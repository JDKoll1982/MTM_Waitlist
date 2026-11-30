using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Shared.Models;
using MTM_Waitlist.Module_Shared.Services;
using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Module_Waitlist.Models;
using MTM_Waitlist.Module_Waitlist.Services;
using MTM_Waitlist.Module_Waitlist.ViewModels;
using MTM_Waitlist.Tests.Fixtures;

namespace MTM_Waitlist.Tests.Module_Waitlist.ViewModels;

[TestClass]
public sealed class NewRequestWorkCenterViewModelTests
{
    /// <summary>
    /// The signed-in person every test in this file runs as. 9004 is deliberately not 6229 — the identifier the
    /// step used to name for everyone (FR-046) — so a step that still writes the literal fails here.
    /// </summary>
    private const string SignedInEmployeeNumber = "9004";

    private const string SignedInEmployeeName = "Sam Reyes";

    [TestMethod]
    public async Task ViewModel_NewRequestWorkCenterViewModelTests_OnNavigatedTo_LoadsCatalogPopulatesHotAndOtherWithDetail()
    {
        var catalogService = new FakeWorkCenterCatalogService
        {
            Catalog = BuildCatalog(
                hot: new[] { "Press 1" },
                other: new[] { "Press 2" },
                active: new[] { "Press 1", "Press 2" },
                details: new Dictionary<string, WorkCenterDetail>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Press 1"] = new()
                    {
                        Building = "Expo Drive",
                        LastUpdatedUtc = new DateTime(2026, 8, 1, 12, 0, 0, DateTimeKind.Utc),
                        HasActiveJob = true,
                        CurrentWorkOrder = "WO-100",
                        CurrentPartNumber = "PART-1",
                        CurrentSequenceNumber = "10",
                    },
                    ["Press 2"] = new()
                    {
                        Building = "Expo Drive",
                        HasActiveJob = true,
                        CurrentWorkOrder = "WO-200",
                        CurrentPartNumber = "PART-2",
                        CurrentSequenceNumber = "20",
                    },
                }),
        };
        var navigationService = new RecordingNavigationService();
        var viewModel = CreateViewModel(catalogService, new StubBuildingSelectionService(), navigationService);

        await viewModel.OnNavigatedToAsync(new NewRequestFlowState());

        Assert.AreEqual(1, viewModel.HotWorkCenters.Count);
        Assert.AreEqual(1, viewModel.OtherWorkCenters.Count);

        var hot = viewModel.HotWorkCenters[0];
        Assert.AreEqual("Press 1", hot.WorkCenterName);
        Assert.AreEqual("Expo Drive", hot.Building);
        Assert.IsTrue(hot.HasActiveJob);
        Assert.AreEqual("WO-100", hot.CurrentWorkOrder);
        Assert.AreEqual("PART-1", hot.CurrentPartNumber);
        Assert.AreEqual("10", hot.CurrentSequenceNumber);
        Assert.IsFalse(hot.IsSelected);

        var other = viewModel.OtherWorkCenters[0];
        Assert.AreEqual("Press 2", other.WorkCenterName);
        Assert.AreEqual("WO-200", other.CurrentWorkOrder);
        Assert.AreEqual("PART-2", other.CurrentPartNumber);
        Assert.AreEqual("20", other.CurrentSequenceNumber);
    }

    [TestMethod]
    public async Task ViewModel_NewRequestWorkCenterViewModelTests_ApplyFilter_FiltersBySelectedBuildingAndOnBuildingChange()
    {
        var catalogService = new FakeWorkCenterCatalogService
        {
            Catalog = BuildCatalog(
                hot: new[] { "Press 1", "Press 2" },
                other: Array.Empty<string>(),
                active: new[] { "Press 1", "Press 2" },
                details: new Dictionary<string, WorkCenterDetail>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Press 1"] = new() { Building = "Expo Drive" },
                    ["Press 2"] = new() { Building = "Vits Drive" },
                }),
        };
        var buildingService = new StubBuildingSelectionService(selectedBuilding: "Vits Drive");
        var viewModel = CreateViewModel(catalogService, buildingService, new RecordingNavigationService());

        await viewModel.OnNavigatedToAsync(new NewRequestFlowState());

        Assert.AreEqual(1, viewModel.HotWorkCenters.Count);
        Assert.AreEqual("Press 2", viewModel.HotWorkCenters[0].WorkCenterName);

        buildingService.SelectedBuilding = "Expo Drive";

        Assert.AreEqual(1, viewModel.HotWorkCenters.Count);
        Assert.AreEqual("Press 1", viewModel.HotWorkCenters[0].WorkCenterName);
    }

    [TestMethod]
    public async Task ViewModel_NewRequestWorkCenterViewModelTests_ApplyFilter_FiltersByFilterTextAcrossNameAndJobDetail()
    {
        var catalogService = new FakeWorkCenterCatalogService
        {
            Catalog = BuildCatalog(
                hot: new[] { "Press 1", "Press 2", "Press 3" },
                other: Array.Empty<string>(),
                active: new[] { "Press 1", "Press 2", "Press 3" },
                details: new Dictionary<string, WorkCenterDetail>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Press 1"] = new() { Building = "Expo Drive", CurrentWorkOrder = "WO-100", CurrentPartNumber = "PART-1" },
                    ["Press 2"] = new() { Building = "Expo Drive", CurrentWorkOrder = "WO-200", CurrentPartNumber = "PART-2" },
                    ["Press 3"] = new() { Building = "Expo Drive", CurrentWorkOrder = "WO-300", CurrentPartNumber = "PART-3" },
                }),
        };
        var viewModel = CreateViewModel(catalogService, new StubBuildingSelectionService(), new RecordingNavigationService());

        await viewModel.OnNavigatedToAsync(new NewRequestFlowState());
        Assert.AreEqual(3, viewModel.HotWorkCenters.Count);

        viewModel.FilterText = "WO-200";

        Assert.AreEqual(1, viewModel.HotWorkCenters.Count);
        Assert.AreEqual("Press 2", viewModel.HotWorkCenters[0].WorkCenterName);

        viewModel.FilterText = "press 3";

        Assert.AreEqual(1, viewModel.HotWorkCenters.Count);
        Assert.AreEqual("Press 3", viewModel.HotWorkCenters[0].WorkCenterName);

        viewModel.FilterText = string.Empty;

        Assert.AreEqual(3, viewModel.HotWorkCenters.Count);
    }

    [TestMethod]
    public async Task ViewModel_NewRequestWorkCenterViewModelTests_LoadWorkCenters_NoLocalHidesLocalSectionAndExpandsOther()
    {
        var catalogService = new FakeWorkCenterCatalogService
        {
            Catalog = BuildCatalog(
                hot: Array.Empty<string>(),
                other: new[] { "Press 1", "Press 2" },
                active: new[] { "Press 1", "Press 2" },
                details: new Dictionary<string, WorkCenterDetail>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Press 1"] = new() { Building = "Expo Drive" },
                    ["Press 2"] = new() { Building = "Expo Drive" },
                }),
        };
        var viewModel = CreateViewModel(catalogService, new StubBuildingSelectionService(), new RecordingNavigationService());

        await viewModel.OnNavigatedToAsync(new NewRequestFlowState());

        Assert.IsFalse(viewModel.IsLocalWorkCentersVisible);
        Assert.IsTrue(viewModel.IsOtherWorkCentersExpanded);
        Assert.AreEqual(2, viewModel.OtherWorkCenters.Count);
        Assert.AreEqual(0, viewModel.HotWorkCenters.Count);
    }

    /// <summary>
    /// Typing in the search box opens the other work centers, because a search looks past this computer's own ones;
    /// clearing the box closes them again.
    /// </summary>
    [TestMethod]
    public async Task ViewModel_NewRequestWorkCenterViewModelTests_FilterText_OpensTheOtherWorkCentersWhileItHasText()
    {
        var catalogService = new FakeWorkCenterCatalogService
        {
            Catalog = BuildCatalog(
                hot: new[] { "Press 1" },
                other: new[] { "Press 2" },
                active: new[] { "Press 1", "Press 2" },
                details: new Dictionary<string, WorkCenterDetail>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Press 1"] = new() { Building = "Expo Drive" },
                    ["Press 2"] = new() { Building = "Expo Drive" },
                }),
        };
        var viewModel = CreateViewModel(catalogService, new StubBuildingSelectionService(), new RecordingNavigationService());

        await viewModel.OnNavigatedToAsync(new NewRequestFlowState());
        Assert.IsFalse(viewModel.IsOtherWorkCentersExpanded, "an empty box leaves the other work centers closed");

        viewModel.FilterText = "press";

        Assert.IsTrue(viewModel.IsOtherWorkCentersExpanded, "a search opens them, so the matches are all on screen");

        viewModel.FilterText = "   ";

        Assert.IsFalse(viewModel.IsOtherWorkCentersExpanded, "whitespace is not a search");
    }

    [TestMethod]
    public void ViewModel_NewRequestWorkCenterViewModelTests_OtherWorkCentersHeader_TracksExpandedState()
    {
        var viewModel = CreateViewModel(
            new FakeWorkCenterCatalogService(),
            new StubBuildingSelectionService(),
            new RecordingNavigationService());

        Assert.IsFalse(viewModel.IsOtherWorkCentersExpanded);
        Assert.AreEqual("Show Other Work Centers", viewModel.OtherWorkCentersHeader);

        viewModel.IsOtherWorkCentersExpanded = true;

        Assert.AreEqual("Hide Other Work Centers", viewModel.OtherWorkCentersHeader);
    }

    [TestMethod]
    public async Task ViewModel_NewRequestWorkCenterViewModelTests_SelectWorkCenter_MarksSelectedClearsOthersAndNavigates()
    {
        var catalogService = new FakeWorkCenterCatalogService
        {
            Catalog = BuildCatalog(
                hot: new[] { "Press 1", "Press 2" },
                other: Array.Empty<string>(),
                active: new[] { "Press 1", "Press 2" },
                details: new Dictionary<string, WorkCenterDetail>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Press 1"] = new() { Building = "Expo Drive", HasActiveJob = true },
                    ["Press 2"] = new() { Building = "Expo Drive", HasActiveJob = true },
                }),
        };
        var navigationService = new RecordingNavigationService();
        var state = new NewRequestFlowState();
        var viewModel = CreateViewModel(catalogService, new StubBuildingSelectionService(), navigationService);

        await viewModel.OnNavigatedToAsync(state);
        var first = viewModel.HotWorkCenters[0];
        var second = viewModel.HotWorkCenters[1];

        await viewModel.SelectWorkCenterCommand.ExecuteAsync(second);

        Assert.IsFalse(first.IsSelected);
        Assert.IsTrue(second.IsSelected);
        Assert.AreEqual("Press 2", state.WorkCenter);
        Assert.AreEqual(SignedInEmployeeNumber, state.RequesterEmployeeNumber);
        Assert.AreEqual(SignedInEmployeeName, state.RequesterEmployeeName);
        Assert.AreEqual(1, navigationService.Navigations.Count);
        Assert.AreEqual(typeof(NewRequestJobTypeViewModel).FullName, navigationService.Navigations[0].PageKey);
        Assert.AreSame(state, navigationService.Navigations[0].Parameter);
    }

    [TestMethod]
    public async Task ViewModel_NewRequestWorkCenterViewModelTests_SelectWorkCenter_AttributesTheRequestToTheSignedInPersonFromTheDirectory()
    {
        // FR-046, SC-021. The signed-in person is 9004, deliberately not the 6229 the step used to name:
        // both the number and the name on the request have to come from that person's stored record, and the
        // lookup has to have been asked for that person's identifier.
        var catalogService = new FakeWorkCenterCatalogService
        {
            Catalog = BuildCatalog(
                hot: new[] { "Press 1" },
                other: Array.Empty<string>(),
                active: new[] { "Press 1" },
                details: new Dictionary<string, WorkCenterDetail>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Press 1"] = new() { Building = "Expo Drive", HasActiveJob = true },
                }),
        };
        var navigationService = new RecordingNavigationService();
        var directory = new StubEmployeeDirectoryService(new EmployeeIdentity
        {
            EmployeeNumber = SignedInEmployeeNumber,
            DisplayName = SignedInEmployeeName,
            IsActive = true,
        });
        var state = new NewRequestFlowState();
        var viewModel = CreateViewModel(
            catalogService,
            new StubBuildingSelectionService(),
            navigationService,
            directory);

        await viewModel.OnNavigatedToAsync(state);
        await viewModel.SelectWorkCenterCommand.ExecuteAsync(viewModel.HotWorkCenters[0]);

        Assert.AreEqual(SignedInEmployeeNumber, directory.LastRequestedIdentifier, "The step must look up the signed-in person's own identifier.");
        Assert.AreEqual(SignedInEmployeeNumber, state.RequesterEmployeeNumber, "The request must carry the signed-in person's number.");
        Assert.AreEqual(SignedInEmployeeName, state.RequesterEmployeeName, "The request must carry the signed-in person's name.");
        Assert.IsFalse(viewModel.IsVerificationWarningVisible);
        Assert.AreEqual(1, navigationService.Navigations.Count);
    }

    [TestMethod]
    public async Task ViewModel_NewRequestWorkCenterViewModelTests_SelectWorkCenter_BlocksTheStepWhenTheDirectoryDoesNotHoldTheSignedInNumber()
    {
        // The refusal survives the fix: a person no active record accounts for cannot raise a request, and
        // the step says so in plain language and stays put rather than navigating on (FR-026, FR-046).
        var catalogService = new FakeWorkCenterCatalogService
        {
            Catalog = BuildCatalog(
                hot: new[] { "Press 1" },
                other: Array.Empty<string>(),
                active: new[] { "Press 1" },
                details: new Dictionary<string, WorkCenterDetail>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Press 1"] = new() { Building = "Expo Drive", HasActiveJob = true },
                }),
        };
        var navigationService = new RecordingNavigationService();
        var state = new NewRequestFlowState();
        var viewModel = CreateViewModel(
            catalogService,
            new StubBuildingSelectionService(),
            navigationService,
            new StubEmployeeDirectoryService(storedIdentity: null));

        await viewModel.OnNavigatedToAsync(state);
        await viewModel.SelectWorkCenterCommand.ExecuteAsync(viewModel.HotWorkCenters[0]);

        Assert.IsTrue(viewModel.IsVerificationWarningVisible, "The step must report the refusal rather than appearing to do nothing.");
        Assert.IsFalse(string.IsNullOrWhiteSpace(viewModel.VerificationMessage), "The refusal must be a plain sentence.");
        Assert.AreEqual(string.Empty, state.RequesterEmployeeNumber);
        Assert.AreEqual(string.Empty, state.RequesterEmployeeName);
        Assert.AreEqual(0, navigationService.Navigations.Count, "A refused step must not navigate on.");
    }

    [TestMethod]
    public async Task ViewModel_NewRequestWorkCenterViewModelTests_SelectWorkCenter_BlocksWorkCenterWithoutActiveJob()
    {
        var catalogService = new FakeWorkCenterCatalogService
        {
            Catalog = BuildCatalog(
                hot: new[] { "Press 1" },
                other: Array.Empty<string>(),
                active: Array.Empty<string>(),
                details: new Dictionary<string, WorkCenterDetail>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Press 1"] = new() { Building = "Expo Drive", HasActiveJob = false },
                }),
        };
        var navigationService = new RecordingNavigationService();
        var viewModel = CreateViewModel(catalogService, new StubBuildingSelectionService(), navigationService);

        await viewModel.OnNavigatedToAsync(new NewRequestFlowState());
        var item = viewModel.HotWorkCenters[0];

        viewModel.SelectWorkCenterCommand.Execute(item);

        Assert.IsTrue(viewModel.IsNoActiveJobWarningVisible);
        Assert.IsFalse(viewModel.IsVerificationWarningVisible);
        Assert.AreEqual(0, navigationService.Navigations.Count);
    }

    [TestMethod]
    public void ViewModel_NewRequestWorkCenterViewModelTests_WorkCenterSelectionItem_ComputedDisplaysFormatJobPartAndLastUpdated()
    {
        var full = new WorkCenterSelectionItem
        {
            WorkCenterName = "Press 1",
            CurrentWorkOrder = "WO-100",
            CurrentSequenceNumber = "10",
            CurrentPartNumber = "PART-1",
            LastUpdatedUtc = new DateTime(2026, 8, 1, 12, 0, 0, DateTimeKind.Utc),
        };

        Assert.AreEqual("WO-100/10", full.CurrentJobSummary);
        Assert.AreEqual("PART-1", full.CurrentPartSummary);
        Assert.AreEqual(
            full.LastUpdatedUtc.Value.ToLocalTime().ToString("MMM d, yyyy h:mm tt"),
            full.LastUpdatedDisplay);

        var workOrderOnly = new WorkCenterSelectionItem { CurrentWorkOrder = "WO-100" };
        Assert.AreEqual("WO-100", workOrderOnly.CurrentJobSummary);

        var empty = new WorkCenterSelectionItem();
        Assert.AreEqual("None", empty.CurrentJobSummary);
        Assert.AreEqual("None", empty.CurrentPartSummary);
        Assert.AreEqual("Never", empty.LastUpdatedDisplay);
    }

    [TestMethod]
    public void ViewModel_NewRequestWorkCenterViewModelTests_WorkCenterSelectionItem_LastUpdatedDisplayFormatsLocalTimeAndNeverWhenNull()
    {
        var withDate = new WorkCenterSelectionItem
        {
            LastUpdatedUtc = new DateTime(2026, 8, 1, 18, 30, 0, DateTimeKind.Utc),
        };
        var expected = withDate.LastUpdatedUtc!.Value.ToLocalTime().ToString("MMM d, yyyy h:mm tt");
        Assert.AreEqual(expected, withDate.LastUpdatedDisplay);

        var withoutDate = new WorkCenterSelectionItem();
        Assert.AreEqual("Never", withoutDate.LastUpdatedDisplay);
    }

    private static NewRequestWorkCenterViewModel CreateViewModel(
        FakeWorkCenterCatalogService catalogService,
        StubBuildingSelectionService buildingService,
        RecordingNavigationService navigationService,
        IEmployeeDirectoryService? employeeDirectory = null)
    {
        var person = new FakePersonIdentity
        {
            SignInName = "test.setup.lead",
            EmployeeNumber = SignedInEmployeeNumber,
            DisplayName = SignedInEmployeeName,
        };

        var launcher = new RecordingGenericRequestLauncher();

        return new NewRequestWorkCenterViewModel(
            navigationService,
            catalogService,
            new FakeNewRequestFlowService(),
            buildingService,
            person,
            employeeDirectory ?? new StubEmployeeDirectoryService(new EmployeeIdentity
            {
                EmployeeNumber = SignedInEmployeeNumber,
                DisplayName = SignedInEmployeeName,
                IsActive = true,
            }),
            launcher);
    }

    /// <summary>
    /// Records every launch into the generic flow, so a step that sends a generic work centre to the work-order flow
    /// can be told apart from one that sends it where it belongs.
    /// </summary>
    private sealed class RecordingGenericRequestLauncher : IGenericRequestLauncher
    {
        public List<(string WorkCenter, string Building)> Launches { get; } = new();

        public void Launch(string workCenter, string building) => Launches.Add((workCenter, building));
    }

    private sealed class StubEmployeeDirectoryService : IEmployeeDirectoryService
    {
        private readonly EmployeeIdentity? _storedIdentity;

        public StubEmployeeDirectoryService(EmployeeIdentity? storedIdentity)
        {
            _storedIdentity = storedIdentity;
        }

        /// <summary>The identifier the view model asked for, so a test can prove the lookup keyed on the signed-in person.</summary>
        public string LastRequestedIdentifier { get; private set; } = string.Empty;

        public Task<EmployeeIdentity?> FindByEmployeeIdentifierAsync(string employeeIdentifier, CancellationToken cancellationToken = default)
        {
            LastRequestedIdentifier = employeeIdentifier?.Trim() ?? string.Empty;

            return Task.FromResult(
                _storedIdentity is not null
                && string.Equals(_storedIdentity.EmployeeNumber, LastRequestedIdentifier, StringComparison.OrdinalIgnoreCase)
                    ? _storedIdentity
                    : null);
        }
    }

    private static WorkCenterCatalogResult BuildCatalog(
        IReadOnlyList<string> hot,
        IReadOnlyList<string> other,
        IReadOnlyList<string> active,
        IReadOnlyDictionary<string, WorkCenterDetail> details)
    {
        return new WorkCenterCatalogResult
        {
            ComputerName = "test-workstation",
            HotWorkCenters = hot,
            OtherWorkCenters = other,
            ActiveJobWorkCenters = active,
            WorkCenterDetails = details,
        };
    }

    private sealed class FakeWorkCenterCatalogService : IWorkCenterCatalogService
    {
        public WorkCenterCatalogResult Catalog { get; set; } = new();

        public string GetCurrentComputerName() => "test-workstation";

        public Task<IReadOnlyList<ComputerOption>> GetAvailableComputersAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ComputerOption>>(new[] { new ComputerOption { Key = "test-workstation", Label = "Test Workstation - test-workstation" } });

        public Task<WorkCenterCatalogResult> GetCatalogAsync(string workstationName, CancellationToken cancellationToken = default) =>
            Task.FromResult(Catalog);

        public Task<IReadOnlyList<string>> GetHotWorkCenterNamesAsync(string workstationName, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>(Catalog.HotWorkCenters);

        public Task<string?> SaveHotWorkCentersAsync(string workstationName, IReadOnlyCollection<string> hotWorkCenters, CancellationToken cancellationToken = default) =>
            Task.FromResult<string?>(null);
    }

    private sealed class FakeNewRequestFlowService : INewRequestFlowService
    {
        public Task<RequestJobPartAvailability> ResolveAvailabilityAsync(string workCenter, CancellationToken cancellationToken = default) =>
            Task.FromResult(RequestJobPartAvailability.All);

        public IReadOnlyList<RequestCategory> GetVisibleCategories(RequestJobPartAvailability availability) =>
        (MTM_Waitlist.Module_Settings.Models.RequestCategory[])[
            RequestCategory.Pickup,
            RequestCategory.Deliver,
            RequestCategory.Assist,
            RequestCategory.Other,
        ];

        public IReadOnlyList<RequestItemDefinition> GetVisibleItems(RequestCategory category, RequestJobPartAvailability availability) =>
            RequestItemCatalog.GetByCategory(category);

        public Task<Dictionary<string, string>> BuildWorkCenterImageLookupAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new Dictionary<string, string>());
    }

    private sealed class StubBuildingSelectionService : IBuildingSelectionService
    {
        private string _selectedBuilding;

        public event EventHandler? BuildingChanged;

        public event EventHandler? BuildingsChanged
        {
            add { }
            remove { }
        }

        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RefreshAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public IReadOnlyList<string> Buildings { get; } = new[] { "Expo Drive", "Vits Drive" };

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

        public StubBuildingSelectionService(string selectedBuilding = "Expo Drive")
        {
            _selectedBuilding = selectedBuilding;
        }
    }

    private sealed class RecordingNavigationService : INavigationService
    {
        public event MTM_Waitlist.Module_Core.Contracts.Services.NavigationCompletedEventHandler? Navigated
        {
            add { }
            remove { }
        }

        public bool CanGoBack => true;

        public Frame? Frame { get; set; }

        public int GoBackCallCount { get; private set; }

        public List<(string PageKey, object? Parameter)> Navigations { get; } = new();

        public bool NavigateTo(string pageKey, object? parameter = null, bool clearNavigation = false)
        {
            Navigations.Add((pageKey, parameter));
            return true;
        }

        public bool GoBack()
        {
            GoBackCallCount++;
            return true;
        }

        public void SetListDataItemForNextConnectedAnimation(object item)
        {
        }
    }
}
