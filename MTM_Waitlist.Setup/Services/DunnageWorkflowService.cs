using MTM_Waitlist.Module_Setup.Contracts.Services;
using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Permissions;
using MTM_Waitlist.Module_Core.Services;
using System.Globalization;
using System.Text.Json;

namespace MTM_Waitlist.Module_Setup.Services;

public sealed class DunnageWorkflowService : IDunnageWorkflowService
{
    /// <summary>The one permission that admits the Quick Add definitions.</summary>
    private const string QuickAddPermissionKey = PermissionKeys.SetupDunnageQuickAdd;

    private readonly MySqlHelperServer _mySqlHelperServer;
    private readonly IPermissionService? _permissionService;

    public DunnageWorkflowService(
        MySqlHelperServer mySqlHelperServer,
        IPermissionService? permissionService = null)
    {
        _mySqlHelperServer = mySqlHelperServer;
        _permissionService = permissionService;
    }

    public async Task<IReadOnlyList<SetupDunnageType>> GetDunnageTypesAsync(string partNumber, string sequenceNumber, CancellationToken cancellationToken = default)
    {
        AppLog.Info("SetupDunnage", $"GetDunnageTypesAsync started. Part='{partNumber}', Sequence='{sequenceNumber}'.");
        return await GetDunnageTypesFromBackendAsync(partNumber, sequenceNumber, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<SetupDunnagePart>> GetDunnagePartsAsync(string dunnageTypeId, string partNumber, string sequenceNumber, CancellationToken cancellationToken = default)
    {
        AppLog.Info("SetupDunnage", $"GetDunnagePartsAsync started. DunnageTypeId='{dunnageTypeId}', Part='{partNumber}', Sequence='{sequenceNumber}'.");
        return await GetDunnagePartsFromBackendAsync(dunnageTypeId, partNumber, sequenceNumber, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<SetupDunnagePart>> GetAllDunnagePartsAsync(CancellationToken cancellationToken = default)
    {
        AppLog.Info("SetupDunnage", "GetAllDunnagePartsAsync started.");
        return await GetAllDunnagePartsFromBackendAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<SetupSelectionResult> AddDunnageTypeAsync(string typeName, CancellationToken cancellationToken = default)
    {
        AppLog.Info("SetupDunnage", $"AddDunnageTypeAsync started. TypeName='{typeName}'.");

        if (!await CanManageDefinitionsAsync(cancellationToken).ConfigureAwait(false))
        {
            return new SetupSelectionResult
            {
                Success = false,
                Message = "You do not have permission to add dunnage types."
            };
        }

        if (string.IsNullOrWhiteSpace(typeName))
        {
            return new SetupSelectionResult
            {
                Success = false,
                Message = "Dunnage type name is required."
            };
        }

        _ = await SetupReceivingStoredProcedureScriptStore.LoadAsync("sp_Dunnage_Types_Insert", cancellationToken).ConfigureAwait(false);

        var affectedRows = await _mySqlHelperServer.ExecuteStoredProcedureNonQueryAsync(
            "sp_Dunnage_Types_Insert",
            new Dictionary<string, object?>
            {
                ["p_type_name"] = typeName.Trim(),
                ["p_icon"] = "PackageVariantClosed",
                ["p_image_path"] = string.Empty,
                ["p_user"] = GetCurrentUserName(),
                ["p_new_id"] = DBNull.Value,
            },
            MySqlDatabaseTarget.MtmReceivingApplication,
            cancellationToken).ConfigureAwait(false);

        AppLog.Info("SetupDunnage", $"AddDunnageTypeAsync completed. AffectedRows={affectedRows}.");

        return new SetupSelectionResult
        {
            Success = affectedRows >= 0,
            Message = affectedRows >= 0
                ? $"Dunnage type '{typeName.Trim()}' added."
                : "Unable to add dunnage type."
        };
    }

    public async Task<SetupSelectionResult> AddDunnagePartAsync(string dunnageTypeId, string partName, CancellationToken cancellationToken = default)
    {
        AppLog.Info("SetupDunnage", $"AddDunnagePartAsync started. TypeId='{dunnageTypeId}', PartName='{partName}'.");

        if (!await CanManageDefinitionsAsync(cancellationToken).ConfigureAwait(false))
        {
            return new SetupSelectionResult
            {
                Success = false,
                Message = "You do not have permission to add dunnage parts."
            };
        }

        if (!int.TryParse(dunnageTypeId, out var typeId))
        {
            return new SetupSelectionResult
            {
                Success = false,
                Message = "A valid dunnage type must be selected before adding a part."
            };
        }

        if (string.IsNullOrWhiteSpace(partName))
        {
            return new SetupSelectionResult
            {
                Success = false,
                Message = "Dunnage part name is required."
            };
        }

        _ = await SetupReceivingStoredProcedureScriptStore.LoadAsync("sp_Dunnage_Parts_Insert", cancellationToken).ConfigureAwait(false);

        var affectedRows = await _mySqlHelperServer.ExecuteStoredProcedureNonQueryAsync(
            "sp_Dunnage_Parts_Insert",
            new Dictionary<string, object?>
            {
                ["p_part_id"] = partName.Trim(),
                ["p_type_id"] = typeId,
                ["p_spec_values"] = "{}",
                ["p_image_path"] = string.Empty,
                ["p_quantity_type"] = "Quantity",
                ["p_home_location"] = string.Empty,
                ["p_user"] = GetCurrentUserName(),
                ["p_new_id"] = DBNull.Value,
            },
            MySqlDatabaseTarget.MtmReceivingApplication,
            cancellationToken).ConfigureAwait(false);

        AppLog.Info("SetupDunnage", $"AddDunnagePartAsync completed. AffectedRows={affectedRows}.");

        return new SetupSelectionResult
        {
            Success = affectedRows >= 0,
            Message = affectedRows >= 0
                ? $"Dunnage part '{partName.Trim()}' added."
                : "Unable to add dunnage part."
        };
    }

    private async Task<IReadOnlyList<SetupDunnageType>> GetDunnageTypesFromBackendAsync(string partNumber, string sequenceNumber, CancellationToken cancellationToken)
    {
        AppLog.Info("SetupDunnage", "Loading receiving SQL script GetDunnageTypes.");
        _ = await SetupReceivingMySqlScriptStore.LoadAsync("GetDunnageTypes", cancellationToken).ConfigureAwait(false);

        var typeImageOverrides = await GetDunnageTypeImageOverridesAsync(cancellationToken).ConfigureAwait(false);

        var rows = await _mySqlHelperServer.ExecuteStoredProcedureQueryAsync(
            "sp_Dunnage_Types_GetAll",
            new Dictionary<string, object?>(),
            MySqlDatabaseTarget.MtmReceivingApplication,
            cancellationToken).ConfigureAwait(false);

        AppLog.Info("SetupDunnage", $"sp_Dunnage_Types_GetAll returned {rows.Count} row(s).");

        if (rows.Count == 0)
        {
            AppLog.Info("SetupDunnage", "No dunnage types returned from receiving database.");
            return Array.Empty<SetupDunnageType>();
        }

        var results = rows
            .Select(row => new SetupDunnageType
            {
                Id = GetValueAsString(row, "id"),
                Name = GetValueAsString(row, "type_name"),
                IconGlyph = ResolveGlyph(GetValueAsString(row, "icon")),
                ImagePath = ResolveTypeImagePath(row, typeImageOverrides),
            })
            .Where(item => !string.IsNullOrWhiteSpace(item.Id) && !string.IsNullOrWhiteSpace(item.Name))
            .ToArray();

        AppLog.Info("SetupDunnage", $"Dunnage type projection completed. Result count={results.Length}.");

        return results;
    }

    private async Task<IReadOnlyList<SetupDunnagePart>> GetDunnagePartsFromBackendAsync(string dunnageTypeId, string partNumber, string sequenceNumber, CancellationToken cancellationToken)
    {
        AppLog.Info("SetupDunnage", "Loading receiving SQL script GetDunnageParts.");
        _ = await SetupReceivingMySqlScriptStore.LoadAsync("GetDunnageParts", cancellationToken).ConfigureAwait(false);

        if (!int.TryParse(dunnageTypeId, out var typeId))
        {
            AppLog.Info("SetupDunnage", $"DunnageTypeId '{dunnageTypeId}' is not numeric; returning empty backend result.");
            return Array.Empty<SetupDunnagePart>();
        }

        var rows = await _mySqlHelperServer.ExecuteStoredProcedureQueryAsync(
            "sp_Dunnage_Parts_GetByType",
            new Dictionary<string, object?>
            {
                ["p_type_id"] = typeId,
            },
            MySqlDatabaseTarget.MtmReceivingApplication,
            cancellationToken).ConfigureAwait(false);

        AppLog.Info("SetupDunnage", $"sp_Dunnage_Parts_GetByType returned {rows.Count} row(s) for typeId={typeId}.");

        if (rows.Count == 0)
        {
            AppLog.Info("SetupDunnage", "No dunnage parts returned from receiving database.");
            return Array.Empty<SetupDunnagePart>();
        }

        var results = rows
            .Select(row =>
            {
                var quantityType = GetValueAsString(row, "quantity_type");
                var homeLocation = GetValueAsString(row, "home_location");

                return new SetupDunnagePart
                {
                    Id = GetValueAsString(row, "id"),
                    TypeId = GetValueAsString(row, "type_id"),
                    PartNumber = GetValueAsString(row, "part_id"),
                    DisplayName = GetValueAsString(row, "part_id"),
                    WaitlistItem = GetValueAsBool(row, "waitlist_item"),
                    WaitlistName = GetValueAsString(row, "waitlist_name"),
                    HomeLocation = homeLocation,
                    ImagePath = ResolvePartOwnImagePath(row),
                    Metadata = BuildMetadata(quantityType, homeLocation),
                };
            })
            // Work-order setup dunnage selection is a waitlist surface too, so it offers only the parts the
            // receiving store marks as waitlist items.
            .Where(item => item.WaitlistItem && !string.IsNullOrWhiteSpace(item.Id) && !string.IsNullOrWhiteSpace(item.PartNumber))
            .ToArray();

            AppLog.Info("SetupDunnage", $"Dunnage part projection completed. Result count={results.Length}.");

            return results;
    }

    private async Task<IReadOnlyList<SetupDunnagePart>> GetAllDunnagePartsFromBackendAsync(CancellationToken cancellationToken)
    {
        AppLog.Info("SetupDunnage", "Loading receiving SQL script GetDunnageParts.");
        _ = await SetupReceivingMySqlScriptStore.LoadAsync("GetDunnageParts", cancellationToken).ConfigureAwait(false);

        var rows = await _mySqlHelperServer.ExecuteStoredProcedureQueryAsync(
            "sp_Dunnage_Parts_GetAll",
            new Dictionary<string, object?>(),
            MySqlDatabaseTarget.MtmReceivingApplication,
            cancellationToken).ConfigureAwait(false);

        AppLog.Info("SetupDunnage", $"sp_Dunnage_Parts_GetAll returned {rows.Count} row(s).");

        if (rows.Count == 0)
        {
            AppLog.Info("SetupDunnage", "No dunnage parts returned from receiving database.");
            return Array.Empty<SetupDunnagePart>();
        }

        // Each part uses its own image (spec_values JSON "image_path" or
        // dunnage_parts.image_path). Parts without an image show a no-image
        // placeholder in the dialog rather than inheriting the parent type's image.
        var results = rows
            .Select(row =>
            {
                var quantityType = GetValueAsString(row, "quantity_type");
                var homeLocation = GetValueAsString(row, "home_location");

                return new SetupDunnagePart
                {
                    Id = GetValueAsString(row, "id"),
                    TypeId = GetValueAsString(row, "type_id"),
                    PartNumber = GetValueAsString(row, "part_id"),
                    DisplayName = GetValueAsString(row, "part_id"),
                    WaitlistItem = GetValueAsBool(row, "waitlist_item"),
                    WaitlistName = GetValueAsString(row, "waitlist_name"),
                    DunnageTypeName = GetValueAsString(row, "type_name"),
                    HomeLocation = homeLocation,
                    ImagePath = ResolvePartOwnImagePath(row),
                    Metadata = BuildMetadata(quantityType, homeLocation),
                };
            })
            // The waitlist catalogue shows only the parts the receiving store marks as waitlist items.
            .Where(item => item.WaitlistItem && !string.IsNullOrWhiteSpace(item.Id) && !string.IsNullOrWhiteSpace(item.PartNumber))
            .ToArray();

        AppLog.Info("SetupDunnage", $"Dunnage all-parts projection completed. Result count={results.Length}.");

        return results;
    }

    private async Task<IReadOnlyDictionary<string, string>> GetDunnageTypeImageOverridesAsync(CancellationToken cancellationToken)
    {
        var rows = await _mySqlHelperServer.ExecuteStoredProcedureQueryAsync(
            "sp_Dunnage_Parts_GetAll",
            new Dictionary<string, object?>(),
            MySqlDatabaseTarget.MtmReceivingApplication,
            cancellationToken).ConfigureAwait(false);

        var overrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            var typeId = GetValueAsString(row, "type_id");
            if (string.IsNullOrWhiteSpace(typeId) || overrides.ContainsKey(typeId))
            {
                continue;
            }

            var imagePath = ResolvePartOwnImagePath(row);
            if (!string.IsNullOrWhiteSpace(imagePath))
            {
                overrides[typeId] = imagePath;
            }
        }

        AppLog.Info("SetupDunnage", $"Built dunnage type image overrides from part spec JSON. Count={overrides.Count}.");
        return overrides;
    }

    private static string ResolveTypeImagePath(IReadOnlyDictionary<string, object?> row, IReadOnlyDictionary<string, string> typeImageOverrides)
    {
        var typeId = GetValueAsString(row, "id");
        if (!string.IsNullOrWhiteSpace(typeId) && typeImageOverrides.TryGetValue(typeId, out var overridePath) && !string.IsNullOrWhiteSpace(overridePath))
        {
            return overridePath;
        }

        return GetValueAsString(row, "image_path");
    }

    private static string ResolvePartOwnImagePath(IReadOnlyDictionary<string, object?> row)
    {
        var fromSpecJson = TryGetImagePathFromJson(GetValueAsString(row, "spec_values"));
        if (!string.IsNullOrWhiteSpace(fromSpecJson))
        {
            return fromSpecJson;
        }

        return GetValueAsString(row, "image_path");
    }

    private static string TryGetImagePathFromJson(string rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return string.Empty;
        }

        try
        {
            using var document = JsonDocument.Parse(rawJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return string.Empty;
            }

            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (!string.Equals(property.Name, "image_path", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var value = property.Value.GetString();
                return value?.Trim() ?? string.Empty;
            }
        }
        catch (Exception exception)
        {
            // A row whose shape does not match answers an empty string rather than throwing out of the reader:
            // the caller is a projection over many rows, and one odd row must not hide the rest. Named so a
            // cancellation is not swallowed with it.
            AppLog.Warn(
                "DunnageWorkflow",
                $"A saved value could not be read as text: {exception.GetType().Name}: {exception.Message}");

            return string.Empty;
        }

        return string.Empty;
    }

    private static string GetValueAsString(IReadOnlyDictionary<string, object?> row, string key)
    {
        if (!row.TryGetValue(key, out var value) || value is null)
        {
            return string.Empty;
        }

        return Convert.ToString(value)?.Trim() ?? string.Empty;
    }

    /// <summary>
    /// Reads a flag from a receiving-store row. MySQL returns <c>TINYINT(1)</c> as a numeric type on most
    /// connectors and as a bool on some, so every zero/non-zero and true/false spelling is accepted.
    /// </summary>
    private static bool GetValueAsBool(IReadOnlyDictionary<string, object?> row, string key)
    {
        if (!row.TryGetValue(key, out var value) || value is null)
        {
            return false;
        }

        switch (value)
        {
            case bool flag:
                return flag;
            case byte number:
                return number != 0;
            case sbyte number:
                return number != 0;
            case short number:
                return number != 0;
            case ushort number:
                return number != 0;
            case int number:
                return number != 0;
            case uint number:
                return number != 0;
            case long number:
                return number != 0;
            case ulong number:
                return number != 0;
            case decimal number:
                return number != 0;
            case double number:
                return number != 0;
            case float number:
                return number != 0;
        }

        var text = Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        if (bool.TryParse(text, out var parsedFlag))
        {
            return parsedFlag;
        }

        return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedNumber)
            && parsedNumber != 0;
    }

    private static string ResolveGlyph(string sourceIcon)
    {
        if (string.IsNullOrWhiteSpace(sourceIcon))
        {
            return "\uE8B7";
        }

        return sourceIcon switch
        {
            "PackageVariantClosed" => "\uE7C1",
            "Folder" => "\uE8B7",
            _ => "\uE8B7",
        };
    }

    private static string BuildMetadata(string quantityType, string homeLocation)
    {
        var quantitySegment = string.IsNullOrWhiteSpace(quantityType)
            ? "Quantity"
            : quantityType;

        var locationSegment = string.IsNullOrWhiteSpace(homeLocation)
            ? "Unassigned"
            : homeLocation;

        return $"Quantity Type: {quantitySegment} | Home Location: {locationSegment}";
    }

    /// <summary>
    /// Whether the signed-in person may add dunnage definitions, answered from
    /// <c>permission.setup.dunnage_quick_add</c> rather than from a list of role names kept here (FR-054).
    /// </summary>
    /// <remarks>
    /// A gate refused here is refused in the same words as the control's absence, so a person never meets two
    /// accounts of the same rule (FR-117). A host with no permission service — a headless test host — is refused
    /// rather than admitted, so an unanswerable question never grants the write.
    /// </remarks>
    private async Task<bool> CanManageDefinitionsAsync(CancellationToken cancellationToken)
    {
        if (_permissionService is null)
        {
            return false;
        }

        return await _permissionService
            .HasPermissionAsync(QuickAddPermissionKey, cancellationToken)
            .ConfigureAwait(false);
    }

    private static string GetCurrentUserName()
    {
        var userName = Environment.UserName?.Trim();
        if (string.IsNullOrWhiteSpace(userName))
        {
            return "waitlist_user";
        }

        return userName.Length > 50 ? userName[..50] : userName;
    }
}