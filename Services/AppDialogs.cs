using Microsoft.UI.Xaml;

using MTM_Waitlist.Module_Shared.Dialogs;

namespace MTM_Waitlist.Services;

/// <summary>
/// Asks the reader a question in the application's own dialog host, over the window that owns the application.
/// </summary>
/// <remarks>
/// <para>
/// A view model decides <i>whether</i> to ask; the act of asking needs a window, which only the composition root can
/// name. A host with no window — a test host, or a launch stage before the shell exists — answers as though the reader
/// dismissed the question, which is the answer that changes nothing.
/// </para>
/// <para>
/// <b>The window is handed in rather than reached for.</b> <see cref="OwnerWindow"/> is set once by the composition
/// root when it builds the window. Reading the host's own window property from here instead kept this helper, the
/// blocked launch stage and the host type in a reference cycle: the host named the stage, the stage asked this
/// helper, and this helper named the host.
/// </para>
/// </remarks>
internal static class AppDialogs
{
    /// <summary>
    /// The window dialogs are owned by, or <c>null</c> before the composition root has built one.
    /// </summary>
    internal static Window? OwnerWindow { get; set; }

    /// <summary>Asks one question over the application's window.</summary>
    /// <param name="request">What to ask and which answer is the act.</param>
    /// <returns>The reader's answer, or the dismissing answer when there is no window to ask over.</returns>
    public static Task<MessageDialogOutcome> AskAsync(MessageDialogRequest request) =>
        OwnerWindow is { } owner
            ? MessageDialogHost.AskAsync(owner, request)
            : Task.FromResult(new MessageDialogOutcome(MessageOutcome.Cancel, true));

    /// <summary>Asks one question and reports whether the reader chose the act.</summary>
    /// <param name="request">What to ask and which answer is the act.</param>
    /// <returns>True when the reader chose the act.</returns>
    public static async Task<bool> AskForActAsync(MessageDialogRequest request) =>
        (await AskAsync(request).ConfigureAwait(true)).IsAct;

    /// <summary>The window the application's dialogs are owned by, or null when there is none yet.</summary>
    public static Window? Owner => OwnerWindow;
}
