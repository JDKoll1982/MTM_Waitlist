using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;

using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Mock.Contracts;
using MTM_Waitlist.Mock.Models;

namespace MTM_Waitlist.Module_Mock.ViewModels;

/// <summary>
/// What the read-status indicator says: whether cached data is in use, and the statement naming the unreachable source,
/// that cached data is in use, and how old it is.
/// </summary>
/// <remarks>
/// <para>
/// There is no control here: the indicator cannot change a mode, switch a source, or dismiss itself (FR-003). It
/// becomes visible on entering <see cref="VisualReadStatus.Cached"/> and disappears on returning to
/// <see cref="VisualReadStatus.Live"/>, driven entirely by <see cref="IReadStatusProvider"/>.
/// </para>
/// <para>
/// Age is stated, never enforced: data is never refused because it is old (FR-022). Before the first successful
/// refresh the statement is the baseline seed note rather than a meaningless age (FR-017).
/// </para>
/// </remarks>
internal sealed partial class ReadStatusIndicatorViewModel : ObservableObject
{
    private readonly IReadStatusProvider _statusProvider;
    private readonly Action<Action> _onUiThread;

    /// <summary>Creates the indicator's state over the provider it follows.</summary>
    /// <param name="statusProvider">The one provider that publishes the read status.</param>
    /// <param name="onUiThread">Runs a change on the thread that owns the surface.</param>
    public ReadStatusIndicatorViewModel(IReadStatusProvider statusProvider, Action<Action> onUiThread)
    {
        _statusProvider = statusProvider ?? throw new ArgumentNullException(nameof(statusProvider));
        _onUiThread = onUiThread ?? throw new ArgumentNullException(nameof(onUiThread));
    }

    /// <summary>Whether cached data is in use; exactly the condition that makes the indicator visible.</summary>
    [ObservableProperty]
    public partial bool IsCachedDataInUse { get; private set; }

    /// <summary>The statement shown: unreachable source, cached data in use, and the age or seed note.</summary>
    [ObservableProperty]
    public partial string Message { get; private set; } = string.Empty;

    /// <summary>The indicator's title, resolved from resources.</summary>
    public string TitleText => "Mock_Indicator.Title".GetLocalized();

    /// <summary>Follows the provider from the status it already holds, and follows every change after that.</summary>
    public void Attach()
    {
        _statusProvider.Changed += OnStatusChanged;
        Apply(_statusProvider.Current);
    }

    /// <summary>Stops following the provider, so nothing tries to draw into a surface that has left.</summary>
    public void Detach() => _statusProvider.Changed -= OnStatusChanged;

    private void OnStatusChanged(object? sender, ReadStatusSnapshot snapshot) => _onUiThread(() => Apply(snapshot));

    private void Apply(ReadStatusSnapshot snapshot)
    {
        IsCachedDataInUse = snapshot.IsCachedDataInUse;

        if (!snapshot.IsCachedDataInUse)
        {
            Message = string.Empty;
            return;
        }

        Message = BuildMessage(snapshot);
    }

    private static string BuildMessage(ReadStatusSnapshot snapshot)
    {
        var unreachable = "Mock_Indicator.Unreachable".GetLocalized();
        var inUse = "Mock_Indicator.CachedInUse".GetLocalized();

        if (snapshot.IsSeedContentOnly)
        {
            return string.Format(
                CultureInfo.CurrentCulture,
                "Mock_Indicator.SeedContent".GetLocalized(),
                unreachable,
                inUse);
        }

        var age = snapshot.CachedDataAgeUtc is { } cachedAge
            ? FormatAge(cachedAge)
            : "Mock_Indicator.UnknownAge".GetLocalized();

        return string.Format(
            CultureInfo.CurrentCulture,
            "Mock_Indicator.AgeText".GetLocalized(),
            unreachable,
            inUse,
            age);
    }

    private static string FormatAge(TimeSpan age)
    {
        if (age < TimeSpan.Zero)
        {
            age = TimeSpan.Zero;
        }

        if (age.TotalMinutes < 60)
        {
            return string.Format(CultureInfo.CurrentCulture, "Mock_Indicator.AgeMinutes".GetLocalized(), (int)age.TotalMinutes);
        }

        if (age.TotalHours < 48)
        {
            return string.Format(CultureInfo.CurrentCulture, "Mock_Indicator.AgeHours".GetLocalized(), (int)age.TotalHours);
        }

        return string.Format(CultureInfo.CurrentCulture, "Mock_Indicator.AgeDays".GetLocalized(), (int)age.TotalDays);
    }
}
