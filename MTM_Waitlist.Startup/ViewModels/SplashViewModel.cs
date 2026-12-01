using System.Globalization;
using System.Reflection;

using CommunityToolkit.Mvvm.ComponentModel;

using Microsoft.UI.Xaml;

using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Startup.Models;
using MTM_Waitlist.Module_Startup.Services;

namespace MTM_Waitlist.Module_Startup.ViewModels;

/// <summary>
/// The launch window's state: the step under way, how far the launch has got, and the cause of the stop
/// (`contracts/launch-step-contract.md` §3, §4; FR-002, FR-004, FR-026, FR-039).
/// </summary>
/// <remarks>
/// <para>
/// <b>It reads the feed; it never writes to it.</b> Lines arrive through <see cref="ILaunchActivityFeed.EntryAppended"/>
/// in the order the launch wrote them, and each one moves the surface on: a start joins the steps in flight, an end
/// leaves it, and the count asks the catalogue how many steps have ended. Nothing is accumulated for display, because
/// the surface states the work under way rather than a history of the launch (FR-039).
/// </para>
/// <para>
/// <b>The count is derived, never stored.</b> The progress text asks the catalogue how many steps it holds and
/// asks the feed how many of them have ended, so the figure cannot disagree with the lines beside it and a
/// catalogue that gains a step cannot leave a stale "of 17" behind (FR-002, FR-003).
/// </para>
/// <para>
/// <b>A stop keeps the cause it first stated.</b> The failing line carries the step's own plain-language
/// diagnosis, so the strip at the bottom of the window repeats the cause rather than showing a step number
/// (FR-004). Once a cause has been stated a later line cannot replace it, because the reason the person is
/// reading must not change under them while they act on it.
/// </para>
/// <para>
/// <b>Lines arrive on whichever thread the launch is on.</b> A launch step awaits work that does not return to
/// the surface's thread, so every change is handed through <see cref="UiThreadMarshaller"/>, which the surface
/// sets to its own dispatcher. A test leaves it alone, and the change is applied where it happens.
/// </para>
/// </remarks>
public sealed partial class SplashViewModel : ObservableObject
{
    private readonly LaunchStepCatalog _catalog;
    private readonly ILaunchActivityFeed _feed;
    private readonly IPictureCopyHold? _pictureCopyHold;

    /// <summary>
    /// The steps that have named themselves and have not yet reported an end, in the order they started.
    /// </summary>
    /// <remarks>
    /// A launch runs several operations at the same time on purpose, so "the step under way" is not one step: the
    /// first-contact group starts the picture refresh, the local read, the machine's identity and the store contact
    /// together. Keeping every one of them means the surface can name the operation that is actually still running
    /// rather than whichever one happened to start last — which is how a thirteen-second picture walk came to be
    /// reported as "Contacting the store" (owner report, 2026-12-01).
    /// </remarks>
    private readonly List<SplashFeedLine> _inFlight = [];

    /// <summary>The step that last reported what it is doing, or <c>null</c> when none has.</summary>
    private string? _detailStepId;

    /// <summary>Creates the launch window's state over the sequence and the lines the launch writes.</summary>
    /// <param name="catalog">The sequence the launch walks, which is where the total comes from.</param>
    /// <param name="feed">The lines the launch writes, which is where the rows come from.</param>
    /// <param name="pictureCopyHold">
    /// The hold that keeps this window on a picture refresh that did not work, or <c>null</c> when the surface has
    /// no such statement to hold.
    /// </param>
    /// <exception cref="ArgumentNullException">Either of the first two arguments is <c>null</c>.</exception>
    public SplashViewModel(
        LaunchStepCatalog catalog,
        ILaunchActivityFeed feed,
        IPictureCopyHold? pictureCopyHold = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(feed);

        _catalog = catalog;
        _feed = feed;
        _pictureCopyHold = pictureCopyHold;

        // A launch that is already under way when the surface appears has lines the surface never saw, so the
        // feed is read once before the subscription starts and nothing is drawn twice.
        foreach (var entry in _feed.Entries)
        {
            Apply(entry);
        }

        _feed.EntryAppended += OnEntryAppended;

        if (_pictureCopyHold is not null)
        {
            IsHoldingForPictureCopies = _pictureCopyHold.IsHolding;
            _pictureCopyHold.Changed += OnPictureCopyHoldChanged;
        }
    }

    /// <summary>
    /// Sends a change to the thread that owns the surface. A launch step's continuation does not return to it, so
    /// a surface sets this to its dispatcher; a test leaves it alone and the change is applied where it happens.
    /// </summary>
    public Action<Action> UiThreadMarshaller { get; set; } = static work => work();

    /// <summary>The step the launch is on, named before its work begins, which is the one line the surface shows.</summary>
    [ObservableProperty]
    public partial string ProgressText { get; set; }

    /// <summary>
    /// The step the launch is on, named before its work begins, which is the line the surface shows under the
    /// progress bar. It is the step's own name rather than a step number, so a stall has something to attribute
    /// itself to (FR-002).
    /// </summary>
    /// <remarks>
    /// When several steps are in flight at once this is the one that has been running longest, because that is the
    /// one the launch is waiting on: a member of a group that started later is usually already finished.
    /// </remarks>
    [ObservableProperty]
    public partial string CurrentStep { get; set; } = string.Empty;

    /// <summary>
    /// Whether a step still in flight is reaching for something this computer does not hold — the store, a share,
    /// the external system — so the surface shows movement rather than a proportion.
    /// </summary>
    /// <remarks>
    /// <b>Derived from the target each step declares, never listed here.</b> A step that names a target is one that
    /// waits on something outside this machine and can therefore stall without any progress to report. A step that
    /// names nothing is reading this computer and finishes at once. Writing the waiting steps out as a list would be
    /// a second account of the catalogue that could drift from it, so the target the step already declares is what
    /// decides this. It stays true while <b>any</b> such step is still running, so a bar stops sweeping only when
    /// the last wait of a group has ended rather than when the first one does.
    /// </remarks>
    [ObservableProperty]
    public partial bool IsWaitingOnSomethingRemote { get; set; }

    /// <summary>
    /// What the step under way says it is doing right now, when that step reports as it goes. Empty for a step
    /// that says nothing, so the surface never invents progress it was not told about.
    /// </summary>
    /// <remarks>
    /// A step that waits on a share cannot know a proportion until its walk has finished, so the bar sweeps and
    /// this line carries the movement instead. The picture refresh is the step that uses it today: "dunnage
    /// pictures: 24 copied, 174 checked" is the difference between a launch that is working and one that looks
    /// stuck (owner decision, 2026-11-23).
    /// </remarks>
    [ObservableProperty]
    public partial string ProgressDetail { get; set; } = string.Empty;

    /// <summary>Whether there is a line about the step's own work to draw.</summary>
    public Visibility ProgressDetailVisibility =>
        ProgressDetail.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    /// The line under the overall bar naming the step that is running and what it says it is doing, laid out as the
    /// plant's other application lays out its own smaller bar.
    /// </summary>
    public string StepStatusMessage =>
        ProgressDetail.Length > 0 ? ProgressDetail : CurrentStep;

    /// <summary>Whether a step is in flight, which is when its own bar is drawn.</summary>
    public bool IsStepVisible => _inFlight.Count > 0;

    /// <summary>
    /// Whether the step's own bar sweeps rather than filling. No step reports a proportion — a share walk knows its
    /// total only once it has finished — so the honest bar is the moving one, as the plant's other application uses
    /// for its indeterminate work.
    /// </summary>
    public bool StepProgressIsIndeterminate => IsStepVisible;

    /// <summary>How many steps have finished, which is the progress bar's position.</summary>
    [ObservableProperty]
    public partial double ProgressValue { get; set; }

    /// <summary>How many steps there are, which is the progress bar's length.</summary>
    [ObservableProperty]
    public partial double ProgressMaximum { get; set; } = 1;

    /// <summary>Whether the progress bar has anything to show yet, which it does once a step has been named.</summary>
    public bool HasProgress => ProgressMaximum > 0;

    /// <summary>
    /// How far the launch has got, as a whole percentage of the steps the catalogue holds. It is derived from the
    /// same two figures the bar draws, so the number and the bar can never disagree.
    /// </summary>
    /// <remarks>
    /// A numeral and a percent sign rather than a localized sentence: there is nothing to translate, and a resource
    /// whose text lost its placeholder would leave the surface with no number at all.
    /// </remarks>
    public string ProgressPercentText
    {
        get
        {
            var percent = ProgressMaximum <= 0
                ? 0d
                : Math.Clamp(ProgressValue / ProgressMaximum, 0d, 1d) * 100d;

            return string.Format(CultureInfo.CurrentCulture, "{0}%", (int)Math.Round(percent));
        }
    }

    /// <summary>
    /// The cause of the stop in plain language, or <c>null</c> while nothing has stopped the launch. It is the
    /// failing line's own text, so the strip repeats what the line says rather than summarising it (FR-004).
    /// </summary>
    [ObservableProperty]
    public partial string? Diagnosis { get; set; }

    /// <summary>The row that stopped the launch, or <c>null</c> when nothing has stopped it.</summary>
    public SplashFeedLine? DiagnosedLine { get; private set; }

    /// <summary>
    /// Whether this window is holding a picture refresh that did not work until the person acknowledges it.
    /// </summary>
    /// <remarks>
    /// The launch has already ended when this turns on: what is held is the window, so the failure is read before
    /// the surface that knows nothing about pictures takes its place. The cause stays in
    /// <see cref="Diagnosis"/> and is drawn beside this statement rather than replaced by it.
    /// </remarks>
    [ObservableProperty]
    public partial bool IsHoldingForPictureCopies { get; set; }

    /// <summary>The statement shown while the picture refresh's failure is held: what went wrong and what is used.</summary>
    public string PictureCopyHoldText => "Startup_Launch.PictureCopiesNotRefreshed".GetLocalized();

    /// <summary>
    /// What the held statement means for the pictures on this computer, drawn after the reason so the strip reads
    /// headline, why, and what it costs.
    /// </summary>
    public string PictureCopyHoldDetailText => "Startup_Launch.PictureCopiesNotRefreshedDetail".GetLocalized();

    /// <summary>The button that ends the hold, which is the person saying they have read it.</summary>
    public string ContinueActionText => "Startup_Launch.ContinueAction".GetLocalized();

    /// <summary>The surface's own name, which is what the mark at the top of it stands for.</summary>
    public string TitleText => "Startup_Launch.Title".GetLocalized();

    /// <summary>
    /// The application's version, under its name the way the plant's other application states it.
    /// </summary>
    /// <remarks>
    /// It is read from the entry assembly rather than typed anywhere, so a build's own number is what a person
    /// reads when they are asked which version they are running. A build in which the entry assembly cannot be
    /// seen says nothing rather than a guess.
    /// </remarks>
    public string VersionText
    {
        get
        {
            var version = Assembly.GetEntryAssembly()?.GetName().Version;
            return version is null
                ? string.Empty
                : string.Format(
                    CultureInfo.CurrentCulture,
                    "Startup_Launch.Version".GetLocalized(),
                    $"{version.Major}.{version.Minor}.{version.Build}");
        }
    }

    /// <summary>The company the application belongs to, under its name and version.</summary>
    public string CompanyText => "Startup_Launch.Company".GetLocalized();

    /// <summary>The footer line this surface carries, as the plant's other application carries its own.</summary>
    public string CopyrightText => "Startup_Launch.Copyright".GetLocalized();

    /// <summary>The one control in the button bar, which is the surface's only visible way out.</summary>
    public string CloseActionText => "Startup_Launch.CloseAction".GetLocalized();

    /// <summary>Copies one line the launch wrote into the surface's list, on the surface's own thread.</summary>
    private void OnEntryAppended(object? sender, LaunchFeedEntry entry)
        => UiThreadMarshaller(() => Apply(entry));

    /// <summary>Follows the hold, which is begun and acknowledged off the surface's thread.</summary>
    private void OnPictureCopyHoldChanged(object? sender, EventArgs args)
    {
        if (_pictureCopyHold is null)
        {
            return;
        }

        UiThreadMarshaller(() => IsHoldingForPictureCopies = _pictureCopyHold.IsHolding);
    }

    /// <summary>
    /// Keeps the percentage in step with the bar. Both figures it is drawn from announce the derived text, because a
    /// bar that moved while the number beside it stood still would be two accounts of one launch.
    /// </summary>
    partial void OnProgressValueChanged(double value) => OnPropertyChanged(nameof(ProgressPercentText));

    /// <inheritdoc cref="OnProgressValueChanged" />
    partial void OnProgressMaximumChanged(double value) => OnPropertyChanged(nameof(ProgressPercentText));

    /// <inheritdoc cref="OnProgressValueChanged" />
    partial void OnProgressDetailChanged(string value)
    {
        OnPropertyChanged(nameof(ProgressDetailVisibility));
        OnPropertyChanged(nameof(StepStatusMessage));
    }

    partial void OnCurrentStepChanged(string value) => OnPropertyChanged(nameof(StepStatusMessage));

    partial void OnIsWaitingOnSomethingRemoteChanged(bool value) =>
        OnPropertyChanged(nameof(StepProgressIsIndeterminate));

    /// <summary>Adds the row and refreshes everything the surface reads from it.</summary>
    /// <param name="entry">The line the launch wrote.</param>
    private void Apply(LaunchFeedEntry entry)


    {
        var line = SplashFeedLine.From(entry);

        var finished = _catalog.CompletedCount(_feed);
        ProgressValue = finished;
        ProgressMaximum = Math.Max(1, _catalog.TotalCount);
        ProgressText = string.Format(
            System.Globalization.CultureInfo.CurrentCulture,
            "Startup_Launch.ProgressCaption".GetLocalized(),
            finished,
            _catalog.TotalCount);

        ApplyStepState(entry);

        // A step that failed, and a line whose outcome is false, are both a statement that something went wrong.
        // The first one is kept: a best-effort step that failed later must not replace the cause of a real stop,
        // and the reason the person is reading must not change under them while they act on it (FR-004, FR-026).
        var wentWrong = entry.Kind is LaunchFeedEntryKind.StepFailed || entry.Succeeded is false;

        if (Diagnosis is null && wentWrong)
        {
            DiagnosedLine = line;
            Diagnosis = entry.Text;
        }
    }

    /// <summary>
    /// Follows which steps are in flight and what the one being waited on says it is doing.
    /// </summary>
    /// <param name="entry">The line the launch wrote.</param>
    /// <remarks>
    /// A group starts several steps at once, so a start is one more line in flight rather than a replacement of the
    /// one before it, and an end takes only its own line away. What the surface then names is the step that has been
    /// running longest among those left, which is the one the launch is waiting on.
    /// </remarks>
    private void ApplyStepState(LaunchFeedEntry entry)
    {
        switch (entry.Kind)
        {
            case LaunchFeedEntryKind.StepStarted:
                RecordStarted(entry);
                break;

            case LaunchFeedEntryKind.SubOperation:
                // The step says what it is doing right now, beneath its name rather than in place of it. A step that
                // is no longer in flight has already ended, so a late line cannot rewrite what the surface says
                // about the work under way.
                if (IsInFlight(entry.StepId))
                {
                    _detailStepId = entry.StepId;
                    ProgressDetail = entry.Text;
                }

                break;

            case LaunchFeedEntryKind.StepCompleted:
            case LaunchFeedEntryKind.StepFailed:
                RecordEnded(entry.StepId);
                break;

            default:
                // A line about the work inside a step does not change which step the launch is on.
                break;
        }
    }

    /// <summary>Puts a step in flight, replacing any earlier line for the same step, and redraws the surface.</summary>
    /// <param name="entry">The announcement the step wrote.</param>
    private void RecordStarted(LaunchFeedEntry entry)
    {
        _inFlight.RemoveAll(step => string.Equals(step.StepId, entry.StepId, StringComparison.Ordinal));
        _inFlight.Add(SplashFeedLine.From(entry));

        // A step's own detail stops being true once that step is named again; another step's detail is kept,
        // because that step is still running beside this one.
        if (_detailStepId is null || string.Equals(_detailStepId, entry.StepId, StringComparison.Ordinal))
        {
            _detailStepId = null;
            ProgressDetail = string.Empty;
        }

        ShowTheWorkUnderWay();
    }

    /// <summary>
    /// Takes a step out of flight, drops the detail that belonged to it, and redraws the surface.
    /// </summary>
    /// <param name="stepId">The step that reported its end.</param>
    /// <remarks>
    /// An end for a step this surface never saw start — a late line, or a retry of a step that had already ended —
    /// changes nothing, so it cannot end another step's wait or clear another step's detail.
    /// </remarks>
    private void RecordEnded(string stepId)
    {
        _inFlight.RemoveAll(step => string.Equals(step.StepId, stepId, StringComparison.Ordinal));

        if (string.Equals(_detailStepId, stepId, StringComparison.Ordinal))
        {
            _detailStepId = null;
            ProgressDetail = string.Empty;
        }

        ShowTheWorkUnderWay();
    }

    /// <summary>
    /// Names the step the launch is waiting on, and keeps the bar sweeping while any step in flight is waiting on
    /// something outside this computer.
    /// </summary>
    /// <remarks>
    /// The name is kept once the last step of a group ends, so the surface does not blank between one step and the
    /// next; only a later start replaces it.
    /// </remarks>
    private void ShowTheWorkUnderWay()
    {
        var showing = _inFlight.FirstOrDefault(step => step.Target is not null) ?? _inFlight.FirstOrDefault();

        if (showing is not null)
        {
            CurrentStep = showing.Text;
        }

        IsWaitingOnSomethingRemote = _inFlight.Exists(step => step.Target is not null);

        OnPropertyChanged(nameof(IsStepVisible));
        OnPropertyChanged(nameof(StepProgressIsIndeterminate));
        OnPropertyChanged(nameof(StepStatusMessage));
    }

    /// <summary>Whether the step with this id has started and not yet reported an end.</summary>
    /// <param name="stepId">The step id the line belongs to.</param>
    private bool IsInFlight(string stepId) =>
        _inFlight.Exists(step => string.Equals(step.StepId, stepId, StringComparison.Ordinal));
}
