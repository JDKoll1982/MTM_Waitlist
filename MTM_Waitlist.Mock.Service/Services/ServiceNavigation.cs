using Microsoft.Extensions.DependencyInjection;

namespace MTM_Waitlist.Mock.Service.Services;

/// <summary>
/// Resolves a page's view model from the service provider a navigation carried.
/// </summary>
/// <remarks>
/// The console navigates to a page with the container as the parameter, because a page is activated through its XAML
/// type and cannot be handed a constructor argument. A navigation that carried no container yields no view model rather
/// than throwing, which is what a driven run that reaches the page some other way gets.
/// </remarks>
internal static class ServiceNavigation
{
    /// <summary>Resolves one view model from the navigation's own container.</summary>
    /// <typeparam name="T">The view model type to resolve.</typeparam>
    /// <param name="parameter">The navigation parameter, which is the container when it is anything.</param>
    /// <returns>The view model, or null when the navigation carried no container.</returns>
    public static T? Resolve<T>(object? parameter)
        where T : class =>
        parameter is IServiceProvider services ? services.GetRequiredService<T>() : null;
}
