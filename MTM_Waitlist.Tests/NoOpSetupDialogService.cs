using MTM_Waitlist.Module_Setup.Contracts.Services;
using MTM_Waitlist.Module_Setup.Models;

namespace MTM_Waitlist.Tests;

public sealed class NoOpSetupDialogService : ISetupDialogService
{
    public Task<SetupDunnagePart?> ShowDunnageImageSearchDialogAsync() => Task.FromResult<SetupDunnagePart?>(null);

    public Task<SetupWorkOrderSearchResult?> ShowWorkOrderSearchDialogAsync() => Task.FromResult<SetupWorkOrderSearchResult?>(null);

    public Task<IReadOnlyList<SetupDunnagePart>?> ShowWorkOrderNotesDialogAsync(string normalizedWorkOrder, string sequenceNumber) =>
        Task.FromResult<IReadOnlyList<SetupDunnagePart>?>(null);

    public Task<string?> ShowScrapCheckDialogAsync(
        string normalizedWorkOrder,
        string sequenceNumber,
        IReadOnlyList<SetupScrapNameMatch> matches) => Task.FromResult<string?>(null);

    public Task<bool> ConfirmNoDunnageAsync() => Task.FromResult(true);
}
