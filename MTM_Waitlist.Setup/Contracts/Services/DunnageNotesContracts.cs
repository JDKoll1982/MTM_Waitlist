using MTM_Waitlist.Module_Setup.Models;

namespace MTM_Waitlist.Module_Setup.Contracts.Services;

/// <summary>
/// Reads and manages the phrases a dunnage part may be called in work-order notes. Aliases are stored in the
/// receiving store through stored procedures.
/// </summary>
public interface IDunnageAliasService
{
    Task<IReadOnlyList<SetupDunnageAlias>> GetAliasesAsync(CancellationToken cancellationToken = default);

    Task<SetupSelectionResult> AddAliasAsync(int dunnagePartId, string alias, CancellationToken cancellationToken = default);

    Task<SetupSelectionResult> RemoveAliasAsync(int aliasId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Scans the selected operation's note and the work-order-level note for dunnage matches against the receiving
/// dunnage catalogue.
/// </summary>
public interface ISetupDunnageNotesService
{
    Task<SetupWorkOrderNotesScanResult> ScanAsync(
        string normalizedWorkOrder,
        string sequenceNumber,
        CancellationToken cancellationToken = default);
}
