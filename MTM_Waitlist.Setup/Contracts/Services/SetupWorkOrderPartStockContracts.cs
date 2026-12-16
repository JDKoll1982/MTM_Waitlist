using MTM_Waitlist.Module_Setup.Models;

namespace MTM_Waitlist.Module_Setup.Contracts.Services;

/// <summary>
/// Fills the work order's own-part subordinate row (the WIP row) from the database that owns the part's stock at
/// the operation being set up, using the same Yellow-versus-Green process rule the AIGA label prints by.
/// </summary>
public interface ISetupWorkOrderPartStockService
{
    /// <summary>
    /// Applies the work order's own-part rules to the subordinate parts read for one operation, in place.
    /// </summary>
    /// <param name="normalizedWorkOrder">The canonical <c>WO-######</c> key the parts were read for.</param>
    /// <param name="partNumber">The work order's own part number.</param>
    /// <param name="sequenceNumber">The operation sequence being set up.</param>
    /// <param name="subordinateParts">The rows read for the operation; the WIP row is the one updated.</param>
    /// <param name="cancellationToken">A token to cancel the reads.</param>
    Task ApplyWorkOrderPartStockAsync(
        string normalizedWorkOrder,
        string partNumber,
        string sequenceNumber,
        IReadOnlyList<SetupSubordinatePart> subordinateParts,
        CancellationToken cancellationToken = default);
}
