using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.UI.Xaml;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Module_Settings.Services;
using MTM_Waitlist.Module_Shared.Services;
using MTM_Waitlist.Module_Startup.Models;
using MTM_Waitlist.Module_Startup.Options;
using MTM_Waitlist.Module_Startup.Services;
using MTM_Waitlist.Module_Startup.ViewModels;
using MTM_Waitlist.Module_Startup.Views;
using MTM_Waitlist.Mock.Contracts;
using MTM_Waitlist.Notifications;
using MTM_Waitlist.Services;
using MTM_Waitlist.Services.DependencyInjection;

namespace MTM_Waitlist;

public partial class App : Application, IApplicationHost
{
    private static Microsoft.UI.Dispatching.DispatcherQueue? s_uiDispatcher;
    private static MainWindow? s_mainWindow;
    private static FrameworkElement? s_shellContent;

    /// <summary>The stage's own surface, when it is one that answers the window's close (FR-008).</summary>
    private static ILaunchStageSurface? s_launchStageSurface;

    /// <summary>The stage the one window is showing, or <c>null</c> before any stage has been shown.</summary>
    private static LaunchStage? s_launchStage;

    /// <summary>Whether the launch has handed over to the shell, after which the window closes normally.</summary>
    private static bool s_launchHandedOver;

    /// <summary>Whether the process has already been asked to end, so an ending is asked for and performed once.</summary>
    private static int s_exitRequested;

    public IHost Host
    {
        get;
    }

    public static T GetService<T>() where T : class
    {
        if ((App.Current as App)!.Host.Services.GetService(typeof(T)) is not T service)
        {
            throw new ArgumentException($"{typeof(T)} needs to be registered in ConfigureServices within App.xaml.cs.");
        }
        return service;
    }

    public static MainWindow MainWindow => s_mainWindow ??= CreateMainWindow();

    /// <summary>
    /// Builds the one window, handing it the host seam it answers closes with and the launch size to read.
    /// </summary>
    /// <remarks>
    /// A window that cannot read the launch size is still a window: the size is resolved here, and a container that
    /// cannot answer leaves it at the surface's own default rather than failing the window's construction
    /// (checklist 8.2c).
    /// </remarks>
    private static MainWindow CreateMainWindow()
    {
        StartupTrace.Stage("App", "The one window is being built.");

        IOptions<LaunchWindowOptions>? launchWindowOptions = null;

        try
        {
            launchWindowOptions = GetService<IOptions<LaunchWindowOptions>>();
        }
        catch (Exception exception)
        {
            // No usable setting was supplied, so the window opens at the launch surface's own default.
            StartupTrace.Gap("App", $"No launch size could be resolved, so the surface's own default is used ({exception.GetType().Name}).");
        }

        var window = new MainWindow(ApplicationHost, launchWindowOptions);

        // The composition root is the only place that may name the window, so it hands the dialog helper its owner
        // once, here. Asked for by the helper itself instead, that reference closed a cycle: App names the blocked
        // stage, the stage asks AppDialogs, and AppDialogs named App.
        AppDialogs.OwnerWindow = window;

        StartupTrace.Stage("App", "The one window is built.");

        return window;
    }

    /// <summary>The host seam the window and the launch surfaces take their outward routes from.</summary>
    private static IApplicationHost ApplicationHost => (App)Current!;

    UIElement? IApplicationHost.Titlebar => AppTitlebar;

    bool IApplicationHost.HasHandedOverToShell => HasHandedOverToShell;

    bool IApplicationHost.IsExitRequested => IsExitRequested;

    void IApplicationHost.OnWindowClosingDuringLaunch() => OnMainWindowClosingDuringLaunch();

    Task IApplicationHost.ShutdownAsync() => ShutdownHostAsync();

    void IApplicationHost.ExitApplication() => ExitApplication();

    /// <summary>
    /// The one window for the whole life of the application, or <c>null</c> before it has been built.
    /// </summary>
    /// <remarks>
    /// There is one window and no second one (FR-016, FR-043). A dialog has to be owned by a window, so this is
    /// the window it belongs to whatever stage is showing, because the stage the person is looking at is content
    /// inside this window rather than a window of its own.
    /// </remarks>
    internal static WindowEx? CurrentSurfaceWindow => s_mainWindow;

    /// <summary>
    /// Whether the launch has handed over to the shell, after which closing the window is an ordinary close
    /// rather than a route out of a launch stage (FR-008, FR-022).
    /// </summary>
    internal static bool HasHandedOverToShell => s_launchHandedOver;

    /// <summary>
    /// Whether the process has already been asked to end, so a close that is part of the ending is not mistaken
    /// for a route out of a launch stage.
    /// </summary>
    internal static bool IsExitRequested => Volatile.Read(ref s_exitRequested) == 1;

    public static UIElement? AppTitlebar
    {
        get; set;
    }

    /// <summary>
    /// Ends the process from whatever thread the caller is on, once the store has received the reason.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>Application.Exit()</c> must run on the UI thread. Signing out reaches this after an await that
    /// deliberately does not return to the UI thread, so calling <c>Exit()</c> directly left the signed-in
    /// window open beside the replacement instance the sign-out had already launched.
    /// </para>
    /// <para>
    /// <b>Until 2026-10-01 the reason the process was going never reached the store.</b> A log entry returns as
    /// soon as it is queued and <c>Exit()</c> takes the queue with it, so an ending that was asked for one line
    /// after the reason was stated left the store holding everything except that line. That is what both runs of
    /// that day look like: a launch that stops mid-step, this process's connections dropped a moment later, and
    /// no account anywhere of who ended it or why — which is indistinguishable from the silent stop FR-004 and
    /// FR-008 forbid. The ending therefore states itself durably and waits, within the log seam's own bound, for
    /// that statement to land before the process goes.
    /// </para>
    /// </remarks>
    public static void ExitApplication()
    {
        // Asked once. A second request is a route that has already been answered, and ending twice would take a
        // second pass through the flush for nothing.
        if (Interlocked.Exchange(ref s_exitRequested, 1) == 1)
        {
            return;
        }

        AppLog.Info(
            "App",
            "The process is ending: the lines already raised, including the reason, are being written to the store first.");
        StartupTrace.Stage("App", $"The process was asked to end (thread {Environment.CurrentManagedThreadId}).");

        _ = LeaveAsync();
    }

    /// <summary>
    /// Waits, within the log seam's own bound, for the lines already raised to reach the store, and then ends the
    /// process.
    /// </summary>
    private static async Task LeaveAsync()
    {
        try
        {
            if ((Current as App)?.Host.Services.GetService<ILogService>() is { } log)
            {
                StartupTrace.Detail("App", "The lines already raised are being flushed to the store before the process goes.");
                await log.FlushAsync(CancellationToken.None).ConfigureAwait(false);
                StartupTrace.Detail("App", "The flush the ending waits on has finished.");
            }
        }
        catch (Exception exception)
        {
            // A store that will not take the reason is not a reason to stay: the process was asked to end, so it
            // ends, with the failure recorded the only way left to record it.
            AppLog.Error("App", exception, "The lines raised before the process ended could not be written to the store.");
        }

        RunOnUiThread(() => Current.Exit());
    }

    public App()
    {
        StartupTrace.Stage("App", "The application object is being constructed.");

        AppLog.Info("App", "App constructor started.");

        // Captured here, on the UI thread, so a caller on any other thread can still end the session.
        s_uiDispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();

        StartupTrace.Detail("App", "The interface thread's dispatcher was captured.");

        InitializeComponent();

        StartupTrace.Detail("App", "App.xaml and its merged resource dictionaries are loaded.");

        Host = Microsoft.Extensions.Hosting.Host.
        CreateDefaultBuilder().
        UseContentRoot(AppContext.BaseDirectory).
        ConfigureServices((context, services) => services.AddAppServices(context)).
        Build();

        StartupTrace.Stage("App", "The dependency-injection host is built.");

        AppServiceLocator.NavigationService = Host.Services.GetService<INavigationService>();
        SharedServiceLocator.TooltipService = Host.Services.GetService<ITooltipService>();
        SharedServiceLocator.ControlInspectorService = Host.Services.GetService<IControlInspectorService>();

        // Replaces the retired app-lifecycle service. The sign-out path lives in a class library that cannot
        // reference this project, and only the host can marshal the exit onto the UI thread.
        MTM_Waitlist.Module_Startup.Services.AppLifecycleHost.Exit = ExitApplication;

        AppLog.Configure(Host.Services.GetService<ILogService>());
        AppLog.Info("App", "Host built.");

        StartupTrace.Detail("App", "The logging seam is attached, so every line from here also reaches the store.");

        // How much the store keeps is a plant-wide setting, so it is applied here rather than only when somebody
        // opens Settings: a machine has to keep what the plant decided from its first entry, not from its first
        // visit to a screen. The read is one configuration row and is deliberately not awaited — the shipped
        // default is already in force, and a launch must never wait on the diagnostics it is recording.
        AdoptStoredLogStoreLevel(Host.Services);

        try
        {
            // The probe driver is what lets the read state leave Unknown and the shell indicator appear
            // (T123). Probing only: refresh scheduling belongs to the on-host service (FR-025), and a probe
            // failure must never block startup.
            App.GetService<IVisualReachabilityProbeHost>().Start();
            AppLog.Info("App", "Visual reachability probe host started.");
        }
        catch (Exception ex)
        {
            AppLog.Error("App", ex, "The Visual reachability probe host failed to start.");
        }

        try
        {
            App.GetService<IAppNotificationService>().Initialize();
            AppLog.Info("App", "App notification service initialized.");
        }
        catch (Exception ex)
        {
            AppLog.Error("App", ex, "App notification service failed to initialize.");
            throw;
        }

        UnhandledException += App_UnhandledException;
        AppLog.Info("App", "UnhandledException handler registered.");

        // A fault on a thread that is not the interface thread never reaches UnhandledException, and it ends the
        // process just the same. On 2026-10-01 a sign-in that changed a temporary credential reached the main
        // screens and the process went half a second later: the store held its last successful line, the store
        // host recorded the pooled connections being dropped, and there was no fault record anywhere, because
        // this route had none. It gets the same record as the interface thread's, since that record is the only
        // one that outlives the process it describes.
        AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
        AppLog.Info("App", "Background-thread fault handler registered.");

    #if DEBUG
        AppDomain.CurrentDomain.FirstChanceException += CurrentDomain_FirstChanceException;
    #endif

        StartupTrace.Stage("App", "The application object is constructed; the platform activates it next.");
    }

    /// <summary>
    /// Shows the launch stage, which is what the one window shows while a launch runs
    /// (`contracts/window-stage-contract.md` §2; US1, FR-016).
    /// </summary>
    /// <remarks>
    /// It is shown before the sequence starts rather than when the sequence ends, because the point of the
    /// surface is that a person can watch a launch that is still happening. A launch that never reaches the main
    /// screens therefore leaves this stage in place, and the host replaces it with the stage the outcome means as
    /// each phase lands.
    /// </remarks>
    private static void ShowLaunchWindow() =>
        ShowLaunchStage(
            LaunchStage.Splash,
            new SplashPage(GetService<SplashViewModel>(), GetService<IPictureCopyHold>(), ApplicationHost));

    /// <summary>
    /// Shows the launch surface again while a launch that waited for a person finishes the steps that remain.
    /// </summary>
    /// <param name="resumeAtStepId">The step the launch is about to resume at.</param>
    /// <remarks>
    /// <para>
    /// <b>A stage that carries a launch on is not the end of the launch.</b> Sign-in exists to hand the launch
    /// something it cannot work out by itself, and once it has that the steps after it still run against the store.
    /// Leaving the form on screen while those steps run says nothing about them, so the launch surface comes back
    /// and states the work rather than letting the window jump from a form to the shell.
    /// </para>
    /// <para>
    /// <b>Nothing is shown when there is nothing left to watch.</b> A resume at the last step has no remaining work,
    /// and a surface that appeared only for the hand-over to replace it would flash for no reason. The shell is
    /// never covered: once the window belongs to it a resume cannot take it back.
    /// </para>
    /// </remarks>
    internal static void ShowLaunchSurfaceForResume(string resumeAtStepId) =>
        RunOnUiThread(() =>
        {
            StartupTrace.Detail("Launch", $"The launch is resuming at '{resumeAtStepId}'.");

            if (s_launchHandedOver)
            {
                StartupTrace.Detail("Launch", "The resume is showing nothing, because the shell already owns the window.");
                return;
            }

            if (!GetService<LaunchStepCatalog>().HasStepsAfter(resumeAtStepId))
            {
                StartupTrace.Detail("Launch", "The resume is showing nothing, because no step follows the one it resumes at.");
                return;
            }

            ShowLaunchWindow();
        });

    /// <summary>
    /// Shows one launch stage as the whole content of the one window, and remembers it so the window's close box
    /// can be answered by the stage that is showing (`contracts/window-stage-contract.md` §§1-2; FR-016, FR-022).
    /// </summary>
    /// <typeparam name="T">The stage's own surface type, which is also its content.</typeparam>
    /// <param name="stage">The stage to show.</param>
    /// <param name="surface">The stage's surface, which is what fills the window.</param>
    private static void ShowLaunchStage<T>(LaunchStage stage, T surface)
        where T : UIElement, ILaunchStageSurface
    {
        StartupTrace.Stage("Window", $"Showing the {stage} stage as the whole content of the one window.");

        s_launchStageSurface = surface;
        s_launchStage = stage;

        MainWindow.ShowStage(stage, surface);
        StartupTrace.Detail("Window", $"The {stage} stage is the window's content.");

        MainWindow.Activate();
        StartupTrace.Detail("Window", $"The one window is activated on the {stage} stage.");
    }

    /// <summary>
    /// Whether the launch window is still what the one window shows.
    /// </summary>
    /// <remarks>
    /// The picture-copy statement is drawn by the launch window and acknowledged there, so it may only hold while
    /// that window is the surface. Once sign-in, machine setup or a stated stop has taken its place there is no
    /// statement on screen to press, and holding would be waiting for an acknowledgement that has no button.
    /// </remarks>
    private static bool LaunchWindowIsStillTheSurface => s_launchStage is null or LaunchStage.Splash;

    /// <summary>
    /// Shows the stage the launch ended at, as the whole content of the one window
    /// (`contracts/window-stage-contract.md` §2; S4, FR-006, FR-016, FR-022).
    /// </summary>
    /// <remarks>
    /// The launch decides where it ended; the host only shows what that outcome means, and the mapping from
    /// outcome to stage is <see cref="LaunchStageSelection"/>'s single answer rather than a list repeated here. The
    /// shell is reachable only from <see cref="LaunchOutcome.MainScreens"/> and machine setup only from
    /// <see cref="LaunchOutcome.MachineSetup"/>, so no outcome shows a stage another outcome owns. Each stage takes
    /// the previous one's place in the same window, so there is never a second window and never a moment with
    /// none.
    /// </remarks>
    private static void ShowLaunchSurface(LaunchOutcome outcome)
    {
        var stage = LaunchStageSelection.For(outcome);

        StartupTrace.Stage("Launch", $"The launch ended at {outcome}, so the {stage} stage is being shown.");

        switch (stage)
        {
            case LaunchStage.Shell:
                HandOverToShell();
                break;

            case LaunchStage.SignIn:
                // The sign-in stage is where a launch ends when nobody is signed in yet (FR-001). It takes the
                // launch surface's place in the same window rather than opening one of its own.
                ShowLaunchStage(
                    LaunchStage.SignIn,
                    new SignInPage(
                        GetService<SignInViewModel>(),
                        GetService<PasswordChangeViewModel>(),
                        GetService<SetUpPanelViewModel>(),
                        GetService<ILaunchPipeline>()));
                break;

            case LaunchStage.MachineSetup:
                // Setup takes the launch surface's place for the same reason sign-in does: the window the person
                // is working in is the one that owns the ending when they abandon it (FR-008).
                ShowLaunchStage(
                    LaunchStage.MachineSetup,
                    new MachineSetupPage(
                        GetService<MachineSetupViewModel>(),
                        GetService<ILaunchPipeline>(),
                        MainWindow));
                break;

            case LaunchStage.ConnectionSetup:
                // No connection has been supplied, so this stage asks for it before anything else — including
                // sign-in, which cannot be checked without a store. Once the details are kept it retries the step
                // that was waiting, so what follows is the pipeline's answer rather than this page's guess.
                ShowLaunchStage(
                    LaunchStage.ConnectionSetup,
                    new ConnectionSetupPage(
                        GetService<ConnectionSetupViewModel>(),
                        GetService<ILaunchPipeline>()));
                break;

            case LaunchStage.Blocked:
                ShowBlockedStateStage();
                break;

            default:
                // The process is going, or an outcome no stage owns. There is no sixth outcome today (FR-001), so
                // this is the guard rather than a route, and it ends rather than leaving a launch running with
                // nothing to report to (SC-001).
                ExitApplication();
                break;
        }
    }

    /// <summary>
    /// Shows the stopped-launch stage and offers the fault to the repair policy before revealing it (FR-019).
    /// </summary>
    /// <remarks>
    /// The stage decides whether it is needed: a fault that can be put right without asking is put right and the
    /// launch carries on, so the stage stays collapsed and the host swaps the content when the launch reaches
    /// its next surface rather than a prompt appearing and taking itself away again (FR-019).
    /// </remarks>
    private static void ShowBlockedStateStage()
    {
        StartupTrace.Stage("Launch", "The stopped-launch stage is being built and offered to the repair policy.");

        var page = new BlockedStatePage(
            GetService<BlockedStateViewModel>(),
            GetService<ILaunchPipeline>(),
            MainWindow);

        ShowLaunchStage(LaunchStage.Blocked, page);

        _ = page.StartAsync();
    }

    /// <summary>
    /// Hands the launch over to the shell: the one window becomes the shell, maximised, and nothing else can
    /// reach it (`contracts/window-stage-contract.md` §§2-3; FR-019, FR-022, FR-043).
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The shell is reachable only from the main-screens outcome.</b> This is the one place it is shown, and
    /// it is reached only from <see cref="LaunchOutcome.MainScreens"/>, which is what keeps a launch that did not
    /// reach the main screens away from it (FR-022, FR-043).
    /// </para>
    /// <para>
    /// <b>The shell is built here rather than in the host's constructor</b>, so it does not exist until the
    /// launch routes to it (FR-008). The one page is kept because the provider creates a new one per call: a
    /// second call would build a second shell and lose the person's place in the first. Without this the main
    /// screens are a blank window — which is what the store's log showed on 2026-09-28, and what the person saw.
    /// </para>
    /// </remarks>
    private static void HandOverToShell()
    {
        StartupTrace.Stage("Shell", "The launch handed over to the shell.");

        s_launchHandedOver = true;

        ShowShellContent();

        s_launchStageSurface = null;

        MainWindow.ShowStage(LaunchStage.Shell, s_shellContent!);
        StartupTrace.Detail("Shell", "The shell is the whole content of the one window.");

        MainWindow.Activate();
        StartupTrace.Stage("Shell", "The one window is activated on the shell, so the startup sequence is complete.");
    }

    /// <summary>
    /// Puts the shell into the one window, once, the first time a launch reaches the main screens. The shell is
    /// maximized by the window itself as part of showing the shell stage, so a window that cannot be maximized
    /// still completes the hand-over at the size it opened at (FR-019).
    /// </summary>
    private static void ShowShellContent()
    {
        if (s_shellContent is not null)
        {
            StartupTrace.Detail("Shell", "The shell built by an earlier hand-over is being reused, so it keeps the person's place.");
            return;
        }

        StartupTrace.Stage("Shell", "The shell is being built for the first time: page service, navigation and first page.");

        var started = System.Diagnostics.Stopwatch.StartNew();

        s_shellContent = App.GetService<IShellContentProvider>().CreateShellContent();

        StartupTrace.Stage("Shell", $"The shell is built, in {started.ElapsedMilliseconds} ms.");
    }

    /// <summary>
    /// Answers the one window's close box while a launch stage is showing, by asking the stage what closing it
    /// means (FR-008).
    /// </summary>
    /// <remarks>
    /// The stage states its own reason — machine setup names the route it was dismissed by, a stop states its
    /// cause, the sign-in states that nobody signed in — rather than the host inventing one reason for all of
    /// them. The window's close was cancelled by the window itself, so it does not vanish before the reason has
    /// been stated.
    /// </remarks>
    internal static void OnMainWindowClosingDuringLaunch()
    {
        StartupTrace.Detail("Window", $"The close box was pressed while the {s_launchStage} stage was showing.");

        if (s_launchStageSurface is { } surface)
        {
            _ = surface.RequestCloseAsync();

            return;
        }

        EndLaunch("Startup_Launch.EndedByWindowClose".GetLocalized());
    }

    /// <summary>
    /// States why the process is ending, then ends it through the launch, which is the only thing that may end it
    /// (FR-008).
    /// </summary>
    /// <param name="reason">Why the process is ending, in the reader's words.</param>
    private static void EndLaunch(string reason)
    {
        StartupTrace.Stage("Launch", $"The process is being asked to end: {reason}");

        try
        {
            App.GetService<ILaunchPipeline>().End(reason);
        }
        catch (Exception exception)
        {
            // A launch that cannot be reached is still a process that was asked to end, so it ends with the
            // failure recorded the only way left to record it.
            AppLog.Error("Launch", exception, "The reason the process is ending could not be stated through the launch.");
            ExitApplication();
        }
    }

    /// <summary>
    /// States the reason the process is ending before it goes, so an abort does not read as a crash (FR-008).
    /// </summary>
    private static void OnLaunchProcessEnding(object? sender, string reason)
    {
        StartupTrace.Stage("Launch", $"The launch is ending: {reason}");
        AppLog.Info("Launch", $"The launch is ending: {reason}");
        ExitApplication();
    }

    /// <summary>
    /// Shows the surface the launch handed back, which is the only way the shell is reached (S4).
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The hand-over is marshalled onto the UI thread, and it has to be.</b> The launch runs its steps with
    /// <c>ConfigureAwait(false)</c> on purpose, so a slow store never blocks the interface, which means this event
    /// is raised on a thread-pool thread. Every surface it leads to is a window: building, activating or closing
    /// one from any other thread fails, and it fails quietly here because the task the launch runs on is one the
    /// host deliberately does not await. On 2026-09-27 that left the first real launch sitting on the launch
    /// window with its feed complete and "The launch ended at MachineSetup" in the log, which is a silent stop of
    /// exactly the kind SC-001 forbids.
    /// </para>
    /// <para>
    /// <b>A picture refresh that did not work holds the window before the surface takes it.</b> The refresh is best
    /// effort (FR-026), so it never stops the launch — but the launch window is what states it, and the surface
    /// that replaces it says nothing about pictures. The window therefore stays, with the failure and the button
    /// that lets the person go on, until they acknowledge it (owner decision, 2026-10-26). A launch that stopped at
    /// a stated stop, that needs this computer set up, or that is asking somebody to sign in is not held: those
    /// surfaces are the person's next action, and a picture notice in front of one would delay the thing they came
    /// for.
    /// </para>
    /// </remarks>
    private static void OnLaunchShellReady(object? sender, LaunchOutcome outcome) =>
        _ = HoldThenHandOverToSurfaceAsync(outcome);

    /// <summary>
    /// Holds the launch window while a failed picture refresh is read, then hands the launch to its surface.
    /// </summary>
    /// <param name="outcome">Where the launch ended.</param>
    /// <remarks>
    /// The work is a task rather than an un-awaited member, and it contains every failure it can raise, because
    /// the caller is an event raised by the launch pipeline and there is nobody to observe what it returns. The
    /// pipeline's own event is typed the way the platform types an event, so it cannot be awaited without making
    /// the launch itself wait for a hold the person has to acknowledge — which is not what the hold means.
    /// </remarks>
    private static async Task HoldThenHandOverToSurfaceAsync(LaunchOutcome outcome)
    {
        StartupTrace.Stage("Launch", $"The launch raised its outcome ({outcome}) on thread {Environment.CurrentManagedThreadId}.");

        try
        {
            AppLog.Info("Launch", $"The launch ended at {outcome}.");

            if (PictureCopyHoldPolicy.HoldsFor(outcome, LaunchWindowIsStillTheSurface))
            {
                StartupTrace.Detail("Launch", "The picture-copy statement may hold this outcome, so the refresh result is being read.");

                var hold = GetService<IPictureCopyHold>();

                if (hold.HoldIfTheRefreshFailed(GetService<ILaunchActivityFeed>().Entries))
                {
                    AppLog.Info(
                        "Launch",
                        "The picture copies could not be refreshed, so the launch window is holding until that is read.");
                    StartupTrace.Detail("Launch", "The launch window is holding for the picture-copy statement to be acknowledged.");
                    await hold.WaitAsync().ConfigureAwait(false);
                    StartupTrace.Detail("Launch", "The picture-copy statement was acknowledged, so the hand-over continues.");
                }
            }
        }
        catch (Exception exception)
        {
            // The hold is a courtesy on top of a launch that has already ended, so failing to hold may delay the
            // surface by nothing at all and must certainly not prevent it.
            AppLog.Error("Launch", exception, "The picture-copy statement could not be held, so the launch surface is being shown.");
        }

        try
        {
            StartupTrace.Detail("Launch", "The surface for the outcome is being marshalled onto the interface thread.");
            RunOnUiThread(() => HandOverToSurface(outcome));
        }
        catch (Exception exception)
        {
            // Nothing is left to report to: the surface is the last thing that stands between the launch and a
            // window nobody can read, so a failure here is recorded rather than raised from a task nobody awaits.
            AppLog.Error("Launch", exception, "The launch surface could not be put on screen.");
        }
    }

    /// <summary>
    /// Builds and shows the surface an outcome means, and refuses to let a surface failure end the process.
    /// </summary>
    /// <param name="outcome">Where the launch ended.</param>
    /// <remarks>
    /// A window that cannot be built is a fault in this application, not a reason for it to vanish: the process
    /// going away without a word is the silent stop SC-001 forbids, and it takes the launch window with it, which
    /// is the surface a person would have read the feed on. So the failure is recorded with its exception and the
    /// launch surface is put back, leaving the person the lines the launch already wrote.
    /// </remarks>
    private static void HandOverToSurface(LaunchOutcome outcome)
    {
        try
        {
            StartupTrace.Detail("Launch", $"The surface for {outcome} is being built on thread {Environment.CurrentManagedThreadId}.");

            ShowLaunchSurface(outcome);
        }
        catch (Exception exception)
        {
            AppLog.Error("Launch", exception, $"The surface for {outcome} could not be shown, so the launch window is staying.");
            StartupTrace.Detail("Launch", $"The launch window is being put back after the {outcome} surface failed.");
            ShowLaunchWindow();
        }
    }

    /// <summary>
    /// Runs work on the interface thread, directly when the caller is already on it.
    /// </summary>
    /// <param name="work">The work that touches a window.</param>
    private static void RunOnUiThread(Action work)
    {
        var dispatcher = s_uiDispatcher;

        if (dispatcher is null || dispatcher.HasThreadAccess)
        {
            StartupTrace.Detail("Threading", $"Work ran on the interface thread already (thread {Environment.CurrentManagedThreadId}).");
            work();
            return;
        }

        StartupTrace.Detail("Threading", $"Work was marshalled from thread {Environment.CurrentManagedThreadId} onto the interface thread.");

        if (!dispatcher.TryEnqueue(() => work()))
        {
            StartupTrace.Gap("Threading", "The interface thread's queue would not take the work.");
        }
    }

    /// <summary>
    /// Stops the host so no background service outlives the last window.
    /// </summary>
    public static Task ShutdownHostAsync() =>
        (Current as App)?.ShutdownAsync() ?? Task.CompletedTask;

    private async Task ShutdownAsync()
    {
        AppLog.Info("Shutdown", "Shutdown started.");
        try
        {
            App.GetService<IAppNotificationService>().Unregister();
            AppLog.Info("Shutdown", "App notification service unregistered.");
        }
        catch (Exception ex)
        {
            AppLog.Error("Shutdown", ex, "Failed to unregister app notification service.");
        }

        try
        {
            await Host.StopAsync().ConfigureAwait(false);
            AppLog.Info("Shutdown", "Host stopped.");
        }
        catch (Exception ex)
        {
            AppLog.Error("Shutdown", ex, "Failed to stop host.");
        }
    }

    /// <summary>
    /// Records a fault that is about to end the process, and does not swallow it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The fault is not handled.</b> This handler records it and returns, so the process goes on to end exactly
    /// as it would have. Marking it handled would leave the person looking at a screen the application can no
    /// longer draw, which is worse than a stop that says what happened.
    /// </para>
    /// <para>
    /// <b>The record has to outlive the process, and the store log cannot.</b> Every line written to the store
    /// goes through a queue that another thread flushes, so a fault that ends the process takes the account of
    /// itself with it. On 2026-09-28 the application died as the main screens loaded (fault bucket
    /// 1839341221626038306, a stowed <c>InvalidOperationException</c> reported as 0x80131509) and the store held
    /// nothing but successful lines, which is what made the cause impossible to read. This is the record that
    /// survives the process, so the next one can be read.
    /// </para>
    /// </remarks>
    private void App_UnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        if (e.Exception is not null)
        {
            AppLog.Error("UnhandledException", e.Exception, $"Unhandled exception message: {e.Message}");
        }
        else
        {
            AppLog.Info("UnhandledException", $"Unhandled exception message: {e.Message}");
        }

        // The process ends when this handler returns, so there is no caller left to await the flush: it is blocked
        // on, for the two-second bound the flush itself carries, because the record of this death is the only
        // thing that survives it (FR-037).
        TryFlushLogStoreAsync().GetAwaiter().GetResult();
    }

    /// <summary>
    /// Waits, within a stated bound, for the lines already raised to reach the store.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Why this exists rather than a file.</b> A fault raised on a background thread ends the process through a
    /// route where the store queue would otherwise be dropped by the thread going away with it, so the account of
    /// that death has to reach the store before the process goes. An earlier version of this wrote the fault to a
    /// file under the application's own local folder instead, and that was wrong twice over: nothing may be kept on
    /// a computer (FR-025), and a fault recorded on a computer is exactly what SC-016 says must not happen. It was
    /// also written unredacted, so a message carrying a connection string or a statement's parameter value would
    /// have reached the machine's disk where the seam would have dropped it.
    /// </para>
    /// <para>
    /// <b>Best effort, off the caller's thread, and bounded.</b> The store write runs on the thread pool so it
    /// cannot deadlock on the interface thread's own context, and a cancellation source ends it after two seconds
    /// so a store that will not answer cannot hold the process open. The callers that are still running when it
    /// finishes await it; the two that are the process's last breath cannot, and say so where they block on it.
    /// A failure here is deliberately not reported: the fault it is recording has already been raised, and raising
    /// a second one would hide it (FR-037).
    /// </para>
    /// </remarks>
    private static async Task TryFlushLogStoreAsync()
    {
        try
        {
            if ((Current as App)?.Host.Services.GetService<ILogService>() is not { } log)
            {
                return;
            }

            using var bound = new CancellationTokenSource(TimeSpan.FromSeconds(2));

            await Task.Run(() => log.FlushAsync(bound.Token)).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Recording the fault is best effort. Nothing is reported here, and nothing is written to the machine.
        }
    }

    /// <summary>
    /// Records a fault raised on a thread that is not the interface thread, which is about to end the process.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>This is the route a launch dies on without a word.</b> Every fault raised on the interface thread reaches
    /// <see cref="App_UnhandledException"/>; a fault raised anywhere else — a hosted service, a task the launch
    /// does not await, a store callback — ends the process through this one instead, and the store queue is
    /// flushed by a thread that is going away with it. The record written here is the account of that death, so it
    /// is written, and the queue is flushed, before the process goes.
    /// </para>
    /// <para>
    /// The fault is not handled, and it cannot be: the process is already ending. Nothing is swallowed here either,
    /// so the runtime still reports what it reported before this handler existed.
    /// </para>
    /// </remarks>
    private static void CurrentDomain_UnhandledException(object sender, System.UnhandledExceptionEventArgs e)
    {
        AppLog.Error(
            "UnhandledException",
            e.ExceptionObject as Exception,
            $"A fault on a thread that is not the interface thread is ending the process. Terminating={e.IsTerminating}.");

        // Same reason as the handler above: the runtime is already on its way out, so the flush is the last thing
        // that can reach the store and it is blocked on rather than awaited (FR-037).
        TryFlushLogStoreAsync().GetAwaiter().GetResult();
    }

    /// <summary>
    /// Applies the plant-wide log-store level to the threshold the logging seam keeps entries at.
    /// </summary>
    /// <param name="services">The host's services.</param>
    /// <remarks>
    /// <para>
    /// <b>Best effort and never awaited.</b> The shipped default is already in force, so the worst a store that
    /// will not answer can cost is that this machine keeps the default until the next launch — which must never
    /// be paid for with a launch that waits on diagnostics.
    /// </para>
    /// <para>
    /// <b>Nothing about it is user-gated.</b> Every computer signs in as somebody, every computer records what
    /// happens on it, and where the level comes from is a plant-wide row rather than a person's role. A host with
    /// no configuration store registered simply keeps the configured default.
    /// </para>
    /// </remarks>
    private static void AdoptStoredLogStoreLevel(IServiceProvider services)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                if (services.GetService<ILogStoreLevelService>() is not { } levels)
                {
                    return;
                }

                var applied = await levels.ApplyStoredLevelAsync().ConfigureAwait(false);

                AppLog.Info("LogStore", $"The log store keeps entries at '{applied}' and above.");
                StartupTrace.Detail("LogStore", $"The plant-wide level is applied: entries at '{applied}' and above are kept.");
            }
            catch (Exception exception)
            {
                // The default is in force, so a stored level that could not be read is a diagnostic about the
                // diagnostics rather than a reason to do anything else about it.
                AppLog.Error("LogStore", exception, "The stored log-store level could not be applied, so the shipped default is in force.");
            }
        });
    }

    private static void CurrentDomain_FirstChanceException(object? sender, FirstChanceExceptionEventArgs e)
    {
#if DEBUG
        if (e.Exception is COMException comException)
        {
            var stack = comException.StackTrace ?? string.Empty;
            if (stack.Contains("MTM_Waitlist", StringComparison.OrdinalIgnoreCase))
            {
                AppLog.Error("FirstChance", comException, $"First-chance COMException in MTM_Waitlist stack. HResult=0x{comException.HResult:X8}.");
            }
        }

        if (e.Exception is NullReferenceException nullReferenceException)
        {
            var stack = nullReferenceException.StackTrace ?? string.Empty;
            if (stack.Contains("MTM_Waitlist", StringComparison.OrdinalIgnoreCase))
            {
                AppLog.Error("FirstChance", nullReferenceException, "First-chance NullReferenceException in MTM_Waitlist stack.");
            }
        }

        // An InvalidOperationException out of the dispatcher reaches the fault record as a stowed fault with no
        // account of itself, because a fault that ends the process takes the store log's unsent lines with it.
        // Recording it while it is still first-chance is what keeps the message and the stack readable afterwards.
        //
        // <b>The exception's own StackTrace is empty here, so the live stack is the one that names the throw
        // site.</b> The runtime raises this event as the exception leaves the throw, before the exception has
        // captured a stack trace, so <c>e.Exception.StackTrace</c> and <c>ToString()</c> carry the type and the
        // message and nothing else — which is why the crashes of 2026-09-28 and 2026-10-01 left no usable record
        // even though this hook was installed. <see cref="Environment.StackTrace"/> is read here instead: it is
        // the stack the throw is standing on, so the record names the method and the line that threw.
        if (e.Exception is InvalidOperationException invalidOperationException)
        {
            var liveStack = Environment.StackTrace;

            if (liveStack.Contains("MTM_Waitlist", StringComparison.OrdinalIgnoreCase)
                || (invalidOperationException.StackTrace ?? string.Empty).Contains("MTM_Waitlist", StringComparison.OrdinalIgnoreCase))
            {
                // The live stack travels in the message rather than in a file of its own: the seam truncates a
                // message that is too long and drops anything that must never be written, and the store is the
                // only place a record is kept (FR-021, FR-025). This is the hook's whole purpose — naming the
                // throw site — so it has to reach the store, not the machine's disk.
                AppLog.Error(
                    "FirstChance",
                    invalidOperationException,
                    $"First-chance InvalidOperationException in MTM_Waitlist stack.{Environment.NewLine}"
                    + $"--- the stack the throw was standing on ---{Environment.NewLine}{liveStack}");

                // Nothing here is ending the process, so the flush is started and left to finish on the pool
                // thread: this hook fires on the throw's own thread, which is often the interface thread, and
                // freezing that thread for two seconds on every first-chance exception is the wait FR-021 forbids.
                // The flush reports nothing, so there is no unobserved failure to carry.
                _ = TryFlushLogStoreAsync();
            }
        }

        if (e.Exception is FileNotFoundException fileNotFoundException)
        {
            var stack = fileNotFoundException.StackTrace ?? string.Empty;
            if (stack.Contains("MTM_Waitlist", StringComparison.OrdinalIgnoreCase)
                || stack.Contains("Tooltip", StringComparison.OrdinalIgnoreCase)
                || stack.Contains("ResourceLoader", StringComparison.OrdinalIgnoreCase)
                || stack.Contains("ResourceManager", StringComparison.OrdinalIgnoreCase))
            {
                var fileName = string.IsNullOrWhiteSpace(fileNotFoundException.FileName)
                    ? "<unknown>"
                    : fileNotFoundException.FileName;
                AppLog.Error(
                    "FirstChance",
                    fileNotFoundException,
                    $"First-chance FileNotFoundException. FileName='{fileName}'.");
            }
        }
#endif
    }

    protected async override void OnLaunched(LaunchActivatedEventArgs args)
    {
        StartupTrace.Stage("Launch", "The platform activated the application object.");

        AppLog.Info("Launch", "OnLaunched started.");
        base.OnLaunched(args);

        try
        {
            // Starts the generic background thread host runtime manager engine
            await Host.StartAsync();
            AppLog.Info("Launch", "Host started.");
            StartupTrace.Stage("Launch", "The host's background services are started, including the store log writer.");

            // A connection this computer was given once is applied here, before the launch reads anything: the
            // launch, the store seam and the Visual provider all read the process environment, so a profile kept on
            // an earlier run has to be in place before the sequence starts rather than when a step asks for it.
            GetService<IConnectionProfileStore>().ApplyStoredProfile();
            StartupTrace.Detail("Launch", "This computer's stored connection profile is applied to the process.");

            // The launch surface is shown before the sequence starts, so a person watches the launch rather than
            // waiting on a window that has not appeared yet (US1).
            ShowLaunchWindow();

            // The host owns one call and two events. Which surface the person is shown is the launch's decision,
            // handed back through ShellReady, and the reason an ending is stated through ProcessEnding before the
            // process goes (S4, FR-008). The host no longer hands windows to each other.
            var pipeline = App.GetService<ILaunchPipeline>();
            pipeline.ShellReady += OnLaunchShellReady;
            pipeline.ProcessEnding += OnLaunchProcessEnding;
            StartupTrace.Detail("Launch", $"The launch pipeline is resolved and both of its events are wired ({pipeline.GetType().Name}).");

            _ = pipeline.RunAsync(CancellationToken.None);
            AppLog.Info("Launch", "The launch was started.");
            StartupTrace.Stage("Launch", "The launch sequence is running; this method returns while it works.");
        }
        catch (Exception ex)
        {
            AppLog.Error("Launch", ex, "Unhandled exception during launch pipeline.");
            StartupTrace.Detail("Launch", "The launch could not be started at all, so the fault is being rethrown.");
            throw;
        }
    }
}
