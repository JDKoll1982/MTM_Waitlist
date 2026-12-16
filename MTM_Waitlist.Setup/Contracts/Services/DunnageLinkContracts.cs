using MTM_Waitlist.Module_Setup.Models;

namespace MTM_Waitlist.Module_Setup.Contracts.Services;

/// <summary>
/// Reads and manages the one-way links between non-inventoried dunnage parts. Links are stored in the receiving
/// store through stored procedures; Setup reads them to add linked parts automatically, and the Settings panel
/// writes them.
/// </summary>
public interface IDunnagePartLinkService
{
    Task<IReadOnlyList<SetupDunnagePartLink>> GetLinksAsync(CancellationToken cancellationToken = default);

    Task<SetupSelectionResult> AddLinkAsync(
        int sourceDunnagePartId,
        int linkedDunnagePartId,
        CancellationToken cancellationToken = default);

    Task<SetupSelectionResult> RemoveLinkAsync(int linkId, CancellationToken cancellationToken = default);
}
