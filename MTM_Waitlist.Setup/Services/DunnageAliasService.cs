using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Core.Permissions;
using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Module_Setup.Contracts.Services;
using MTM_Waitlist.Module_Setup.Models;

namespace MTM_Waitlist.Module_Setup.Services;

/// <summary>
/// Reads and writes dunnage part aliases through the receiving store's stored procedures.
/// </summary>
public sealed class DunnageAliasService : IDunnageAliasService
{
    private const string GetAllProcedure = "sp_Dunnage_PartAliases_GetAll";
    private const string InsertProcedure = "sp_Dunnage_PartAliases_Insert";
    private const string DeleteProcedure = "sp_Dunnage_PartAliases_Delete";
    private const int AliasMaxLength = 100;

    private readonly MySqlHelperServer _mySqlHelperServer;
    private readonly IPermissionService? _permissionService;

    public DunnageAliasService(
        MySqlHelperServer mySqlHelperServer,
        IPermissionService? permissionService = null)
    {
        _mySqlHelperServer = mySqlHelperServer ?? throw new ArgumentNullException(nameof(mySqlHelperServer));
        _permissionService = permissionService;
    }

    public async Task<IReadOnlyList<SetupDunnageAlias>> GetAliasesAsync(CancellationToken cancellationToken = default)
    {
        var rows = await _mySqlHelperServer.ExecuteStoredProcedureQueryAsync(
            GetAllProcedure,
            new Dictionary<string, object?>(),
            MySqlDatabaseTarget.MtmReceivingApplication,
            cancellationToken).ConfigureAwait(false);

        return rows
            .Select(row => new SetupDunnageAlias
            {
                Id = ParseInt(GetString(row, "id")),
                DunnagePartId = ParseInt(GetString(row, "dunnage_part_id")),
                PartNumber = GetString(row, "part_id"),
                WaitlistName = GetString(row, "waitlist_name"),
                DunnageTypeName = GetString(row, "dunnage_type_name"),
                Alias = GetString(row, "alias"),
                CreatedBy = GetString(row, "created_by"),
                CreatedDate = GetString(row, "created_date"),
            })
            .Where(alias => alias.Id > 0 && alias.DunnagePartId > 0 && !string.IsNullOrWhiteSpace(alias.Alias))
            .OrderBy(alias => alias.PartDisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(alias => alias.Alias, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public async Task<SetupSelectionResult> AddAliasAsync(
        int dunnagePartId,
        string alias,
        CancellationToken cancellationToken = default)
    {
        if (!await CanManageAliasesAsync(cancellationToken).ConfigureAwait(false))
        {
            return Failure("You do not have permission to manage dunnage aliases.");
        }

        var normalizedAlias = alias?.Trim() ?? string.Empty;
        if (dunnagePartId <= 0)
        {
            return Failure("Choose a dunnage part first.");
        }

        if (normalizedAlias.Length == 0)
        {
            return Failure("Enter an alias first.");
        }

        if (normalizedAlias.Length > AliasMaxLength)
        {
            return Failure($"An alias can be at most {AliasMaxLength} characters.");
        }

        try
        {
            var existing = await GetAliasesAsync(cancellationToken).ConfigureAwait(false);
            if (existing.Any(item => item.DunnagePartId == dunnagePartId
                && string.Equals(item.Alias, normalizedAlias, StringComparison.OrdinalIgnoreCase)))
            {
                return Failure("That alias is already assigned to this dunnage part.");
            }

            await _mySqlHelperServer.ExecuteStoredProcedureNonQueryAsync(
                InsertProcedure,
                new Dictionary<string, object?>
                {
                    ["p_dunnage_part_id"] = dunnagePartId,
                    ["p_alias"] = normalizedAlias,
                    ["p_user"] = GetCurrentUserName(),
                    ["p_new_id"] = DBNull.Value,
                },
                MySqlDatabaseTarget.MtmReceivingApplication,
                cancellationToken).ConfigureAwait(false);

            var after = await GetAliasesAsync(cancellationToken).ConfigureAwait(false);
            var saved = after.Any(item => item.DunnagePartId == dunnagePartId
                && string.Equals(item.Alias, normalizedAlias, StringComparison.OrdinalIgnoreCase));

            return saved
                ? new SetupSelectionResult { Success = true, Message = $"Alias '{normalizedAlias}' added." }
                : Failure("The alias was not added. The dunnage part may no longer exist.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLog.Error("DunnageAliases", ex, $"Adding the alias '{normalizedAlias}' failed.");
            return Failure("The alias could not be saved. Try again.");
        }
    }

    public async Task<SetupSelectionResult> RemoveAliasAsync(
        int aliasId,
        CancellationToken cancellationToken = default)
    {
        if (!await CanManageAliasesAsync(cancellationToken).ConfigureAwait(false))
        {
            return Failure("You do not have permission to manage dunnage aliases.");
        }

        if (aliasId <= 0)
        {
            return Failure("Choose an alias to remove.");
        }

        try
        {
            var existing = await GetAliasesAsync(cancellationToken).ConfigureAwait(false);
            if (!existing.Any(item => item.Id == aliasId))
            {
                return Failure("The alias was not found.");
            }

            await _mySqlHelperServer.ExecuteStoredProcedureNonQueryAsync(
                DeleteProcedure,
                new Dictionary<string, object?>
                {
                    ["p_id"] = aliasId,
                },
                MySqlDatabaseTarget.MtmReceivingApplication,
                cancellationToken).ConfigureAwait(false);

            var after = await GetAliasesAsync(cancellationToken).ConfigureAwait(false);
            return after.Any(item => item.Id == aliasId)
                ? Failure("The alias could not be removed. Try again.")
                : new SetupSelectionResult { Success = true, Message = "Alias removed." };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLog.Error("DunnageAliases", ex, $"Removing alias {aliasId} failed.");
            return Failure("The alias could not be removed. Try again.");
        }
    }

    private async Task<bool> CanManageAliasesAsync(CancellationToken cancellationToken)
    {
        if (_permissionService is null)
        {
            return false;
        }

        return await _permissionService
            .HasPermissionAsync(PermissionKeys.SettingsDunnageAliases, cancellationToken)
            .ConfigureAwait(false);
    }

    private static SetupSelectionResult Failure(string message) => new() { Success = false, Message = message };

    private static string GetString(IReadOnlyDictionary<string, object?> row, string key) =>
        row.TryGetValue(key, out var value) && value is not null
            ? Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)?.Trim() ?? string.Empty
            : string.Empty;

    private static int ParseInt(string value) =>
        int.TryParse(value, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : 0;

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
