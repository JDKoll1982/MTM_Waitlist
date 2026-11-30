using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Module_Settings.ViewModels;

namespace MTM_Waitlist.Module_Settings.Views;

/// <summary>
/// The lugger arrangement (013-lugger-location-config, FR-030, FR-031).
/// </summary>
/// <remarks>
/// <para>
/// The page holds no rule of its own: the cards, the editor's answers, the store's refusal, the permission gate and
/// the order a drag left the cards in all come from the view model. What the page does own is the two things a
/// window needs and a view model cannot do: opening the modal window that edits one lugger, and reading the place a
/// dragged card landed in.
/// </para>
/// <para>
/// <b>Which lugger an action is about is the card's own answer.</b> Each card's Edit and Rename actions hand over
/// the row they were drawn from, so neither window asks the reader to pick a lugger the page could have named.
/// </para>
/// </remarks>
public sealed partial class LuggerArrangementPage : Page
{
    public LuggerArrangementViewModel ViewModel
    {
        get;
    }

    public LuggerArrangementPage()
    {
        AppLog.Info("LuggerArrangementPage", "Constructor started.");
        ViewModel = App.GetService<LuggerArrangementViewModel>();
        InitializeComponent();
        AppLog.Info("LuggerArrangementPage", "Constructor completed.");
    }

    /// <summary>Opens the editor for the lugger whose card was acted on.</summary>
    private async void OnEditLuggerClick(object sender, RoutedEventArgs e) =>
        await ViewModel.EditLuggerFromAsync(
            RowOf(sender),
            name => LuggerEditorDialog.ShowOverAsync(App.MainWindow, ViewModel, name));

    /// <summary>Asks for the lugger's new name and renames it when the answer is accepted.</summary>
    private async void OnRenameLuggerClick(object sender, RoutedEventArgs e) =>
        await ViewModel.RenameLuggerFromAsync(RowOf(sender), ShowNameQuestionAsync);

    /// <summary>Asks for a new lugger's name and adds it when the answer is accepted.</summary>
    private async void OnAddLuggerClick(object sender, RoutedEventArgs e) =>
        await ViewModel.AddLuggerWithQuestionAsync(ShowNameQuestionAsync);

    /// <summary>Persists the order a drag left the cards in, once per drop.</summary>
    private void OnLuggerDragItemsCompleted(ListViewBase sender, DragItemsCompletedEventArgs args)
    {
        var moved = args.Items.OfType<LuggerArrangementRow>().FirstOrDefault();

        _ = ViewModel.PublishDragOrderAsync(moved, IndexOfCard(sender, moved) + 1);
    }

    /// <summary>Asks the name question in its own window, over the application's window.</summary>
    private Task ShowNameQuestionAsync(string actionText, Func<Task> accept) =>
        LuggerNameDialog.ShowOverAsync(App.MainWindow, ViewModel, actionText, actionText, accept);

    /// <summary>The place a card holds in the grid as it stands, or <c>-1</c> when it is not there.</summary>
    private static int IndexOfCard(ListViewBase list, LuggerArrangementRow? card) =>
        card is null ? -1 : list.Items.IndexOf(card);

    /// <summary>The lugger a card's own action is about, taken from the card the button was drawn in.</summary>
    private static LuggerArrangementRow? RowOf(object sender) =>
        (sender as FrameworkElement)?.DataContext as LuggerArrangementRow;
}
