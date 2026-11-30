using CommunityToolkit.WinUI.Animations;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Waitlist.ViewModels;

namespace MTM_Waitlist.Module_Waitlist.Views;

public sealed partial class WaitlistViewDetailPage : Page
{
    public WaitlistViewDetailViewModel ViewModel
    {
        get;
    }

    public WaitlistViewDetailPage()
    {
        ViewModel = App.GetService<WaitlistViewDetailViewModel>();
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        this.RegisterElementForConnectedAnimation("animationKeyContentGrid", ItemHero);
    }

    protected override void OnNavigatingFrom(NavigatingCancelEventArgs e)
    {
        base.OnNavigatingFrom(e);

        // Going Back hands the row to the list, so the card the person came from can animate into place.
        ViewModel.PrepareListReturnAnimation(e.NavigationMode == NavigationMode.Back);
    }
}
