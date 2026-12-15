using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Shared.Dialogs;

namespace MTM_Waitlist.Module_Waitlist.Views;

/// <summary>
/// The Print AIGA Label modal: the resolved label facts and the two fields the operator supplies.
/// </summary>
public sealed partial class AigaLabelPrintDialog : UserControl
{
    public AigaLabelPrintDialog()
    {
        InitializeComponent();
        MinWidth = DialogSizing.MinWidth;
        Width = DialogSizing.PreferredWidth;
        MaxHeight = DialogSizing.MaxBodyHeight;

        LoadQtyBox.Header = AigaLabelPresentation.Text("AigaLabel_Prompt_LoadQty", "Load Qty");
        LoadQtyBox.PlaceholderText = AigaLabelPresentation.Text(
            "AigaLabel_Prompt_LoadQtyPlaceholder",
            "Enter the load quantity");
        EmployeeIdBox.Header = AigaLabelPresentation.Text("AigaLabel_Prompt_EmployeeId", "Employee ID");
        EmployeeIdBox.PlaceholderText = AigaLabelPresentation.Text(
            "AigaLabel_Prompt_EmployeeIdPlaceholder",
            "Enter your employee ID");
    }

    public event EventHandler? ValidationChanged;

    public AigaLabelPromptError ValidationError { get; private set; } = AigaLabelPromptError.LoadQtyRequired;

    public int ParsedLoadQty { get; private set; }

    public string LoadQty => (LoadQtyBox.Text ?? string.Empty).Trim();

    public string EmployeeId => (EmployeeIdBox.Text ?? string.Empty).Trim();

    public async Task<bool> ShowWindowedAsync(Window owner, AigaLabelResolution resolution)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(resolution);

        Initialize(resolution);
        var dialog = WindowedDialogHost.Create(
            owner,
            AigaLabelPresentation.Text("AigaLabel_Prompt_Title", "Print AIGA Label"),
            this,
            AigaLabelPresentation.Text("AigaLabel_Prompt_Print", "Print"),
            AigaLabelPresentation.Text("AigaLabel_Prompt_Cancel", "Cancel"),
            MessageDialogButton.Act);

        void UpdateValidation() =>
            dialog.IsPrimaryButtonEnabled = ValidationError == AigaLabelPromptError.None;

        ValidationChanged += (_, _) => UpdateValidation();
        UpdateValidation();

        var result = await dialog.ShowAsync();
        return result == ContentDialogResult.Primary && ValidationError == AigaLabelPromptError.None;
    }

    private void Initialize(AigaLabelResolution resolution)
    {
        LabelNameText.Text = resolution.LabelTitle;
        PartValueText.Text = resolution.PartNumber;
        DescriptionValueText.Text = resolution.PartDescription;
        DescriptionFact.Visibility = string.IsNullOrWhiteSpace(resolution.PartDescription)
            ? Visibility.Collapsed
            : Visibility.Visible;
        WorkOrderValueText.Text = resolution.WorkOrderDisplay;
        OperationValueText.Text = resolution.Sequence;
        NextOperationValueText.Text = resolution.NextOperation;
        NextOperationFact.Visibility = resolution.HasNextOperation ? Visibility.Visible : Visibility.Collapsed;
        NextResourceValueText.Text = resolution.NextResourceId;
        NextResourceFact.Visibility = resolution.HasNextResource ? Visibility.Visible : Visibility.Collapsed;
        EmployeeIdBox.Text = resolution.EmployeeNumber;
        UpdateValidation();
    }

    private void OnInputChanged(object sender, TextChangedEventArgs e) => UpdateValidation();

    private void UpdateValidation()
    {
        ValidationError = AigaLabelPromptRules.Validate(LoadQtyBox.Text, EmployeeIdBox.Text, out var parsedLoadQty);
        ParsedLoadQty = parsedLoadQty;
        ValidationText.Text = AigaLabelPresentation.ValidationMessage(ValidationError);
        ValidationStrip.Visibility = ValidationError == AigaLabelPromptError.None
            ? Visibility.Collapsed
            : Visibility.Visible;
        ValidationChanged?.Invoke(this, EventArgs.Empty);
    }
}
