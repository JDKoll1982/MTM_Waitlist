using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Waitlist.Helpers;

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
}
