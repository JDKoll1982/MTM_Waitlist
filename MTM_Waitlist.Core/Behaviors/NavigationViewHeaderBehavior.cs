using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Xaml.Interactivity;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Services;

namespace MTM_Waitlist.Module_Core.Behaviors;

public class NavigationViewHeaderBehavior : Behavior<NavigationView>
{
    private Page? _currentPage;

    public DataTemplate? DefaultHeaderTemplate
    {
        get; set;
    }

    public object DefaultHeader
    {
        get => GetValue(DefaultHeaderProperty);
        set => SetValue(DefaultHeaderProperty, value);
    }

    public static readonly DependencyProperty DefaultHeaderProperty =
        DependencyProperty.Register("DefaultHeader", typeof(object), typeof(NavigationViewHeaderBehavior), new PropertyMetadata(null, OnDefaultHeaderChanged));

    public static NavigationViewHeaderMode GetHeaderMode(Page item)
    {
        var value = item.GetValue(HeaderModeProperty);
        return value is NavigationViewHeaderMode mode
            ? mode
            : NavigationViewHeaderMode.Always;
    }

    public static void SetHeaderMode(Page item, NavigationViewHeaderMode value) => item.SetValue(HeaderModeProperty, value);

    public static readonly DependencyProperty HeaderModeProperty =
        DependencyProperty.RegisterAttached("HeaderMode", typeof(NavigationViewHeaderMode), typeof(NavigationViewHeaderBehavior), new PropertyMetadata(NavigationViewHeaderMode.Always, OnHeaderModeChanged));

    public static object GetHeaderContext(Page item) => item.GetValue(HeaderContextProperty);

    public static void SetHeaderContext(Page item, object value) => item.SetValue(HeaderContextProperty, value);

    public static readonly DependencyProperty HeaderContextProperty =
        DependencyProperty.RegisterAttached("HeaderContext", typeof(object), typeof(NavigationViewHeaderBehavior), new PropertyMetadata(null, OnHeaderContextChanged));

    public static DataTemplate GetHeaderTemplate(Page item) => (DataTemplate)item.GetValue(HeaderTemplateProperty);

    public static void SetHeaderTemplate(Page item, DataTemplate value) => item.SetValue(HeaderTemplateProperty, value);

    public static readonly DependencyProperty HeaderTemplateProperty =
        DependencyProperty.RegisterAttached("HeaderTemplate", typeof(DataTemplate), typeof(NavigationViewHeaderBehavior), new PropertyMetadata(null, OnHeaderTemplateChanged));

    protected override void OnAttached()
    {
        base.OnAttached();

        var navigationService = AppServiceLocator.NavigationService
            ?? throw new InvalidOperationException("NavigationService is not initialized.");
        navigationService.Navigated += OnNavigated;

    }

    protected override void OnDetaching()
    {
        base.OnDetaching();

        var navigationService = AppServiceLocator.NavigationService
            ?? throw new InvalidOperationException("NavigationService is not initialized.");
        navigationService.Navigated -= OnNavigated;
    }

    private void OnNavigated(object sender, NavigationCompletedEventArgs e)
    {
        if (sender is Frame frame && frame.Content is Page page)
        {
            _currentPage = page;

            UpdateHeader();
            UpdateHeaderTemplate();
        }
    }

    private void UpdateHeader()
    {
        if (AssociatedObject is null)
        {
            return;
        }

        if (_currentPage != null)
        {
            var headerMode = GetHeaderMode(_currentPage);
            if (headerMode == NavigationViewHeaderMode.Never)
            {
                AssociatedObject.Header = null;
                AssociatedObject.AlwaysShowHeader = false;
            }
            else
            {
                var headerFromPage = GetHeaderContext(_currentPage);
                AssociatedObject.Header = headerFromPage ?? DefaultHeader;
                AssociatedObject.AlwaysShowHeader = headerMode == NavigationViewHeaderMode.Always;
            }
        }
    }

    private void UpdateHeaderTemplate()
    {
        if (AssociatedObject is null)
        {
            return;
        }

        if (_currentPage != null)
        {
            var headerTemplate = GetHeaderTemplate(_currentPage);
            AssociatedObject.HeaderTemplate = headerTemplate ?? DefaultHeaderTemplate;
        }
    }

    private static void OnDefaultHeaderChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs args)
    {
        if (dependencyObject is NavigationViewHeaderBehavior behavior)
        {
            behavior.UpdateHeader();
        }
    }

    private static void OnHeaderModeChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs args)
    {
        if (dependencyObject is NavigationViewHeaderBehavior behavior)
        {
            behavior.UpdateHeader();
        }
    }

    private static void OnHeaderContextChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs args)
    {
        if (dependencyObject is NavigationViewHeaderBehavior behavior)
        {
            behavior.UpdateHeader();
        }
    }

    private static void OnHeaderTemplateChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs args)
    {
        if (dependencyObject is NavigationViewHeaderBehavior behavior)
        {
            behavior.UpdateHeaderTemplate();
        }
    }
}
