using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

using MTM_Waitlist.Module_Waitlist.ViewModels;

using Windows.System;

namespace MTM_Waitlist.Module_Waitlist.Views;

public sealed partial class NewRequestJobTypePage : Page
{
    public NewRequestJobTypeViewModel ViewModel
    {
        get;
    }

    public NewRequestJobTypePage()
    {
        ViewModel = App.GetService<NewRequestJobTypeViewModel>();
        InitializeComponent();
    }

    /// <summary>
    /// Choose the category whose card was clicked, the way the generic flow's category cards do, and move the
    /// caret to the description the Other category asks for.
    /// </summary>
    private void JobTypeGridView_ItemClick(object sender, ItemClickEventArgs e)
    {
        ViewModel.SelectFromItem(e.ClickedItem);

        // The Other category asks its question on the click, so the caret goes there rather than making the
        // requester click the box as well.
        FocusDescription();
    }

    /// <summary>
    /// Enter in the description is the description: the Other category is that text and nothing else, so it
    /// leaves for the review step instead of waiting for the button.
    /// </summary>
    private void OnDescriptionKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter || sender is not TextBox)
        {
            return;
        }

        if (!ViewModel.ContinueCommand.CanExecute(null))
        {
            return;
        }

        e.Handled = true;
        ViewModel.ContinueCommand.Execute(null);
    }

    private void FocusDescription()
    {
        if (ViewModel.QuestionVisibility == Visibility.Visible)
        {
            DescriptionBox.Focus(FocusState.Programmatic);
        }
    }
}
