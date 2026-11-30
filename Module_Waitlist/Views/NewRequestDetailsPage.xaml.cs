using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

using MTM_Waitlist.Module_Waitlist.ViewModels;

using Windows.System;

namespace MTM_Waitlist.Module_Waitlist.Views;

/// <summary>
/// Additional-details step of the New Request wizard. The step has no Continue button: the answer itself is the
/// way out. A listed answer moves the flow on as soon as it is picked, and a typed answer moves it on when Enter
/// is pressed — so a value that does not satisfy the Item's configuration row is reported on the step the person
/// is still looking at, rather than ending the request somewhere else (FR-014, FR-026).
/// </summary>
public sealed partial class NewRequestDetailsPage : Page
{
    public NewRequestDetailsViewModel ViewModel
    {
        get;
    }

    public NewRequestDetailsPage()
    {
        ViewModel = App.GetService<NewRequestDetailsViewModel>();
        InitializeComponent();
    }

    /// <summary>
    /// Chooses the answer whose card was clicked, and moves the flow on exactly as a drop-down selection did.
    /// </summary>
    private void OnOptionCardClick(object sender, ItemClickEventArgs e) => ViewModel.PickAnswerCard(e.ClickedItem);

    private void OnDetailInputKeyDown(object sender, KeyRoutedEventArgs e)
    {
        // {x:Bind} sends TextBox.Text to its source on lost focus and Enter does not move focus, so the box's own
        // text is handed over as it stands rather than read back from the bound property.
        e.Handled = ViewModel.AdvanceOnEnter(e.Key == VirtualKey.Enter, DetailInput.Text);
    }
}
