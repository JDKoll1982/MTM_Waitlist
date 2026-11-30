using Microsoft.UI.Xaml;

using MTM_Waitlist.Module_Shared.Dialogs;

namespace MTM_Waitlist.Services;

/// <summary>
/// Asks the reader a question in the application's own dialog host, over the window that owns the application.
/// </summary>
/// <remarks>
/// A view model decides <i>whether</i> to ask; the act of asking needs a window, which only the composition root can
/// name. A host with no window — a test host, or a launch stage before the shell exists — answers as though the reader
/// dismissed the question, which is the answer that changes nothing.
/// </remarks>
internal static class AppDialogs
{
    /// <summary>Asks one question over the application's window.</summary>
    /// <param name="request">What to ask and which answer is the act.</param>
    /// <returns>The reader's answer, or the dismissing answer when there is no window to ask over.</returns>
    public static Task<MessageDialogOutcome> AskAsync(MessageDialogRequest request) =>
        App.MainWindow is { } owner
            ? MessageDialogHost.AskAsync(owner, request)
            : Task.FromResult(new MessageDialogOutcome(MessageOutcome.Cancel, true));

    /// <summary>Asks one question and reports whether the reader chose the act.</summary>
    /// <param name="request">What to ask and which answer is the act.</param>
    /// <returns>True when the reader chose the act.</returns>
    public static async Task<bool> AskForActAsync(MessageDialogRequest request) =>
        (await AskAsync(request).ConfigureAwait(true)).IsAct;

    /// <summary>The window the application's dialogs are owned by, or null when there is none yet.</summary>
    public static Window? Owner => App.MainWindow;
}
