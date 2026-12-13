using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using MTM_Waitlist.Mock.Service.Services;
using MTM_Waitlist.Mock.Service.ViewModels;

namespace MTM_Waitlist.Mock.Service.Views;

/// <summary>
/// Reports what the service answers for the MTM WIP application's Visual reads.
/// </summary>
/// <remarks>
/// This page is the only place the WIP surface appears in the waitlist's console, and it is deliberately a
/// destination of its own rather than a section on the status or settings page: it describes a different
/// application's reads, and the waitlist's own health must stay readable without it.
/// </remarks>
public sealed partial class ServiceWipSurfacePage : Page
{
    /// <summary>Creates the page. The view model is attached in <see cref="OnNavigatedTo"/>.</summary>
    public ServiceWipSurfacePage()
    {
        InitializeComponent();
    }

    /// <summary>The page's view model.</summary>
    public ServiceWipSurfaceViewModel ViewModel { get; private set; } = null!;

    /// <inheritdoc />
    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        if (ServiceNavigation.Resolve<ServiceWipSurfaceViewModel>(e.Parameter) is { } viewModel)
        {
            ViewModel = viewModel;
        }
    }
}
