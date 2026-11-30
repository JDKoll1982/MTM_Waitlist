using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Waitlist.Helpers;

using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

using Windows.System;

namespace MTM_Waitlist.Module_Waitlist.ViewModels;

/// <summary>
/// The body of the status word's flyout: the conditions it offers, its own heading, and whether a choice is one of
/// the four (FR-071, FR-075, FR-102).
/// </summary>
/// <remarks>
/// The control keeps the flyout, the focus path and the event; what the flyout shows, and whether a reported choice
/// may be handed on at all, is decided here (DEV-004, FR-014).
/// </remarks>
public sealed class WaitlistStatusFlyoutViewModel
{
    /// <summary>
    /// The conditions the flyout offers, in their settled order (FR-071).
    /// </summary>
    /// <remarks>
    /// The shared vocabulary, so the picker that writes a condition and the card that reads one back cannot
    /// disagree about the four (FR-102).
    /// </remarks>
    public IReadOnlyList<string> Conditions => HandlerStatusCatalog.Conditions;

    /// <summary>The flyout's own heading and accessible name, from a resource key rather than a literal (FR-075, FR-104).</summary>
    public string AccessibleName => "Waitlist_Card_StatusFlyout.Heading".GetLocalized();

    /// <summary>
    /// Whether the reported value is one of the four conditions, so a host is never handed a value the store would
    /// refuse (FR-071, FR-102).
    /// </summary>
    /// <param name="condition">What the flyout's choice reported.</param>
    /// <returns>True when it is part of the shared vocabulary.</returns>
    public bool IsOneOfTheFour(string? condition) =>
        condition is not null && HandlerStatusCatalog.IsCondition(condition);

    /// <summary>
    /// The condition a clicked choice reported, when it is one of the four and the source carried it.
    /// </summary>
    /// <remarks>
    /// Only the four conditions are ever reported: the vocabulary is closed at both ends, so a host cannot be handed a
    /// value the store would refuse (FR-071, FR-102).
    /// </remarks>
    /// <param name="source">The element the click came from.</param>
    /// <param name="condition">The condition it named, when it named one.</param>
    /// <returns>True when a condition was reported, so the caller hands it on.</returns>
    public bool TryReadChosenCondition(object? source, out string condition)
    {
        condition = (source as Button)?.Content as string ?? string.Empty;

        return IsOneOfTheFour(condition);
    }

    /// <summary>
    /// Reports the condition a clicked choice named, when it is one of the four. The control hands it on.
    /// </summary>
    /// <param name="source">The element the click came from.</param>
    public void ChooseCondition(object? source)
    {
        if (TryReadChosenCondition(source, out var condition))
        {
            ConditionChosen?.Invoke(this, condition);
        }
    }

    /// <summary>
    /// Moves the focus one place with an arrow key, and reports whether the key was a move at all.
    /// </summary>
    /// <remarks>
    /// Moving between the choices is the control's own job; which key means which direction, and that a key that is
    /// not an arrow moves nothing, is the vocabulary's. The activation itself stays the button's own Enter or Space,
    /// which raises the same Click the pointer raises (FR-075).
    /// </remarks>
    /// <param name="key">The key the reader pressed.</param>
    /// <param name="move">Moves the focus in the direction named, reporting whether it could.</param>
    /// <returns>True when the key moved the focus, so the caller marks it handled.</returns>
    public static bool TryMoveFocusFrom(VirtualKey key, Func<FocusNavigationDirection, bool> move)
    {
        var direction = key switch
        {
            VirtualKey.Down or VirtualKey.Right => FocusNavigationDirection.Down,
            VirtualKey.Up or VirtualKey.Left => FocusNavigationDirection.Up,
            _ => (FocusNavigationDirection?)null,
        };

        return direction is { } target && move(target);
    }

    /// <summary>The control's own report of a chosen condition, which it hands to its host.</summary>
    public event EventHandler<string>? ConditionChosen;
}
