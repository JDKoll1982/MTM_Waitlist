using Microsoft.UI.Xaml.Controls;

namespace MTM_Waitlist.Module_Core.Helpers;

public static class FrameExtensions
{
    public static object? GetPageViewModel(this Frame frame) => frame?.Content?.GetType().GetProperty("ViewModel")?.GetValue(frame.Content, null);

    /// <summary>
    /// Goes back when there is somewhere to go back to, which is what a page's back button means: a false
    /// <see cref="Frame.CanGoBack"/> is not a failure, it is a frame that this page was opened on directly.
    /// </summary>
    /// <param name="frame">The frame to go back in.</param>
    public static void GoBackIfPossible(this Frame frame)
    {
        if (frame.CanGoBack)
        {
            frame.GoBack();
        }
    }
}
