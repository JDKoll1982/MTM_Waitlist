using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Setup.Contracts.Services;
using MTM_Waitlist.Module_Setup.Models;
using Microsoft.UI.Dispatching;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MTM_Waitlist.Module_Setup.Services;

public sealed class SetupPersistenceService : ISetupPersistenceService
{
    private readonly IActiveJobCoordinatorService _activeJobCoordinatorService;
    private readonly IMySqlHelperServer _mySqlHelperServer;

    private static string LocalizeOrDefault(string key, string fallback)
    {
        DispatcherQueue? dispatcherQueue;
        try
        {
            dispatcherQueue = DispatcherQueue.GetForCurrentThread();
        }
        catch (COMException)
        {
            return fallback;
        }
        catch (FileNotFoundException)
        {
            return fallback;
        }

        if (dispatcherQueue is null || !dispatcherQueue.HasThreadAccess)
        {
            // Setup persistence frequently runs off the UI thread; avoid WinRT resource-loader COM calls there.
            return fallback;
        }

        var localized = key.GetLocalized();
        return string.Equals(localized, key, StringComparison.Ordinal) ? fallback : localized;
    }

    public SetupPersistenceService(IActiveJobCoordinatorService activeJobCoordinatorService, IMySqlHelperServer mySqlHelperServer)
    {
        _activeJobCoordinatorService = activeJobCoordinatorService;
        _mySqlHelperServer = mySqlHelperServer;
    }

    public async Task<SetupSaveResult> SaveAsync(SetupSaveRequest request, bool forceReplace = false, CancellationToken cancellationToken = default)
    {
        AppLog.Info("SetupPersistence", $"SaveAsync started. ForceReplace={forceReplace}, WorkCenter='{request.WorkCenter}', WO='{request.WorkOrder}', Part='{request.PartNumber}', Sequence='{request.SequenceNumber}'.");
        if (await _activeJobCoordinatorService.HasActiveJobAsync(request.WorkCenter, cancellationToken).ConfigureAwait(false) && !forceReplace)
        {
            AppLog.Info("SetupPersistence", $"Active job exists for WorkCenter='{request.WorkCenter}'. Replacement confirmation required.");
            return new SetupSaveResult
            {
                Success = false,
                RequiresReplacementConfirmation = true,
                Message = string.Format(LocalizeOrDefault("Setup_Review_Confirmation.ReplacePrompt", "Work center '{0}' already has an active setup. Replace it?"), request.WorkCenter)
            };
        }

        // Internal stores are always written live. The former demo short-circuit acknowledged the save
        // without writing it, which is the reported "save acknowledged but the work-center card never
        // updates" defect (FR-001, SC-001).
        var result = await SaveBackendAsync(request, cancellationToken).ConfigureAwait(false);

        AppLog.Info("SetupPersistence", $"SaveAsync completed. Success={result.Success}, RequiresReplacementConfirmation={result.RequiresReplacementConfirmation}, Message='{result.Message}'.");
        return result;
    }

    public async Task<IReadOnlyList<SetupDunnagePart>> LoadSavedDunnageAssignmentsAsync(string workOrder, string partNumber, string sequenceNumber, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(workOrder)
            || string.IsNullOrWhiteSpace(partNumber)
            || string.IsNullOrWhiteSpace(sequenceNumber))
        {
            return Array.Empty<SetupDunnagePart>();
        }

        var rows = await _mySqlHelperServer.ExecuteStoredProcedureQueryAsync(
            "sp_setup_active_job_dunnage_assignments_get",
            new Dictionary<string, object?>
            {
                ["p_work_order"] = workOrder.Trim(),
                ["p_part_number"] = partNumber.Trim(),
                ["p_sequence_number"] = sequenceNumber.Trim(),
            },
            MySqlDatabaseTarget.MtmWaitlist,
            cancellationToken).ConfigureAwait(false);

        if (rows.Count == 0)
        {
            return Array.Empty<SetupDunnagePart>();
        }

        if (!rows[0].TryGetValue("selected_dunnage_parts_json", out var jsonValue) || jsonValue is null)
        {
            return Array.Empty<SetupDunnagePart>();
        }

        var json = Convert.ToString(jsonValue);
        if (string.IsNullOrWhiteSpace(json))
        {
            return Array.Empty<SetupDunnagePart>();
        }

        try
        {
            var payload = JsonSerializer.Deserialize<List<PersistedDunnagePart>>(json) ?? new List<PersistedDunnagePart>();
            return payload
                .Where(item => !string.IsNullOrWhiteSpace(item.Id) && !string.IsNullOrWhiteSpace(item.PartNumber))
                .Select(item => new SetupDunnagePart
                {
                    Id = item.Id ?? string.Empty,
                    TypeId = item.TypeId ?? string.Empty,
                    PartNumber = item.PartNumber ?? string.Empty,
                    DisplayName = string.IsNullOrWhiteSpace(item.DisplayName) ? item.PartNumber ?? string.Empty : item.DisplayName!,
                    WaitlistItem = item.WaitlistItem,
                    WaitlistName = item.WaitlistName ?? string.Empty,
                    DunnageTypeName = item.DunnageTypeName ?? string.Empty,
                    ImagePath = item.ImagePath ?? string.Empty,
                    Metadata = item.Metadata ?? string.Empty,
                })
                .ToArray();
        }
        catch (Exception exception)
        {
            // The saved pair list is a convenience on top of the wizard: a store that cannot answer leaves the
            // person filling the form by hand. Reported, because a silently empty list looks like "nothing was
            // ever saved". Named so a cancellation is not swallowed with it.
            AppLog.Warn(
                "SetupPersistence",
                $"The saved dunnage parts could not be read: {exception.GetType().Name}: {exception.Message}");

            return Array.Empty<SetupDunnagePart>();
        }
    }

    public async Task<string?> LoadSavedScrapTypeAsync(string workOrder, string partNumber, string sequenceNumber, CancellationToken cancellationToken = default)
    {
        AppLog.Info("SetupPersistence", $"LoadSavedScrapTypeAsync started. WO='{workOrder}', Part='{partNumber}', Sequence='{sequenceNumber}'.");
        if (string.IsNullOrWhiteSpace(workOrder)
            || string.IsNullOrWhiteSpace(partNumber)
            || string.IsNullOrWhiteSpace(sequenceNumber))
        {
            AppLog.Info("SetupPersistence", "LoadSavedScrapTypeAsync skipped due to missing required key(s).");
            return null;
        }

        var exactPairScrapType = await LoadSavedScrapTypeInternalAsync(
            workOrder,
            partNumber,
            sequenceNumber,
            cancellationToken).ConfigureAwait(false);

        if (!string.IsNullOrWhiteSpace(exactPairScrapType))
        {
            AppLog.Info("SetupPersistence", $"LoadSavedScrapTypeAsync matched exact WO+Part+Sequence history entry. ScrapType='{exactPairScrapType}'.");
            return exactPairScrapType;
        }

        AppLog.Info("SetupPersistence", "LoadSavedScrapTypeAsync found no exact WO+Part+Sequence history scrap type.");
        return null;
    }

    private async Task<string?> LoadSavedScrapTypeInternalAsync(
        string workOrder,
        string partNumber,
        string sequenceNumber,
        CancellationToken cancellationToken)
    {
        AppLog.Info("SetupPersistence", $"LoadSavedScrapTypeInternalAsync started. Source=setup_part_sequence_custom_data, Scope=Part+Sequence, Part='{partNumber}', Sequence='{sequenceNumber}'.");
                var rows = await _mySqlHelperServer.ExecuteStoredProcedureQueryAsync(
                        "sp_setup_job_history_scrap_type_get",
            new Dictionary<string, object?>
            {
                ["p_work_order"] = workOrder.Trim(),
                ["p_part_number"] = partNumber.Trim(),
                ["p_sequence_number"] = sequenceNumber.Trim(),
            },
            MySqlDatabaseTarget.MtmWaitlist,
            cancellationToken).ConfigureAwait(false);

        AppLog.Info("SetupPersistence", $"LoadSavedScrapTypeInternalAsync query completed. Source=setup_part_sequence_custom_data, RowCount={rows.Count}.");

        if (rows.Count == 0)
        {
            return null;
        }

        if (!rows[0].TryGetValue("selected_scrap_type", out var scrapValue) || scrapValue is null)
        {
            AppLog.Info("SetupPersistence", "LoadSavedScrapTypeInternalAsync found row but selected_scrap_type was null/missing.");
            return null;
        }

        var selectedScrapType = Convert.ToString(scrapValue)?.Trim();
        if (string.IsNullOrWhiteSpace(selectedScrapType))
        {
            AppLog.Info("SetupPersistence", "LoadSavedScrapTypeInternalAsync found row but selected_scrap_type was empty.");
            return null;
        }

        AppLog.Info("SetupPersistence", $"LoadSavedScrapTypeInternalAsync resolved selected_scrap_type='{selectedScrapType}'.");
        return selectedScrapType;
    }

    private async Task<SetupSaveResult> SaveBackendAsync(SetupSaveRequest request, CancellationToken cancellationToken)
    {
        AppLog.Info("SetupPersistence", "SaveBackendAsync started. Loading waitlist SQL script and executing stored procedure.");
        var distinctRequestScrapValues = request.SubordinateParts
            .Select(part => part.SelectedScrapType?.Trim())
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        AppLog.Info("SetupPersistence", $"SaveBackendAsync scrap payload snapshot. RequestSelectedScrapType='{request.SelectedScrapType}', SubordinatePartCount={request.SubordinateParts.Count}, DistinctSubordinateScrapCount={distinctRequestScrapValues.Length}, DistinctSubordinateScrapValues='{string.Join(" | ", distinctRequestScrapValues)}'.");
        _ = await SetupWaitlistMySqlScriptStore.LoadAsync("create.sql", cancellationToken).ConfigureAwait(false);

        var parameters = new Dictionary<string, object?>
        {
            ["p_work_order"] = request.WorkOrder,
            ["p_part_number"] = request.PartNumber,
            ["p_sequence_number"] = request.SequenceNumber,
            ["p_work_center"] = request.WorkCenter,
            ["p_selected_dunnage_type_id"] = request.SelectedDunnageTypeId,
            ["p_selected_dunnage_part_id"] = request.SelectedDunnagePartId,
            ["p_subordinate_parts_json"] = JsonSerializer.Serialize(request.SubordinateParts),
            ["p_selected_dunnage_parts_json"] = JsonSerializer.Serialize(request.SelectedDunnageParts),
            ["p_saved_by_user_id"] = null,
        };
        AppLog.Info("SetupPersistence", $"SaveBackendAsync procedure parameters assembled. SubordinateJsonLength={Convert.ToString(parameters["p_subordinate_parts_json"])?.Length ?? 0}, SelectedDunnageJsonLength={Convert.ToString(parameters["p_selected_dunnage_parts_json"])?.Length ?? 0}." );

        var affectedRows = await _mySqlHelperServer.ExecuteStoredProcedureNonQueryAsync(
            "sp_setup_save_setup",
            parameters,
            MySqlDatabaseTarget.MtmWaitlist,
            cancellationToken).ConfigureAwait(false);

        AppLog.Info("SetupPersistence", $"sp_setup_save_setup completed. AffectedRows={affectedRows}.");

        if (affectedRows <= 0)
        {
            AppLog.Info("SetupPersistence", "SaveBackendAsync failed because stored procedure did not persist any row.");
            return new SetupSaveResult
            {
                Success = false,
                Message = "Setup save failed: no rows were written to setup_active_jobs."
            };
        }

        var customDataRows = await _mySqlHelperServer.ExecuteStoredProcedureNonQueryAsync(
            "sp_setup_part_sequence_custom_data_upsert",
            new Dictionary<string, object?>
            {
                ["p_part_number"] = request.PartNumber,
                ["p_sequence_number"] = request.SequenceNumber,
                ["p_selected_scrap_type"] = request.SelectedScrapType,
                ["p_selected_dunnage_type_id"] = request.SelectedDunnageTypeId,
                ["p_selected_dunnage_part_id"] = request.SelectedDunnagePartId,
                ["p_subordinate_parts_json"] = JsonSerializer.Serialize(request.SubordinateParts),
                ["p_selected_dunnage_parts_json"] = JsonSerializer.Serialize(request.SelectedDunnageParts),
                ["p_updated_by_user_id"] = null,
            },
            MySqlDatabaseTarget.MtmWaitlist,
            cancellationToken).ConfigureAwait(false);

        AppLog.Info("SetupPersistence", $"sp_setup_part_sequence_custom_data_upsert completed. AffectedRows={customDataRows}.");

        // The scrap type belongs to the part: whenever a real scrap decision is saved, write it against every
        // operation sequence of the part as well (owner decision, 2026-12-16), so selecting another sequence
        // rehydrates the same scrap type. A sequence whose own subordinate part declares a scrap keeps that
        // scrap instead of the pick (owner decision, 2026-12-17: the sequence using the MMF part stays Skeleton
        // while the other sequences take the picked type).
        if (ScrapDecisionRules.HasScrapDecision(request.SelectedScrapType) && request.SequenceNumbers.Count > 0)
        {
            foreach (var group in GroupSequencesByScrapType(request))
            {
                var sequenceList = string.Join(",", group.Sequences);
                var scrapRows = await _mySqlHelperServer.ExecuteStoredProcedureNonQueryAsync(
                    "sp_setup_part_sequence_scrap_type_set",
                    new Dictionary<string, object?>
                    {
                        ["p_part_number"] = request.PartNumber,
                        ["p_sequence_numbers"] = sequenceList,
                        ["p_selected_scrap_type"] = group.ScrapType,
                        ["p_updated_by_user_id"] = null,
                    },
                    MySqlDatabaseTarget.MtmWaitlist,
                    cancellationToken).ConfigureAwait(false);

                AppLog.Info("SetupPersistence", $"sp_setup_part_sequence_scrap_type_set completed. ScrapType='{group.ScrapType}', Sequences='{sequenceList}', AffectedRows={scrapRows}.");
            }
        }

        var historyRows = await _mySqlHelperServer.ExecuteStoredProcedureNonQueryAsync(
            "sp_setup_job_history_insert_for_pair",
            new Dictionary<string, object?>
            {
                ["p_event_action"] = "save",
                ["p_changed_by_user_id"] = null,
                ["p_work_order"] = request.WorkOrder,
                ["p_part_number"] = request.PartNumber,
                ["p_sequence_number"] = request.SequenceNumber,
            },
            MySqlDatabaseTarget.MtmWaitlist,
            cancellationToken).ConfigureAwait(false);

        AppLog.Info("SetupPersistence", $"setup_job_history insert completed. AffectedRows={historyRows}.");

        if (historyRows <= 0)
        {
            return new SetupSaveResult
            {
                Success = false,
                Message = "Setup save failed: job history was not recorded."
            };
        }

        var touchRows = await _mySqlHelperServer.ExecuteStoredProcedureNonQueryAsync(
            "sp_setup_work_centers_touch",
            new Dictionary<string, object?>
            {
                ["p_work_center"] = request.WorkCenter,
                ["p_updated_by_user_id"] = null,
            },
            MySqlDatabaseTarget.MtmWaitlist,
            cancellationToken).ConfigureAwait(false);

        AppLog.Info("SetupPersistence", $"sp_setup_work_centers_touch completed. WorkCenter='{request.WorkCenter}', AffectedRows={touchRows}.");

        await _activeJobCoordinatorService.RegisterActiveJobAsync(request, cancellationToken).ConfigureAwait(false);
        AppLog.Info("SetupPersistence", "Active job coordinator registration completed.");

        return new SetupSaveResult
        {
            Success = affectedRows > 0,
            Message = LocalizeOrDefault("Setup_Review_Status.Saved", "Setup was saved successfully.")
        };
    }

    /// <summary>
    /// Groups the part's operation sequences by the scrap type each one is saved with: the saved pick for every
    /// sequence, except a sequence listed in <see cref="SetupSaveRequest.ScrapTypeOverridesBySequence"/> (one whose
    /// own subordinate part declares a scrap in USER_8), which keeps its declared scrap.
    /// </summary>
    internal static IReadOnlyList<(string ScrapType, List<string> Sequences)> GroupSequencesByScrapType(SetupSaveRequest request)
    {
        var pick = request.SelectedScrapType?.Trim() ?? string.Empty;
        var overrides = request.ScrapTypeOverridesBySequence;
        var groups = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var sequence in request.SequenceNumbers
            .Select(value => value?.Trim() ?? string.Empty)
            .Where(value => value.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var scrapType = overrides.TryGetValue(sequence, out var declared) && !string.IsNullOrWhiteSpace(declared)
                ? declared.Trim()
                : pick;
            if (!groups.TryGetValue(scrapType, out var sequences))
            {
                sequences = new List<string>();
                groups[scrapType] = sequences;
            }

            sequences.Add(sequence);
        }

        return groups
            .OrderBy(group => string.Equals(group.Key, pick, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .Select(group => (group.Key, group.Value))
            .ToArray();
    }

    private sealed class PersistedDunnagePart
    {
        [JsonPropertyName("Id")]
        public string? Id { get; set; }

        [JsonPropertyName("TypeId")]
        public string? TypeId { get; set; }

        [JsonPropertyName("PartNumber")]
        public string? PartNumber { get; set; }

        [JsonPropertyName("DisplayName")]
        public string? DisplayName { get; set; }

        [JsonPropertyName("WaitlistItem")]
        public bool WaitlistItem { get; set; }

        [JsonPropertyName("WaitlistName")]
        public string? WaitlistName { get; set; }

        [JsonPropertyName("DunnageTypeName")]
        public string? DunnageTypeName { get; set; }

        [JsonPropertyName("ImagePath")]
        public string? ImagePath { get; set; }

        [JsonPropertyName("Metadata")]
        public string? Metadata { get; set; }
    }
}