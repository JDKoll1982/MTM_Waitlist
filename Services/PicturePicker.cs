using Microsoft.UI.Xaml;

using OpenFilePicker = Windows.Storage.Pickers.FileOpenPicker;
using PickerLocationId = Windows.Storage.Pickers.PickerLocationId;
using PickerViewMode = Windows.Storage.Pickers.PickerViewMode;

namespace MTM_Waitlist.Services;

/// <summary>
/// Picks one picture file, through the platform picker that needs a window to be associated with.
/// </summary>
/// <remarks>
/// Choosing a file is a platform call rather than a rule, so it lives beside the dialogs in the composition root: the
/// surface names the picker, the view model holds the answer, and nothing is written by choosing.
/// </remarks>
internal static class PicturePicker
{
    /// <summary>Asks the reader for one picture file.</summary>
    /// <param name="owner">The window the picker belongs to.</param>
    /// <param name="extensions">The file types the picker offers.</param>
    /// <returns>The chosen file's full path, or null when the reader cancelled.</returns>
    public static async Task<string?> PickImageAsync(Window? owner, params string[] extensions)
    {
        var picker = new OpenFilePicker
        {
            SuggestedStartLocation = PickerLocationId.PicturesLibrary,
            ViewMode = PickerViewMode.Thumbnail,
        };

        foreach (var extension in extensions)
        {
            picker.FileTypeFilter.Add(extension);
        }

        // WinUI 3 pickers are unowned until associated with the app window.
        WinRT.Interop.InitializeWithWindow.Initialize(
            picker,
            WinRT.Interop.WindowNative.GetWindowHandle(owner));

        var file = await picker.PickSingleFileAsync();

        return file?.Path;
    }
}
