using MTM_Waitlist.Module_Setup.Models;

namespace MTM_Waitlist.Module_Setup.Contracts.Services;

/// <summary>
/// Provides app-owned dialog interactions for the Setup dunnage workflow.
/// Implemented by the composition root (app) because showing the dialogs requires
/// the app-side <c>SetupDunnageImageSearchDialog</c> view and a live XAML root.
/// View models depend on this abstraction so they never reference the app static
/// or app-owned views.
/// </summary>
public interface ISetupDialogService
{
    /// <summary>
    /// Shows the image-backed dunnage part search dialog and returns the part the
    /// user picked (or <c>null</c> when dismissed or no XAML root is available).
    /// </summary>
    Task<SetupDunnagePart?> ShowDunnageImageSearchDialogAsync();

    /// <summary>
    /// Shows the work-order search window and returns the order the user picked, or <c>null</c> when the
    /// window was dismissed or no XAML root is available.
    /// </summary>
    Task<SetupWorkOrderSearchResult?> ShowWorkOrderSearchDialogAsync();

    /// <summary>
    /// Scans the selected operation's note and the work-order-level note for dunnage matches and shows the
    /// candidates for the reader to validate. Returns the selected parts, or <c>null</c> when dismissed.
    /// </summary>
    Task<IReadOnlyList<SetupDunnagePart>?> ShowWorkOrderNotesDialogAsync(string normalizedWorkOrder, string sequenceNumber);

    /// <summary>
    /// Shows the scrap names the work order's subordinate parts state and returns the scrap type the reader picked,
    /// or <c>null</c> when the window was dismissed.
    /// </summary>
    Task<string?> ShowScrapCheckDialogAsync(
        string normalizedWorkOrder,
        string sequenceNumber,
        IReadOnlyList<SetupScrapNameMatch> matches);

    /// <summary>
    /// Asks the user whether to continue without selecting dunnage.
    /// Returns <c>true</c> to continue, <c>false</c> to cancel. Returns <c>true</c>
    /// when no XAML root is available (for example a headless test host).
    /// </summary>
    Task<bool> ConfirmNoDunnageAsync();
}
