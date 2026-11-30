using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Shared.Dialogs;

namespace MTM_Waitlist.Services;

/// <summary>
/// Asks for one scrap type, in the application's own windowed dialog.
/// </summary>
/// <remarks>
/// The question collects a value rather than asking what to do, so it keeps its own body and takes only the shared
/// window. It lives here, beside the other dialog plumbing, because a box and a window are things a view model must
/// not build for itself.
/// </remarks>
internal static class ScrapTypePrompt
{
    private static string LocalizeOrDefault(string key, string fallback)
    {
        var localized = key.GetLocalized();
        return string.Equals(localized, key, StringComparison.Ordinal) ? fallback : localized;
    }

    /// <summary>Asks the reader for a scrap type.</summary>
    /// <param name="owner">The window the question belongs to, or null when there is none yet.</param>
    /// <returns>What the reader typed, or null when the question was dismissed.</returns>
    public static async Task<string?> ShowAsync(Window? owner)
    {
        if (owner is null)
        {
            return null;
        }

        var scrapTypeInput = new TextBox
        {
            PlaceholderText = LocalizeOrDefault("Setup_DunnagePair.ScrapType.DialogPlaceholder", "Enter scrap type"),
            MinWidth = 320,
        };

        var result = await WindowedDialogHost
            .ShowAsync(
                owner,
                LocalizeOrDefault("Setup_DunnagePair.ScrapType.DialogTitle", "Add Scrap Type"),
                scrapTypeInput,
                LocalizeOrDefault("Setup_DunnagePair.ScrapType.Add", "Add"),
                LocalizeOrDefault("Setup_DunnagePair.ScrapType.Cancel", "Cancel"),
                MessageDialogButton.Act)
            .ConfigureAwait(true);

        return result == ContentDialogResult.Primary ? scrapTypeInput.Text : null;
    }
}
