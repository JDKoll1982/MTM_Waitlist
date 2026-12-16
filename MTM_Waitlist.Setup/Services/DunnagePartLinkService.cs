using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Core.Permissions;
using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Module_Setup.Contracts.Services;
using MTM_Waitlist.Module_Setup.Models;

namespace MTM_Waitlist.Module_Setup.Services;

/// <summary>
/// Reads and writes one-way dunnage part links through the receiving store's stored procedures.
/// </summary>
public sealed class DunnagePartLinkService : IDunnagePartLinkService
{
    private const string GetAllProcedure = "sp_Dunnage_PartLinks_GetAll";
    private const string InsertProcedure = "sp_Dunnage_PartLinks_Insert";
    private const string DeleteProcedure = "sp_Dunnage_PartLinks_Delete";

    private readonly MySqlHelperServer _mySqlHelperServer;
    private readonly IPermissionService? _permissionService;

    public DunnagePartLinkService(
        MySqlHelperServer mySqlHelperServer,
        IPermissionService? permissionService = null)
    {
        _mySqlHelperServer = mySqlHelperServer ?? throw new ArgumentNullException(nameof(mySqlHelperServer));
        _permissionService = permissionService;
    }

    public async Task<IReadOnlyList<SetupDunnagePartLink>> GetLinksAsync(CancellationToken cancellationToken = default)
    {
        var rows = await _mySqlHelperServer.ExecuteStoredProcedureQueryAsync(
            GetAllProcedure,
            new Dictionary<string, object?>(),
            MySqlDatabaseTarget.MtmReceivingApplication,
            cancellationToken).ConfigureAwait(false);

        return rows
            .Select(row => new SetupDunnagePartLink
            {
                Id = ParseInt(GetString(row, "id")),
                SourceDunnagePartId = ParseInt(GetString(row, "source_dunnage_part_id")),
                SourcePartNumber = GetString(row, "source_part_id"),
                SourceWaitlistName = GetString(row, "source_waitlist_name"),
                SourceDunnageTypeName = GetString(row, "source_dunnage_type_name"),
                LinkedDunnagePartId = ParseInt(GetString(row, "linked_dunnage_part_id")),
                LinkedPartNumber = GetString(row, "linked_part_id"),
                LinkedWaitlistName = GetString(row, "linked_waitlist_name"),
                LinkedDunnageTypeName = GetString(row, "linked_dunnage_type_name"),
                CreatedBy = GetString(row, "created_by"),
                CreatedDate = GetString(row, "created_date"),
            })
            .Where(link => link.Id > 0 && link.SourceDunnagePartId > 0 && link.LinkedDunnagePartId > 0)
            .OrderBy(link => link.SourceDisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(link => link.LinkedDisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public async Task<SetupSelectionResult> AddLinkAsync(
        int sourceDunnagePartId,
        int linkedDunnagePartId,
        CancellationToken cancellationToken = default)
    {
        if (!await CanManageLinksAsync(cancellationToken).ConfigureAwait(false))
        {
            return Failure("You do not have permission to manage linked dunnage items.");
        }

        if (sourceDunnagePartId <= 0)
        {
            return Failure("Choose a dunnage part first.");
        }

        if (linkedDunnagePartId <= 0)
        {
            return Failure("Choose a dunnage part to link.");
        }

        if (sourceDunnagePartId == linkedDunnagePartId)
        {
            return Failure("A dunnage part cannot be linked to itself.");
        }

        try
        {
            var existing = await GetLinksAsync(cancellationToken).ConfigureAwait(false);
            if (existing.Any(link => link.SourceDunnagePartId == sourceDunnagePartId
                && link.LinkedDunnagePartId == linkedDunnagePartId))
            {
                return Failure("That part is already linked to this one.");
            }

            await _mySqlHelperServer.ExecuteStoredProcedureNonQueryAsync(
                InsertProcedure,
                new Dictionary<string, object?>
                {
                    ["p_source_dunnage_part_id"] = sourceDunnagePartId,
                    ["p_linked_dunnage_part_id"] = linkedDunnagePartId,
                    ["p_user"] = GetCurrentUserName(),
                    ["p_new_id"] = DBNull.Value,
                },
                MySqlDatabaseTarget.MtmReceivingApplication,
                cancellationToken).ConfigureAwait(false);

            var after = await GetLinksAsync(cancellationToken).ConfigureAwait(false);
            var saved = after.FirstOrDefault(link => link.SourceDunnagePartId == sourceDunnagePartId
                && link.LinkedDunnagePartId == linkedDunnagePartId);

            return saved is not null
                ? new SetupSelectionResult
                {
                    Success = true,
                    Message = $"Linked '{saved.LinkedDisplayName}' to '{saved.SourceDisplayName}'.",
                }
                : Failure("The link was not added. Both parts must still be dunnage parts marked as waitlist items.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLog.Error("DunnagePartLinks", ex, $"Linking dunnage part {linkedDunnagePartId} to {sourceDunnagePartId} failed.");
            return Failure("The link could not be saved. Try again.");
        }
    }

    public async Task<SetupSelectionResult> RemoveLinkAsync(int linkId, CancellationToken cancellationToken = default)
    {
        if (!await CanManageLinksAsync(cancellationToken).ConfigureAwait(false))
        {
            return Failure("You do not have permission to manage linked dunnage items.");
        }

        if (linkId <= 0)
        {
            return Failure("Choose a linked part to remove.");
        }

        try
        {
            var existing = await GetLinksAsync(cancellationToken).ConfigureAwait(false);
            if (!existing.Any(link => link.Id == linkId))
            {
                return Failure("The link was not found.");
            }

            await _mySqlHelperServer.ExecuteStoredProcedureNonQueryAsync(
                DeleteProcedure,
                new Dictionary<string, object?>
                {
                    ["p_id"] = linkId,
                },
                MySqlDatabaseTarget.MtmReceivingApplication,
                cancellationToken).ConfigureAwait(false);

            var after = await GetLinksAsync(cancellationToken).ConfigureAwait(false);
            return after.Any(link => link.Id == linkId)
                ? Failure("The link could not be removed. Try again.")
                : new SetupSelectionResult { Success = true, Message = "Linked part removed." };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLog.Error("DunnagePartLinks", ex, $"Removing dunnage part link {linkId} failed.");
            return Failure("The link could not be removed. Try again.");
        }
    }

    private async Task<bool> CanManageLinksAsync(CancellationToken cancellationToken)
    {
        if (_permissionService is null)
        {
            return false;
        }

        return await _permissionService
            .HasPermissionAsync(PermissionKeys.SettingsLinkedItems, cancellationToken)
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
