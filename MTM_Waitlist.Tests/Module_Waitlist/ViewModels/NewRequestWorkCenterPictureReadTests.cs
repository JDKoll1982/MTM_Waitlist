using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Shared.Models;
using MTM_Waitlist.Module_Shared.Services;
using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Module_Settings.Services;
using MTM_Waitlist.Module_Waitlist.Models;
using MTM_Waitlist.Module_Waitlist.Services;
using MTM_Waitlist.Module_Waitlist.ViewModels;
using MTM_Waitlist.Tests.Fixtures;
using MTM_Waitlist.Tests.Module_Settings;

namespace MTM_Waitlist.Tests.Module_Waitlist.ViewModels;

/// <summary>
/// The work-center step's picture read (026 PERF-001, FR-007 and FR-008), asserted through the view model the page
/// drives rather than against the service in isolation.
/// </summary>
/// <remarks>
/// <para>
/// <b>What is counted is what the requirement counts.</b> FR-007 says one batched picture read per page load, so
/// the double below records every read the picture store is asked for — the single-row read and the whole-scope
/// read alike — and the test asserts the total for a page holding five configured work centers. A page that still
/// read one work center at a time would record five.
/// </para>
/// <para>
/// <b>The real services are in the middle.</b> The view model here is the real
/// <see cref="NewRequestWorkCenterViewModel"/> over the real <see cref="NewRequestFlowService"/> and the real
/// <see cref="ImageLocationService"/>; only the store and the filesystem are doubled. Asserting against a fake
/// flow service would prove nothing about the batched read, because the batching lives below it.
/// </para>
/// </remarks>
[TestClass]
public sealed class NewRequestWorkCenterPictureReadTests
{
    /// <summary>
    /// The placeholder a work center draws when nothing is configured for it. Read from the source of truth rather
    /// than copied, so the test cannot pass against a stale literal.
    /// </summary>
    private static string DefaultPicture => ImageLocationDefaults.WorkCenterDefaultPath;

    private string _workingDirectory = string.Empty;
    private CountingImageOverrideReadService _overrides = null!;
    private FakeMySqlHelperServer _mysql = null!;
    private ImageLocationService _imageLocationService = null!;
    private FakeWorkCenterCatalogService _catalog = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        _workingDirectory = Path.Combine(Path.GetTempPath(), "mtm-work-center-picture-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_workingDirectory);

        _overrides = new CountingImageOverrideReadService();
        _mysql = new FakeMySqlHelperServer();
        _catalog = new FakeWorkCenterCatalogService { Catalog = BuildCatalog(s_fiveWorkCenters) };

        _imageLocationService = new ImageLocationService(
            NullLogger<ImageLocationService>.Instance,
            _overrides,
            new FakeImageStorageConfigurationResolver { SharedFolderPath = _workingDirectory },
            _catalog,
            _mysql);
    }

    [TestCleanup]
    public void TestCleanup()
    {
        _imageLocationService?.Dispose();

        if (Directory.Exists(_workingDirectory))
        {
            Directory.Delete(_workingDirectory, recursive: true);
        }
    }

    [TestMethod]
    public async Task ViewModel_NewRequestWorkCenterPictureReadTests_OnePageLoad_IssuesOnePictureLookupForFiveWorkCenters()
    {
        foreach (var name in s_fiveWorkCenters)
        {
            _overrides.AddOverride("work_center", IdOf(name), CreatePicture($"{name}.png"));
        }

        var viewModel = CreateViewModel();

        await viewModel.OnNavigatedToAsync(new NewRequestFlowState());

        Assert.AreEqual(5, viewModel.HotWorkCenters.Count, "The page must still draw all five work centers.");
        Assert.AreEqual(
            1,
            _overrides.PictureLookupCount,
            "One page load reads the picture store once, whatever the number of work centers on it (FR-007).");
    }

    [TestMethod]
    public async Task ViewModel_NewRequestWorkCenterPictureReadTests_AWorkCenterWithNoConfiguredPicture_DrawsTheDefault()
    {
        _overrides.AddOverride("work_center", IdOf(s_fiveWorkCenters[0]), CreatePicture("configured.png"));

        var viewModel = CreateViewModel();

        await viewModel.OnNavigatedToAsync(new NewRequestFlowState());

        var configured = viewModel.HotWorkCenters.Single(item => item.WorkCenterName == s_fiveWorkCenters[0]);
        StringAssert.Contains(configured.ResolvedImagePath, "configured.png", "A configured picture is the one drawn.");

        foreach (var unconfigured in s_fiveWorkCenters.Skip(1))
        {
            var item = viewModel.HotWorkCenters.Single(candidate => candidate.WorkCenterName == unconfigured);
            Assert.AreEqual(
                DefaultPicture,
                item.ResolvedImagePath,
                $"{unconfigured} has no configured picture, so it draws the default (FR-008).");
        }
    }

    [TestMethod]
    public async Task ViewModel_NewRequestWorkCenterPictureReadTests_AFailedLookup_DrawsTheDefaultForEveryWorkCenter()
    {
        foreach (var name in s_fiveWorkCenters)
        {
            _overrides.AddOverride("work_center", IdOf(name), CreatePicture($"{name}.png"));
        }

        _overrides.FailScopeReads = new InvalidOperationException("The picture store could not be read.");

        var viewModel = CreateViewModel();

        await viewModel.OnNavigatedToAsync(new NewRequestFlowState());

        Assert.AreEqual(5, viewModel.HotWorkCenters.Count, "A failed picture read must not empty the page.");
        foreach (var item in viewModel.HotWorkCenters)
        {
            Assert.AreEqual(
                DefaultPicture,
                item.ResolvedImagePath,
                "A read that failed proves nothing about any work center, so every one of them draws the default (FR-008).");
        }
    }

    // ── Fixtures ────────────────────────────────────────────────────────────────────────────────────────────

    private static readonly string[] s_fiveWorkCenters = ["Press 1", "Press 2", "Press 3", "Press 4", "Press 5"];

    /// <summary>The identifier the store keys a work center by, derived from its position so it is stable.</summary>
    private static string IdOf(string workCenterName) =>
        (Array.IndexOf(s_fiveWorkCenters, workCenterName) + 1).ToString();

    private string CreatePicture(string name)
    {
        var path = Path.Combine(_workingDirectory, name);
        File.WriteAllText(path, "image");
        return path;
    }

    private static WorkCenterCatalogResult BuildCatalog(IReadOnlyList<string> names) =>
        new()
        {
            ComputerName = "test-workstation",
            HotWorkCenters = names.ToArray(),
            OtherWorkCenters = Array.Empty<string>(),
            ActiveJobWorkCenters = names.ToArray(),
            WorkCenterDetails = names
                .Select(name => new KeyValuePair<string, WorkCenterDetail>(
                    name,
                    new WorkCenterDetail
                    {
                        Building = "Expo Drive",
                        HasActiveJob = true,
                        CurrentWorkOrder = "WO-1",
                        CurrentPartNumber = "PART-1",
                        CurrentSequenceNumber = "10",
                    }))
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase),
        };

    private NewRequestWorkCenterViewModel CreateViewModel()
    {
        // The catalog the step reads and the catalog the picture service resolves work-center ids from are the same
        // catalog in the shipped app, so the same double is handed to both.
        _catalog.Catalog = BuildCatalog(s_fiveWorkCenters);
        _mysql.EnqueueQueryResult(
            s_fiveWorkCenters
                .Select((name, index) => new Dictionary<string, object?>
                {
                    ["id"] = (long)(index + 1),
                    ["work_center_name"] = name,
                    ["building"] = "Expo Drive",
                    ["sort_rank"] = index + 1,
                    ["is_active"] = true,
                })
                .ToArray());

        var flowService = new NewRequestFlowService(
            _imageLocationService,
            new StubAvailabilityProvider(),
            new StubPickerService());

        return new NewRequestWorkCenterViewModel(
            new StubNavigationService(),
            _catalog,
            flowService,
            new StubBuildingSelectionService(),
            new FakePersonIdentity { SignInName = "test.setup.lead", EmployeeNumber = "9004", DisplayName = "Sam Reyes" },
            new StubEmployeeDirectoryService(),
            new StubGenericRequestLauncher());
    }

    /// <summary>
    /// Counts every picture read the page issues. Both members count, because the requirement is about the number
    /// of reads, not about which shape they take.
    /// </summary>
    private sealed class CountingImageOverrideReadService : IImageOverrideReadService
    {
        private readonly Dictionary<string, ImageOverride> _overrides = new(StringComparer.OrdinalIgnoreCase);

        public int PictureLookupCount { get; private set; }

        public Exception? FailScopeReads { get; set; }

        public void AddOverride(string scope, string scopeItemId, string imagePath) =>
            _overrides[Key(scope, scopeItemId)] = new ImageOverride
            {
                Scope = scope,
                ScopeItemId = scopeItemId,
                ImagePath = imagePath,
                IsActive = true,
            };

        public Task<ImageOverride?> GetOverrideAsync(string scope, string scopeItemId, CancellationToken cancellationToken = default)
        {
            PictureLookupCount++;
            return Task.FromResult(_overrides.TryGetValue(Key(scope, scopeItemId), out var value) ? value : null);
        }

        public Task<IReadOnlyList<ImageOverride>> GetOverridesByScopeAsync(string scope, CancellationToken cancellationToken = default)
        {
            PictureLookupCount++;
            return FailScopeReads is not null
                ? Task.FromException<IReadOnlyList<ImageOverride>>(FailScopeReads)
                : Task.FromResult<IReadOnlyList<ImageOverride>>(
                    _overrides.Values
                        .Where(row => string.Equals(row.Scope, scope, StringComparison.OrdinalIgnoreCase))
                        .ToList());
        }

        public Task<bool> HasOverrideAsync(string scope, string scopeItemId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_overrides.ContainsKey(Key(scope, scopeItemId)));

        public Task<int> CountAllActiveOverridesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(_overrides.Count);

        public Task<int> CountActiveOverridesByScopeAsync(string scope, CancellationToken cancellationToken = default) =>
            Task.FromResult(_overrides.Values.Count(row => string.Equals(row.Scope, scope, StringComparison.OrdinalIgnoreCase)));

        public Task<IReadOnlyList<ImageOverride>> DetectOrphanedOverridesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ImageOverride>>(Array.Empty<ImageOverride>());

        public Task<ImageOverride?> GetOverrideByPublicIdAsync(string publicId, CancellationToken cancellationToken = default) =>
            Task.FromResult<ImageOverride?>(null);

        public Task<IReadOnlyList<ImageOverride>> GetRecentlyUpdatedOverridesAsync(int maxRecordCount = 100, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ImageOverride>>(Array.Empty<ImageOverride>());

        private static string Key(string scope, string scopeItemId) => $"{scope}|{scopeItemId}";
    }

    private sealed class StubAvailabilityProvider : IRequestJobPartAvailabilityProvider
    {
        public Task<RequestJobPartAvailability> GetAvailabilityAsync(string workCenter, CancellationToken cancellationToken = default) =>
            Task.FromResult(RequestJobPartAvailability.None);
    }

    private sealed class StubPickerService : INewRequestPickerService
    {
        public IReadOnlyList<RequestCategory> GetCategoriesInOrder() => Array.Empty<RequestCategory>();

        public IReadOnlyList<RequestItemDefinition> GetItems(RequestCategory category) => Array.Empty<RequestItemDefinition>();

        public IReadOnlyList<RequestItemDefinition> GetVisibleItems(RequestCategory category, RequestJobPartAvailability availability) =>
            Array.Empty<RequestItemDefinition>();

        public IReadOnlyList<RequestCategory> GetVisibleCategories(RequestJobPartAvailability availability) =>
            Array.Empty<RequestCategory>();

        public IReadOnlyList<RequestItemDefinition> GetAllVisible(RequestJobPartAvailability availability) =>
            Array.Empty<RequestItemDefinition>();
    }

    private sealed class StubEmployeeDirectoryService : IEmployeeDirectoryService
    {
        public Task<EmployeeIdentity?> FindByEmployeeIdentifierAsync(string employeeIdentifier, CancellationToken cancellationToken = default) =>
            Task.FromResult<EmployeeIdentity?>(new EmployeeIdentity
            {
                EmployeeNumber = "9004",
                DisplayName = "Sam Reyes",
                IsActive = true,
            });
    }

    private sealed class StubGenericRequestLauncher : IGenericRequestLauncher
    {
        public void Launch(string workCenter, string building)
        {
        }
    }

    private sealed class StubBuildingSelectionService : IBuildingSelectionService
    {
        private string _selectedBuilding = "Expo Drive";

        public event EventHandler? BuildingChanged;

        public event EventHandler? BuildingsChanged
        {
            add { }
            remove { }
        }

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RefreshAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public IReadOnlyList<string> Buildings { get; } = new[] { "Expo Drive" };

        public string SelectedBuilding
        {
            get => _selectedBuilding;
            set
            {
                if (string.IsNullOrWhiteSpace(value) || string.Equals(_selectedBuilding, value, StringComparison.Ordinal))
                {
                    return;
                }

                _selectedBuilding = value;
                BuildingChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    private sealed class StubNavigationService : INavigationService
    {
        public event MTM_Waitlist.Module_Core.Contracts.Services.NavigationCompletedEventHandler? Navigated
        {
            add { }
            remove { }
        }

        public bool CanGoBack => true;

        public Frame? Frame { get; set; }

        public bool NavigateTo(string pageKey, object? parameter = null, bool clearNavigation = false) => true;

        public bool GoBack() => true;

        public void SetListDataItemForNextConnectedAnimation(object item)
        {
        }
    }
}
