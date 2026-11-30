using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

using MTM_Waitlist.Module_Shared.Dialogs;

namespace MTM_Waitlist.Services;

/// <summary>
/// Asks for one work center's name, building and designation, in the application's own windowed dialog.
/// </summary>
/// <remarks>
/// The question collects values rather than asking what to do, so it keeps its own body and takes only the shared
/// window. It lives here, beside the other dialog plumbing, because a box, a picker and a switch are things a view
/// model must not build for itself. Both callers are already behind the management gate, so the designation control
/// is absent for anyone without the permission rather than greyed out (016 FR-001, FR-002).
/// </remarks>
internal static class WorkCenterEditorPrompt
{
    /// <summary>Asks the reader for one work center's fields.</summary>
    /// <param name="owner">The window the question belongs to, or null when there is none yet.</param>
    /// <param name="title">The question's title: new or edit.</param>
    /// <param name="name">The name the box starts with.</param>
    /// <param name="building">The building the picker starts on.</param>
    /// <param name="isGeneric">Whether the designation switch starts on.</param>
    /// <param name="buildings">The buildings the picker offers.</param>
    /// <returns>What the reader answered, or null when the question was dismissed.</returns>
    public static async Task<(string Name, string Building, bool IsGeneric)?> ShowAsync(
        Window? owner,
        string title,
        string name,
        string building,
        bool isGeneric,
        IReadOnlyList<string> buildings)
    {
        if (owner is null)
        {
            return null;
        }

        var nameInput = new TextBox
        {
            Header = "Workstation",
            PlaceholderText = "Enter workstation name",
            Text = name,
            MinWidth = 320,
        };

        var buildingInput = new ComboBox
        {
            Header = "Building",
            ItemsSource = buildings,
            SelectedItem = building,
            MinWidth = 320,
        };

        var genericInput = new ToggleSwitch
        {
            Header = "Generic work center",
            OnContent = "Requests raised here use the generic flow: no work order",
            OffContent = "Requests raised here follow the work-order flow",
            IsOn = isGeneric,
            MinWidth = 320,
        };

        AutomationProperties.SetAutomationId(genericInput, "SetupWorkCenterDialog_GenericToggle");

        var content = new StackPanel { Spacing = 12, MinWidth = DialogSizing.MinWidth };
        content.Children.Add(nameInput);
        content.Children.Add(buildingInput);
        content.Children.Add(genericInput);

        var result = await WindowedDialogHost
            .ShowAsync(owner, title, content, "Save", "Cancel", MessageDialogButton.Act)
            .ConfigureAwait(true);

        return result == ContentDialogResult.Primary
            ? (nameInput.Text, buildingInput.SelectedItem as string ?? string.Empty, genericInput.IsOn)
            : null;
    }
}
