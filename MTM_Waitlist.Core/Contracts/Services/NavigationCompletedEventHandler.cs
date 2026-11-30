namespace MTM_Waitlist.Module_Core.Contracts.Services;

/// <summary>
/// Raised once a navigation has finished, which is after the page on screen has finished loading its data.
/// </summary>
/// <param name="sender">The frame the page was shown in.</param>
/// <param name="e">The page now on screen and the parameter it was handed.</param>
public delegate void NavigationCompletedEventHandler(object sender, NavigationCompletedEventArgs e);
