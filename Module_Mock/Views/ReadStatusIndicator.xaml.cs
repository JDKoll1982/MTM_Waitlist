using Microsoft.UI.Xaml.Controls;

using MTM_Waitlist.Mock.Contracts;
using MTM_Waitlist.Mock.ViewModels;

using MTM_Waitlist.Services;

namespace MTM_Waitlist.Module_Mock.Views;

/// <summary>
/// The shell's cached-data notice: states when Infor Visual is unreachable, that cached data is in use, and how old
/// that cached data is. The notice can be closed, and closes itself ten seconds after it opens.
/// </summary>
/// <remarks>
/// <para>
/// It draws what <see cref="ReadStatusIndicatorViewModel"/> says and nothing else: whether the notice is open, the
/// statement naming the unreachable source and the age of what is drawn, and the notice's own title all come from
/// there, so the wording is provable without a window.
/// </para>
/// <para>
/// <b>The status event arrives off the UI thread.</b> The probe host raises it from a background task, and every bound
/// member is thread-affine — touching one from there fails with <c>RPC_E_WRONG_THREAD</c> (0x8001010E), which would
/// leave the indicator closed and its statement unset even though cached data is in use. The view model is given this
/// control's <see cref="Microsoft.UI.Dispatching.DispatcherQueue"/> for that reason, and its auto-close continuation
/// lands there too.
/// </para>
/// </remarks>
public sealed partial class ReadStatusIndicator : UserControl
{
    public ReadStatusIndicator()
    {
        InitializeComponent();

        ViewModel = new ReadStatusIndicatorViewModel(
            App.GetService<IReadStatusProvider>(),
            work => UiThread.Run(DispatcherQueue, work));

        ViewModel.Attach();
        Unloaded += (_, _) => ViewModel.Detach();
    }

    /// <summary>What the indicator says: whether the notice is open, and the statement beside it.</summary>
    internal ReadStatusIndicatorViewModel ViewModel { get; }

    /// <summary>
    /// Closes the notice when the person presses its close button. The view model records the dismissal, so a later
    /// status change in the same outage does not reopen it.
    /// </summary>
    private void OnStatusInfoBarClosed(InfoBar sender, InfoBarClosedEventArgs args) => ViewModel.Dismiss();
}
