using System.Collections.Concurrent;
using System.Text.Json;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Module_Settings.Services;
using MTM_Waitlist.Module_Waitlist.Helpers;
using MTM_Waitlist.Module_Waitlist.Models;

namespace MTM_Waitlist.Module_Waitlist.Services;

public sealed class WaitlistRequestService : IWaitlistRequestService
{
    public event EventHandler? RequestsChanged;

    private readonly IMySqlHelperServer? _mySqlHelperServer;
    private readonly INewRequestAlertNotifier? _newRequestAlertNotifier;
    private readonly IUrgencyDeadlineService? _urgencyDeadlineService;

    /// <summary>
    /// Where the resolved-retention window is read from.
    /// </summary>
    /// <remarks>
    /// <c>waitlist.resolved_retention_days</c> is seeded at 90 and is a plant setting, not a build constant, so the
    /// number is read rather than compiled in. Absent or unreadable leaves
    /// <see cref="ResolvedRetentionFilter.DefaultResolvedRetentionDays"/> in force: a board that stops showing
    /// recently finished work because a settings read failed would be the worse failure.
    /// </remarks>
    private readonly IConfigSettingsValueService? _configSettingsValueService;

    /// <summary>The setting the retention window comes from; seeded at 90 days.</summary>
    internal const string ResolvedRetentionSettingKey = "waitlist.resolved_retention_days";

    /// <summary>The scope the setting is stored under; it is a plant-wide number.</summary>
    internal const string ResolvedRetentionScopeKey = "all_users";

    /// <summary>
    /// The longest window the setting may name. A year is already far longer than any shop-floor board needs, and
    /// a typo of 9000 must not stall the read by asking for a decade of closed requests.
    /// </summary>
    internal const int MaximumResolvedRetentionDays = 3650;

    /// <summary>The store-side duplicate read, whose contract is `contracts/sp_waitlist_request_active_match_get.md`.</summary>
    internal const string ActiveMatchProcedure = "sp_waitlist_request_active_match_get";

    /// <summary>
    /// How long the store-side duplicate read may take before the submission stops waiting for it.
    /// </summary>
    /// <remarks>
    /// The read exists for a duplicate raised on a different workstation, so it is a courtesy around the
    /// person's own submission rather than part of it. The seam's retry budget alone can spend three command
    /// timeouts on a store that will not answer, and three seconds is long enough for the one indexed row this
    /// procedure looks for while still short enough that a stuck store reads as no match with the person still at
    /// the button (FR-005). A missed duplicate costs the floor a second request it can cancel; a submit that hangs
    /// costs the person the work in front of them.
    /// </remarks>
    internal static readonly TimeSpan DuplicateReadTimeout = TimeSpan.FromSeconds(3);

    /// <summary>
    /// The one place this service asks what a person may do, so a handler action is refused at the action and
    /// not only at the control that offered it (FR-056, FR-117). A caller that never drew the screen is refused
    /// here too, which is the whole point of asking a second time.
    /// </summary>
    private readonly IPermissionService? _permissionService;
    private readonly ConcurrentDictionary<Guid, WaitlistRequest> _requests = new();
    private readonly ConcurrentDictionary<Guid, List<WaitlistRequestAuditEntry>> _auditTrail = new();

    public WaitlistRequestService(
        IMySqlHelperServer? mySqlHelperServer = null,
        INewRequestAlertNotifier? newRequestAlertNotifier = null,
        IUrgencyDeadlineService? urgencyDeadlineService = null,
        IPermissionService? permissionService = null,
        IConfigSettingsValueService? configSettingsValueService = null)
    {
        _mySqlHelperServer = mySqlHelperServer;
        _newRequestAlertNotifier = newRequestAlertNotifier;
        _urgencyDeadlineService = urgencyDeadlineService;
        _permissionService = permissionService;
        _configSettingsValueService = configSettingsValueService;
    }

    public async Task<int> RefreshFromDatabaseAsync(string? building = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // The app's own store is always read live: there is no mock/demo short-circuit (FR-001, SC-002).
        if (_mySqlHelperServer is null)
        {
            AppLog.Info("WaitlistRequest", "RefreshFromDatabaseAsync skipped: no MySQL helper is configured.");
            return 0;
        }

        var retentionDays = await ResolveResolvedRetentionDaysAsync().ConfigureAwait(false);
        var resolvedSince = ResolvedRetentionFilter.RetentionCutoff(DateTimeOffset.UtcNow, retentionDays);

        var rows = await _mySqlHelperServer.ExecuteStoredProcedureQueryAsync(
            "sp_waitlist_request_list",
            new Dictionary<string, object?>
            {
                ["p_building"] = building,

                // Resolved rows are read so a request that was completed inside the retention window stays in the
                // session: "my requests" promises every status, and the detail page can still be reached by id
                // after a refresh. The board itself keeps its open-only rule — GetActiveRequests draws Pending and
                // Accepted — so asking for resolved rows changes nothing about what the board shows. The window is
                // what keeps this from growing without limit, and it is applied in the stored procedure rather than
                // after the read, so a year of closed requests is never fetched only to be discarded.
                ["p_include_resolved"] = 1,
                ["p_resolved_since"] = resolvedSince.UtcDateTime,
            },
            MySqlDatabaseTarget.MtmWaitlist,
            cancellationToken).ConfigureAwait(false);

        var loaded = new List<WaitlistRequest>(rows.Count);
        var now = DateTimeOffset.UtcNow;
        foreach (var row in rows)
        {
            var mapped = MapRowToRequest(row);
            if (mapped is null)
            {
                continue;
            }

            // Belt and braces over the procedure's own filter: the read is the authority on which rows exist, and
            // this is the authority on which of them are still current. An open request carries no completion time
            // and always passes; a resolved one is aged out once its completion falls outside the window.
            if (mapped.CompletedUtc is { } completed
                && ResolvedRetentionFilter.IsAgedOut(completed, now, retentionDays))
            {
                continue;
            }

            loaded.Add(mapped);
        }

        // The DB is the authoritative source for open requests: replace the in-memory set with the rows
        // read back so the list reflects reality.
        _requests.Clear();
        foreach (var request in loaded)
        {
            _requests[request.Id] = request;
        }

        AppLog.Info("WaitlistRequest", $"RefreshFromDatabaseAsync loaded {loaded.Count} open request(s) from DB. Building='{building ?? "all"}'.");
        return loaded.Count;
    }

    /// <summary>
    /// How many days a resolved request stays on the board, from <c>waitlist.resolved_retention_days</c>.
    /// </summary>
    /// <returns>
    /// The configured window, or <see cref="ResolvedRetentionFilter.DefaultResolvedRetentionDays"/> when there is no
    /// settings service, the read fails, or the stored value is not a usable day count.
    /// </returns>
    private async Task<int> ResolveResolvedRetentionDaysAsync()
    {
        if (_configSettingsValueService is null)
        {
            return ResolvedRetentionFilter.DefaultResolvedRetentionDays;
        }

        try
        {
            var setting = await _configSettingsValueService
                .GetSettingValueAsync(ResolvedRetentionSettingKey, ResolvedRetentionScopeKey)
                .ConfigureAwait(false);

            var days = setting?.SettingValueInt;
            return days is > 0 and <= MaximumResolvedRetentionDays
                ? (int)days.Value
                : ResolvedRetentionFilter.DefaultResolvedRetentionDays;
        }
        catch (Exception ex)
        {
            AppLog.Error(
                "WaitlistRequest",
                ex,
                $"The resolved-retention window could not be read, so {ResolvedRetentionFilter.DefaultResolvedRetentionDays} days is in force.");
            return ResolvedRetentionFilter.DefaultResolvedRetentionDays;
        }
    }

    /// <summary>
    /// Turns one row of <c>sp_waitlist_request_list</c> into the request the card is built from.
    /// </summary>
    /// <remarks>
    /// Internal rather than private because it is the one mapper between the store's row shape and the card, and a
    /// check that drives the card from a live store has to map its rows exactly as the list does rather than
    /// through a second copy that can drift from this one (the suite reaches internals through
    /// <c>InternalsVisibleTo</c>).
    /// </remarks>
    internal static WaitlistRequest? MapRowToRequest(IReadOnlyDictionary<string, object?> row)
    {
        var publicId = ReadString(row, "public_id");
        if (!Guid.TryParse(publicId, out var requestId))
        {
            return null;
        }

        return new WaitlistRequest
        {
            Id = requestId,
            Building = ReadString(row, "building"),
            WorkCenter = ReadString(row, "work_center"),
            Category = ReadString(row, "category"),
            Item = ReadString(row, "item"),
            InputValue = ReadNullableString(row, "input_value"),
            HandlerStatus = ReadNullableString(row, "handler_status"),
            Answers = ReadAnswers(row, "answers_json"),
            IsGeneric = ReadBool(row, "is_generic"),
            Description = ReadNullableString(row, "description"),
            AcceptedWarnings = ReadWarnings(row, "accepted_warnings_json"),
            ActiveSetupJobId = ReadString(row, "active_setup_job_id"),
            ProvenanceWorkOrder = ReadNullableString(row, "provenance_work_order"),
            WorkCenterName = ReadString(row, "work_center_name"),
            RequesterEmployeeNumber = ReadString(row, "requester_employee_number"),
            RequesterEmployeeName = ReadString(row, "requester_employee_name"),
            Status = ReadString(row, "status"),
            RequestedUtc = ReadDateTimeUtc(row, "requested_utc") ?? DateTimeOffset.UtcNow,
            TargetTimeUtc = ReadDateTimeUtc(row, "target_time_utc"),
            IsOverdue = ReadBool(row, "is_overdue"),
            AssignedMaterialHandler = ReadNullableString(row, "assigned_material_handler"),
            AssignedMaterialHandlerName = ReadNullableString(row, "assigned_material_handler_name"),
            CancellationReason = ReadNullableString(row, "cancellation_reason"),
            CanceledUtc = ReadDateTimeUtc(row, "canceled_utc"),
            CanceledByEmployeeNumber = ReadNullableString(row, "canceled_by_employee_number"),
            Note = ReadNullableString(row, "note"),
            AcceptedUtc = ReadDateTimeUtc(row, "accepted_utc"),
            CompletedUtc = ReadDateTimeUtc(row, "completed_utc"),
            ReleasedUtc = ReadDateTimeUtc(row, "released_utc"),
            UpdatedUtc = ReadDateTimeUtc(row, "updated_utc"),
            LastMessageUtc = ReadDateTimeUtc(row, "last_message_utc"),
        };
    }

    private static string ReadString(IReadOnlyDictionary<string, object?> row, string key)
        => row.TryGetValue(key, out var value) ? Convert.ToString(value)?.Trim() ?? string.Empty : string.Empty;

    /// <summary>
    /// The Item code a draft asks for. The wizard sets it from the Item step, and it is the draft's single
    /// identity — there is no legacy (type, subtype) pair to fall back on, because the store carries neither
    /// column and a request that carried a second, derived pair could disagree with itself (FR-004, FR-023).
    /// </summary>
    private static string ResolveItemCode(WaitlistRequestDraft draft)
        => string.IsNullOrWhiteSpace(draft.Item) ? string.Empty : draft.Item.Trim();

    private static string? ReadNullableString(IReadOnlyDictionary<string, object?> row, string key)
    {
        var value = ReadString(row, key);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static bool ReadBool(IReadOnlyDictionary<string, object?> row, string key)
    {
        if (row.TryGetValue(key, out var value) && value is not null)
        {
            try { return Convert.ToBoolean(value); }
            catch (Exception) { /* fall through */ }
        }
        return false;
    }

    private static DateTimeOffset? ReadDateTimeUtc(IReadOnlyDictionary<string, object?> row, string key)
    {
        if (row.TryGetValue(key, out var value) && value is not null)
        {
            if (value is DateTime dateTime)
            {
                return new DateTimeOffset(DateTime.SpecifyKind(dateTime, DateTimeKind.Utc));
            }
            if (DateTimeOffset.TryParse(Convert.ToString(value), out var parsed))
            {
                return parsed.ToUniversalTime();
            }
        }
        return null;
    }

    /// <summary>
    /// The request's captured answers, read from the stored label-to-value JSON object, or null when the row
    /// carries none. A blank entry is dropped rather than carried, so the card adds no cell for an answer the
    /// request never gave (FR-006, FR-073).
    /// </summary>
    /// <remarks>
    /// A payload that cannot be read yields no answers rather than a half-read map or an exception: the list is
    /// what the whole screen is built from, and one unusable row must not take the list with it.
    /// </remarks>
    private static IReadOnlyDictionary<string, string>? ReadAnswers(IReadOnlyDictionary<string, object?> row, string key)
    {
        var json = ReadNullableString(row, key);
        if (json is null)
        {
            return null;
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<Dictionary<string, string?>>(json);
            if (parsed is null || parsed.Count == 0)
            {
                return null;
            }

            var answers = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (label, value) in parsed)
            {
                if (string.IsNullOrWhiteSpace(label) || string.IsNullOrWhiteSpace(value))
                {
                    continue;
                }

                answers[label.Trim()] = value.Trim();
            }

            return answers.Count == 0 ? null : answers;
        }
        catch (JsonException)
        {
            AppLog.Info("WaitlistRequest", $"The stored answers payload could not be read and was ignored. Payload='{json}'.");
            return null;
        }
    }

    public IReadOnlyList<WaitlistRequest> GetActiveRequests(string? building = null)
    {
        var normalizedBuilding = building?.Trim();
        return _requests.Values
            .Where(request => string.IsNullOrWhiteSpace(normalizedBuilding) || string.Equals(request.Building, normalizedBuilding, StringComparison.OrdinalIgnoreCase))
            .Where(request => string.Equals(request.Status, "Pending", StringComparison.OrdinalIgnoreCase) || string.Equals(request.Status, "Accepted", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(request => request.RequestedUtc)
            .ToArray();
    }

    public WaitlistRequest? GetRequest(Guid requestId)
    {
        return _requests.TryGetValue(requestId, out var request) ? request : null;
    }

    /// <summary>
    /// Returns the requests submitted by a given requester (across all statuses so the "My
    /// Requests" view can show Waiting, In Progress, Done, and Cancelled together), optionally
    /// scoped to a building, newest first.
    /// </summary>
    public IReadOnlyList<WaitlistRequest> GetMyRequests(string requesterEmployeeNumber, string? building = null)
    {
        var normalizedRequester = (requesterEmployeeNumber ?? string.Empty).Trim();
        var normalizedBuilding = building?.Trim();
        return _requests.Values
            .Where(request => string.Equals(request.RequesterEmployeeNumber, normalizedRequester, StringComparison.OrdinalIgnoreCase))
            .Where(request => string.IsNullOrWhiteSpace(normalizedBuilding) || string.Equals(request.Building, normalizedBuilding, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(request => request.RequestedUtc)
            .ToArray();
    }

    public IReadOnlyList<WaitlistRequestAuditEntry> GetAuditTrail(Guid requestId)
    {
        if (_auditTrail.TryGetValue(requestId, out var auditEntries))
        {
            return auditEntries.OrderBy(item => item.OccurredUtc).ToArray();
        }

        return Array.Empty<WaitlistRequestAuditEntry>();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<WaitlistRequestAuditEntry>> LoadAuditTrailAsync(Guid requestId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_mySqlHelperServer is null)
        {
            return GetAuditTrail(requestId);
        }

        IReadOnlyList<IReadOnlyDictionary<string, object?>> rows;
        try
        {
            rows = await _mySqlHelperServer.ExecuteStoredProcedureQueryAsync(
                "sp_waitlist_request_audit_list",
                new Dictionary<string, object?>
                {
                    ["p_request_public_id"] = requestId.ToString(),
                },
                MySqlDatabaseTarget.MtmWaitlist,
                cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // A history that cannot be read is reported by leaving the in-memory trail in place. Replacing it
            // with the empty set would render a failed read as "this request has no history".
            AppLog.Error("WaitlistRequest", ex, $"Reading the audit trail for request '{requestId}' failed; keeping what this session already holds.");
            return GetAuditTrail(requestId);
        }

        var merged = new List<WaitlistRequestAuditEntry>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        void Add(WaitlistRequestAuditEntry entry)
        {
            // An entry this session already holds is also in the store, so the two sources overlap. The key is
            // the entry's own content, which makes the merge idempotent however many times it runs.
            //
            // The time component is truncated to whole seconds on purpose. occurred_utc is a MySQL datetime
            // with no fractional part, so the store returns 04:38:00 while this session stamped 04:38:00.897 —
            // comparing full precision made one note look like two, and the history showed it twice.
            var key = string.Join(
                '|',
                TruncateToSeconds(entry.OccurredUtc).ToString("O", System.Globalization.CultureInfo.InvariantCulture),
                entry.EventType,
                entry.EmployeeNumber ?? string.Empty,
                entry.Details ?? string.Empty);

            if (seen.Add(key))
            {
                merged.Add(entry);
            }
        }

        foreach (var row in rows)
        {
            var mapped = MapRowToAuditEntry(requestId, row);
            if (mapped is not null)
            {
                Add(mapped);
            }
        }

        foreach (var entry in GetAuditTrail(requestId))
        {
            Add(entry);
        }

        var ordered = merged.OrderBy(entry => entry.OccurredUtc).ToArray();
        _auditTrail[requestId] = ordered.ToList();
        AppLog.Info("WaitlistRequest", $"Audit trail loaded for request '{requestId}'. Entries={ordered.Length}.");
        return ordered;
    }

    /// <summary>
    /// Drops the sub-second part of a timestamp, matching the precision the store can hold
    /// (<c>occurred_utc</c> is a MySQL <c>datetime</c>). This is what lets an entry this session recorded be
    /// recognised as the same entry the store returns, instead of being merged in beside it as a duplicate.
    /// </summary>
    private static DateTimeOffset TruncateToSeconds(DateTimeOffset value) =>
        new(value.Ticks - (value.Ticks % TimeSpan.TicksPerSecond), value.Offset);

    private static WaitlistRequestAuditEntry? MapRowToAuditEntry(Guid requestId, IReadOnlyDictionary<string, object?> row)    {
        var eventType = ReadString(row, "event_type");
        if (string.IsNullOrWhiteSpace(eventType))
        {
            return null;
        }

        return new WaitlistRequestAuditEntry
        {
            RequestId = requestId,
            FromStatus = ReadNullableString(row, "from_status"),
            ToStatus = ReadNullableString(row, "to_status"),
            EventType = eventType,
            OccurredUtc = ReadDateTimeUtc(row, "occurred_utc") ?? DateTimeOffset.UtcNow,
            EmployeeNumber = ReadNullableString(row, "actor_employee_number"),
            EmployeeName = ReadNullableString(row, "actor_employee_name"),
            Details = ReadNullableString(row, "details"),
        };
    }

    public async Task<bool> TransitionStatusAsync(Guid requestId, string status, string? cancellationReason = null, string? canceledByEmployeeNumber = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!_requests.TryGetValue(requestId, out var existing))
        {
            return false;
        }

        var normalizedStatus = (status ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalizedStatus))
        {
            return false;
        }

        var nextStatus = NormalizeStatus(normalizedStatus, status);

        if (!IsValidStatusTransition(existing.Status, nextStatus))
        {
            return false;
        }

        var updated = WithNextStatus(existing, nextStatus, cancellationReason, canceledByEmployeeNumber);

        _requests[requestId] = updated;
        AppLog.Info(
            "WaitlistRequest",
            $"Request '{requestId}' transitioned from '{existing.Status}' to '{nextStatus}'. AcceptedUtc='{updated.AcceptedUtc}', CompletedUtc='{updated.CompletedUtc}'.");
        await RecordAuditAsync(requestId, existing.Status, nextStatus, nextStatus, canceledByEmployeeNumber, null, cancellationReason, cancellationToken);

        // Persist the transition to the MySQL DB whenever a helper is present. The in-memory request id
        // equals the DB public_id (client-supplied on insert / DB row id on load), so the status update
        // targets the correct row. The transition is guarded on the state read a moment ago (FR-043), so a
        // store that no longer holds that state reports zero rows rather than overwriting whoever got there
        // first.
        if (_mySqlHelperServer is not null)
        {
            var rowsAffected = await _mySqlHelperServer.ExecuteStoredProcedureNonQueryAsync(
                "sp_waitlist_request_status_update",
                new Dictionary<string, object?>
                {
                    ["p_public_id"] = requestId.ToString(),
                    ["p_status"] = nextStatus,
                    ["p_assigned_material_handler"] = updated.AssignedMaterialHandler,
                    ["p_cancellation_reason"] = string.Equals(nextStatus, CanceledStatus, StringComparison.OrdinalIgnoreCase) ? cancellationReason : null,
                    ["p_canceled_by_employee_number"] = string.Equals(nextStatus, CanceledStatus, StringComparison.OrdinalIgnoreCase) ? canceledByEmployeeNumber : null,
                    ["p_note"] = updated.Note,
                    ["p_expected_status"] = existing.Status,
                },
                MySqlDatabaseTarget.MtmWaitlist,
                cancellationToken).ConfigureAwait(false);
            AppLog.Info("WaitlistRequest", $"Status transition '{nextStatus}' persisted to DB for request '{requestId}'. RowsAffected={rowsAffected}.");
        }

        RequestsChanged?.Invoke(this, EventArgs.Empty);
        await Task.CompletedTask.ConfigureAwait(false);
        return true;
    }

    /// <summary>The one status this service cancels a request into.</summary>
    private const string CanceledStatus = "Canceled";

    /// <summary>The status the caller named, refusing a word the request model does not carry.</summary>
    private static string NormalizeStatus(string normalizedStatus, string? status) => normalizedStatus switch
    {
        "Pending" => "Pending",
        "Accepted" => "Accepted",
        "Completed" => "Completed",
        CanceledStatus => CanceledStatus,
        _ => throw new ArgumentOutOfRangeException(nameof(status), $"Unsupported request status '{status}'.")
    };

    /// <summary>Copies a request onto its next status, stamping only the times that status gives.</summary>
    private static WaitlistRequest WithNextStatus(
        WaitlistRequest existing,
        string nextStatus,
        string? cancellationReason,
        string? canceledByEmployeeNumber)
    {
        var isCanceled = string.Equals(nextStatus, CanceledStatus, StringComparison.OrdinalIgnoreCase);

        return new WaitlistRequest
        {
            Id = existing.Id,
            Building = existing.Building,
            WorkCenter = existing.WorkCenter,
            Category = existing.Category,
            Item = existing.Item,
            InputValue = existing.InputValue,
            HandlerStatus = existing.HandlerStatus,
            Answers = existing.Answers,
            ActiveSetupJobId = existing.ActiveSetupJobId,
            WorkCenterName = existing.WorkCenterName,
            RequesterEmployeeNumber = existing.RequesterEmployeeNumber,
            RequesterEmployeeName = existing.RequesterEmployeeName,
            Status = nextStatus,
            RequestedUtc = existing.RequestedUtc,
            TargetTimeUtc = existing.TargetTimeUtc,
            IsOverdue = existing.IsOverdue,
            AssignedMaterialHandler = existing.AssignedMaterialHandler,
            AssignedMaterialHandlerName = existing.AssignedMaterialHandlerName,
            CancellationReason = isCanceled
                ? (string.IsNullOrWhiteSpace(cancellationReason) ? existing.CancellationReason : cancellationReason.Trim())
                : null,
            CanceledUtc = isCanceled ? DateTimeOffset.UtcNow : null,
            CanceledByEmployeeNumber = isCanceled
                ? (string.IsNullOrWhiteSpace(canceledByEmployeeNumber) ? existing.CanceledByEmployeeNumber : canceledByEmployeeNumber.Trim())
                : null,
            AcceptedUtc = string.Equals(nextStatus, "Accepted", StringComparison.OrdinalIgnoreCase)
                ? (existing.AcceptedUtc ?? DateTimeOffset.UtcNow)
                : existing.AcceptedUtc,
            CompletedUtc = string.Equals(nextStatus, "Completed", StringComparison.OrdinalIgnoreCase)
                ? (existing.CompletedUtc ?? DateTimeOffset.UtcNow)
                : existing.CompletedUtc,
            ReleasedUtc = existing.ReleasedUtc,
            Note = existing.Note,
            LastMessageUtc = existing.LastMessageUtc,
        };
    }

    public async Task<WaitlistRequestCancelResult> CancelOwnRequestAsync(
        Guid requestId,
        string requesterEmployeeNumber,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!_requests.TryGetValue(requestId, out var existing))
        {
            AppLog.Info("WaitlistRequest", $"Cancel-own skipped: request '{requestId}' not found.");
            return WaitlistRequestCancelResult.NotFound();
        }

        var normalizedRequester = (requesterEmployeeNumber ?? string.Empty).Trim();
        if (!string.Equals(normalizedRequester, existing.RequesterEmployeeNumber, StringComparison.OrdinalIgnoreCase))
        {
            AppLog.Info(
                "WaitlistRequest",
                $"Cancel-own denied: requester '{normalizedRequester}' is not the creator of request '{requestId}' (creator '{existing.RequesterEmployeeNumber}').");
            return WaitlistRequestCancelResult.NotOwnedByRequester();
        }

        if (!string.Equals(existing.Status, "Pending", StringComparison.OrdinalIgnoreCase))
        {
            AppLog.Info(
                "WaitlistRequest",
                $"Cancel-own denied: request '{requestId}' is in state '{existing.Status}', not Waiting (Pending).");
            return WaitlistRequestCancelResult.NotInCancelableState();
        }

        var transitioned = await TransitionStatusAsync(requestId, CanceledStatus, reason, normalizedRequester, cancellationToken).ConfigureAwait(false);
        if (!transitioned)
        {
            return WaitlistRequestCancelResult.Failed();
        }

        _requests.TryGetValue(requestId, out var cancelled);
        AppLog.Info("WaitlistRequest", $"Requester '{normalizedRequester}' cancelled their own request '{requestId}'. Reason='{(reason ?? "null")}'.");
        return cancelled is null ? WaitlistRequestCancelResult.Failed() : WaitlistRequestCancelResult.Success(cancelled);
    }

    public void Reset()
    {
        _requests.Clear();
        _auditTrail.Clear();
    }

    public async Task<WaitlistRequest?> UpdateNoteAsync(
        Guid requestId,
        string? note,
        string? actorEmployeeNumber = null,
        string? actorEmployeeName = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!_requests.TryGetValue(requestId, out var existing))
        {
            AppLog.Info("WaitlistRequest", $"Update note skipped: request '{requestId}' not found.");
            return null;
        }

        var normalizedNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (string.Equals(existing.Note ?? string.Empty, normalizedNote ?? string.Empty, StringComparison.Ordinal))
        {
            return existing; // no change
        }

        // The audit entry is written first so the row can carry the very instant the message was recorded. The
        // card's new-message indicator compares against it, and a second clock reading would drift from the
        // timestamp the store holds.
        var entry = await RecordAuditAsync(requestId, existing.Status, existing.Status, "NoteUpdated", actorEmployeeNumber, actorEmployeeName, normalizedNote, cancellationToken).ConfigureAwait(false);

        var updated = new WaitlistRequest
        {
            Id = existing.Id,
            Building = existing.Building,
            WorkCenter = existing.WorkCenter,
            Category = existing.Category,
            Item = existing.Item,
            InputValue = existing.InputValue,
            HandlerStatus = existing.HandlerStatus,
            Answers = existing.Answers,
            ActiveSetupJobId = existing.ActiveSetupJobId,
            WorkCenterName = existing.WorkCenterName,
            RequesterEmployeeNumber = existing.RequesterEmployeeNumber,
            RequesterEmployeeName = existing.RequesterEmployeeName,
            Status = existing.Status,
            RequestedUtc = existing.RequestedUtc,
            TargetTimeUtc = existing.TargetTimeUtc,
            IsOverdue = existing.IsOverdue,
            AssignedMaterialHandler = existing.AssignedMaterialHandler,
            AssignedMaterialHandlerName = existing.AssignedMaterialHandlerName,
            CancellationReason = existing.CancellationReason,
            CanceledUtc = existing.CanceledUtc,
            CanceledByEmployeeNumber = existing.CanceledByEmployeeNumber,
            AcceptedUtc = existing.AcceptedUtc,
            CompletedUtc = existing.CompletedUtc,
            ReleasedUtc = existing.ReleasedUtc,
            UpdatedUtc = existing.UpdatedUtc,
            Note = normalizedNote,
            // A note written by a person is a message; clearing the note is not, so the marker keeps the time of
            // the last thing somebody actually said.
            LastMessageUtc = string.IsNullOrWhiteSpace(normalizedNote) ? existing.LastMessageUtc : entry.OccurredUtc,
        };

        _requests[requestId] = updated;
        AppLog.Info("WaitlistRequest", $"Note updated for request '{requestId}'. Status='{updated.Status}'.");

        // Persist the note through the status-update path (status unchanged).
        if (_mySqlHelperServer is not null)
        {
            try
            {
                await _mySqlHelperServer.ExecuteStoredProcedureNonQueryAsync(
                    "sp_waitlist_request_status_update",
                    new Dictionary<string, object?>
                    {
                        ["p_public_id"] = requestId.ToString(),
                        ["p_status"] = updated.Status,
                        ["p_assigned_material_handler"] = updated.AssignedMaterialHandler,
                        ["p_cancellation_reason"] = updated.CancellationReason,
                        ["p_canceled_by_employee_number"] = updated.CanceledByEmployeeNumber,
                        ["p_note"] = updated.Note,
                        ["p_expected_status"] = existing.Status,
                    },
                    MySqlDatabaseTarget.MtmWaitlist,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                AppLog.Error("WaitlistRequest", ex, $"Failed to persist note for request '{requestId}'.");
            }
        }

        RequestsChanged?.Invoke(this, EventArgs.Empty);
        return updated;
    }

    public async Task<WaitlistRequest?> AcceptAsync(
        Guid requestId,
        string handlerEmployeeNumber,
        string? handlerEmployeeName = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!_requests.TryGetValue(requestId, out var existing))
        {
            return null;
        }

        var handler = (handlerEmployeeNumber ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(handler))
        {
            return null;
        }

        // Only an available (Pending / unclaimed) request may be accepted.
        if (!RequestActionPolicy.IsAvailable(existing.Status))
        {
            return null;
        }

        // And only a person who holds the named permission may accept. The status rule above is about the
        // request; this one is about the person, and it is asked here rather than only on the screen so a
        // caller that never drew the screen is refused (FR-056). An unreachable store answers from the shipped
        // fallback rather than refusing, so an outage does not stop the shop floor (FR-050).
        if (!await RequestActionPolicy.CanViewerHandleRequestsAsync(_permissionService, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        var updated = new WaitlistRequest
        {
            Id = existing.Id,
            Building = existing.Building,
            WorkCenter = existing.WorkCenter,
            Category = existing.Category,
            Item = existing.Item,
            InputValue = existing.InputValue,
            HandlerStatus = existing.HandlerStatus,
            Answers = existing.Answers,
            ActiveSetupJobId = existing.ActiveSetupJobId,
            WorkCenterName = existing.WorkCenterName,
            RequesterEmployeeNumber = existing.RequesterEmployeeNumber,
            RequesterEmployeeName = existing.RequesterEmployeeName,
            Status = "Accepted",
            RequestedUtc = existing.RequestedUtc,
            TargetTimeUtc = existing.TargetTimeUtc,
            IsOverdue = existing.IsOverdue,
            AssignedMaterialHandler = handler,
            // The handler who took this request is the caller, so the name is known here and the row (and the
            // card drawn from it) names them immediately, without waiting for the next list read to resolve it.
            AssignedMaterialHandlerName = string.IsNullOrWhiteSpace(handlerEmployeeName) ? null : handlerEmployeeName.Trim(),
            CancellationReason = null,
            CanceledUtc = null,
            CanceledByEmployeeNumber = null,
            AcceptedUtc = existing.AcceptedUtc ?? DateTimeOffset.UtcNow,
            CompletedUtc = existing.CompletedUtc,
            ReleasedUtc = existing.ReleasedUtc,
            Note = existing.Note,
            LastMessageUtc = existing.LastMessageUtc,
        };

        var applied = await PersistHandlerActionAsync(requestId, existing.Status, updated, "Accepted", handler, handlerEmployeeName, "Waitlist_History_Event.Accepted".GetLocalized(), cancellationToken).ConfigureAwait(false);
        if (!applied)
        {
            // Another handler got there first: the store refused the transition, so this handler did not take
            // the request and must not be told they did (FR-043, FR-026).
            return null;
        }

        AppLog.Info("WaitlistRequest", $"Request '{requestId}' accepted by handler '{handler}'. Status 'Pending' -> 'Accepted'.");
        return updated;
    }

    public async Task<WaitlistRequest?> CompleteAsync(
        Guid requestId,
        string handlerEmployeeNumber,
        string? handlerEmployeeName = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!_requests.TryGetValue(requestId, out var existing))
        {
            return null;
        }

        var handler = (handlerEmployeeNumber ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(handler)
            || !RequestActionPolicy.CanViewerCompleteOrRelease(existing.Status, existing.AssignedMaterialHandler, handler)
            || !await RequestActionPolicy.CanViewerHandleRequestsAsync(_permissionService, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        var updated = new WaitlistRequest
        {
            Id = existing.Id,
            Building = existing.Building,
            WorkCenter = existing.WorkCenter,
            Category = existing.Category,
            Item = existing.Item,
            InputValue = existing.InputValue,
            HandlerStatus = existing.HandlerStatus,
            Answers = existing.Answers,
            ActiveSetupJobId = existing.ActiveSetupJobId,
            WorkCenterName = existing.WorkCenterName,
            RequesterEmployeeNumber = existing.RequesterEmployeeNumber,
            RequesterEmployeeName = existing.RequesterEmployeeName,
            Status = "Completed",
            RequestedUtc = existing.RequestedUtc,
            TargetTimeUtc = existing.TargetTimeUtc,
            IsOverdue = existing.IsOverdue,
            AssignedMaterialHandler = existing.AssignedMaterialHandler,
            AssignedMaterialHandlerName = existing.AssignedMaterialHandlerName,
            CancellationReason = existing.CancellationReason,
            CanceledUtc = existing.CanceledUtc,
            CanceledByEmployeeNumber = existing.CanceledByEmployeeNumber,
            AcceptedUtc = existing.AcceptedUtc,
            CompletedUtc = existing.CompletedUtc ?? DateTimeOffset.UtcNow,
            ReleasedUtc = existing.ReleasedUtc,
            Note = existing.Note,
            LastMessageUtc = existing.LastMessageUtc,
        };

        var applied = await PersistHandlerActionAsync(requestId, existing.Status, updated, "Completed", handler, handlerEmployeeName, "Waitlist_History_Event.Completed".GetLocalized(), cancellationToken).ConfigureAwait(false);
        if (!applied)
        {
            return null;
        }

        AppLog.Info("WaitlistRequest", $"Request '{requestId}' completed by handler '{handler}'. Status 'Accepted' -> 'Completed'.");
        return updated;
    }

    public async Task<WaitlistRequest?> ReleaseAsync(
        Guid requestId,
        string handlerEmployeeNumber,
        string? handlerEmployeeName = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!_requests.TryGetValue(requestId, out var existing))
        {
            return null;
        }

        var handler = (handlerEmployeeNumber ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(handler)
            || !RequestActionPolicy.CanViewerCompleteOrRelease(existing.Status, existing.AssignedMaterialHandler, handler)
            || !await RequestActionPolicy.CanViewerHandleRequestsAsync(_permissionService, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        // Release returns the job to the OPEN list: status -> Pending, assignee cleared, ReleasedUtc stamped.
        // It is NOT a cancellation and must never touch the cancellation metadata.
        //
        // The reported condition goes with the assignee. A condition is what the ASSIGNED handler said about this
        // job, so giving the job back cannot leave it behind: the card would otherwise keep reading the previous
        // handler's condition — and stay themed for it — on a job nobody holds, instead of Waiting again. The
        // store applies the same rule in sp_waitlist_request_status_update, so a re-read agrees with this row.
        var updated = new WaitlistRequest
        {
            Id = existing.Id,
            Building = existing.Building,
            WorkCenter = existing.WorkCenter,
            Category = existing.Category,
            Item = existing.Item,
            InputValue = existing.InputValue,
            HandlerStatus = null,
            Answers = existing.Answers,
            ActiveSetupJobId = existing.ActiveSetupJobId,
            WorkCenterName = existing.WorkCenterName,
            RequesterEmployeeNumber = existing.RequesterEmployeeNumber,
            RequesterEmployeeName = existing.RequesterEmployeeName,
            Status = "Pending",
            RequestedUtc = existing.RequestedUtc,
            TargetTimeUtc = existing.TargetTimeUtc,
            IsOverdue = existing.IsOverdue,
            AssignedMaterialHandler = null,
            // Releasing clears the assignee, so the name goes with it: a released request is back in the open
            // list and the card names its requester again.
            AssignedMaterialHandlerName = null,
            CancellationReason = existing.CancellationReason,
            CanceledUtc = existing.CanceledUtc,
            CanceledByEmployeeNumber = existing.CanceledByEmployeeNumber,
            AcceptedUtc = existing.AcceptedUtc,
            CompletedUtc = existing.CompletedUtc,
            ReleasedUtc = DateTimeOffset.UtcNow,
            Note = existing.Note,
            LastMessageUtc = existing.LastMessageUtc,
        };

        var applied = await PersistHandlerActionAsync(requestId, existing.Status, updated, "Released", handler, handlerEmployeeName, "Waitlist_History_Event.Released".GetLocalized(), cancellationToken).ConfigureAwait(false);
        if (!applied)
        {
            return null;
        }

        AppLog.Info("WaitlistRequest", $"Request '{requestId}' released by handler '{handler}'. Status 'Accepted' -> 'Pending' (not a cancellation).");
        return updated;
    }

    /// <summary>
    /// Sets the condition the row's own material handler reported from its card, and hands the store's own
    /// affected-row count back so a lost race is told rather than shown as success (FR-070, FR-073, FR-076).
    /// </summary>
    /// <remarks>
    /// <para>
    /// The write goes through the same non-query seam and the same conditional shape as the lifecycle update:
    /// a bare <c>UPDATE</c>, gated on the handler the caller read, whose affected-row count <i>is</i> the answer.
    /// The condition is stored beside the lifecycle status and never over it, so nothing here touches the
    /// status, the assignee or any other column (FR-072, FR-073).
    /// </para>
    /// <para>
    /// The four conditions are the closed vocabulary (<see cref="HandlerStatusCatalog"/>), so a value that is not
    /// one of the four is refused here rather than written. This method never clears a condition — but a condition
    /// does not outlive the assignment it was reported against: <see cref="ReleaseAsync"/> clears it, and the store
    /// clears it with the assignee on any transition that carries none, so giving a job back leaves the card reading
    /// the lifecycle word again instead of the condition the previous handler left on it (FR-106).
    /// </para>
    /// </remarks>
    /// <returns>
    /// The store's affected-row count: 1 when the condition was written; 0 when nothing was affected — a caller
    /// that is not the row's own material handler, an expected handler with nothing to match on, a request this
    /// session does not hold, or a value that is not one of the four conditions.
    /// </returns>
    public async Task<int> SetHandlerStatusAsync(
        Guid requestId,
        string? handlerStatus,
        string expectedMaterialHandler,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var condition = string.IsNullOrWhiteSpace(handlerStatus) ? null : handlerStatus.Trim();
        if (condition is null || !HandlerStatusCatalog.IsCondition(condition))
        {
            AppLog.Info(
                "WaitlistRequest",
                $"Handler status write refused for request '{requestId}': '{handlerStatus ?? "null"}' is not one of the four conditions (FR-071, FR-102).");
            return 0;
        }

        if (!_requests.TryGetValue(requestId, out var existing))
        {
            AppLog.Info("WaitlistRequest", $"Handler status write skipped: request '{requestId}' is not held by this session.");
            return 0;
        }

        // The same gate the procedure applies, applied to the row this session holds: only the row's own
        // material handler can set its condition, and an expected handler with nothing to match on writes
        // nothing rather than everything (FR-076).
        var expectedHandler = (expectedMaterialHandler ?? string.Empty).Trim();
        if (expectedHandler.Length == 0
            || !string.Equals(expectedHandler, existing.AssignedMaterialHandler, StringComparison.OrdinalIgnoreCase))
        {
            AppLog.Info(
                "WaitlistRequest",
                $"Handler status write denied for request '{requestId}': '{expectedHandler}' is not its material handler ('{existing.AssignedMaterialHandler ?? "none"}') (FR-076).");
            return 0;
        }

        var rowsAffected = 1;
        if (_mySqlHelperServer is not null)
        {
            rowsAffected = await _mySqlHelperServer.ExecuteStoredProcedureNonQueryAsync(
                "sp_waitlist_request_handler_status_update",
                new Dictionary<string, object?>
                {
                    ["p_public_id"] = requestId.ToString(),
                    ["p_handler_status"] = condition,
                    ["p_expected_material_handler"] = expectedHandler,
                },
                MySqlDatabaseTarget.MtmWaitlist,
                cancellationToken).ConfigureAwait(false);
        }

        if (rowsAffected <= 0)
        {
            // The store matched no row: the condition was not recorded, so the row this session holds is left
            // exactly as it was and the caller is answered with the count rather than a success (FR-076).
            AppLog.Info(
                "WaitlistRequest",
                $"Handler status '{condition}' did not take on request '{requestId}': the row is no longer held by handler '{expectedHandler}'. RowsAffected={rowsAffected}.");
            return rowsAffected;
        }

        _requests[requestId] = new WaitlistRequest
        {
            Id = existing.Id,
            Building = existing.Building,
            WorkCenter = existing.WorkCenter,
            Category = existing.Category,
            Item = existing.Item,
            InputValue = existing.InputValue,
            HandlerStatus = condition,
            Answers = existing.Answers,
            ActiveSetupJobId = existing.ActiveSetupJobId,
            WorkCenterName = existing.WorkCenterName,
            RequesterEmployeeNumber = existing.RequesterEmployeeNumber,
            RequesterEmployeeName = existing.RequesterEmployeeName,
            Status = existing.Status,
            RequestedUtc = existing.RequestedUtc,
            TargetTimeUtc = existing.TargetTimeUtc,
            IsOverdue = existing.IsOverdue,
            AssignedMaterialHandler = existing.AssignedMaterialHandler,
            AssignedMaterialHandlerName = existing.AssignedMaterialHandlerName,
            CancellationReason = existing.CancellationReason,
            CanceledUtc = existing.CanceledUtc,
            CanceledByEmployeeNumber = existing.CanceledByEmployeeNumber,
            AcceptedUtc = existing.AcceptedUtc,
            CompletedUtc = existing.CompletedUtc,
            ReleasedUtc = existing.ReleasedUtc,
            UpdatedUtc = existing.UpdatedUtc,
            Note = existing.Note,
            LastMessageUtc = existing.LastMessageUtc,
        };

        AppLog.Info("WaitlistRequest", $"Handler status '{condition}' set on request '{requestId}'. RowsAffected={rowsAffected}.");
        RequestsChanged?.Invoke(this, EventArgs.Empty);
        return rowsAffected;
    }

    /// <summary>
    /// The draft's captured answers as a label-to-value map with the blank answers left out, or null when
    /// nothing was captured. A blank answer is never written, so no cell is added for it (FR-006).
    /// </summary>
    private static Dictionary<string, string>? NormalizeAnswers(IReadOnlyDictionary<string, string>? answers)
    {
        if (answers is null || answers.Count == 0)
        {
            return null;
        }

        var captured = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (label, value) in answers)
        {
            if (string.IsNullOrWhiteSpace(label) || string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            captured[label.Trim()] = value.Trim();
        }

        return captured.Count == 0 ? null : captured;
    }

    /// <summary>
    /// The answers as the store's JSON object, or null when the request captured none — the procedure stores
    /// NULL rather than an empty object, so a request with no answers reads back as no answers.
    /// </summary>
    private static string? SerializeAnswers(Dictionary<string, string>? answers)
        => answers is null ? null : JsonSerializer.Serialize(answers);

    /// <summary>
    /// The warnings a requester accepted, read from the stored JSON array, or null when none was recorded.
    /// </summary>
    /// <remarks>
    /// A stored payload that cannot be read is reported as no warnings rather than throwing: the warnings are a
    /// recollection of what the requester was told, and losing them must not lose the request with them.
    /// </remarks>
    private static IReadOnlyList<string>? ReadWarnings(IReadOnlyDictionary<string, object?> row, string key)
    {
        var json = ReadNullableString(row, key);
        if (json is null)
        {
            return null;
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<List<string?>>(json);
            var warnings = parsed?
                .Where(warning => !string.IsNullOrWhiteSpace(warning))
                .Select(warning => warning!.Trim())
                .ToArray();

            return warnings is { Length: > 0 } ? warnings : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? SerializeWarnings(IReadOnlyList<string>? warnings)
    {
        var present = warnings?.Where(warning => !string.IsNullOrWhiteSpace(warning)).ToArray();

        return present is { Length: > 0 } ? JsonSerializer.Serialize(present) : null;
    }

    /// <summary>
    /// Stores a handler-action transition, records its audit entry, persists it through the status-update
    /// path, and raises <see cref="RequestsChanged"/>.
    /// <para>
    /// The store is written <b>first</b> and the transition is conditional on the state the handler saw
    /// (FR-043). When it reports zero affected rows the action did not take: the in-memory row is left alone,
    /// no audit entry is recorded, and <c>false</c> is handed back so the losing handler is told rather than
    /// shown a success they did not get (FR-026).
    /// </para>
    /// </summary>
    /// <returns>Whether the transition was applied.</returns>
    private async Task<bool> PersistHandlerActionAsync(
        Guid requestId,
        string fromStatus,
        WaitlistRequest updated,
        string eventType,
        string? actorNumber,
        string? actorName,
        string? details,
        CancellationToken cancellationToken)
    {
        if (_mySqlHelperServer is not null)
        {
            var rowsAffected = await _mySqlHelperServer.ExecuteStoredProcedureNonQueryAsync(
                "sp_waitlist_request_status_update",
                new Dictionary<string, object?>
                {
                    ["p_public_id"] = requestId.ToString(),
                    ["p_status"] = updated.Status,
                    ["p_assigned_material_handler"] = updated.AssignedMaterialHandler,
                    ["p_cancellation_reason"] = updated.CancellationReason,
                    ["p_canceled_by_employee_number"] = updated.CanceledByEmployeeNumber,
                    ["p_note"] = updated.Note,
                    ["p_expected_status"] = fromStatus,
                },
                MySqlDatabaseTarget.MtmWaitlist,
                cancellationToken).ConfigureAwait(false);

            if (rowsAffected <= 0)
            {
                AppLog.Info(
                    "WaitlistRequest",
                    $"Handler action '{eventType}' for request '{requestId}' did not take: the row is no longer '{fromStatus}'. RowsAffected={rowsAffected}.");
                return false;
            }
        }

        _requests[requestId] = updated;
        await RecordAuditAsync(requestId, fromStatus, updated.Status, eventType, actorNumber, actorName, details, cancellationToken).ConfigureAwait(false);
        RequestsChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private static bool IsValidStatusTransition(string currentStatus, string nextStatus)
    {
        var current = (currentStatus ?? string.Empty).Trim();
        var next = (nextStatus ?? string.Empty).Trim();

        return current switch
        {
            "Pending" => next is "Accepted" or CanceledStatus or "Completed",
            "Accepted" => next is "Completed" or CanceledStatus,
            "Completed" => false,
            CanceledStatus => false,
            _ => false,
        };
    }

    public async Task<WaitlistRequestSubmitResult> SubmitAsync(WaitlistRequestDraft draft, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (draft is null)
        {
            return WaitlistRequestSubmitResult.ValidationFailure("Request details are required.");
        }

        var resolvedItem = ResolveItemCode(draft);
        var validation = ValidateDraft(draft, resolvedItem);
        if (validation is not null)
        {
            return validation;
        }

        var normalizedDraftInput = draft.InputValue?.Trim();
        var duplicate = GetActiveRequests(draft.Building).FirstOrDefault(request =>
            string.Equals(request.WorkCenter, draft.WorkCenter.Trim(), StringComparison.OrdinalIgnoreCase)
            && string.Equals(request.Item, resolvedItem, StringComparison.OrdinalIgnoreCase)
            && string.Equals(DuplicateDetailOf(request), normalizedDraftInput ?? string.Empty, StringComparison.OrdinalIgnoreCase));

        // A duplicate is refused outright: there is no override path, because two active requests for the same
        // work centre, item and answer are two jobs the floor would have to do twice for one need.
        if (duplicate is not null)
        {
            AppLog.Info("WaitlistRequest", $"Duplicate request refused. Building='{draft.Building}', WorkCenter='{draft.WorkCenter}', Category='{draft.Category}', Item='{resolvedItem}'.");
            return WaitlistRequestSubmitResult.DuplicateWarning(duplicate);
        }

        // The in-memory check above only knows what this session has loaded, so a duplicate raised on another
        // workstation is invisible to it. Ask the store before inserting (FR-003); the fast path keeps answering
        // first, so a duplicate this workstation knows about never costs a round trip (FR-004).
        var storeDuplicate = await FindActiveRequestInStoreAsync(draft, resolvedItem, normalizedDraftInput, cancellationToken)
            .ConfigureAwait(false);

        if (storeDuplicate is not null)
        {
            AppLog.Info("WaitlistRequest", $"Duplicate request refused by the store. Building='{draft.Building}', WorkCenter='{draft.WorkCenter}', Category='{draft.Category}', Item='{resolvedItem}', MatchedPublicId='{storeDuplicate.Id}'.");
            return WaitlistRequestSubmitResult.DuplicateWarning(storeDuplicate);
        }

        // Workflow 08: if the flow did not already set a due time, derive one from the request's created time and
        // its sub-type's max-allotted time (UrgencyDeadlineService) so every submitted request carries a deadline.
        var resolvedTargetUtc = await ResolveTargetTimeAsync(draft, resolvedItem, cancellationToken).ConfigureAwait(false);

        var capturedAnswers = NormalizeAnswers(draft.Answers);
        var request = BuildRequestFromDraft(draft, resolvedItem, capturedAnswers, resolvedTargetUtc);

        // Waitlist requests are REAL mtm_waitlist data and are always persisted (FR-001, SC-002).
        // Persist whenever a helper server is configured.
        var persistenceFailure = await PersistRequestAsync(request, capturedAnswers, cancellationToken)
            .ConfigureAwait(false);
        if (persistenceFailure is not null)
        {
            return persistenceFailure;
        }

        _requests[request.Id] = request;
        await RecordAuditAsync(request.Id, null, null, "Created", request.RequesterEmployeeNumber, request.RequesterEmployeeName, request.InputValue, cancellationToken);
        RequestsChanged?.Invoke(this, EventArgs.Empty);
        AppLog.Info("WaitlistRequest", $"Request stored in session and production route acknowledged. Id='{request.Id}', Building='{request.Building}', WorkCenter='{request.WorkCenter}', Category='{request.Category}', Item='{request.Item}', ActiveJobId='{request.ActiveSetupJobId}', Requester='{request.RequesterEmployeeNumber}'.");
        await NotifyRequestCreatedAsync(request).ConfigureAwait(false);
        return WaitlistRequestSubmitResult.Success(request);
    }

    /// <summary>
    /// The detail a request is told apart by: its own value column, or for a generic part request recorded before
    /// that column carried the part, the part number in its answers.
    /// </summary>
    private static string DuplicateDetailOf(WaitlistRequest request)
    {
        if (!string.IsNullOrWhiteSpace(request.InputValue))
        {
            return request.InputValue.Trim();
        }

        if (request.IsGeneric
            && request.Answers is not null
            && request.Answers.TryGetValue(GenericRequestPartAnswer.PartNumberKey, out var partNumber)
            && !string.IsNullOrWhiteSpace(partNumber))
        {
            return partNumber.Trim();
        }

        return string.Empty;
    }

    /// <summary>Refuses a draft that cannot become a request, stating which detail is missing.</summary>
    private static WaitlistRequestSubmitResult? ValidateDraft(WaitlistRequestDraft draft, string resolvedItem)
    {
        if (string.IsNullOrWhiteSpace(draft.Building) || string.IsNullOrWhiteSpace(draft.WorkCenter) || string.IsNullOrWhiteSpace(resolvedItem))
        {
            return WaitlistRequestSubmitResult.ValidationFailure("Building, Work Center, and item are required.");
        }

        if (string.IsNullOrWhiteSpace(draft.ActiveSetupJobId) && !draft.IsGeneric)
        {
            return WaitlistRequestSubmitResult.ValidationFailure("A valid active setup job is required before submitting a waitlist request.");
        }

        if (string.IsNullOrWhiteSpace(draft.WorkCenterName))
        {
            return WaitlistRequestSubmitResult.ValidationFailure("The current workstation name is required before submitting a waitlist request.");
        }

        if (string.IsNullOrWhiteSpace(draft.RequesterEmployeeNumber) || string.IsNullOrWhiteSpace(draft.RequesterEmployeeName))
        {
            return WaitlistRequestSubmitResult.ValidationFailure("The verified requester employee identity is required before submitting a waitlist request.");
        }

        return null;
    }

    /// <summary>Derives the request's due time when the flow did not already set one.</summary>
    private async Task<DateTimeOffset?> ResolveTargetTimeAsync(
        WaitlistRequestDraft draft,
        string resolvedItem,
        CancellationToken cancellationToken)
    {
        if (draft.TargetTimeUtc is not null || _urgencyDeadlineService is null)
        {
            return draft.TargetTimeUtc;
        }

        try
        {
            var urgency = await _urgencyDeadlineService
                .ComputeAsync(draft.RequestedUtc, resolvedItem, DateTimeOffset.UtcNow, cancellationToken)
                .ConfigureAwait(false);
            return urgency.DueUtc;
        }
        catch (Exception ex)
        {
            AppLog.Error("WaitlistRequest", ex, "Failed to derive the urgency deadline for a new request.");
            return null;
        }
    }

    /// <summary>Builds the stored request from a draft that has passed every check.</summary>
    private static WaitlistRequest BuildRequestFromDraft(
        WaitlistRequestDraft draft,
        string resolvedItem,
        Dictionary<string, string>? capturedAnswers,
        DateTimeOffset? resolvedTargetUtc) =>
        new()
        {
            Building = draft.Building.Trim(),
            WorkCenter = draft.WorkCenter.Trim(),
            Category = string.IsNullOrWhiteSpace(draft.Category) ? string.Empty : draft.Category.Trim(),
            Item = resolvedItem,
            InputValue = string.IsNullOrWhiteSpace(draft.InputValue) ? null : draft.InputValue.Trim(),
            Answers = capturedAnswers,
            IsGeneric = draft.IsGeneric,
            Description = string.IsNullOrWhiteSpace(draft.Description) ? null : draft.Description.Trim(),
            AcceptedWarnings = draft.AcceptedWarnings,
            ActiveSetupJobId = draft.ActiveSetupJobId.Trim(),
            ProvenanceWorkOrder = string.IsNullOrWhiteSpace(draft.ProvenanceWorkOrder) ? null : draft.ProvenanceWorkOrder.Trim(),
            WorkCenterName = draft.WorkCenterName.Trim(),
            RequesterEmployeeNumber = draft.RequesterEmployeeNumber.Trim(),
            RequesterEmployeeName = draft.RequesterEmployeeName.Trim(),
            RequestedUtc = draft.RequestedUtc,
            TargetTimeUtc = resolvedTargetUtc,
            IsOverdue = draft.IsOverdue,
            AssignedMaterialHandler = string.IsNullOrWhiteSpace(draft.AssignedMaterialHandler) ? null : draft.AssignedMaterialHandler.Trim(),
            CancellationReason = string.IsNullOrWhiteSpace(draft.CancellationReason) ? null : draft.CancellationReason.Trim(),
            Note = string.IsNullOrWhiteSpace(draft.Note) ? null : draft.Note.Trim(),
        };

    /// <summary>
    /// Inserts the request through the store when one is configured, answering the failure to report or
    /// <see langword="null"/> when the request landed.
    /// </summary>
    private async Task<WaitlistRequestSubmitResult?> PersistRequestAsync(
        WaitlistRequest request,
        Dictionary<string, string>? capturedAnswers,
        CancellationToken cancellationToken)
    {
        if (_mySqlHelperServer is null)
        {
            return null;
        }

        var affectedRows = await _mySqlHelperServer.ExecuteStoredProcedureNonQueryAsync(
            "sp_waitlist_request_insert",
            new Dictionary<string, object?>
            {
                ["p_public_id"] = request.Id.ToString(),
                ["p_building"] = request.Building,
                ["p_work_center"] = request.WorkCenter,
                ["p_category"] = request.Category,
                ["p_item"] = request.Item,
                ["p_input_value"] = request.InputValue,
                ["p_active_setup_job_id"] = request.ActiveSetupJobId,
                ["p_work_center_name"] = request.WorkCenterName,
                ["p_requester_employee_number"] = request.RequesterEmployeeNumber,
                ["p_requester_employee_name"] = request.RequesterEmployeeName,
                ["p_status"] = request.Status,
                ["p_requested_utc"] = request.RequestedUtc.UtcDateTime,
                ["p_target_time_utc"] = request.TargetTimeUtc?.UtcDateTime,
                ["p_is_overdue"] = request.IsOverdue,
                ["p_assigned_material_handler"] = request.AssignedMaterialHandler,
                ["p_cancellation_reason"] = request.CancellationReason,
                ["p_note"] = request.Note,
                ["p_answers_json"] = SerializeAnswers(capturedAnswers),
                ["p_is_generic"] = request.IsGeneric ? 1 : 0,
                ["p_description"] = request.Description,
                ["p_accepted_warnings_json"] = SerializeWarnings(request.AcceptedWarnings),
                ["p_provenance_work_order"] = request.ProvenanceWorkOrder,
            },
            MySqlDatabaseTarget.MtmWaitlist,
            cancellationToken).ConfigureAwait(false);

        if (affectedRows > 0)
        {
            return null;
        }

        AppLog.Error(
            "WaitlistRequest",
            new InvalidOperationException("Production waitlist persistence failed. No rows were affected by stored procedure 'sp_waitlist_request_insert'."),
            $"Production waitlist persistence failed for request '{request.Id}'. No rows were affected by stored procedure 'sp_waitlist_request_insert'.");
        return WaitlistRequestSubmitResult.PersistenceFailure("Production waitlist persistence is not configured or failed. Re-check the helper-server route and database contract.");
    }

    /// <summary>
    /// Asks the store whether an active request already holds this draft's place, and answers it, or
    /// <see langword="null" /> when nothing matches or the read could not be used.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Failure is not a refusal.</b> A thrown error, an unreachable store or a read that outlives
    /// <see cref="DuplicateReadTimeout"/> all answer "no match" and the submission carries on unchanged (FR-005).
    /// Blocking a legitimate request because the store was slow is the failure this rule exists to prevent, and
    /// the insert that follows is the operation that must be told about a real problem — it already is.
    /// </para>
    /// <para>
    /// The caller's own cancellation still travels: a person who cancelled the submit asked to stop, which is a
    /// different thing from the store not answering in time.
    /// </para>
    /// </remarks>
    private async Task<WaitlistRequest?> FindActiveRequestInStoreAsync(
        WaitlistRequestDraft draft,
        string resolvedItem,
        string? normalizedInputValue,
        CancellationToken cancellationToken)
    {
        if (_mySqlHelperServer is null)
        {
            return null;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(DuplicateReadTimeout);

        try
        {
            var rows = await _mySqlHelperServer.ExecuteStoredProcedureQueryAsync(
                ActiveMatchProcedure,
                new Dictionary<string, object?>
                {
                    ["p_building"] = draft.Building.Trim(),
                    ["p_work_center"] = draft.WorkCenter.Trim(),
                    ["p_item"] = resolvedItem,

                    // A draft with no input value is stored as NULL (see the insert below), and the procedure
                    // compares NULL-safely, so a blank answer is asked for as NULL rather than as an empty string
                    // the store would never hold. Without this the two checks would disagree about the one value a
                    // person is most likely to leave out.
                    ["p_input_value"] = string.IsNullOrWhiteSpace(normalizedInputValue) ? null : normalizedInputValue,
                },
                MySqlDatabaseTarget.MtmWaitlist,
                timeout.Token).ConfigureAwait(false);

            // The procedure answers at most one row, and a row that cannot be read as a request is not one this
            // submission can be refused for.
            return rows.Count == 0 ? null : MapRowToRequest(rows[0]);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The person cancelled the submit. That is not the store failing to answer, so it travels as it would
            // from any other awaited call on this path rather than being read as "no match".
            throw;
        }
        catch (OperationCanceledException)
        {
            AppLog.Info(
                "WaitlistRequest",
                $"The duplicate read did not answer within {DuplicateReadTimeout.TotalSeconds:0} seconds, so the submission continued as if no active request matched. Building='{draft.Building}', WorkCenter='{draft.WorkCenter}', Item='{resolvedItem}'.");
            return null;
        }
        catch (Exception ex)
        {
            AppLog.Error(
                "WaitlistRequest",
                ex,
                $"The duplicate read failed, so the submission continued as if no active request matched. Building='{draft.Building}', WorkCenter='{draft.WorkCenter}', Item='{resolvedItem}'.");
            return null;
        }
    }

    /// <summary>
    /// Appends an audit entry in memory and to the store, and hands the entry back so a caller can use the
    /// instant it recorded rather than taking its own clock reading a moment later.
    /// </summary>
    private async Task<WaitlistRequestAuditEntry> RecordAuditAsync(
        Guid requestId,
        string? fromStatus,
        string? toStatus,
        string eventType,
        string? employeeNumber,
        string? employeeName,
        string? details,
        CancellationToken cancellationToken)
    {
        var entry = new WaitlistRequestAuditEntry
        {
            RequestId = requestId,
            FromStatus = string.IsNullOrWhiteSpace(fromStatus) ? null : fromStatus.Trim(),
            ToStatus = string.IsNullOrWhiteSpace(toStatus) ? null : toStatus.Trim(),
            EventType = (eventType ?? string.Empty).Trim(),
            OccurredUtc = DateTimeOffset.UtcNow,
            EmployeeNumber = string.IsNullOrWhiteSpace(employeeNumber) ? null : employeeNumber.Trim(),
            EmployeeName = string.IsNullOrWhiteSpace(employeeName) ? null : employeeName.Trim(),
            Details = string.IsNullOrWhiteSpace(details) ? null : details.Trim(),
        };

        var auditEntries = _auditTrail.GetOrAdd(requestId, _ => new List<WaitlistRequestAuditEntry>());
        lock (auditEntries)
        {
            auditEntries.Add(entry);
        }

        // Persist the audit entry to the DB; cancelled records are never purged.
        if (_mySqlHelperServer is not null)
        {
            await _mySqlHelperServer.ExecuteStoredProcedureNonQueryAsync(
                "sp_waitlist_request_audit_insert",
                new Dictionary<string, object?>
                {
                    ["p_request_public_id"] = requestId.ToString(),
                    ["p_from_status"] = entry.FromStatus,
                    ["p_to_status"] = entry.ToStatus,
                    ["p_event_type"] = entry.EventType,
                    ["p_actor_employee_number"] = entry.EmployeeNumber,
                    ["p_actor_employee_name"] = entry.EmployeeName,
                    ["p_details"] = entry.Details,
                },
                MySqlDatabaseTarget.MtmWaitlist,
                cancellationToken).ConfigureAwait(false);
            AppLog.Info("WaitlistRequest", $"Audit entry persisted for request '{requestId}'. EventType='{entry.EventType}', From='{(entry.FromStatus ?? "null")}', To='{(entry.ToStatus ?? "null")}'.");
        }

        return entry;
    }

    private async Task NotifyRequestCreatedAsync(WaitlistRequest request)
    {
        if (_newRequestAlertNotifier is null)
        {
            return;
        }

        try
        {
            var title = "NewRequestAlert_Title.Text".GetLocalized();
            var body = string.Format(
                "NewRequestAlert_Body.Text".GetLocalized(),
                request.WorkCenter,
                WaitlistRequestTitles.ResolveLine1(request.ItemDefinition));
            await _newRequestAlertNotifier
                .NotifyNewRequestAsync(request.Id, title, body, RuntimeHelper.IsMSIX)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // A toast failure must never break a successful request submission.
            AppLog.Error("WaitlistRequest", ex, "Failed to raise the new-request alert.");
        }
    }
}