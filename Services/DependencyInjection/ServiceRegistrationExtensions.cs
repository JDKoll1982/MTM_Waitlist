using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

using MTM_Waitlist.Services;
using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Module_Settings.ViewModels;
using MTM_Waitlist.Module_Settings.Views;
using MTM_Waitlist.Module_Setup.Contracts.Services;
using MTM_Waitlist.Module_Setup.Services;
using MTM_Waitlist.Module_Setup.ViewModels;
using MTM_Waitlist.Module_Setup.Views;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Waitlist.ViewModels;
using MTM_Waitlist.Module_Waitlist.Views;
using MTM_Waitlist.Module_Waitlist.Services;
using MTM_Waitlist.Module_Core.Views;
using MTM_Waitlist.ViewModels;
using MTM_Waitlist.Module_Shared.Helpers;
using MTM_Waitlist.Module_Shared.Services;
using MTM_Waitlist.Module_Shared.ViewModels;
using MTM_Waitlist.Module_Shared.Views;
using MTM_Waitlist.Mock.DependencyInjection;
using MTM_Waitlist.Notifications;

namespace MTM_Waitlist.Services.DependencyInjection;

public static partial class ServiceRegistrationExtensions
{
    /// <summary>
    /// The routes feature 006's story phases contribute. Each phase registers its own page in its own file and adds
    /// its route here, and the page service applies them as it builds its route table, so no phase edits the
    /// factory the others also edit.
    /// </summary>
    private static readonly List<Action<PageService>> s_pageRouteRegistrations = [];

    public static IServiceCollection AddAppServices(this IServiceCollection services, HostBuilderContext context)
    {
        // Services
        services.AddSingleton<IAppNotificationService, AppNotificationService>();
        services.AddSingleton<IAppWindowProvider, AppWindowProvider>();
        services.AddSingleton<IDeepLinkWindow, AppWindowDeepLinkWindow>();
        services.AddSingleton<RequestDeepLinkHandler>();
        services.AddSingleton<IShellContentProvider, ShellContentProvider>();
        services.AddSingleton<ISetupDialogService, SetupDialogService>();
        // The New Request dunnage step's substitute picker reuses the Setup dunnage image-search dialog, so the
        // bridge lives here where both sides are visible (FR-049).
        services.AddSingleton<MTM_Waitlist.Module_Settings.Services.IDunnageSubstitutePicker, DunnageSubstitutePicker>();
        services.AddSingleton<IWaitlistRequestActionPrompt, WaitlistRequestActionPrompt>();
        services.AddSingleton<IWorkCenterImageService, MTM_Waitlist.Module_Settings.Services.ImageLocationService>();
        // The folder dialog is a surface concern - it has to be owned by the window on screen - so its one
        // implementation lives here rather than in the startup module, which stays free of windows.
        services.AddSingleton<IFolderBrowserService, WindowsFolderBrowserService>();
        services.AddSingleton<IIgnoredLocationsService, MTM_Waitlist.Module_Core.Services.IgnoredLocationsService>();
        services.AddSingleton<IThemeSelectorService, ThemeSelectorService>();
        // The building list every chooser reads, and the one writer of a building. Registered before the
        // selection service so the selection service is built over the catalog rather than over its own defaults.
        services.AddSingleton<IBuildingCatalogService, MTM_Waitlist.Module_Core.Services.BuildingCatalogService>();
        services.AddSingleton<IBuildingSelectionService, BuildingSelectionService>();
        services.AddTransient<INavigationViewService, NavigationViewService>();
        services.AddSingleton<PageService>();
        services.AddSingleton<IPageService>(sp =>
        {
            var pageService = sp.GetRequiredService<PageService>();
            pageService.Configure<WaitlistViewViewModel, WaitlistViewPage>();
            pageService.Configure<WaitlistViewDetailViewModel, WaitlistViewDetailPage>();
            pageService.Configure<NewRequestWorkCenterViewModel, NewRequestWorkCenterPage>();
            pageService.Configure<NewRequestJobTypeViewModel, NewRequestJobTypePage>();
            pageService.Configure<NewRequestItemViewModel, NewRequestItemPage>();
            pageService.Configure<NewRequestDunnageViewModel, NewRequestDunnagePage>();
            pageService.Configure<NewRequestDieViewModel, NewRequestDiePage>();
            pageService.Configure<NewRequestComponentViewModel, NewRequestComponentPage>();
            pageService.Configure<NewRequestDetailsViewModel, NewRequestDetailsPage>();
            pageService.Configure<NewRequestHopperViewModel, NewRequestHopperPage>();
            pageService.Configure<NewRequestPartSearchViewModel, NewRequestPartSearchPage>();
            pageService.Configure<NewRequestCoilTurnViewModel, NewRequestCoilTurnPage>();
            pageService.Configure<NewRequestSkidCountViewModel, NewRequestSkidCountPage>();
            pageService.Configure<NewRequestSummaryViewModel, NewRequestSummaryPage>();
            pageService.Configure<NewRequestResultViewModel, NewRequestResultPage>();

            // The generic request flow's routes (016). Each step's view model name is the page key the flow's
            // navigator asks for, so a step with no route here fails at navigation rather than silently repeating
            // the previous screen.
            pageService.Configure<MTM_Waitlist.GenericRequest.ViewModels.GenericRequestCategoryViewModel, MTM_Waitlist.GenericRequest.Views.GenericRequestCategoryPage>();
            pageService.Configure<MTM_Waitlist.GenericRequest.ViewModels.GenericRequestItemViewModel, MTM_Waitlist.GenericRequest.Views.GenericRequestItemPage>();
            // The finished-product page is asked by the item step's one product card, so it is reached from that
            // step rather than by the flow's step order (its own route is what the navigator asks for).
            pageService.Configure<MTM_Waitlist.GenericRequest.ViewModels.GenericRequestPartViewModel, MTM_Waitlist.GenericRequest.Views.GenericRequestPartPage>();
            // The dunnage step's page is not in this list any more: it moved to the application project, and its
            // route is contributed by ServiceRegistrationExtensions.DunnageCataloguePage.cs (018, FR-001).
            pageService.Configure<MTM_Waitlist.GenericRequest.ViewModels.GenericRequestScrapTypeViewModel, MTM_Waitlist.GenericRequest.Views.GenericRequestScrapTypePage>();
            pageService.Configure<MTM_Waitlist.GenericRequest.ViewModels.GenericRequestDieViewModel, MTM_Waitlist.GenericRequest.Views.GenericRequestDiePage>();
            pageService.Configure<MTM_Waitlist.GenericRequest.ViewModels.GenericRequestDetailsViewModel, MTM_Waitlist.GenericRequest.Views.GenericRequestDetailsPage>();
            pageService.Configure<MTM_Waitlist.GenericRequest.ViewModels.GenericRequestSummaryViewModel, MTM_Waitlist.GenericRequest.Views.GenericRequestSummaryPage>();
            pageService.Configure<MTM_Waitlist.GenericRequest.ViewModels.GenericRequestResultViewModel, MTM_Waitlist.GenericRequest.Views.GenericRequestResultPage>();

            pageService.Configure<SettingsViewModel, SettingsPage>();
        pageService.Configure<GeneralSettingsRoute, GeneralSettingsPage>();
        pageService.Configure<OperationsSettingsRoute, OperationsSettingsPage>();
        pageService.Configure<PicturesSettingsRoute, PicturesSettingsPage>();
        pageService.Configure<DevicesSettingsRoute, DevicesSettingsPage>();
        pageService.Configure<DiagnosticsSettingsRoute, DiagnosticsSettingsPage>();
        pageService.Configure<AdministrationSettingsRoute, AdministrationSettingsPage>();
            pageService.Configure<SetupWorkCenterViewModel, SetupWorkCenterPage>();
            pageService.Configure<SetupWorkCenterHistoryViewModel, SetupWorkCenterHistoryPage>();
            pageService.Configure<SetupWorkOrderViewModel, SetupWorkOrderPage>();
            pageService.Configure<SetupPartSelectionViewModel, SetupPartSelectionPage>();
            pageService.Configure<SetupSequenceSelectionViewModel, SetupSequenceSelectionPage>();
            pageService.Configure<SetupDunnageTypeViewModel, SetupDunnageTypePage>();
            pageService.Configure<SetupReviewViewModel, SetupReviewPage>();
            pageService.Configure<SetupCompletionViewModel, SetupCompletionPage>();

            // Feature 006's story phases each own their own registration file, so the routes they add are
            // contributed there and applied here rather than being written into this factory by three phases.
            foreach (var configureRoutes in s_pageRouteRegistrations)
            {
                configureRoutes(pageService);
            }

            return pageService;
        });
        services.AddSingleton<IPageTransitionService, PageTransitionService>();
        services.AddSingleton<INavigationService, NavigationService>();

        // Core services. The app's own store, the floor/WIP store, and the receiving store are always read
        // and written live: no sample/demo catalog and no mock short-circuit is registered (FR-001, FR-014).
        services.AddSingleton<MTM_Waitlist.Module_Core.Services.InforVisualSqlQueryService>();

        // Internal-store availability (FR-021): the seam records the outcome of every bounded-retry read here,
        // and a screen reads it to show its own Unavailable state with a manual retry.
        services.AddSingleton<MTM_Waitlist.Module_Core.Contracts.Services.IStoreAvailabilityTracker,
            MTM_Waitlist.Module_Core.Services.StoreAvailabilityTracker>();
        services.AddSingleton(MTM_Waitlist.Module_Core.Services.InternalStoreRetryPolicy.Default);
        services.AddSingleton<MySqlHelperServer>();
        services.AddSingleton<MTM_Waitlist.Module_Core.Contracts.Services.IMySqlHelperServer>(
            sp => sp.GetRequiredService<MySqlHelperServer>());

        // The one reviewed route that runs a checked-in WIP queue script. It is a separate contract on purpose:
        // the data seam above runs stored procedures only, so no service can reach statement text through it.
        services.AddSingleton<MTM_Waitlist.Module_Core.Contracts.Services.IReviewedQueueScriptReader>(
            sp => sp.GetRequiredService<MySqlHelperServer>());

        // The account records, read by the employee identifier the signed-in session carries. The request flow
        // attributes a request from this lookup rather than from a name or a literal (FR-046).
        services.AddSingleton<
            MTM_Waitlist.Module_Core.Contracts.Services.IEmployeeDirectoryService,
            MTM_Waitlist.Module_Waitlist.Services.EmployeeDirectoryService>();

        // Infor Visual read fallback: the reachability detector and every read shape's fallback, so each Visual
        // read is attempted live and transparently falls back to the mtm_mock mirror only when the source is
        // unreachable (FR-002, FR-004). The generic work centre request's five shapes (7, 9, 10, 11 and 12) are
        // among them, which is what lets that whole workflow run with the plant system down.
        services.AddVisualReadFallback();

        // The bridge between the startup module's plant-system employee read and the sixth read shape (feature
        // 011). The startup module declares the abstraction; this root, where both libraries are visible, is the
        // only place that can join them without giving the module a reference to the mock library.
        services.AddSingleton<MTM_Waitlist.Module_Startup.Services.IPlantEmployeeReader, PlantEmployeeReader>();

        services.AddSingleton<MTM_Waitlist.Module_Core.Services.WipFloorInventoryService>();
        services.AddSingleton<MTM_Waitlist.Module_Settings.Services.RequestDispositionResolver>();
        services.AddSingleton<MTM_Waitlist.Module_Settings.Services.IRequestItemCatalogService, MTM_Waitlist.Module_Settings.Services.RequestItemCatalogService>();
        services.AddSingleton<MTM_Waitlist.Module_Settings.Services.INewRequestPickerService, MTM_Waitlist.Module_Settings.Services.NewRequestPickerService>();
        services.AddSingleton<MTM_Waitlist.Module_Settings.Services.IRequestItemConfigurationService, MTM_Waitlist.Module_Settings.Services.RequestItemConfigurationService>();

        // The plant's part-classification codes, converted to words and part kinds. One instance, one read per
        // session: every screen that asks "what kind of part is this?" reads the same answer.
        services.AddSingleton<MTM_Waitlist.Module_Settings.Services.IPartClassificationProvider, MTM_Waitlist.Module_Settings.Services.PartClassificationProvider>();
        services.AddSingleton<MTM_Waitlist.Module_Settings.Services.RequestItemLine2Resolver>();
        services.AddSingleton<MTM_Waitlist.Module_Settings.Services.IRequestItemObservedTimeService, MTM_Waitlist.Module_Settings.Services.RequestItemObservedTimeService>();

        // The availability snapshot's mapping is owned here, because the composition root is the only place
        // that sees both the Setup resolver and the Settings snapshot. It is *invoked* when the Item step is
        // entered, never at registration time (contract §3).
        services.AddSingleton<MTM_Waitlist.Module_Settings.Services.IRequestJobPartAvailabilityProvider, RequestJobAvailabilityProvider>();
        services.AddSingleton<MTM_Waitlist.Module_Settings.Services.IDefectTypeCatalogService, MTM_Waitlist.Module_Settings.Services.DefectTypeCatalogService>();
        services.AddSingleton<IExternalConnectionInfoProvider, ExternalConnectionInfoProvider>();
        services.AddSingleton<IConnectionHealthService, MTM_Waitlist.Module_Core.Services.ConnectionHealthService>();
        services.AddSingleton<INewRequestAlertService, MTM_Waitlist.Module_Core.Services.NewRequestAlertService>();
        services.AddSingleton<INewRequestAlertNotifier, MTM_Waitlist.Module_Core.Services.NewRequestAlertNotifier>();
        services.AddSingleton<IUrgencySettingsService, MTM_Waitlist.Module_Core.Services.UrgencySettingsService>();
        services.AddSingleton<IUrgencyDeadlineService, MTM_Waitlist.Module_Core.Services.UrgencyDeadlineService>();

        // The list's order is the viewer's own preference, held against them in the store so it follows them to
        // another computer rather than staying on the machine it was set on (FR-023, SC-008).
        services.AddSingleton<IWaitlistSortPreferenceService, MTM_Waitlist.Module_Core.Services.WaitlistSortPreferenceService>();
        services.AddSingleton<IReportPrintService, ReportPrintService>();
        services.AddSingleton<MTM_Waitlist.Module_Core.Services.AigaLabelPrintService>();
        services.AddSingleton<MTM_Waitlist.Module_Core.Contracts.Services.IAigaLabelService, AigaLabelService>();

        // Views and view models
        services.AddTransient<SettingsViewModel>();
        services.AddTransient<UrgencyAllotmentEditorViewModel>();
        services.AddTransient<SettingsPage>();
        // The six settings screens are routes too, and the navigation service builds a page in the container
        // rather than letting the frame activate it, so each one has to be resolvable here (MOD-002, FR-029).
        services.AddTransient<GeneralSettingsPage>();
        services.AddTransient<OperationsSettingsPage>();
        services.AddTransient<PicturesSettingsPage>();
        services.AddTransient<DevicesSettingsPage>();
        services.AddTransient<DiagnosticsSettingsPage>();
        services.AddTransient<AdministrationSettingsPage>();
        services.AddTransient<SetupWorkOrderViewModel>();
        services.AddTransient<SetupWorkCenterViewModel>();
        services.AddTransient<SetupWorkCenterHistoryViewModel>();
        services.AddTransient<SetupPartSelectionViewModel>();
        services.AddTransient<SetupSequenceSelectionViewModel>();
        services.AddTransient<SetupDunnageTypeViewModel>();
        services.AddTransient<SetupReviewViewModel>();
        services.AddTransient<SetupCompletionViewModel>();
        services.AddTransient<SetupDunnageImageSearchDialogViewModel>();
        services.AddTransient<SetupDunnageImageSearchDialog>();
        services.AddTransient<SetupWorkOrderSearchDialogViewModel>();
        services.AddTransient<SetupWorkOrderSearchDialog>();
        services.AddTransient<SetupWorkOrderNotesDialogViewModel>();
        services.AddTransient<SetupWorkOrderNotesDialog>();
        services.AddTransient<SetupScrapCheckDialogViewModel>();
        services.AddTransient<SetupScrapCheckDialog>();
        services.AddTransient<SetupWorkOrderNoteViewerDialogViewModel>();
        services.AddTransient<SetupWorkOrderNoteViewerDialog>();
        services.AddTransient<SetupWorkOrderPage>();
        services.AddTransient<SetupWorkCenterPage>();
        services.AddTransient<SetupWorkCenterHistoryPage>();
        services.AddTransient<SetupPartSelectionPage>();
        services.AddTransient<SetupSequenceSelectionPage>();
        services.AddTransient<SetupDunnageTypePage>();
        services.AddTransient<SetupReviewPage>();
        services.AddTransient<SetupCompletionPage>();
        services.AddTransient<WaitlistViewDetailViewModel>(provider => new WaitlistViewDetailViewModel(
            navigationService: provider.GetRequiredService<INavigationService>(),
            buildingSelectionService: provider.GetRequiredService<IBuildingSelectionService>(),
            imageLocationService: provider.GetRequiredService<MTM_Waitlist.Module_Settings.Services.IImageLocationService>(),
            requestService: provider.GetRequiredService<MTM_Waitlist.Module_Waitlist.Services.IWaitlistRequestService>(),
            inventoryService: provider.GetRequiredService<MTM_Waitlist.Module_Waitlist.Services.IWaitlistInventoryService>(),
            personIdentity: provider.GetRequiredService<MTM_Waitlist.Module_Core.Contracts.Services.IPersonIdentity>(),
            dispatcherQueue: DispatcherQueue.GetForCurrentThread(),
            messageSeenStore: provider.GetRequiredService<MTM_Waitlist.Module_Waitlist.Services.IWaitlistMessageSeenStore>(),
            itemConfigurationService: provider.GetRequiredService<MTM_Waitlist.Module_Settings.Services.IRequestItemConfigurationService>(),
            jobAvailabilityProvider: provider.GetRequiredService<MTM_Waitlist.Module_Settings.Services.IRequestJobPartAvailabilityProvider>(),
            partPictureResolver: provider.GetRequiredService<MTM_Waitlist.Module_Core.Contracts.Services.IPartPictureResolver>()));
        services.AddTransient<WaitlistViewDetailPage>();
        services.AddTransient<MTM_Waitlist.Module_Waitlist.ViewModels.PartStockDialogViewModel>();
        services.AddTransient<NewRequestWorkCenterViewModel>();
        services.AddTransient<NewRequestWorkCenterPage>();
        services.AddTransient<NewRequestJobTypeViewModel>();
        services.AddTransient<NewRequestJobTypePage>();
        services.AddTransient<NewRequestItemViewModel>();
        services.AddTransient<NewRequestItemPage>();
        services.AddTransient<NewRequestDunnageViewModel>();
        services.AddTransient<NewRequestDunnagePage>();
        services.AddTransient<NewRequestDieViewModel>();
        services.AddTransient<NewRequestDiePage>();
        services.AddTransient<NewRequestComponentViewModel>();
        services.AddTransient<NewRequestComponentPage>();
        services.AddTransient<NewRequestDetailsViewModel>();
        services.AddTransient<NewRequestDetailsPage>();
        services.AddTransient<NewRequestHopperViewModel>();
        services.AddTransient<NewRequestHopperPage>();
        services.AddTransient<NewRequestPartSearchViewModel>();
        services.AddTransient<NewRequestPartSearchPage>();
        services.AddTransient<NewRequestCoilTurnViewModel>();
        services.AddTransient<NewRequestCoilTurnPage>();
        services.AddTransient<NewRequestSkidCountViewModel>();
        services.AddTransient<NewRequestSkidCountPage>();
        services.AddTransient<NewRequestSummaryViewModel>();
        services.AddTransient<NewRequestSummaryPage>();
        services.AddTransient<NewRequestResultViewModel>();
        services.AddTransient<NewRequestResultPage>();

        // The generic request flow (016). The navigator is a singleton because it carries the one draft every step
        // shares; the step view models are transient because each screen asks for its own. The answer seam is a
        // singleton because it holds no state and every step talks to the same one.
        services.AddSingleton<MTM_Waitlist.Services.GenericRequestNavigator>();
        services.AddSingleton<MTM_Waitlist.GenericRequest.Contracts.IGenericRequestNavigator>(
            provider => provider.GetRequiredService<MTM_Waitlist.Services.GenericRequestNavigator>());
        services.AddSingleton<MTM_Waitlist.Module_Waitlist.Services.IGenericRequestLauncher>(
            provider => provider.GetRequiredService<MTM_Waitlist.Services.GenericRequestNavigator>());
        services.AddSingleton<MTM_Waitlist.GenericRequest.Contracts.IGenericRequestStepData, MTM_Waitlist.GenericRequest.Services.GenericRequestLiveStepData>();

        // The part answer's own seam (017). The part step asks it directly, and the wide seam above forwards its
        // sequence read to the same instance, so both routes reach one live implementation. Its four Infor Visual
        // reads are read shapes 9, 10, 11 and 7, so each one falls back to the mtm_mock mirror when the plant
        // system cannot be reached.
        services.AddSingleton<MTM_Waitlist.GenericRequest.Contracts.IGenericRequestPartData, MTM_Waitlist.GenericRequest.Data.Services.GenericRequestPartData>();

        // The die answer's own seam (020). The die step asks the wide seam above, which forwards to this instance,
        // so one die search answers every route. It travels read shape 12 for the same reason.
        services.AddSingleton<MTM_Waitlist.GenericRequest.Contracts.IGenericRequestDieData, MTM_Waitlist.GenericRequest.Data.Services.GenericRequestDieData>();

        // The job-fill offer's own seam (021). It is implemented at the composition root because it wraps the Setup
        // module's active-job read, and no library in this solution may reference that module (research R4).
        services.AddSingleton<MTM_Waitlist.GenericRequest.Contracts.IGenericRequestJobFillData, GenericRequestJobFillSource>();

        services.AddTransient<MTM_Waitlist.GenericRequest.ViewModels.GenericRequestCategoryViewModel>();
        services.AddTransient<MTM_Waitlist.GenericRequest.Views.GenericRequestCategoryPage>();
        services.AddTransient<MTM_Waitlist.GenericRequest.ViewModels.GenericRequestItemViewModel>();
        services.AddTransient<MTM_Waitlist.GenericRequest.Views.GenericRequestItemPage>();
        services.AddTransient<MTM_Waitlist.GenericRequest.ViewModels.GenericRequestPartViewModel>();
        services.AddTransient<MTM_Waitlist.GenericRequest.Views.GenericRequestPartPage>();
        services.AddTransient<MTM_Waitlist.GenericRequest.ViewModels.GenericRequestDunnageViewModel>();
        services.AddTransient<MTM_Waitlist.GenericRequest.ViewModels.GenericRequestScrapTypeViewModel>();
        services.AddTransient<MTM_Waitlist.GenericRequest.Views.GenericRequestScrapTypePage>();
        services.AddTransient<MTM_Waitlist.GenericRequest.ViewModels.GenericRequestDieViewModel>();
        services.AddTransient<MTM_Waitlist.GenericRequest.Views.GenericRequestDiePage>();
        services.AddTransient<MTM_Waitlist.GenericRequest.ViewModels.GenericRequestDetailsViewModel>();
        services.AddTransient<MTM_Waitlist.GenericRequest.Views.GenericRequestDetailsPage>();
        services.AddTransient<MTM_Waitlist.GenericRequest.ViewModels.GenericRequestSummaryViewModel>();
        services.AddTransient<MTM_Waitlist.GenericRequest.Views.GenericRequestSummaryPage>();
        services.AddTransient<MTM_Waitlist.GenericRequest.ViewModels.GenericRequestResultViewModel>();
        services.AddTransient<MTM_Waitlist.GenericRequest.Views.GenericRequestResultPage>();
        services.AddTransient<ControlInspectorDetailViewModel>();

        // The inspector's window is opened by the service that watches for the shortcut, through a seam, because
        // that service is in a library that may not reference a window. It is a singleton so one window is reused
        // while it stays open rather than a new one per press.
        services.AddSingleton<IControlInspectorDetailPresenter, ControlInspectorDetailPresenter>();
        // Named arguments on purpose: every constructor parameter is supplied explicitly. A positional call
        // would silently leave the optional ones null, and a null prompt seam means the handler gets no
        // confirmation and no lost-claim warning at all — a control the user is shown whose wiring is absent.
        services.AddTransient<WaitlistViewViewModel>(provider => new WaitlistViewViewModel(
            navigationService: provider.GetRequiredService<INavigationService>(),
            buildingSelectionService: provider.GetRequiredService<IBuildingSelectionService>(),
            waitlistRequestService: provider.GetRequiredService<MTM_Waitlist.Module_Waitlist.Services.IWaitlistRequestService>(),
            imageLocationService: provider.GetRequiredService<MTM_Waitlist.Module_Settings.Services.IImageLocationService>(),
            dispatcherQueue: DispatcherQueue.GetForCurrentThread(),
            personIdentity: provider.GetRequiredService<MTM_Waitlist.Module_Core.Contracts.Services.IPersonIdentity>(),
            storeAvailabilityTracker: provider.GetRequiredService<IStoreAvailabilityTracker>(),
            actionPrompt: provider.GetRequiredService<MTM_Waitlist.Module_Waitlist.Services.IWaitlistRequestActionPrompt>(),
            urgencyDeadlineService: provider.GetRequiredService<IUrgencyDeadlineService>(),
            messageSeenStore: provider.GetRequiredService<MTM_Waitlist.Module_Waitlist.Services.IWaitlistMessageSeenStore>(),
            sortPreferenceService: provider.GetRequiredService<IWaitlistSortPreferenceService>(),
            jobAvailabilityProvider: provider.GetRequiredService<MTM_Waitlist.Module_Settings.Services.IRequestJobPartAvailabilityProvider>(),
            permissionService: provider.GetRequiredService<IPermissionService>(),
            partPictureResolver: provider.GetRequiredService<MTM_Waitlist.Module_Core.Contracts.Services.IPartPictureResolver>(),
            // The Item's declaration is where the card's cells come from, so a null seam here would leave every
            // card drawing no detail cell at all while the screen still looked wired (FR-025).
            itemConfigurationService: provider.GetRequiredService<MTM_Waitlist.Module_Settings.Services.IRequestItemConfigurationService>(),
            // A null notice seam would leave the strip permanently empty, so the change notice the handler is
            // owed would never be drawn while the screen still looked wired (FR-033).
            luggerChangeNoticeService: provider.GetRequiredService<MTM_Waitlist.Module_Waitlist.Services.ILuggerChangeNoticeService>(),
            // A null seam here leaves the Local Work Centers filter matching nothing at all, so the header
            // switch would look wired and always empty the list.
            workCenterCatalogService: provider.GetRequiredService<MTM_Waitlist.Module_Shared.Services.IWorkCenterCatalogService>(),
            // A generic scrap request has no job, so this is the only place its card can learn which lugger its
            // stated scrap type dumps into. A null seam here would leave that card naming the type and no lugger
            // (FR-006).
            luggerArrangementService: provider.GetRequiredService<MTM_Waitlist.Module_Core.Contracts.Services.ILuggerArrangementService>()));
        services.AddTransient<WaitlistViewPage>();
        services.AddTransient<ShellPage>();
        services.AddTransient<ShellViewModel>();

        // User management and permissions (feature 006). One declaration of every permission, the user-management
        // rules, and the store seam beneath them, all in MTM_Waitlist.Core so the sign-in path, the settings
        // library, the setup library and the separate service host read one implementation rather than a copy.
        services.AddSingleton<IPermissionService, PermissionService>();
        services.AddSingleton<IRoleCatalogService, RoleCatalogService>();
        services.AddSingleton<IUserManagementRepository, UserManagementRepository>();
        services.AddSingleton<IUserManagementService, UserManagementService>();
        services.AddSingleton<IPermissionAdministrationService, PermissionAdministrationService>();
        // Feature 006's pages, one registration file per story phase so three phases never contend on this one.
        // Each declaration below is implemented by its own file; a phase that has not landed yet contributes
        // nothing, and the page is simply not reachable until it does.
        RegisterUserManagementPages(services);
        RegisterUserAccountPages(services);
        RegisterPermissionsPages(services);
        RegisterPartPictureServices(services);
        RegisterPartPictureScreen(services);
        RegisterPartPictureCache(services);

        // The scrap-lugger arrangement (feature 013): the service now, and the Settings page when its story phase
        // lands. The two declarations are separate so the page's file can be added without a second edit here.
        RegisterLuggerArrangementServices(services);
        RegisterLuggerArrangementPage(services);

        // The dunnage catalogue (feature 018): the one read both surfaces share, and the page route its story
        // phase contributes. The two declarations are separate so the page's file can be added without a second
        // edit here.
        RegisterDunnageCatalogue(services);
        RegisterDunnageCataloguePage(services);

        // Configuration
        services.Configure<WaitlistDatabaseOptions>(context.Configuration.GetSection(nameof(WaitlistDatabaseOptions)));
        services.Configure<ReceivingDatabaseOptions>(context.Configuration.GetSection(nameof(ReceivingDatabaseOptions)));

        // The file-based logging path's registration is gone: the seam and the store-backed ILogger provider are
        // registered by the logging module (AddLoggingModuleServices), and nothing writes a local log file any
        // more (FR-025). The retired options' binding went with it, so nothing reads a file destination.

        // Dunnage images (Setup) resolve against the shared Dunnage image root (the same
        // root the MTM Receiving Application writes via "Dunnage.Application.DefaultImageLocation"). The root is
        // this machine's own configuration and is adopted at launch, below, rather than from appsettings: the
        // folders a machine reads now live in its configuration rows (T155, FR-025).

        // The local picture cache, mirroring both trees the application reads. The waitlist root is a setting, so
        // the factory resolves it when a run starts rather than when the container is built; the Dunnage cache
        // folder is the shipped default, which is the receiving application's own root.
        services.AddSingleton<MTM_Waitlist.Module_Shared.Services.IImageCacheSyncService>(provider =>
            new MTM_Waitlist.Module_Shared.Services.ImageCacheSyncService(async cancellationToken =>
            {
                var storageConfiguration = provider
                    .GetRequiredService<MTM_Waitlist.Module_Settings.Services.IImageStorageConfigurationResolver>();

                // One resolution, not a dozen, because this delegate is the first thing a launch asks and each of
                // these settings is a separate round-trip to the store — which the picture step was paying, one
                // sequential read after another, before it had compared a single picture. The resolver caches each
                // key it has read, so asking it once for the whole set is the whole of the store's cost here.
                var storage = await storageConfiguration
                    .GetEffectiveConfigurationAsync()
                    .ConfigureAwait(false);

                // The dunnage root is a plant-wide setting like the picture folder, adopted before anything
                // resolves a dunnage path, so the folder the copy is written into and the folder the screens look
                // in are the same one (FR-040).
                DunnageImagePathResolver.ConfigureRootFolder(
                    await storageConfiguration.GetDunnageRootPathAsync().ConfigureAwait(false));

                // Adopted before anything reads a cached path, so the folder the copy is written into and the
                // folder the screens look in are the same one.
                MTM_Waitlist.Module_Shared.Helpers.ImageCachePaths.SetCacheRoot(storage.CacheFolderPath);

                // Adopted here, beside the other plant-wide picture settings, so the artwork a surface draws for
                // "no picture" is the plant's own from the first card of the run rather than from the first visit
                // to the settings screen (FR-040).
                MTM_Waitlist.Module_Shared.Helpers.ImagePicturePolicy.SetNoImageOverride(storage.NoImagePath);

                if (storage.CacheEnabled is false)
                {
                    // No sources means nothing is copied and nothing is removed: a machine with caching switched
                    // off keeps whatever it already had and reads every picture from the share.
                    return Array.Empty<MTM_Waitlist.Module_Shared.Services.ImageCacheSource>();
                }

                var sources = new List<MTM_Waitlist.Module_Shared.Services.ImageCacheSource>
                {
                    new(
                        "dunnage pictures",
                        DunnageImagePathResolver.RootFolder,
                        MTM_Waitlist.Module_Shared.Helpers.ImageCachePaths.ResolveDunnageCacheFolder()),
                };

                // The image location service is initialized here rather than assumed. This delegate is the first
                // thing to ask it for a path, and it runs inside startup, before any screen has initialized it:
                // asking first threw, the synchroniser swallowed the throw as "nothing to do", and the cache was
                // never built in the one run that is meant to build it — while the Settings screen went on saying
                // that pictures are copied onto this computer when the application starts.
                var imageLocationService = provider
                    .GetRequiredService<MTM_Waitlist.Module_Settings.Services.IImageLocationService>();

                if (await imageLocationService.EnsureInitializedAsync().ConfigureAwait(false))
                {
                    sources.Insert(
                        0,
                        new MTM_Waitlist.Module_Shared.Services.ImageCacheSource(
                            "waitlist pictures",
                            storage.SharedFolderPath,
                            Path.Combine(
                                MTM_Waitlist.Module_Shared.Helpers.ImageCachePaths.LocalCacheRoot,
                                MTM_Waitlist.Module_Shared.Helpers.ImageCachePaths.WaitlistFolderName),

                            // The two part collections are left to the part cache store: a part's picture is
                            // copied when that part is first drawn, not mirrored in one pass at startup (FR-030).
                            MTM_Waitlist.Module_Shared.Helpers.PartPictureLayout.PartCollectionFolders,

                            // The same walk cleans up the pictures a replace has archived, once their retention
                            // period has passed: the period is the store's setting, read with the rest of them.
                            storage.ArchiveKeepDays));
                }
                else
                {
                    // One source skipped and one kept, rather than both lost: the Dunnage tree is still mirrored
                    // from its own setting, and the waitlist pictures are read from the share for this run. The
                    // service has already logged why it could not initialize.
                    AppLog.Info(
                        "ImageCache",
                        "The waitlist picture source is skipped for this run because the image locations could not be initialized; those pictures are read from the share.");
                }

                return sources;
            }));

        services.AddModuleServices(context.Configuration);

        return services;
    }

    /// <summary>
    /// Registers the user-list page and its view model, in the story phase that builds them.
    /// </summary>
    static partial void RegisterUserManagementPages(IServiceCollection services);

    /// <summary>
    /// Registers the create page, the person's page and the one-time PIN window, in the story phase that builds
    /// them.
    /// </summary>
    static partial void RegisterUserAccountPages(IServiceCollection services);

    /// <summary>
    /// Registers the permissions page and the who-holds-this view, in the story phase that builds them.
    /// </summary>
    static partial void RegisterPermissionsPages(IServiceCollection services);

    /// <summary>
    /// Feature 008's own services: the part-picture reader, and later the part-picture screen and the local copy
    /// store. Each is implemented in its own file beside this one, so no phase edits the factory the others edit.
    /// </summary>
    static partial void RegisterPartPictureServices(IServiceCollection services);

    /// <summary>
    /// Feature 008's part-picture screen: the write path, the coverage read, the view model and the page route.
    /// </summary>
    static partial void RegisterPartPictureScreen(IServiceCollection services);

    /// <summary>
    /// Feature 008's local copy store: this computer's copy of one part's picture, made the first time that part is
    /// drawn rather than in one pass at startup.
    /// </summary>
    static partial void RegisterPartPictureCache(IServiceCollection services);

    /// <summary>
    /// The scrap-lugger arrangement's service, in its own file beside this one so no later phase edits the
    /// service list.
    /// </summary>
    static partial void RegisterLuggerArrangementServices(IServiceCollection services);

    /// <summary>
    /// The lugger arrangement's Settings page and its route, contributed by the story phase that builds them.
    /// </summary>
    static partial void RegisterLuggerArrangementPage(IServiceCollection services);

    /// <summary>
    /// Feature 018's dunnage catalogue: the one read both surfaces draw, and the view model in front of it.
    /// </summary>
    static partial void RegisterDunnageCatalogue(IServiceCollection services);

    /// <summary>
    /// Feature 018's dunnage page and its route, contributed by the story phase that builds the page.
    /// </summary>
    static partial void RegisterDunnageCataloguePage(IServiceCollection services);
}
