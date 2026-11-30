using Microsoft.UI.Xaml;

using MTM_Waitlist.Mock.Service.Contracts;
using MTM_Waitlist.Module_Shared.Dialogs;

namespace MTM_Waitlist.Mock.Service.Services;

/// <summary>
/// Asks the operator a question in the service's own dialog host, over the window that owns the service.
/// </summary>
/// <remarks>
/// The service keeps its dialog plumbing beside its other services: the view model decides whether to ask, and this is
/// where the asking happens. A service with no window — a headless run, or a start-up that has not reached one — answers
/// as though the operator dismissed the question, which is the answer that changes nothing.
/// </remarks>
internal static class ServiceDialogs
{
    /// <summary>Asks one question and reports whether the operator chose the act.</summary>
    /// <param name="runtime">The running service, which owns the window.</param>
    /// <param name="request">What to ask and which answer is the act.</param>
    /// <returns>True when the operator chose the act.</returns>
    public static Task<bool> AskForActAsync(IServiceRuntime? runtime, MessageDialogRequest request) =>
        runtime?.ShellWindow is { } owner
            ? ConfirmAsync(owner, request)
            : Task.FromResult(false);

    private static async Task<bool> ConfirmAsync(Window owner, MessageDialogRequest request) =>
        (await MessageDialogHost.AskAsync(owner, request).ConfigureAwait(true)).IsAct;
}
