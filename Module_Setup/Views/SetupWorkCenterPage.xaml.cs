using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Setup.ViewModels;

using MTM_Waitlist.Services;

namespace MTM_Waitlist.Module_Setup.Views;

/// <summary>
/// The work-center step: which work centre the setup is for, and the catalog the reader may keep it in.
/// </summary>
/// <remarks>
/// The page names no rule. Which work centre a gesture chose, whether it can be set up at all, who may change the
/// catalog and what a save means all come from the view model; what is left here is reading the visual tree for the
/// card a gesture landed on, and handing the answer of a question back.
/// </remarks>
public sealed partial class SetupWorkCenterPage : Page
{
    public SetupWorkCenterViewModel ViewModel { get; }

    public SetupWorkCenterPage()
    {
        ViewModel = App.GetService<SetupWorkCenterViewModel>();
        InitializeComponent();
    }

    private void WorkCenterCard_ItemClick(object sender, ItemClickEventArgs e) => ViewModel.SelectFromItem(e.ClickedItem);

    /// <summary>
    /// A double-click on a card is the Continue button's own gesture: the person has chosen that work centre and
    /// wants to move on, so the second click selects and continues rather than only re-selecting (FR-002).
    /// </summary>
    private async void WorkCenterCard_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) =>
        await ViewModel.ContinueFromCardAsync(
            VisualTreeQuery.FindAncestor<Button>(e.OriginalSource as DependencyObject) is not null,
            VisualTreeQuery.FindCardItem<SetupWorkCenter>(e.OriginalSource as DependencyObject),
            AppDialogs.AskAsync);

    /// <summary>
    /// The Continue button, held here rather than bound straight to the command so a generic work centre can be
    /// refused before the workflow moves on.
    /// </summary>
    private async void OnContinueClick(object sender, RoutedEventArgs e) =>
        await ViewModel.ContinueWithGenericCheckAsync(AppDialogs.AskAsync);

    private void OnViewHistoryClick(object sender, RoutedEventArgs e) =>
        ViewModel.ViewHistoryFrom((sender as FrameworkElement)?.Tag);

    private async void OnNewWorkCenterClick(object sender, RoutedEventArgs e) =>
        await ViewModel.AddWorkCenterWithPromptAsync(
            () => WorkCenterEditorPrompt.ShowAsync(
                AppDialogs.Owner,
                "New Workstation",
                name: string.Empty,
                building: ViewModel.Buildings.FirstOrDefault() ?? string.Empty,
                isGeneric: false,
                buildings: ViewModel.Buildings));

    private async void OnEditWorkCenterClick(object sender, RoutedEventArgs e) =>
        await ViewModel.EditWorkCenterWithPromptAsync(
            (sender as FrameworkElement)?.Tag,
            workstation => WorkCenterEditorPrompt.ShowAsync(
                AppDialogs.Owner,
                "Edit Workstation",
                workstation.Name,
                workstation.Building,
                workstation.IsGeneric,
                ViewModel.Buildings));

    private async void OnRemoveWorkCenterClick(object sender, RoutedEventArgs e) =>
        await ViewModel.RemoveWorkCenterFromAsync((sender as FrameworkElement)?.Tag);
}
