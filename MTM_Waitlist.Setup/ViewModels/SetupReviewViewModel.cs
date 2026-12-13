using System.Collections.ObjectModel;
using System.Globalization;
using System.Runtime.InteropServices;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Contracts.ViewModels;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Setup.Contracts.Services;
using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Module_Shared.Helpers;

namespace MTM_Waitlist.Module_Setup.ViewModels;

public partial class SetupReviewViewModel : ObservableRecipient, INavigationAware
{
    private readonly INavigationService _navigationService;
    private readonly ISetupWorkflowService _workflowService;
    private readonly IAppWindowProvider _appWindowProvider;

    /// <summary>
    /// The reader this review resolves each subordinate part's picture through, before the rows are drawn. The rows
    /// stay grouped by family exactly as they were; what each row gains is the <b>part's own</b> picture, never the
    /// family's artwork (FR-014, FR-015, FR-018). Null on a headless host, which leaves every row on the one shared
    /// placeholder.
    /// </summary>
    private readonly IPartPictureResolver? _partPictureResolver;

    [ObservableProperty]
    public partial string StatusMessage
    {
        get; set;
    } = string.Empty;

    [ObservableProperty]
    public partial bool IsSaving
    {
        get; set;
    }

    public Visibility ReplacementConfirmationVisibility => State.RequiresReplacementConfirmation ? Visibility.Visible : Visibility.Collapsed;

    public Visibility ConfirmButtonVisibility => State.RequiresReplacementConfirmation ? Visibility.Collapsed : Visibility.Visible;

    public SetupWorkflowState State => _workflowService.State;

    public ObservableCollection<SetupSubordinatePart> SubordinateParts => State.SubordinateParts;

    public ObservableCollection<SetupDunnagePart> DunnagePairAssignments => State.SelectedDunnageParts;

    private IReadOnlyList<SetupDunnageAssignmentDisplay> _dunnageAssignmentDisplays = [];
    private IReadOnlyList<SetupSubordinatePartGroup> _subordinatePartGroups = [];

    public IReadOnlyList<SetupDunnageAssignmentDisplay> DunnageAssignmentDisplays => _dunnageAssignmentDisplays;

    public IReadOnlyList<SetupSubordinatePartGroup> SubordinatePartGroups => _subordinatePartGroups;

    /// <summary>
    /// Rebuilds the two grouped lists the page draws. Both read the workflow state afresh, so the review shows what
    /// was actually selected rather than what an earlier visit left behind.
    /// </summary>
    private void RefreshReviewCollections()
    {
        _dunnageAssignmentDisplays = State.SelectedDunnageParts
            .GroupBy(part => string.IsNullOrWhiteSpace(part.PartNumber) ? part.DisplayName : part.PartNumber, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .Select(part => new SetupDunnageAssignmentDisplay
            {
                PartNumber = part.PartNumber,
                DisplayName = string.IsNullOrWhiteSpace(part.DisplayName) ? part.PartNumber : part.DisplayName,
                IconGlyph = ResolveTypeIconGlyph(part.TypeId)
            })
            .OrderBy(item => item.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        _subordinatePartGroups = State.SubordinateParts
            .GroupBy(part => string.IsNullOrWhiteSpace(part.Category) ? "Other" : part.Category)
            .OrderBy(group => group.Key)
            .Select(group => new SetupSubordinatePartGroup
            {
                Category = group.Key,
                Parts = group.ToArray()
            })
            .ToArray();
    }

    public string PageTitle => "Setup_Review.Title".GetLocalized();

    public string ProgressText => "Setup_Progress.Step5".GetLocalized();

    public string SelectedDunnageSummary => State.SelectedDunnageSummary;

    /// <summary>
    /// Whether the operation consumes any subordinate parts, which decides whether the review draws the list or says
    /// there are none. An empty card reads as a fault; a stated absence does not.
    /// </summary>
    public bool HasSubordinateParts => State.SubordinateParts.Count > 0;

    /// <summary>Whether the review has an empty subordinate-parts section to explain instead of a list.</summary>
    public bool HasNoSubordinateParts => !HasSubordinateParts;

    /// <summary>How many subordinate parts the operation consumes, as the section header states it.</summary>
    /// <remarks>
    /// The key is the one the markup asks for, suffix included: MakePri stores a name containing a dot as a subtree
    /// and a resource, so a second dot-less key beside this one cannot be declared in the same file (PRI175).
    /// </remarks>
    public string SubordinatePartsCountLabel => string.Format(
        CultureInfo.CurrentCulture,
        "Setup_Review_Section_SubordinateParts_Count.Text".GetLocalized(),
        State.SubordinateParts.Count);

    /// <summary>Whether the setup is paired with any dunnage, which decides whether the section draws a list.</summary>
    public bool HasDunnageAssignments => State.SelectedDunnageParts.Count > 0;

    /// <summary>Whether the review has an empty dunnage section to explain instead of a list.</summary>
    public bool HasNoDunnageAssignments => !HasDunnageAssignments;

    /// <summary>
    /// The scrap type saved with this pair, or the words for not having one. The section is named for dunnage and
    /// scrap, so the scrap type is stated rather than left to be discovered on the edit screen.
    /// </summary>
    public string ScrapTypeDisplay => string.IsNullOrWhiteSpace(State.SelectedScrapType)
        ? "Setup_Review_Scrap_None.Text".GetLocalized()
        : State.SelectedScrapType;

    public SetupReviewViewModel(
        INavigationService navigationService,
        ISetupWorkflowService workflowService,
        IAppWindowProvider appWindowProvider,
        IPartPictureResolver? partPictureResolver = null)
    {
        _navigationService = navigationService;
        _workflowService = workflowService;
        _appWindowProvider = appWindowProvider;
        _partPictureResolver = partPictureResolver;
    }

    public async Task OnNavigatedToAsync(object parameter)
    {
        StatusMessage = State.StatusMessage;

        // Every subordinate part's picture is resolved here, where the resolver is in hand, and carried on the
        // row (FR-018).
        foreach (var part in State.SubordinateParts)
        {
            part.ImagePath = await ResolvePartPictureAsync(part.PartNumber).ConfigureAwait(true);
        }

        RefreshReviewCollections();

        OnPropertyChanged(nameof(PageTitle));
        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(SubordinatePartGroups));
        OnPropertyChanged(nameof(HasSubordinateParts));
        OnPropertyChanged(nameof(HasNoSubordinateParts));
        OnPropertyChanged(nameof(SubordinatePartsCountLabel));
        OnPropertyChanged(nameof(DunnageAssignmentDisplays));
        OnPropertyChanged(nameof(HasDunnageAssignments));
        OnPropertyChanged(nameof(HasNoDunnageAssignments));
        OnPropertyChanged(nameof(ScrapTypeDisplay));
        OnPropertyChanged(nameof(ReplacementConfirmationVisibility));
        OnPropertyChanged(nameof(ConfirmButtonVisibility));
        OnPropertyChanged(nameof(SelectedDunnageSummary));
        OnPropertyChanged(nameof(DunnageAssignmentDisplays));
    }

    /// <summary>The part's picture, or the one shared placeholder when the part cannot be pictured (FR-014, FR-015).</summary>
    private async Task<string> ResolvePartPictureAsync(string? partNumber)
    {
        if (_partPictureResolver is null || string.IsNullOrWhiteSpace(partNumber))
        {
            return ImagePicturePolicy.NoImagePath;
        }

        try
        {
            var resolved = await _partPictureResolver
                .ResolvePartPicturePathAsync(PartPictureLayout.VisualPartScope, partNumber.Trim())
                .ConfigureAwait(true);

            return string.IsNullOrWhiteSpace(resolved) ? ImagePicturePolicy.NoImagePath : resolved;
        }
        catch (Exception ex)
        {
            AppLog.Error(
                "SetupReview",
                ex,
                $"Resolving the picture for part '{partNumber}' failed; the row will draw the no-image placeholder.");
            return ImagePicturePolicy.NoImagePath;
        }
    }

    public void OnNavigatedFrom()
    {
    }

    [RelayCommand]
    private void Edit()
    {
        _navigationService.GoBack();
    }

    [RelayCommand]
    private async Task ConfirmAsync()
    {
        IsSaving = true;
        try
        {
            var result = await _workflowService.SaveAsync(false).ConfigureAwait(true);
            StatusMessage = result.Message;
            State.RequiresReplacementConfirmation = result.RequiresReplacementConfirmation;
            OnPropertyChanged(nameof(ReplacementConfirmationVisibility));
            OnPropertyChanged(nameof(ConfirmButtonVisibility));

            if (result.RequiresReplacementConfirmation)
            {
                return;
            }

            State.StatusMessage = result.Message;
            NavigateToCompletion(result.Success, result.Message);
        }
        finally
        {
            IsSaving = false;
        }
    }

    [RelayCommand]
    private async Task ReplaceAsync()
    {
        IsSaving = true;
        try
        {
            var result = await _workflowService.SaveAsync(true).ConfigureAwait(true);
            StatusMessage = result.Message;
            State.RequiresReplacementConfirmation = false;
            OnPropertyChanged(nameof(ReplacementConfirmationVisibility));
            OnPropertyChanged(nameof(ConfirmButtonVisibility));
            State.StatusMessage = result.Message;
            NavigateToCompletion(result.Success, result.Message);
        }
        finally
        {
            IsSaving = false;
        }
    }

    [RelayCommand]
    private void CancelReplacement()
    {
        State.RequiresReplacementConfirmation = false;
        OnPropertyChanged(nameof(ReplacementConfirmationVisibility));
        OnPropertyChanged(nameof(ConfirmButtonVisibility));
    }

    private string ResolveTypeIconGlyph(string typeId)
    {
        var type = State.DunnageTypes.FirstOrDefault(candidate => string.Equals(candidate.Id, typeId, StringComparison.OrdinalIgnoreCase));
        return string.IsNullOrWhiteSpace(type?.IconGlyph) ? "\uE8B7" : type.IconGlyph;
    }

    private void NavigateToCompletion(bool success, string message)
    {
        var navigationData = new SetupCompletionNavigationData
        {
            Success = success,
            Message = message,
        };

        try
        {
            _ = _navigationService.NavigateTo(SetupRoutes.Completion, navigationData);
        }
        catch (COMException ex)
        {
            AppLog.Error("SetupReviewVm", ex, "NavigateTo completion threw COMException. Retrying on dispatcher queue.");

            var dispatcherQueue = _appWindowProvider.MainWindow.DispatcherQueue;
            if (dispatcherQueue is not null)
            {
                _ = dispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
                {
                    _ = _navigationService.NavigateTo(SetupRoutes.Completion, navigationData);
                });
            }
        }
    }
}

public sealed class SetupDunnageAssignmentDisplay
{
    public string DisplayName { get; set; } = string.Empty;

    public string PartNumber { get; set; } = string.Empty;

    public string IconGlyph { get; set; } = "\uE8B7";
}
