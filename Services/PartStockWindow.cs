using Microsoft.UI.Xaml;

using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Waitlist.ViewModels;
using MTM_Waitlist.Module_Waitlist.Views;

namespace MTM_Waitlist.Services;

/// <summary>
/// Shows one part's stock window over the application's own window.
/// </summary>
/// <remarks>
/// The window exists to answer one more question about a row that is already on screen, so a failure to show it is
/// reported and swallowed rather than allowed to take the list down with it. Showing it is handed in by the card,
/// because a window is something a view model must not open for itself.
/// </remarks>
internal static class PartStockWindow
{
    /// <summary>Shows the stock window for one part.</summary>
    /// <param name="owner">The window the stock window is centred on and belongs to.</param>
    /// <param name="partNumber">The part to look up.</param>
    /// <returns>A task that completes when the window has closed.</returns>
    public static async Task ShowAsync(Window? owner, string partNumber)
    {
        if (owner is null)
        {
            return;
        }

        try
        {
            await new PartStockDialog(App.GetService<PartStockDialogViewModel>())
                .ShowWindowedAsync(partNumber, owner)
                .ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            AppLog.Error("WaitlistLineCard", ex, $"The stock window for part '{partNumber}' could not be shown.");
        }
    }
}
