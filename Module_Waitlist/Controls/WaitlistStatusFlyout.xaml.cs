using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Waitlist.Helpers;
using MTM_Waitlist.Module_Waitlist.ViewModels;

using MTM_Waitlist.Services;

using Windows.System;

namespace MTM_Waitlist.Module_Waitlist.Controls;

/// <summary>
/// The body of the status word's flyout: the four conditions a material handler can report, drawn from the one
/// vocabulary and operable without a pointer (FR-071, FR-075).
/// </summary>
/// <remarks>
/// The control decides nothing about who may open it and writes nothing of its own. Its host is the gated status
/// word, so the picker is only ever reached by the row's own material handler, and the choice it reports is
/// handed to the row, which invokes the single command that stores a condition (FR-070, FR-074, FR-076).
/// </remarks>
public sealed partial class WaitlistStatusFlyout : UserControl
{
    /// <summary>
    /// What the flyout shows and whether a reported choice may be handed on. The control keeps the flyout, the
    /// focus path and the event (DEV-004, FR-014).
    /// </summary>
    public WaitlistStatusFlyoutViewModel ViewModel { get; } = new();

    public static readonly DependencyProperty ConditionsProperty = DependencyProperty.Register(
        nameof(Conditions),
        typeof(IReadOnlyList<string>),
        typeof(WaitlistStatusFlyout),
        new PropertyMetadata(HandlerStatusCatalog.Conditions));

    public WaitlistStatusFlyout()
    {
        InitializeComponent();

        // The flyout's own report of a chosen condition is the control's event: the view model decides which values
        // are reportable, and the control hands one on unchanged.
        ViewModel.ConditionChosen += (_, condition) => ConditionChosen?.Invoke(this, condition);
    }

    /// <summary>
    /// The conditions the flyout offers, in their settled order (FR-071).
    /// </summary>
    /// <remarks>
    /// Defaulted to the shared vocabulary — through the view model, which reads the one catalog — and handed in by
    /// the card from the same value, so the picker and the card that reads a condition back cannot disagree about
    /// the four (FR-102).
    /// </remarks>
    public IReadOnlyList<string> Conditions
    {
        get => (IReadOnlyList<string>?)GetValue(ConditionsProperty) ?? ViewModel.Conditions;
        set => SetValue(ConditionsProperty, value);
    }

    /// <summary>The flyout's own heading and accessible name, from a resource key rather than a literal (FR-075, FR-104).</summary>
    public string FlyoutAccessibleName => ViewModel.AccessibleName;

    /// <summary>
    /// The one of the four conditions the handler chose, reported rather than written: whether the choice may be
    /// made at all is the host's gate, and the write is the row's own command (FR-070, FR-072, FR-076).
    /// </summary>
    public event EventHandler<string>? ConditionChosen;

    /// <summary>
    /// Places focus on the first choice, so a handler who opened the flyout with the keyboard is already inside
    /// it and can reach the other three without a pointer (FR-075).
    /// </summary>
    public void FocusFirstChoice() => VisualTreeQuery.FindFirstDescendant<Button>(ConditionChoices)?.Focus(FocusState.Programmatic);

    private void OnConditionChoiceClick(object sender, RoutedEventArgs e) => ViewModel.ChooseCondition(sender);

    /// <summary>
    /// Moves between the choices with the arrow keys, so the four can be read through without a pointer. The
    /// activation itself is the button's own Enter or Space, which raises the same Click the pointer raises
    /// (FR-075).
    /// </summary>
    private void OnConditionChoiceKeyDown(object sender, KeyRoutedEventArgs e) =>
        e.Handled = WaitlistStatusFlyoutViewModel.TryMoveFocusFrom(e.Key, FocusManager.TryMoveFocus);
}
