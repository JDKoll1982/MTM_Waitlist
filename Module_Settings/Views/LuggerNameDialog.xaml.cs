using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using MTM_Waitlist.Module_Settings.ViewModels;
using MTM_Waitlist.Module_Shared.Dialogs;

using MTM_Waitlist.Services;

namespace MTM_Waitlist.Module_Settings.Views;

/// <summary>
/// The question add and rename share: what is this lugger called, and which write follows the answer
/// (013-lugger-location-config, FR-003).
/// </summary>
/// <remarks>
/// <para>
/// The answer's write is handed in rather than chosen here, so the window asks one question and the caller says
/// whether the answer adds a lugger or renames one.
/// </para>
/// <para>
/// A refused or unreachable write now reports itself in the shared message window after this one has closed, rather
/// than holding this window open over the failure. The windowed host cannot refuse a close, and the view model keeps
/// the typed name, so nothing is lost: the report names the failure and the editor is one press away.
/// </para>
/// </remarks>
public sealed partial class LuggerNameDialog : UserControl
{
    private readonly Func<Task> _accept;

    public LuggerNameDialog(LuggerArrangementViewModel viewModel, string title, string acceptText, Func<Task> accept)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _accept = accept ?? throw new ArgumentNullException(nameof(accept));

        InitializeComponent();

        HeaderText = title;
        AcceptText = acceptText;

        MinWidth = DialogSizing.MinWidth;
        Width = DialogSizing.PreferredWidth;
        MaxHeight = DialogSizing.MaxBodyHeight;
    }

    public LuggerArrangementViewModel ViewModel
    {
        get;
    }

    /// <summary>The window's title, kept until the host is built.</summary>
    public string HeaderText { get; }

    /// <summary>The affirmative button's text, kept until the host is built.</summary>
    public string AcceptText { get; }

    /// <summary>
    /// Opens the question in its own window, owned by <paramref name="owner"/>, and runs the answer's write when the
    /// person accepts.
    /// </summary>
    /// <param name="owner">The application window the question is centred on and belongs to.</param>
    public async Task ShowWindowedAsync(Window owner)
    {
        var host = WindowedDialogHost.Create(
            owner,
            HeaderText,
            this,
            AcceptText,
            ViewModel.CancelActionText,
            MessageDialogButton.Act);

        var result = await host.ShowAsync();

        await ViewModel
            .CompleteNameEntryAsync(
                result == ContentDialogResult.Primary,
                HeaderText,
                AcceptText,
                _accept,
                AppDialogs.AskForActAsync)
            .ConfigureAwait(true);
    }

    /// <summary>
    /// Opens the question over the application's own window, when there is one to own it.
    /// </summary>
    /// <param name="owner">The application window, or null when there is none yet.</param>
    /// <param name="viewModel">The arrangement the answer writes to.</param>
    /// <param name="title">The question's title.</param>
    /// <param name="acceptText">The affirmative button's text.</param>
    /// <param name="accept">The write the answer carries.</param>
    /// <returns>A task that completes when the question has closed.</returns>
    public static Task ShowOverAsync(
        Window? owner,
        LuggerArrangementViewModel viewModel,
        string title,
        string acceptText,
        Func<Task> accept) =>
        owner is null
            ? Task.CompletedTask
            : new LuggerNameDialog(viewModel, title, acceptText, accept).ShowWindowedAsync(owner);
}
