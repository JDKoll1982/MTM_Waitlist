using System.Linq;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Setup.Contracts.Services;
using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Setup.ViewModels;

namespace MTM_Waitlist.Tests.Module_Setup.ViewModels;

[TestClass]
public sealed class SetupDunnageTypeViewModelTests
{
    [TestMethod]
    public void ViewModel_SetupDunnageTypeViewModelTests_CanContinue_WhenNoScrapSelectedIsFalse()
    {
        var (viewModel, _) = CreateViewModel();

        viewModel.SelectedScrapType = string.Empty;

        Assert.IsFalse(viewModel.HasScrapDecision);
        Assert.IsTrue(viewModel.IsScrapSelectionMissing);
        Assert.IsFalse(viewModel.CanContinue);
    }

    [TestMethod]
    public void ViewModel_SetupDunnageTypeViewModelTests_CanContinue_WhenPlaceholderSelectedIsFalse()
    {
        var (viewModel, _) = CreateViewModel();

        viewModel.SelectedScrapType = "Scrap Type Required";

        Assert.IsFalse(viewModel.HasScrapDecision);
        Assert.IsTrue(viewModel.IsScrapSelectionMissing);
        Assert.IsFalse(viewModel.CanContinue);
    }

    [TestMethod]
    public void ViewModel_SetupDunnageTypeViewModelTests_CanContinue_WhenNoScrapExplicitlyChosenIsTrue()
    {
        var (viewModel, _) = CreateViewModel();

        viewModel.SelectedScrapType = "No Scrap";

        Assert.IsTrue(viewModel.HasScrapDecision);
        Assert.IsFalse(viewModel.IsScrapSelectionMissing);
        Assert.IsTrue(viewModel.CanContinue);
    }

    [TestMethod]
    public void ViewModel_SetupDunnageTypeViewModelTests_CanContinue_WhenRealScrapTypeSelectedIsTrue()
    {
        var (viewModel, _) = CreateViewModel();

        viewModel.SelectedScrapType = "3003 Aluminum";

        Assert.IsTrue(viewModel.HasScrapDecision);
        Assert.IsFalse(viewModel.IsScrapSelectionMissing);
        Assert.IsTrue(viewModel.CanContinue);
    }

    [TestMethod]
    public void ViewModel_SetupDunnageTypeViewModelTests_DisplayScrapTypes_ExcludesPlaceholderAndIncludesNoScrap()
    {
        var state = new SetupWorkflowState();
        state.ScrapTypes.Add("Scrap Type Required");
        state.ScrapTypes.Add("No Scrap");
        state.ScrapTypes.Add("3003 Aluminum");

        var (viewModel, _) = CreateViewModel(state);
        viewModel.OnNavigatedTo(null!);

        CollectionAssert.AreEqual(
            new[] { "No Scrap", "3003 Aluminum" },
            viewModel.DisplayScrapTypes.ToArray());
    }

    [TestMethod]
    public void ViewModel_SetupDunnageTypeViewModelTests_AddScrapType_SelectionSurvivesWhenThePickerItemsChange()
    {
        var state = new SetupWorkflowState();
        state.ScrapTypes.Add("Scrap Type Required");
        state.ScrapTypes.Add("No Scrap");
        var (viewModel, _) = CreateViewModel(state);
        viewModel.OnNavigatedTo(null!);
        var pickerItems = viewModel.DisplayScrapTypes;

        // Emulates the picker's TwoWay SelectedItem binding: an announced item-list change is reloaded and
        // clears the selection back to null, which the view model then receives.
        viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(SetupDunnageTypeViewModel.DisplayScrapTypes))
            {
                viewModel.SelectedScrapType = null!;
            }
        };

        viewModel.AddScrapType("Custom Scrap");

        Assert.AreSame(pickerItems, viewModel.DisplayScrapTypes);
        CollectionAssert.Contains(viewModel.DisplayScrapTypes.ToList(), "Custom Scrap");
        Assert.AreEqual("Custom Scrap", viewModel.SelectedScrapType);
        Assert.AreEqual("Custom Scrap", state.SelectedScrapType);
    }

    [TestMethod]
    public async Task ViewModel_SetupDunnageTypeViewModelTests_ContinueToReviewAsync_WhenNoDunnageAndConfirmedNavigatesToReview()
    {
        var state = new SetupWorkflowState();
        var navigation = new RecordingNavigationService();
        var viewModel = new TestableSetupDunnageTypeViewModel(
            confirmNoDunnageResult: true,
            imageSearchPart: null,
            navigation,
            new StubSetupWorkflowService(state),
            dunnageWorkflowService: null!,
            dialogService: new NoOpSetupDialogService());

        await viewModel.ContinueToReviewCommand.ExecuteAsync(null);

        Assert.AreEqual(1, navigation.NavigateCount);
        Assert.AreEqual(typeof(SetupReviewViewModel).FullName, navigation.LastPageKey);
    }

    [TestMethod]
    public async Task ViewModel_SetupDunnageTypeViewModelTests_ContinueToReviewAsync_WhenNoDunnageAndCanceledDoesNotNavigate()
    {
        var state = new SetupWorkflowState();
        var navigation = new RecordingNavigationService();
        var viewModel = new TestableSetupDunnageTypeViewModel(
            confirmNoDunnageResult: false,
            imageSearchPart: null,
            navigation,
            new StubSetupWorkflowService(state),
            dunnageWorkflowService: null!,
            dialogService: new NoOpSetupDialogService());

        await viewModel.ContinueToReviewCommand.ExecuteAsync(null);

        Assert.AreEqual(0, navigation.NavigateCount);
    }

    [TestMethod]
    public async Task ViewModel_SetupDunnageTypeViewModelTests_ContinueToReviewAsync_WhenDunnageSelectedNavigatesWithoutConfirmation()
    {
        var state = new SetupWorkflowState();
        state.SelectedDunnageParts.Add(new SetupDunnagePart
        {
            Id = "coil-a",
            PartNumber = "1",
            DisplayName = "Dunnage Coil A",
        });

        var navigation = new RecordingNavigationService();
        var viewModel = new TestableSetupDunnageTypeViewModel(
            confirmNoDunnageResult: false,
            imageSearchPart: null,
            navigation,
            new StubSetupWorkflowService(state),
            dunnageWorkflowService: null!,
            dialogService: new NoOpSetupDialogService());

        await viewModel.ContinueToReviewCommand.ExecuteAsync(null);

        Assert.AreEqual(1, navigation.NavigateCount);
        Assert.AreEqual(typeof(SetupReviewViewModel).FullName, navigation.LastPageKey);
    }

    [TestMethod]
    public async Task ViewModel_SetupDunnageTypeViewModelTests_AddDunnageAsync_WhenPartSelectedAddsToPairAndShowsMessage()
    {
        var state = new SetupWorkflowState();
        var navigation = new RecordingNavigationService();
        var part = new SetupDunnagePart
        {
            Id = "coil-a",
            TypeId = "Coils",
            PartNumber = "DUN-COIL-A",
            DisplayName = "Dunnage Coil A",
        };
        var viewModel = new TestableSetupDunnageTypeViewModel(
            confirmNoDunnageResult: false,
            imageSearchPart: part,
            navigation,
            new StubSetupWorkflowService(state),
            dunnageWorkflowService: null!,
            dialogService: new NoOpSetupDialogService());

        await viewModel.AddDunnageCommand.ExecuteAsync(null);

        Assert.AreEqual(1, state.SelectedDunnageParts.Count);
        Assert.AreEqual("coil-a", state.SelectedDunnageParts[0].Id);
        Assert.IsFalse(string.IsNullOrWhiteSpace(viewModel.StatusMessage));
        Assert.AreEqual(SetupStatusKind.Success, viewModel.StatusMessageKind, "Adding a part is a confirmation, not a fault.");
        Assert.IsTrue(viewModel.IsStatusMessageSuccess);
        Assert.IsFalse(viewModel.IsStatusMessageError);
    }

    [TestMethod]
    public async Task ViewModel_SetupDunnageTypeViewModelTests_AddDunnageAsync_WhenTheServiceRefusesMarksTheStatusAsAnError()
    {
        var state = new SetupWorkflowState();
        var workflow = new StubSetupWorkflowService(state)
        {
            AddDunnageResultOverride = new SetupSelectionResult
            {
                Success = false,
                Message = "A dunnage part must be selected before adding it to the job.",
            },
        };
        var part = new SetupDunnagePart { Id = "coil-a", DisplayName = "Dunnage Coil A" };
        var viewModel = new TestableSetupDunnageTypeViewModel(
            confirmNoDunnageResult: false,
            imageSearchPart: part,
            new RecordingNavigationService(),
            workflow,
            dunnageWorkflowService: null!,
            dialogService: new NoOpSetupDialogService());

        await viewModel.AddDunnageCommand.ExecuteAsync(null);

        Assert.AreEqual("A dunnage part must be selected before adding it to the job.", viewModel.StatusMessage);
        Assert.AreEqual(SetupStatusKind.Error, viewModel.StatusMessageKind);
        Assert.IsTrue(viewModel.IsStatusMessageError);
        Assert.IsFalse(viewModel.IsStatusMessageSuccess);
    }

    [TestMethod]
    public async Task ViewModel_SetupDunnageTypeViewModelTests_AddDunnageAsync_WhenDialogDismissedDoesNotAdd()
    {
        var state = new SetupWorkflowState();
        var navigation = new RecordingNavigationService();
        var viewModel = new TestableSetupDunnageTypeViewModel(
            confirmNoDunnageResult: false,
            imageSearchPart: null,
            navigation,
            new StubSetupWorkflowService(state),
            dunnageWorkflowService: null!,
            dialogService: new NoOpSetupDialogService());

        await viewModel.AddDunnageCommand.ExecuteAsync(null);

        Assert.AreEqual(0, state.SelectedDunnageParts.Count);
    }

    [TestMethod]
    public async Task ViewModel_SetupDunnageTypeViewModelTests_CheckWorkOrderNotes_AddsTheValidatedParts()
    {
        var state = new SetupWorkflowState
        {
            NormalizedWorkOrder = "WO-076573",
            SelectedSequence = "20",
        };
        var selectedPart = new SetupDunnagePart
        {
            Id = "19",
            TypeId = "1",
            PartNumber = "Short Gaylords",
            DisplayName = "Short Gaylords",
            WaitlistName = "Short Gaylords (>36 Inches)",
        };
        var navigation = new RecordingNavigationService();
        var viewModel = new TestableSetupDunnageTypeViewModel(
            confirmNoDunnageResult: false,
            imageSearchPart: null,
            navigation,
            new StubSetupWorkflowService(state),
            dunnageWorkflowService: null!,
            dialogService: new NoOpSetupDialogService(),
            notesParts: [selectedPart]);

        await viewModel.CheckWorkOrderNotesCommand.ExecuteAsync(null);

        Assert.AreEqual("WO-076573", ((TestableSetupDunnageTypeViewModel)viewModel).RequestedNotesWorkOrder);
        Assert.AreEqual("20", ((TestableSetupDunnageTypeViewModel)viewModel).RequestedNotesSequence);
        Assert.AreEqual(1, state.SelectedDunnageParts.Count);
        Assert.AreEqual("19", state.SelectedDunnageParts[0].Id);
        Assert.AreEqual(SetupStatusKind.Success, viewModel.StatusMessageKind);
    }

    [TestMethod]
    public async Task ViewModel_SetupDunnageTypeViewModelTests_CheckWorkOrderScrap_SetsTheScrapTypeTheReaderPicked()
    {
        var state = new SetupWorkflowState
        {
            NormalizedWorkOrder = "WO-076574",
            SelectedSequence = "30",
        };
        state.ScrapTypes.Add("Scrap Type Required");
        state.ScrapTypes.Add("No Scrap");
        state.ScrapTypes.Add("Skeleton");
        state.ScrapTypes.Add("Galvanized Steel");
        var workflow = new StubSetupWorkflowService(state)
        {
            ScrapCheckResult = new SetupScrapCheckResult
            {
                Status = SetupScrapCheckStatus.Matched,
                Matches =
                [
                    new SetupScrapNameMatch
                    {
                        ScrapType = "Skeleton",
                        PartNumber = "MMF0006003",
                        SequenceNumber = "10",
                        Source = SetupScrapNameSource.User8,
                        SourceText = "Scrap = Skeleton",
                    },
                ],
            },
        };
        var viewModel = new TestableSetupDunnageTypeViewModel(
            confirmNoDunnageResult: false,
            imageSearchPart: null,
            new RecordingNavigationService(),
            workflow,
            dunnageWorkflowService: null!,
            dialogService: new NoOpSetupDialogService(),
            scrapDialogResult: "Skeleton");

        await viewModel.CheckWorkOrderScrapCommand.ExecuteAsync(null);

        Assert.AreEqual(1, viewModel.RequestedScrapMatches?.Count);
        Assert.AreEqual("Skeleton", viewModel.SelectedScrapType);
        Assert.AreEqual("Skeleton", state.SelectedScrapType);
    }

    [TestMethod]
    public async Task ViewModel_SetupDunnageTypeViewModelTests_CheckWorkOrderScrap_SelectionSurvivesThePickerItemsBeingRefreshed()
    {
        var state = new SetupWorkflowState
        {
            NormalizedWorkOrder = "WO-076574",
            SelectedSequence = "30",
        };
        state.ScrapTypes.Add("Scrap Type Required");
        state.ScrapTypes.Add("No Scrap");
        state.ScrapTypes.Add("Skeleton");
        state.ScrapTypes.Add("Galvanized Steel");
        var workflow = new StubSetupWorkflowService(state)
        {
            ScrapCheckResult = new SetupScrapCheckResult
            {
                Status = SetupScrapCheckStatus.Matched,
                Matches =
                [
                    new SetupScrapNameMatch
                    {
                        ScrapType = "Skeleton",
                        PartNumber = "MMF0006003",
                        SequenceNumber = "10",
                        Source = SetupScrapNameSource.User8,
                        SourceText = "Scrap = Skeleton",
                    },
                ],
            },
        };
        var viewModel = new TestableSetupDunnageTypeViewModel(
            confirmNoDunnageResult: false,
            imageSearchPart: null,
            new RecordingNavigationService(),
            workflow,
            dunnageWorkflowService: null!,
            dialogService: new NoOpSetupDialogService(),
            scrapDialogResult: "Skeleton");
        viewModel.OnNavigatedTo(null!);
        var pickerItems = viewModel.DisplayScrapTypes;

        // Emulates the picker's TwoWay SelectedItem binding: an announced item-list change is reloaded and
        // clears the selection back to null, which the view model then receives.
        viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(SetupDunnageTypeViewModel.DisplayScrapTypes))
            {
                viewModel.SelectedScrapType = null!;
            }
        };

        await viewModel.CheckWorkOrderScrapCommand.ExecuteAsync(null);

        Assert.AreSame(pickerItems, viewModel.DisplayScrapTypes);
        CollectionAssert.Contains(viewModel.DisplayScrapTypes.ToList(), "Skeleton");
        Assert.AreEqual("Skeleton", viewModel.SelectedScrapType);
        Assert.AreEqual("Skeleton", state.SelectedScrapType);
    }

    [TestMethod]
    public async Task ViewModel_SetupDunnageTypeViewModelTests_CheckWorkOrderScrap_KeepsThePartDeclaredScrapForItsOwnSequenceWhileTheRestTakeThePick()
    {
        var state = new SetupWorkflowState
        {
            NormalizedWorkOrder = "WO-076573",
            SelectedSequence = "20",
        };
        state.ScrapTypes.Add("Scrap Type Required");
        state.ScrapTypes.Add("No Scrap");
        state.ScrapTypes.Add("Skeleton");
        state.ScrapTypes.Add("Steel");
        var workflow = new StubSetupWorkflowService(state)
        {
            ScrapCheckResult = new SetupScrapCheckResult
            {
                Status = SetupScrapCheckStatus.Matched,
                Matches =
                [
                    new SetupScrapNameMatch
                    {
                        ScrapType = "Skeleton",
                        PartNumber = "MMF0005507",
                        SequenceNumber = "10",
                        Source = SetupScrapNameSource.User8,
                        SourceText = "Scrap = Skeleton",
                    },
                    new SetupScrapNameMatch
                    {
                        ScrapType = "Steel",
                        PartNumber = "MMF0005507",
                        SequenceNumber = "10",
                        Source = SetupScrapNameSource.User10,
                        SourceText = "Hot Rolled P&O HSLA-F Grade 50 per ASTM A1011",
                    },
                ],
            },
        };
        var viewModel = new TestableSetupDunnageTypeViewModel(
            confirmNoDunnageResult: false,
            imageSearchPart: null,
            new RecordingNavigationService(),
            workflow,
            dunnageWorkflowService: null!,
            dialogService: new NoOpSetupDialogService(),
            scrapDialogResult: "Steel");

        await viewModel.CheckWorkOrderScrapCommand.ExecuteAsync(null);

        Assert.AreEqual("Steel", viewModel.SelectedScrapType);
        Assert.AreEqual(1, state.ScrapTypeOverridesBySequence.Count);
        Assert.AreEqual("Skeleton", state.ScrapTypeOverridesBySequence["10"]);
    }

    [TestMethod]
    public async Task ViewModel_SetupDunnageTypeViewModelTests_CheckWorkOrderScrap_WhenThePickIsTheDeclaredScrapLeavesNoSequenceOverride()
    {
        var state = new SetupWorkflowState
        {
            NormalizedWorkOrder = "WO-076573",
            SelectedSequence = "20",
        };
        state.ScrapTypes.Add("Scrap Type Required");
        state.ScrapTypes.Add("No Scrap");
        state.ScrapTypes.Add("Skeleton");
        state.ScrapTypes.Add("Steel");
        var workflow = new StubSetupWorkflowService(state)
        {
            ScrapCheckResult = new SetupScrapCheckResult
            {
                Status = SetupScrapCheckStatus.Matched,
                Matches =
                [
                    new SetupScrapNameMatch
                    {
                        ScrapType = "Skeleton",
                        PartNumber = "MMF0005507",
                        SequenceNumber = "10",
                        Source = SetupScrapNameSource.User8,
                        SourceText = "Scrap = Skeleton",
                    },
                    new SetupScrapNameMatch
                    {
                        ScrapType = "Steel",
                        PartNumber = "MMF0005507",
                        SequenceNumber = "10",
                        Source = SetupScrapNameSource.User10,
                        SourceText = "Hot Rolled P&O HSLA-F Grade 50 per ASTM A1011",
                    },
                ],
            },
        };
        var viewModel = new TestableSetupDunnageTypeViewModel(
            confirmNoDunnageResult: false,
            imageSearchPart: null,
            new RecordingNavigationService(),
            workflow,
            dunnageWorkflowService: null!,
            dialogService: new NoOpSetupDialogService(),
            scrapDialogResult: "Skeleton");

        await viewModel.CheckWorkOrderScrapCommand.ExecuteAsync(null);

        Assert.AreEqual("Skeleton", viewModel.SelectedScrapType);
        Assert.AreEqual(0, state.ScrapTypeOverridesBySequence.Count);
    }

    [TestMethod]
    public async Task ViewModel_SetupDunnageTypeViewModelTests_CheckWorkOrderScrap_WhenNothingMatchedKeepsTheScrapTypeAndShowsTheMessage()
    {
        var state = new SetupWorkflowState { NormalizedWorkOrder = "WO-076574", SelectedSequence = "30" };
        var workflow = new StubSetupWorkflowService(state)
        {
            ScrapCheckResult = new SetupScrapCheckResult
            {
                Status = SetupScrapCheckStatus.NoMatches,
                Message = "No scrap name was found on the work order's subordinate parts.",
            },
        };
        var viewModel = new TestableSetupDunnageTypeViewModel(
            confirmNoDunnageResult: false,
            imageSearchPart: null,
            new RecordingNavigationService(),
            workflow,
            dunnageWorkflowService: null!,
            dialogService: new NoOpSetupDialogService(),
            scrapDialogResult: "Skeleton");

        await viewModel.CheckWorkOrderScrapCommand.ExecuteAsync(null);

        Assert.IsNull(viewModel.RequestedScrapMatches, "The results window is not opened when nothing matched.");
        Assert.AreEqual(string.Empty, viewModel.SelectedScrapType);
        Assert.AreEqual("No scrap name was found on the work order's subordinate parts.", viewModel.StatusMessage);
        Assert.AreEqual(SetupStatusKind.Warning, viewModel.StatusMessageKind, "Nothing found is a notice, not a fault.");
        Assert.IsTrue(viewModel.IsStatusMessageWarning);
    }

    private static (TestableSetupDunnageTypeViewModel ViewModel, RecordingNavigationService Navigation) CreateViewModel(SetupWorkflowState? state = null)
    {
        var setupState = state ?? new SetupWorkflowState();
        var navigation = new RecordingNavigationService();
        var viewModel = new TestableSetupDunnageTypeViewModel(
            confirmNoDunnageResult: false,
            imageSearchPart: null,
            navigation,
            new StubSetupWorkflowService(setupState),
            dunnageWorkflowService: null!,
            dialogService: new NoOpSetupDialogService());
        return (viewModel, navigation);
    }

    private sealed class TestableSetupDunnageTypeViewModel : SetupDunnageTypeViewModel
    {
        private readonly bool _confirmNoDunnageResult;
        private readonly SetupDunnagePart? _imageSearchPart;
        private readonly IReadOnlyList<SetupDunnagePart>? _notesParts;
        private readonly string? _scrapDialogResult;

        public TestableSetupDunnageTypeViewModel(
            bool confirmNoDunnageResult,
            SetupDunnagePart? imageSearchPart,
            INavigationService navigationService,
            ISetupWorkflowService workflowService,
            IDunnageWorkflowService dunnageWorkflowService,
            ISetupDialogService dialogService,
            IReadOnlyList<SetupDunnagePart>? notesParts = null,
            string? scrapDialogResult = null)
            : base(navigationService, workflowService, dunnageWorkflowService, dialogService)
        {
            _confirmNoDunnageResult = confirmNoDunnageResult;
            _imageSearchPart = imageSearchPart;
            _notesParts = notesParts;
            _scrapDialogResult = scrapDialogResult;
        }

        public string? RequestedNotesWorkOrder { get; private set; }

        public string? RequestedNotesSequence { get; private set; }

        public IReadOnlyList<SetupScrapNameMatch>? RequestedScrapMatches { get; private set; }

        protected override Task<bool> ConfirmNoDunnageAsync() => Task.FromResult(_confirmNoDunnageResult);

        protected override Task<SetupDunnagePart?> ShowImageSearchDialogAsync() => Task.FromResult(_imageSearchPart);

        protected override Task<IReadOnlyList<SetupDunnagePart>?> ShowWorkOrderNotesDialogAsync(
            string normalizedWorkOrder,
            string sequenceNumber)
        {
            RequestedNotesWorkOrder = normalizedWorkOrder;
            RequestedNotesSequence = sequenceNumber;
            return Task.FromResult(_notesParts);
        }

        protected override Task<string?> ShowScrapCheckDialogAsync(IReadOnlyList<SetupScrapNameMatch> matches)
        {
            RequestedScrapMatches = matches;
            return Task.FromResult(_scrapDialogResult);
        }
    }

    private sealed class StubSetupWorkflowService : ISetupWorkflowService
    {
        public StubSetupWorkflowService(SetupWorkflowState state)
        {
            State = state;
        }

        public SetupWorkflowState State { get; }

        public bool HasUnsavedChanges => State.HasUnsavedChanges;

        public SetupScrapCheckResult ScrapCheckResult { get; set; } = new();

        /// <summary>When set, the add-dunnage call answers with this result instead of adding the part.</summary>
        public SetupSelectionResult? AddDunnageResultOverride { get; set; }

        public Task ResetAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<SetupLookupResult> SearchWorkOrderAsync(string workOrderInput, CancellationToken cancellationToken = default) =>
            Task.FromResult(new SetupLookupResult { Success = true });

        public Task<SetupSelectionResult> SelectPartAsync(string partNumber, CancellationToken cancellationToken = default) =>
            Task.FromResult(new SetupSelectionResult { Success = true });

        public Task<SetupSelectionResult> SelectSequenceAsync(string sequenceNumber, CancellationToken cancellationToken = default) =>
            Task.FromResult(new SetupSelectionResult { Success = true });

        public Task<SetupSelectionResult> SelectDunnageTypeAsync(string dunnageTypeId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new SetupSelectionResult { Success = true });

        public Task<SetupSelectionResult> SelectDunnagePartAsync(string dunnagePartId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new SetupSelectionResult { Success = true });

        public Task<SetupSelectionResult> AddDunnagePartToPairAsync(SetupDunnagePart part, CancellationToken cancellationToken = default)
        {
            if (AddDunnageResultOverride is { } refused && !refused.Success)
            {
                return Task.FromResult(refused);
            }

            if (part is not null && !State.SelectedDunnageParts.Any(existing => existing.Id == part.Id))
            {
                State.SelectedDunnageParts.Add(part);
            }

            return Task.FromResult(AddDunnageResultOverride ?? new SetupSelectionResult { Success = true, Message = $"Dunnage part '{part?.DisplayName}' added to the job." });
        }

        public Task<SetupSelectionResult> RemoveDunnagePartAsync(string dunnagePartId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new SetupSelectionResult { Success = true });

        public Task<SetupSelectionResult> RemoveAllDunnageForTypeAsync(string dunnageTypeId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new SetupSelectionResult { Success = true });

        public Task<SetupSelectionResult> ClearAllDunnageForPairAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new SetupSelectionResult { Success = true });

        public Task<SetupSaveResult> SaveAsync(bool forceReplace = false, CancellationToken cancellationToken = default) =>
            Task.FromResult(new SetupSaveResult { Success = true });

        public Task<SetupScrapCheckResult> CheckWorkOrderScrapAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(ScrapCheckResult);
    }

    private sealed class RecordingNavigationService : INavigationService
    {
        public event MTM_Waitlist.Module_Core.Contracts.Services.NavigationCompletedEventHandler? Navigated
        {
            add { }
            remove { }
        }

        public Microsoft.UI.Xaml.Controls.Frame? Frame
        {
            get => null;
            set { }
        }

        public bool CanGoBack => false;

        public int NavigateCount { get; private set; }

        public string? LastPageKey { get; private set; }

        public bool GoBack() => false;

        public bool NavigateTo(string pageKey, object? parameter = null, bool clearNavigation = false)
        {
            NavigateCount++;
            LastPageKey = pageKey;
            return true;
        }

        public void SetListDataItemForNextConnectedAnimation(object item)
        {
        }
    }
}
