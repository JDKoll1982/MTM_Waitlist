using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Microsoft.UI.Xaml;

using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Core.Services;

namespace MTM_Waitlist.GenericRequest.ViewModels;

/// <summary>
/// The die step: a search of Infor Visual, then the die or dies the request needs.
/// </summary>
/// <remarks>
/// <para>
/// A generic request has no job to read a die from, so this step is the search itself (020 FR-001). It asks the seam
/// one question and the answer says which of the three presentations to draw, so a term that matched nothing is told
/// apart from a source that could not be asked without the screen guessing at either.
/// </para>
/// <para>
/// A tap marks a die rather than leaving the step: a request may need several, and each one becomes its own request
/// (FR-010). A die already marked stays marked when a later search returns it, so narrowing a search never quietly
/// drops a choice.
/// </para>
/// <para>
/// One match is offered by default (FR-006), but it is not a choice the requester made: it is dropped when a later
/// search no longer returns it, and clicking another die replaces it instead of adding to it. Without that, the
/// first match of an intermediate term typed on the way to a search silently stayed in the request.
/// </para>
/// </remarks>
public sealed partial class GenericRequestDieViewModel : GenericRequestStepViewModel
{
    private readonly IGenericRequestStepData _data;

    /// <summary>Every die the requester has marked, in the order they marked them.</summary>
    private readonly List<GenericRequestDieOption> _chosen = new();

    /// <summary>
    /// The die offered automatically as the current search's default, or empty when none is. It is a default and
    /// not a requester's choice, so it yields to a click on another die and is dropped when a search stops
    /// returning it.
    /// </summary>
    private string _defaultDieNumber = string.Empty;

    /// <summary>
    /// The die the running job carries, waiting to be proved by the search. It is a candidate, not a choice, so a die
    /// the search does not return leaves nothing chosen (FR-010).
    /// </summary>
    private string _pendingJobDie = string.Empty;

    /// <summary>
    /// Which search is the current one. A read that lands after a later one describes a term the person has already
    /// typed past, so its answer is dropped rather than drawn.
    /// </summary>
    private int _searchGeneration;

    /// <summary>The term the last search asked Infor Visual about, so leaving the box twice does not ask twice.</summary>
    private string _lastReadTerm = string.Empty;

    /// <summary>Whether the fuzzy part list is on screen, waiting for the requester to state the exact part.</summary>
    private bool _showingParts;

    /// <summary>The exact part the requester chose, or empty while a fuzzy term is still being narrowed.</summary>
    private string _selectedPartNumber = string.Empty;

    public GenericRequestDieViewModel(IGenericRequestStepData data, IGenericRequestNavigator navigator)
        : base(navigator)
    {
        ArgumentNullException.ThrowIfNull(data);

        _data = data;
        SearchCommand = new AsyncRelayCommand(LoadAsync);

        // Nothing has been asked yet, so nothing may be claimed. A step starts in the loading state, and the frame
        // hides a step's body behind any settled presentation that is not populated — which is what left this
        // screen showing "No die in Infor Visual matches that search" before anybody had searched, with the search
        // box hidden along with the body and no way to ask anything at all. Starting settled and populated keeps
        // the box on screen, and the list simply holds nothing until the first search.
        Presentation = GenericRequestPresentation.Populated;
    }

    public override GenericRequestStep Step => GenericRequestStep.Die;

    public override string TitleKey => "GenericRequest_Die_Title.Text";

    public override string IntroKey => "GenericRequest_Die_Intro.Text";

    public override string EmptyKey => "GenericRequest_Die_Empty.Text";

    /// <summary>
    /// How many characters the requester has to type before Infor Visual is asked. A read per keystroke would be a
    /// plant-system connection per letter, which is the same rule the part step's search follows.
    /// </summary>
    private const int MinimumSearchLength = 2;

    /// <summary>Run the search again with the text as typed.</summary>
    public IAsyncRelayCommand SearchCommand { get; }

    /// <summary>
    /// Mark or unmark one die, which is what clicking its card does. A request may need several dies, so the card is
    /// a mark rather than the step's single selection (FR-010).
    /// </summary>
    [RelayCommand]
    private void ToggleDie(GenericRequestDieOption? option)
    {
        if (option is null)
        {
            return;
        }

        // A click is the requester's own choice. When the only die held is the default the search offered and the
        // click is on another card, the click replaces that default rather than adding to a die nobody chose.
        if (!option.IsSelected
            && _defaultDieNumber.Length > 0
            && _chosen.Count == 1
            && !SameDie(option.DieNumber, _defaultDieNumber))
        {
            var offered = _chosen[0];
            _defaultDieNumber = string.Empty;
            offered.IsSelected = false;
        }
        else
        {
            _defaultDieNumber = string.Empty;
        }

        // Flipping the flag raises the option's own change notification, which is what records the choice; the same
        // path a checkbox used to take, kept so the choice is recorded in exactly one place.
        option.IsSelected = !option.IsSelected;
    }

    /// <summary>The dies this search matched, each one a choice.</summary>
    public ObservableCollection<GenericRequestDieOption> Options { get; } = new();

    /// <summary>The parts a fuzzy term matched, each one the exact number the requester can select.</summary>
    public ObservableCollection<GenericRequestDiePartOption> PartOptions { get; } = new();

    /// <summary>Whether the step is asking which exact part is meant, before its dies are shown.</summary>
    public bool IsChoosingPart => _showingParts;

    public Visibility PartListVisibility => _showingParts ? Visibility.Visible : Visibility.Collapsed;

    public Visibility DieListVisibility => _showingParts ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>The line asking for the exact part while the fuzzy part results are on screen.</summary>
    public string StageInstructionText => _showingParts
        ? "GenericRequest_Die_ChoosePart.Text".GetLocalized()
        : string.Empty;

    public bool HasStageInstruction => StageInstructionText.Length > 0;

    /// <summary>The exact part whose dies are now on screen, or empty when no part was picked.</summary>
    public string SelectedPartText => !_showingParts && _selectedPartNumber.Length > 0
        ? string.Format(
            CultureInfo.CurrentCulture,
            "GenericRequest_Die_SelectedPart.Text".GetLocalized(),
            _selectedPartNumber)
        : string.Empty;

    public bool HasSelectedPart => SelectedPartText.Length > 0;

    /// <summary>
    /// Select the exact part behind the card that was clicked, then show the dies associated with it.
    /// </summary>
    /// <param name="item">The part the grid reported as clicked.</param>
    public void SelectPartFromItem(object? item) => _ = SelectPartAsync(item as GenericRequestDiePartOption);

    /// <summary>State the exact part and load the dies associated with it.</summary>
    public Task SelectPartAsync(GenericRequestDiePartOption? part)
    {
        if (part is null || part.PartNumber.Length == 0)
        {
            return Task.CompletedTask;
        }

        _selectedPartNumber = part.PartNumber;
        _showingParts = false;
        SearchText = part.PartNumber;
        NotifyStageChanged();
        return LoadAsync();
    }

    /// <summary>
    /// Mark or unmark the die behind the card that was clicked, when the click landed on one.
    /// </summary>
    /// <param name="item">The item the grid reported as clicked.</param>
    public void ToggleFromItem(object? item) => ToggleDie(item as GenericRequestDieOption);

    /// <summary>
    /// Take the term the requester has typed so far without asking the plant. The reads happen on Enter and when the
    /// box loses focus, which are the two moments the requester is done typing.
    /// </summary>
    /// <param name="text">What the box holds now.</param>
    public void NoteTypedTerm(string text) => SearchText = text;

    /// <summary>
    /// Ask the plant about the term when the box loses focus, so a requester who types and then clicks elsewhere
    /// still gets the matches without a per-keystroke read.
    /// </summary>
    /// <returns>A task that completes when the read has landed.</returns>
    /// <remarks>
    /// Only a term the step has not already asked about is read, so moving focus out after a search does not repeat
    /// the same question. A read still in flight is not short-circuited: a newer term is what the step waits for.
    /// </remarks>
    public Task SearchOnFocusLostAsync()
    {
        var term = SearchText.Trim();

        if (term.Length == 0)
        {
            _lastReadTerm = string.Empty;
            ClearBlankSearchState();
            return Task.CompletedTask;
        }

        if (term.Length < MinimumSearchLength)
        {
            return Task.CompletedTask;
        }

        return !IsLoading && string.Equals(term, _lastReadTerm, StringComparison.Ordinal)
            ? Task.CompletedTask
            : LoadAsync();
    }

    /// <summary>What the requester typed, which a failed read keeps so the retry asks the same question.</summary>
    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    /// <summary>How many dies this search matched, drawn above the list so a partial list cannot pass for a full one.</summary>
    [ObservableProperty]
    public partial int MatchCount { get; set; }

    /// <summary>Whether a search has been run at all, which is what makes a "nothing matched" line meaningful.</summary>
    [ObservableProperty]
    public partial bool HasSearched { get; set; }

    /// <summary>Whether the search that just ran matched no die, drawn in the step rather than in place of it.</summary>
    [ObservableProperty]
    public partial bool HasNoMatch { get; set; }

    /// <summary>
    /// What the step says when a search matched nothing, drawn beside the box that can ask again rather than in
    /// place of it: the frame's own empty state takes the body away, and the body is where the box is.
    /// </summary>
    public string NoMatchText => (_showingParts
        ? "GenericRequest_Die_PartEmpty.Text"
        : "GenericRequest_Die_Empty.Text").GetLocalized();

    /// <summary>What the box asks for, so the field says what to type before anything is typed in it.</summary>
    public string SearchPlaceholderText => "GenericRequest_Die_SearchPlaceholder.Text".GetLocalized();

    /// <summary>A search having run is what makes the hint worth drawing, so both follow it.</summary>
    partial void OnHasSearchedChanged(bool value)
    {
        OnPropertyChanged(nameof(HintText));
        OnPropertyChanged(nameof(HasHint));
    }

    /// <summary>A miss takes the hint away with it, because there is nothing left to choose from.</summary>
    partial void OnHasNoMatchChanged(bool value)
    {
        OnPropertyChanged(nameof(HintText));
        OnPropertyChanged(nameof(HasHint));
    }

    /// <summary>The match count as the step draws it, or empty when there is nothing to count.</summary>
    public string CountText => _showingParts ? PartCountText : DieCountText;

    private string DieCountText => MatchCount switch
    {
        0 => string.Empty,
        1 => "GenericRequest_Die_Count_One.Text".GetLocalized(),
        _ => string.Format(
            CultureInfo.CurrentCulture,
            "GenericRequest_Die_Count.Text".GetLocalized(),
            MatchCount),
    };

    private string PartCountText => MatchCount switch
    {
        0 => string.Empty,
        1 => "GenericRequest_Die_PartCount_One.Text".GetLocalized(),
        _ => string.Format(
            CultureInfo.CurrentCulture,
            "GenericRequest_Die_PartCount.Text".GetLocalized(),
            MatchCount),
    };

    /// <summary>Whether there is a count to draw at all.</summary>
    public bool HasCount => MatchCount > 0;

    /// <summary>
    /// The line the step shows while nothing is marked, so a Continue that cannot be pressed has its reason beside
    /// it rather than looking broken.
    /// </summary>
    /// <remarks>
    /// Only when there is something to choose from: before the first search there is no list, and after a search
    /// that matched nothing there is still no list — telling somebody to choose a die from an empty list is the kind
    /// of instruction that reads as a broken screen.
    /// </remarks>
    public string HintText => !_showingParts && HasSearched && IsPopulated && !HasNoMatch && Options.Count > 0 && _chosen.Count == 0
        ? "GenericRequest_Die_NothingChosen.Text".GetLocalized()
        : string.Empty;

    /// <summary>Whether the step has a hint to draw.</summary>
    public bool HasHint => HintText.Length > 0;

    protected override bool CanAnswer => _chosen.Count > 0 && !_showingParts;

    /// <summary>
    /// The qualifier that says these dies came from the running job, or empty when they did not or the requester has
    /// changed the choice since (FR-006, FR-007).
    /// </summary>
    public string FromJobText => Draft.JobFill is { IsDieFromJob: true } fill && IsChosen(fill.DieNumber)
        ? string.Format(
            CultureInfo.CurrentCulture,
            "GenericRequest_JobFill_FromJob.Text".GetLocalized(),
            fill.WorkOrder)
        : string.Empty;

    /// <summary>Whether the qualifier is drawn at all.</summary>
    public bool HasFromJob => FromJobText.Length > 0;

    public Visibility FromJobVisibility => HasFromJob ? Visibility.Visible : Visibility.Collapsed;

    protected override async Task LoadCoreAsync()
    {
        SeedChosenDies();

        var term = SearchText.Trim();
        var generation = ++_searchGeneration;
        _lastReadTerm = term;

        if (term.Length == 0)
        {
            // A blank box is not a question, so nothing is asked and nothing is claimed: the step stays settled
            // and populated with no dies and no line about them.
            ClearBlankSearchState();
            return;
        }

        // A chosen exact part whose dies are on screen — including a retry of a failed die read — asks for its
        // dies again rather than sending the requester back to the part list.
        if (!_showingParts && _selectedPartNumber.Length > 0 && SameDie(term, _selectedPartNumber))
        {
            await LoadDiesForTermAsync(term, generation);
            return;
        }

        if (IsDieNumberTerm(term))
        {
            _selectedPartNumber = string.Empty;
            SetShowingParts(false);
            await LoadDiesForTermAsync(term, generation);
            return;
        }

        // A part term is fuzzy until the requester states the exact part: the matching parts come first, and the
        // dies are shown only once one of them is chosen.
        _selectedPartNumber = string.Empty;
        SetShowingParts(true);
        await LoadPartsForTermAsync(term, generation);
    }

    /// <summary>
    /// Show the dies a die number or an exact selected part matches.
    /// </summary>
    private async Task LoadDiesForTermAsync(string term, int generation)
    {
        var result = await _data.ReadDiesAsync(term);

        // A read that lands after a later one describes a term the person has already typed past. Applying it would
        // put another term's dies on screen, so it is dropped.
        if (generation != _searchGeneration)
        {
            return;
        }

        ClearPartMatches();
        ClearMatches();

        DropStaleDefault(result);

        foreach (var option in result.Items)
        {
            option.IsSelected = IsChosen(option.DieNumber);
            option.PropertyChanged += OnOptionChanged;
            Options.Add(option);
        }

        AdoptFreshRows();
        AdoptPendingJobDie();
        SelectFirstWhenNothingChosen();

        MatchCount = result.Count;
        HasSearched = true;

        // A miss is drawn inside the step, beside the box that can ask again, and the step stays populated so that
        // box is still on screen. Only a read that failed takes the body away, and then with the attempt time and a
        // retry (FR-005).
        var failed = result.Presentation == GenericRequestPresentation.Unavailable;

        HasNoMatch = result.Presentation == GenericRequestPresentation.Empty;
        Presentation = failed ? GenericRequestPresentation.Unavailable : GenericRequestPresentation.Populated;
        AttemptedAtUtc = failed ? result.AttemptedAtUtc : null;

        NotifyStageChanged();
        NotifyChoiceChanged();
    }

    /// <summary>
    /// Show the parts a fuzzy term matches, so the requester can choose the exact part before its dies are read.
    /// </summary>
    private async Task LoadPartsForTermAsync(string term, int generation)
    {
        var result = await _data.ReadDiePartsAsync(term);

        if (generation != _searchGeneration)
        {
            return;
        }

        ClearMatches();
        ClearPartMatches();

        foreach (var part in result.Items)
        {
            PartOptions.Add(part);
        }

        MatchCount = result.Count;
        HasSearched = true;

        var failed = result.Presentation == GenericRequestPresentation.Unavailable;

        HasNoMatch = result.Presentation == GenericRequestPresentation.Empty;
        Presentation = failed ? GenericRequestPresentation.Unavailable : GenericRequestPresentation.Populated;
        AttemptedAtUtc = failed ? result.AttemptedAtUtc : null;

        NotifyStageChanged();
        NotifyChoiceChanged();
    }

    // Only an explicit FGT number searches dies directly. Any other term is a fuzzy part search: it shows the
    // matching parts first so the requester states the exact part before its dies are shown.
    private static bool IsDieNumberTerm(string term) =>
        term.StartsWith("FGT", StringComparison.OrdinalIgnoreCase);

    private void SetShowingParts(bool showingParts)
    {
        if (_showingParts == showingParts)
        {
            return;
        }

        _showingParts = showingParts;
        NotifyStageChanged();
    }

    private void NotifyStageChanged()
    {
        OnPropertyChanged(nameof(IsChoosingPart));
        OnPropertyChanged(nameof(PartListVisibility));
        OnPropertyChanged(nameof(DieListVisibility));
        OnPropertyChanged(nameof(StageInstructionText));
        OnPropertyChanged(nameof(HasStageInstruction));
        OnPropertyChanged(nameof(SelectedPartText));
        OnPropertyChanged(nameof(HasSelectedPart));
        OnPropertyChanged(nameof(NoMatchText));
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(HasCount));
        OnPropertyChanged(nameof(HintText));
        OnPropertyChanged(nameof(HasHint));
        NotifyAnswerChanged();
    }
    /// <summary>
    /// Start this step with the dies the draft already holds, and put the running job's die in front of the requester
    /// as a candidate the search can prove.
    /// </summary>
    /// <remarks>
    /// A marked die survives leaving and returning to the step, because the draft is what remembers the choice. The
    /// job's die is only a search term here: it is marked once the search returns it, so a die Infor Visual no longer
    /// records leaves nothing chosen and the step cannot advance (FR-010, 020 FR-002).
    /// </remarks>
    private void SeedChosenDies()
    {
        if (_chosen.Count == 0)
        {
            // The default die number stands for an unentered die, so a draft carrying it is not a valid answer.
            _chosen.AddRange(Draft.SelectedDies.Where(option => DieDecisionRules.HasRealDie(option.DieNumber, option.Description)));

            if (_chosen.Count == 0
                && Draft.JobFill is { IsDieFromJob: true } fill
                && fill.DieNumber.Length > 0)
            {
                _pendingJobDie = fill.DieNumber;
            }
        }

        if (SearchText.Trim().Length == 0)
        {
            // The search is what proves a die exists, so the job's die is searched for exactly as a typed one is.
            SearchText = Draft.DieNumber.Length > 0
                ? Draft.DieNumber
                : _pendingJobDie.Length > 0
                    ? _pendingJobDie
                    : _chosen.Count > 0 ? _chosen[0].DieNumber : string.Empty;
        }

        OnPropertyChanged(nameof(FromJobText));
        OnPropertyChanged(nameof(HasFromJob));
        OnPropertyChanged(nameof(FromJobVisibility));
    }

    /// <summary>
    /// Mark the job's die if the search that just ran returned it, and forget it either way.
    /// </summary>
    /// <remarks>
    /// A die the search did not return is not offered, so the requester is asked to choose one rather than raising a
    /// request for a die the plant's system does not record.
    /// </remarks>
    private void AdoptPendingJobDie()
    {
        if (_pendingJobDie.Length == 0)
        {
            return;
        }

        var match = Options.FirstOrDefault(option => SameDie(option.DieNumber, _pendingJobDie));
        _pendingJobDie = string.Empty;

        if (match is not null)
        {
            _defaultDieNumber = match.DieNumber;
            match.IsSelected = true;
        }
    }

    /// <summary>Reset the visible search state for an empty or erased term without asking anything.</summary>
    private void ClearBlankSearchState()
    {
        ClearMatches();
        ClearPartMatches();
        _selectedPartNumber = string.Empty;
        SetShowingParts(false);
        HasSearched = false;
        HasNoMatch = false;
        Presentation = GenericRequestPresentation.Populated;
        AttemptedAtUtc = null;
    }

    /// <summary>Drop everything the previous search matched, without asking anything.</summary>
    private void ClearMatches()
    {
        foreach (var previous in Options)
        {
            previous.PropertyChanged -= OnOptionChanged;
        }

        Options.Clear();
        MatchCount = 0;
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(HasCount));
    }

    /// <summary>Drop the previous fuzzy part matches, without asking anything.</summary>
    private void ClearPartMatches() => PartOptions.Clear();

    protected override void CommitToDraft()
    {
        Draft.SelectedDies.Clear();
        Draft.SelectedDies.AddRange(_chosen);
        Draft.DieNumber = _chosen.Count == 0 ? string.Empty : _chosen[0].DieNumber;
    }

    /// <summary>
    /// Replace a marked die with the row this search returned for it, so the request records the die's current
    /// description and location rather than a copy from an earlier search.
    /// </summary>
    private void AdoptFreshRows()
    {
        for (var index = 0; index < _chosen.Count; index++)
        {
            var fresh = Options.FirstOrDefault(option => SameDie(option.DieNumber, _chosen[index].DieNumber));
            if (fresh is not null)
            {
                // A die number search names no part, so it must not erase the exact part an earlier search
                // recorded for the chosen die.
                if (fresh.PartNumber.Length == 0 && _chosen[index].PartNumber.Length > 0)
                {
                    continue;
                }

                _chosen[index] = fresh;
            }
        }
    }

    private bool IsChosen(string dieNumber) => _chosen.Any(chosen => SameDie(chosen.DieNumber, dieNumber));

    /// <summary>
    /// One die is offered by default, so the common case — one die, one search — needs no further click. A request that
    /// already names dies keeps them, and a click on another die marks it as well rather than replacing the first
    /// (FR-006).
    /// </summary>
    private void SelectFirstWhenNothingChosen()
    {
        if (_chosen.Count == 0 && Options.Count > 0 && !Options[0].IsSelected)
        {
            _defaultDieNumber = Options[0].DieNumber;
            Options[0].IsSelected = true;
        }
    }

    /// <summary>
    /// Drop the automatically offered die when a search that returned no error no longer returns it. A term typed
    /// on the way to a longer one can match a die the final search leaves out; that die was never chosen, so it must
    /// not stay in the request unseen.
    /// </summary>
    private void DropStaleDefault(GenericRequestStepResult<GenericRequestDieOption> result)
    {
        if (_defaultDieNumber.Length == 0
            || result.Presentation == GenericRequestPresentation.Unavailable)
        {
            return;
        }

        if (result.Items.Any(option => SameDie(option.DieNumber, _defaultDieNumber)))
        {
            return;
        }

        var dropped = _defaultDieNumber;
        _defaultDieNumber = string.Empty;
        _chosen.RemoveAll(chosen => SameDie(chosen.DieNumber, dropped));
        ClearJobQualifierWhenChosenChanged();
    }

    private void OnOptionChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (sender is not GenericRequestDieOption option
            || !string.Equals(args.PropertyName, nameof(GenericRequestDieOption.IsSelected), StringComparison.Ordinal))
        {
            return;
        }

        _chosen.RemoveAll(chosen => SameDie(chosen.DieNumber, option.DieNumber));

        if (option.IsSelected)
        {
            _chosen.Add(option);
        }
        else if (SameDie(option.DieNumber, _defaultDieNumber))
        {
            _defaultDieNumber = string.Empty;
        }

        ClearJobQualifierWhenChosenChanged();
        NotifyChoiceChanged();
    }

    /// <summary>
    /// A set of dies that no longer includes the job's is the requester's own choice, so the step stops saying the
    /// job supplied it (FR-007).
    /// </summary>
    private void ClearJobQualifierWhenChosenChanged()
    {
        if (Draft.JobFill is { IsDieFromJob: true } fill
            && !_chosen.Any(chosen => SameDie(chosen.DieNumber, fill.DieNumber)))
        {
            Draft.JobFill.ClearDie();
            OnPropertyChanged(nameof(FromJobText));
            OnPropertyChanged(nameof(HasFromJob));
            OnPropertyChanged(nameof(FromJobVisibility));
        }
    }

    private void NotifyChoiceChanged()
    {
        OnPropertyChanged(nameof(HintText));
        OnPropertyChanged(nameof(HasHint));
        OnPropertyChanged(nameof(FromJobText));
        OnPropertyChanged(nameof(HasFromJob));
        OnPropertyChanged(nameof(FromJobVisibility));
        NotifyAnswerChanged();
    }

    private static bool SameDie(string first, string second) =>
        string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
}
