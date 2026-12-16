using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Microsoft.UI.Xaml;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Contracts.ViewModels;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Module_Settings.Services;
using MTM_Waitlist.Module_Waitlist.Models;
using MTM_Waitlist.Module_Waitlist.Services;

namespace MTM_Waitlist.Module_Waitlist.ViewModels;

/// <summary>
/// Category step of the New Request wizard — the second step, between the work centre and the Item. It binds the
/// Categories that would offer at least one Item to the requesting job, so a Category that would open an empty
/// Item step is never offered (FR-002, SC-005), and it resolves the job's availability snapshot here — between
/// the Category and the Item step — so the Item list is filtered before it is built (contract §3).
/// </summary>
/// <remarks>
/// The type and subtype stages are gone (FR-003): the step asks for an umbrella Category and nothing else, and
/// the wizard then asks for the Item on its own step.
/// <para>
/// The Other Category states the whole request as a description on this step, the way the generic request's
/// category step does: it has one Item and no choice, so its Item step could only ask the question this step can
/// ask instead. Choosing it shows the description box and a Continue button here, and the answer recorded is the
/// Other Item itself.
/// </para>
/// </remarks>
public partial class NewRequestJobTypeViewModel : ObservableRecipient, INavigationAware
{
    /// <summary>The Item code the Other Category records, which is the description itself.</summary>
    public const string OtherItemCode = "other";

    private readonly INavigationService _navigationService;
    private readonly INewRequestFlowService _flowService;
    private readonly ICoilAvailabilityService _coilAvailabilityService;
    private readonly IRequestItemConfigurationService _configurationService;

    private NewRequestFlowState? _state;
    private RequestItemConfiguration? _otherConfiguration;
    private RequestCategory? _selectedCategory;

    [ObservableProperty]
    public partial string WorkCenterText
    {
        get; set;
    } = string.Empty;

    /// <summary>The description the Other Category asks for, as it is typed.</summary>
    [ObservableProperty]
    public partial string Description
    {
        get; set;
    } = string.Empty;

    /// <summary>True when the Other Item's configuration cannot be used and the step has stopped to say so.</summary>
    [ObservableProperty]
    public partial bool IsUnavailableVisible
    {
        get; set;
    }

    [ObservableProperty]
    public partial string UnavailableMessage
    {
        get; set;
    } = string.Empty;

    [ObservableProperty]
    public partial bool IsLoading
    {
        get; set;
    }

    [ObservableProperty]
    public partial bool IsLoadFailed
    {
        get; set;
    }

    [ObservableProperty]
    public partial bool IsCoilBannerVisible
    {
        get; set;
    }

    [ObservableProperty]
    public partial string CoilBannerText
    {
        get; set;
    } = string.Empty;

    /// <summary>Prompt shown under the header.</summary>
    [ObservableProperty]
    public partial string PromptText
    {
        get; set;
    } = NewRequestItemViewModel.ResolveCategoryPrompt();

    /// <summary>The Categories this job actually supports, in canonical order.</summary>
    public ObservableCollection<NewRequestPickerTile> Options { get; } = new();

    /// <summary>Whether the chosen Category asks for its description on this step instead of offering Items.</summary>
    public bool IsDescriptionAsked => _selectedCategory == RequestCategory.Other;

    /// <summary>
    /// The question the description answers, in the stored row's own words when it was read, and in the approved
    /// words it ships with when it was not.
    /// </summary>
    public string DescriptionPrompt =>
        string.IsNullOrWhiteSpace(UsableOtherConfiguration?.PromptText)
            ? ResolveDescriptionPromptFallback()
            : UsableOtherConfiguration!.PromptText!;

    /// <summary>The longest description the stored row accepts, or 0 when it sets no ceiling.</summary>
    public int DescriptionMaxLength => UsableOtherConfiguration?.MaxLength ?? 200;

    /// <summary>The shortest description the stored row accepts.</summary>
    public int DescriptionMinLength => Math.Max(0, UsableOtherConfiguration?.MinLength ?? 5);

    /// <summary>Whether the description is owed, so the step can say why it will not move on.</summary>
    public bool IsDescriptionIncomplete => IsDescriptionAsked && !IsDescriptionComplete;

    /// <summary>The note shown while the description is unanswered, worded for the person writing it.</summary>
    public string AnswerIncompleteText => ResolveAnswerIncompleteText();

    /// <summary>Whether the description block is drawn at all.</summary>
    public Visibility QuestionVisibility => IsDescriptionAsked ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Whether the note saying the description is owed is drawn.</summary>
    public Visibility IncompleteVisibility => IsDescriptionIncomplete ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    /// Whether the step draws its Continue button: only for the Category that asks a question here. Every other
    /// Category's card is the way on, so Continue appears beside the Other description alone.
    /// </summary>
    public bool ShowsContinue => IsDescriptionAsked;

    private RequestItemConfiguration? UsableOtherConfiguration =>
        _otherConfiguration is { IsAvailable: true } configuration ? configuration : null;

    private bool IsDescriptionComplete
    {
        get
        {
            var trimmed = Description.Trim();

            return trimmed.Length >= DescriptionMinLength
                && (DescriptionMaxLength <= 0 || trimmed.Length <= DescriptionMaxLength);
        }
    }

    public NewRequestJobTypeViewModel(
        INavigationService navigationService,
        INewRequestFlowService flowService,
        ICoilAvailabilityService coilAvailabilityService,
        IRequestItemConfigurationService configurationService)
    {
        _navigationService = navigationService;
        _flowService = flowService;
        _coilAvailabilityService = coilAvailabilityService;
        _configurationService = configurationService;
    }

    public async Task OnNavigatedToAsync(object parameter)
    {
        if (parameter is not NewRequestFlowState state)
        {
            _navigationService.GoBack();
            return;
        }

        _state = state;

        // Returning from the review step restores the description that was written here, so it can be corrected
        // without retyping it; arriving from the work-centre step starts this step clean.
        var resumedDescription = string.Equals(
                state.Category?.ToString(),
                RequestCategory.Other.ToString(),
                StringComparison.OrdinalIgnoreCase)
            && string.Equals(state.Item?.Id, OtherItemCode, StringComparison.OrdinalIgnoreCase)
                ? state.InputValue ?? string.Empty
                : null;

        _selectedCategory = null;
        Description = string.Empty;
        IsUnavailableVisible = false;
        UnavailableMessage = string.Empty;
        state.Category = null;
        state.Item = null;
        state.ItemConfiguration = null;
        WorkCenterText = $"Work Center: {state.WorkCenter}";
        await LoadCategoriesAsync().ConfigureAwait(true);

        if (resumedDescription is not null
            && Options.FirstOrDefault(option => option.Category == RequestCategory.Other) is { } otherOption)
        {
            SelectOption(otherOption);
            Description = resumedDescription;
        }
    }

    public void OnNavigatedFrom()
    {
    }

    /// <summary>
    /// Resolves the job's availability snapshot and binds the Categories that would offer at least one Item to
    /// it. The snapshot is resolved <b>here</b> — between the Category and the Item step — which is what makes the
    /// check run before the Item list is built rather than after an Item has been offered (FR-002, contract §3).
    /// </summary>
    private async Task LoadCategoriesAsync()
    {
        IsLoading = true;
        IsLoadFailed = false;
        try
        {
            var workCenter = _state?.WorkCenter?.Trim() ?? string.Empty;

            var availability = await _flowService.ResolveAvailabilityAsync(workCenter).ConfigureAwait(true);
            if (_state is not null)
            {
                _state.Availability = availability;
            }

            // Up-front coil readout: show the coil on the job before the worker chooses a category. A job with
            // no coil gets no banner at all, so the step never announces an absence.
            var coil = await _coilAvailabilityService.GetCoilForJobAsync(workCenter).ConfigureAwait(true);
            var showCoil = coil.HasCoil && !string.IsNullOrWhiteSpace(coil.CoilNumber);
            IsCoilBannerVisible = showCoil;
            CoilBannerText = showCoil
                ? $"Current coil {coil.CoilNumber} - {coil.Description} - {coil.QuantityOnHand} on hand - {coil.AverageWeight}"
                : string.Empty;

            Options.Clear();
            foreach (var category in _flowService.GetVisibleCategories(availability))
            {
                var itemCount = _flowService.GetVisibleItems(category, availability).Count;
                Options.Add(new NewRequestPickerTile
                {
                    Name = NewRequestItemViewModel.ResolveCategoryName(category),
                    Summary = itemCount == 1 ? "1 option" : $"{itemCount} options",
                    IconGlyph = NewRequestCategoryGlyphs.For(category),
                    Category = category,
                });
            }

            await LoadOtherQuestionAsync().ConfigureAwait(true);
            NotifyDescriptionChanged();

            AppLog.Info("NewRequestJobType", $"Category step for work center '{workCenter}' bound {Options.Count} category(ies).");
        }
        catch (Exception ex)
        {
            AppLog.Error("NewRequestJobType", ex, "Failed to load the request categories.");
            IsLoadFailed = true;
            _otherConfiguration = null;
            Options.Clear();
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Read the question the Other Category asks, so the step asks it in the stored row's own words and holds the
    /// answer to the length that row declares. A read that fails leaves the approved wording and limits in place.
    /// </summary>
    private async Task LoadOtherQuestionAsync()
    {
        try
        {
            _otherConfiguration = await _configurationService
                .GetConfigurationAsync(OtherItemCode)
                .ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            AppLog.Error(
                "NewRequestJobType",
                ex,
                "Reading the Other item's configuration failed; the approved wording and limits are used.");
            _otherConfiguration = null;
        }
    }

    /// <summary>
    /// Records the Category and moves to its Item step. Nothing is chosen on the requester's behalf: the Item is
    /// its own step, so an Item this job does not support can never be offered and then refused.
    /// </summary>
    /// <summary>Choose the card that was clicked, when the click landed on one.</summary>
    /// <param name="item">The item the grid reported as clicked.</param>
    public void SelectFromItem(object? item) => SelectOption(item as NewRequestPickerTile);

    [RelayCommand]
    private void SelectOption(NewRequestPickerTile? tile)
    {
        if (_state is null || tile?.Category is not { } category)
        {
            return;
        }

        // The clicked card carries the choice, the way the generic flow's category cards do: the grid keeps no
        // selection of its own, so every card is marked explicitly.
        foreach (var option in Options)
        {
            option.IsSelected = ReferenceEquals(option, tile);
        }

        _selectedCategory = category;
        IsUnavailableVisible = false;
        UnavailableMessage = string.Empty;

        _state.Category = category;
        _state.Item = null;
        _state.ItemConfiguration = null;
        _state.InputValue = null;
        _state.SelectedDunnagePart = null;

        AppLog.Info("NewRequestJobType", $"Selected category '{category}' for work center '{_state.WorkCenter}'.");
        NotifyDescriptionChanged();

        // The Other Category asks its description here rather than on an Item step that has nothing to choose;
        // every other Card is the whole choice and leaves for its Item step.
        if (IsDescriptionAsked)
        {
            return;
        }

        _navigationService.NavigateTo(NewRequestStepRoutes.Item, _state);
    }

    /// <summary>
    /// Leave the Other Category with the description that was written here: the description is the Other Item's
    /// answer, so the Item and its configuration are recorded with it and the review step follows directly.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanContinue))]
    private void Continue()
    {
        if (_state is null || !IsDescriptionAsked || !IsDescriptionComplete)
        {
            return;
        }

        if (_otherConfiguration is not { IsAvailable: true } configuration)
        {
            IsUnavailableVisible = true;
            UnavailableMessage = _otherConfiguration is { UnavailableMessage.Length: > 0 }
                ? _otherConfiguration.UnavailableMessage
                : RequestItemConfigurationSet.ResolveUnavailableMessage();
            return;
        }

        var otherItem = _flowService
            .GetVisibleItems(RequestCategory.Other, _state.Availability)
            .FirstOrDefault(item => string.Equals(item.Id, OtherItemCode, StringComparison.OrdinalIgnoreCase));
        if (otherItem is null)
        {
            IsUnavailableVisible = true;
            UnavailableMessage = RequestItemConfigurationSet.ResolveUnavailableMessage();
            return;
        }

        _state.Item = otherItem;
        _state.ItemConfiguration = configuration;
        _state.InputValue = Description.Trim();
        IsUnavailableVisible = false;
        UnavailableMessage = string.Empty;

        AppLog.Info("NewRequestJobType", $"Recorded Other request for work center '{_state.WorkCenter}'.");
        _navigationService.NavigateTo(NewRequestStepRoutes.Summary, _state);
    }

    private bool CanContinue() => IsDescriptionAsked && IsDescriptionComplete;

    partial void OnDescriptionChanged(string value) => NotifyDescriptionChanged();

    /// <summary>Tell the description block, its note and Continue what the chosen Category now asks.</summary>
    private void NotifyDescriptionChanged()
    {
        OnPropertyChanged(nameof(IsDescriptionAsked));
        OnPropertyChanged(nameof(DescriptionPrompt));
        OnPropertyChanged(nameof(DescriptionMaxLength));
        OnPropertyChanged(nameof(DescriptionMinLength));
        OnPropertyChanged(nameof(IsDescriptionIncomplete));
        OnPropertyChanged(nameof(AnswerIncompleteText));
        OnPropertyChanged(nameof(QuestionVisibility));
        OnPropertyChanged(nameof(IncompleteVisibility));
        OnPropertyChanged(nameof(ShowsContinue));
        ContinueCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// The question's approved words, resolved through the resource mechanism so a missing entry shows them rather
    /// than a resource key.
    /// </summary>
    private static string ResolveDescriptionPromptFallback()
    {
        const string Key = "NewRequest_Category_Other_Prompt.Text";
        const string Approved = "Enter a short description";

        var localized = Key.GetLocalized();

        return string.IsNullOrWhiteSpace(localized) || string.Equals(localized, Key, StringComparison.Ordinal)
            ? Approved
            : localized;
    }

    private static string ResolveAnswerIncompleteText()
    {
        const string Key = "NewRequest_Category_Other_AnswerIncomplete.Text";
        const string Approved = "Answer the question above to continue.";

        var localized = Key.GetLocalized();

        return string.IsNullOrWhiteSpace(localized) || string.Equals(localized, Key, StringComparison.Ordinal)
            ? Approved
            : localized;
    }

    [RelayCommand]
    private void Back() => _navigationService.GoBack();
}
