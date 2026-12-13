using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;

using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Mock.Contracts;
using MTM_Waitlist.Mock.Models;

namespace MTM_Waitlist.Mock.ViewModels;

/// <summary>
/// What the read-status indicator says: whether cached data is in use, and the statement naming the unreachable source,
/// that cached data is in use, and how old it is.
/// </summary>
/// <remarks>
/// <para>
/// There is no control that changes a mode or a source (FR-003). The notice opens on entering
/// <see cref="VisualReadStatus.Cached"/> and closes when the provider returns to <see cref="VisualReadStatus.Live"/>,
/// and the person may also close it or let it close itself ten seconds after it opened (owner decision 2026-12-12):
/// a dismissed notice stays closed for that cached episode and opens again the next time the source drops.
/// </para>
/// <para>
/// Age is stated, never enforced: data is never refused because it is old (FR-022). Before the first successful
/// refresh the statement is the baseline seed note rather than a meaningless age (FR-017).
/// </para>
/// </remarks>
internal sealed partial class ReadStatusIndicatorViewModel : ObservableObject
{
    /// <summary>How long the notice stands before it closes itself.</summary>
    internal static readonly TimeSpan DefaultAutoCloseAfter = TimeSpan.FromSeconds(10);

    private readonly IReadStatusProvider _statusProvider;
    private readonly Action<Action> _onUiThread;
    private readonly TimeSpan _autoCloseAfter;

    private bool _isDismissedForEpisode;
    private CancellationTokenSource? _autoClose;

    /// <summary>Creates the indicator's state over the provider it follows.</summary>
    /// <param name="statusProvider">The one provider that publishes the read status.</param>
    /// <param name="onUiThread">Runs a change on the thread that owns the surface.</param>
    /// <param name="autoCloseAfter">
    /// How long an opened notice stands before it closes itself; <see cref="DefaultAutoCloseAfter"/> when omitted.
    /// </param>
    public ReadStatusIndicatorViewModel(
        IReadStatusProvider statusProvider,
        Action<Action> onUiThread,
        TimeSpan? autoCloseAfter = null)
    {
        _statusProvider = statusProvider ?? throw new ArgumentNullException(nameof(statusProvider));
        _onUiThread = onUiThread ?? throw new ArgumentNullException(nameof(onUiThread));
        _autoCloseAfter = autoCloseAfter ?? DefaultAutoCloseAfter;
    }

    /// <summary>Whether the notice is on screen: cached data is in use and the person has not closed it.</summary>
    [ObservableProperty]
    public partial bool IsNoticeOpen { get; private set; }

    /// <summary>Whether cached data is in use, whether or not the notice has been closed.</summary>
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

    /// <summary>Stops following the provider and its own timer, so nothing draws into a surface that has left.</summary>
    public void Detach()
    {
        _statusProvider.Changed -= OnStatusChanged;
        CancelAutoClose();
    }

    /// <summary>
    /// Closes the notice for the cached episode it belongs to. The next time the source drops the notice opens
    /// again, so closing it never states that the data is live.
    /// </summary>
    public void Dismiss()
    {
        _isDismissedForEpisode = true;
        CancelAutoClose();
        IsNoticeOpen = false;
    }

    private void OnStatusChanged(object? sender, ReadStatusSnapshot snapshot) => _onUiThread(() => Apply(snapshot));

    private void Apply(ReadStatusSnapshot snapshot)
    {
        var wasCached = IsCachedDataInUse;
        IsCachedDataInUse = snapshot.IsCachedDataInUse;

        if (!snapshot.IsCachedDataInUse)
        {
            Message = string.Empty;
            _isDismissedForEpisode = false;
            CancelAutoClose();
            IsNoticeOpen = false;
            return;
        }

        // A new cached episode opens the notice again, even if the previous one was closed.
        if (!wasCached)
        {
            _isDismissedForEpisode = false;
        }

        Message = BuildMessage(snapshot);

        if (!_isDismissedForEpisode)
        {
            IsNoticeOpen = true;
            StartAutoClose();
        }
    }

    private void StartAutoClose()
    {
        CancelAutoClose();

        if (_autoCloseAfter <= TimeSpan.Zero)
        {
            return;
        }

        var cancellation = new CancellationTokenSource();
        _autoClose = cancellation;

        _ = Task.Delay(_autoCloseAfter, cancellation.Token).ContinueWith(
            delay =>
            {
                if (!delay.IsCanceled)
                {
                    _onUiThread(() => Dismiss());
                }
            },
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private void CancelAutoClose()
    {
        _autoClose?.Cancel();
        _autoClose?.Dispose();
        _autoClose = null;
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
