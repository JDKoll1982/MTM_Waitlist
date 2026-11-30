using System.ComponentModel;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Module_Settings.ViewModels;

using MTM_Waitlist.Services;

namespace MTM_Waitlist.Module_Settings.Views;

/// <summary>
/// Shared body for the three image-override dialogs.
/// </summary>
/// <remarks>
/// The control draws the view model's state and nothing else: every list, every count and every enabled button is the
/// view model's answer, and the two actions that need a surface (the file picker and the reset question) hand the
/// answer straight back to it.
/// </remarks>
public sealed partial class ImageOverrideEditorControl : UserControl
{
    private static readonly string[] s_pickerExtensions = [".png", ".jpg", ".jpeg"];

    private ImageOverrideDialogViewModel _viewModel = null!;

    public ImageOverrideEditorControl()
    {
        InitializeComponent();
    }

    public void Attach(ImageOverrideDialogViewModel viewModel)
    {
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _viewModel.PropertyChanged += ViewModel_PropertyChanged;

        GroupsItemsControl.ItemsSource = _viewModel.Groups;
        SearchTextBox.PlaceholderText = _viewModel.SupportsGrouping ? "Search by name or group" : "Search by name";

        RefreshState();
    }

    public void Detach() => _viewModel.PropertyChanged -= ViewModel_PropertyChanged;

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e) => RefreshState();

    private void RefreshState()
    {
        LoadingRing.IsActive = _viewModel.IsLoading;
        LoadingRing.Visibility = _viewModel.IsLoading ? Visibility.Visible : Visibility.Collapsed;
        RowsScrollViewer.Visibility = _viewModel.IsLoading ? Visibility.Collapsed : Visibility.Visible;

        ErrorInfoBar.Message = _viewModel.ErrorMessage;
        ErrorInfoBar.IsOpen = _viewModel.HasError;

        StatusInfoBar.Message = _viewModel.StatusMessage;
        StatusInfoBar.IsOpen = _viewModel.HasStatus;

        EmptyTextBlock.Visibility = _viewModel.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
        ResetAllButton.IsEnabled = _viewModel.CanSave && _viewModel.HasRows;
    }

    private void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e) => _viewModel.SearchText = SearchTextBox.Text;

    private void CustomOnlyToggle_Toggled(object sender, RoutedEventArgs e) => _viewModel.ShowOnlyCustomImages = CustomOnlyToggle.IsOn;

    private async void ResetAllButton_Click(object sender, RoutedEventArgs e) => await _viewModel.ResetAllWithConfirmationAsync(AppDialogs.AskForActAsync);

    private async void BrowseButton_Click(object sender, RoutedEventArgs e) =>
        _viewModel.ApplyRowPick((sender as Button)?.Tag, await PicturePicker.PickImageAsync(App.MainWindow, s_pickerExtensions));

    private async void ResetButton_Click(object sender, RoutedEventArgs e) => await _viewModel.ResetRowFromTagAsync((sender as Button)?.Tag);
}
