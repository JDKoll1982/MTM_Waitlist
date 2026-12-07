using System.Collections.ObjectModel;
using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Microsoft.UI.Xaml;

using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Module_Settings.Services;

namespace MTM_Waitlist.GenericRequest.ViewModels;

/// <summary>
/// The part step: state the part, choose the sequence it is standing at, and see how much is on hand.
/// </summary>
/// <remarks>
/// <para>
/// The screen carries three independent reads, and the frame's state belongs to the first of them. The sequence list
/// and the quantity region each report their own failure with their own attempt time and retry, so a failed
/// quantity read leaves the list the requester is looking at visible (plan OD-1).
/// </para>
/// <para>
/// Nothing is asked that the app can work out. The requester never says whether the part is work in progress or a
/// finished good, and never types a quantity: the chosen sequence's operation state decides who owns the figure
/// (FR-009, FR-012).
/// </para>
/// <para>
/// <b>The box searches on every keystroke, as the die step does</b> (owner direction, 2026-12-05). That supersedes
/// the single-read-per-typing-pause target recorded for this screen earlier: a person narrowing a part number expects
/// the cards to follow what they type. The previous read is cancelled and a late answer is discarded by its
/// generation number, so the extra reads cannot put another term's cards on screen.
/// </para>
/// </remarks>
public sealed partial class GenericRequestPartViewModel : GenericRequestStepViewModel
{
    private readonly IGenericRequestPartData _data;
    private readonly IPartClassificationProvider _classifications;

    /// <summary>
    /// Which completion read is the newest. Every keystroke starts a read, and a read that lands after a later one
    /// must not draw: the requester is typing, and only the term currently on screen describes what they want to see.
    /// An answer is judged by the attempt it belongs to and never by the order the answers happen to come back in
    /// (PERF-001).
    /// </summary>
    private long _searchGeneration;

    /// <summary>
    /// The read in flight for the previous keystroke, cancelled when a new keystroke asks. Cancelling stops a read
    /// nobody is waiting for; the generation above is what still protects the screen from an answer the plant had
    /// already given.
    /// </summary>
    private CancellationTokenSource? _searchCancellation;

    /// <summary>
    /// How many characters the requester has to type before the plant system is asked. One: the die search reads from
    /// the first character, and a part number is no different — a term the requester is still typing simply matches
    /// fewer rows.
    /// </summary>
    private const int MinimumSearchLength = 1;

    public GenericRequestPartViewModel(
        IGenericRequestPartData data,
        IGenericRequestNavigator navigator,
        IPartClassificationProvider classifications)
        : base(navigator)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(classifications);

        _data = data;
        _classifications = classifications;
        RetrySequencesCommand = new AsyncRelayCommand(LoadSequencesAsync);
        RetryQuantityCommand = new AsyncRelayCommand(RetryQuantityAsync);

        foreach (var state in GenericRequestProductStateNames.Choices)
        {
            ProductStateChoices.Add(GenericRequestProductStateNames.Of(state));
        }
    }

    public override GenericRequestStep Step => GenericRequestStep.Part;

    public override string TitleKey => "GenericRequest_Part_Title.Text";

    public override string IntroKey => "GenericRequest_Part_Intro.Text";

    public override string EmptyKey => "GenericRequest_Part_Empty.Text";

    /// <summary>The completions the typed term produced, each with the system that supplied it.</summary>
    /// <remarks>
    /// Drawn as two columns rather than one list: <see cref="VisualCompletions"/> on the left and
    /// <see cref="WipCompletions"/> on the right. This collection is the two of them together, ordered with the system
    /// the item step named first, and is what a typed number is accepted against.
    /// </remarks>
    public ObservableCollection<GenericRequestPartOption> Completions { get; } = new();

    /// <summary>The parts Infor Visual answered, drawn in the left column.</summary>
    public ObservableCollection<GenericRequestPartOption> VisualCompletions { get; } = new();

    /// <summary>The parts the WIP floor answered, drawn in the right column.</summary>
    public ObservableCollection<GenericRequestPartOption> WipCompletions { get; } = new();

    /// <summary>Every sequence attributable to the accepted part, each number once.</summary>
    public ObservableCollection<GenericRequestSequenceOption> Sequences { get; } = new();

    /// <summary>Re-read the sequence list, which only the list's own failure shows.</summary>
    public IAsyncRelayCommand RetrySequencesCommand { get; }

    /// <summary>Re-read the quantity, which only the quantity region's own failure shows.</summary>
    public IAsyncRelayCommand RetryQuantityCommand { get; }

    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    /// <summary>The part the requester picked. A number they typed but did not pick is never accepted (FR-002).</summary>
    [ObservableProperty]
    public partial GenericRequestPartOption? AcceptedPart { get; set; }

    [ObservableProperty]
    public partial GenericRequestSequenceOption? SelectedSequence { get; set; }

    /// <summary>Which presentation the sequence list draws, independent of the part read (plan OD-1).</summary>
    [ObservableProperty]
    public partial GenericRequestPresentation SequencesPresentation { get; set; } = GenericRequestPresentation.Empty;

    [ObservableProperty]
    public partial DateTimeOffset? SequencesAttemptedAtUtc { get; set; }

    /// <summary>Which presentation the quantity region draws, independent of the other two reads (plan OD-1).</summary>
    [ObservableProperty]
    public partial GenericRequestPresentation QuantityPresentation { get; set; } = GenericRequestPresentation.Empty;

    [ObservableProperty]
    public partial DateTimeOffset? QuantityAttemptedAtUtc { get; set; }

    /// <summary>The reading the chosen sequence produced, or null before one is chosen.</summary>
    [ObservableProperty]
    public partial GenericRequestQuantityReading? QuantityReading { get; set; }

    /// <summary>The figure as a person reads it, or empty when there is no figure to read (FR-013).</summary>
    [ObservableProperty]
    public partial string QuantityFigure { get; set; } = string.Empty;

    /// <summary>The system that answered, or empty when nothing did.</summary>
    [ObservableProperty]
    public partial string QuantityAnsweredBy { get; set; } = string.Empty;

    /// <summary>The stage the chosen sequence's operation state gave, derived and never asked (FR-012).</summary>
    [ObservableProperty]
    public partial string StageLabel { get; set; } = string.Empty;

    /// <summary>True when the typed number is one neither system knows (FR-002).</summary>
    [ObservableProperty]
    public partial bool HasNoMatch { get; set; }

    /// <summary>
    /// How many parts the term matched, as the die step counts its matches. Empty while nothing has been searched, so
    /// the line is drawn only when there is a count to read.
    /// </summary>
    [ObservableProperty]
    public partial string CountText { get; set; } = string.Empty;

    /// <summary>Whether the match count is drawn.</summary>
    public bool HasCount => CountText.Length > 0;

    /// <summary>What Infor Visual's own read reported, independent of the floor's (plan OD-1).</summary>
    [ObservableProperty]
    public partial GenericRequestPresentation VisualPresentation { get; set; } = GenericRequestPresentation.Empty;

    /// <summary>What the WIP floor's own read reported, independent of Visual's (plan OD-1).</summary>
    [ObservableProperty]
    public partial GenericRequestPresentation WipPresentation { get; set; } = GenericRequestPresentation.Empty;

    /// <summary>Whether Infor Visual's column says its read failed.</summary>
    public Visibility VisualUnavailableVisibility =>
        VisualPresentation == GenericRequestPresentation.Unavailable ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Whether the floor's column says its read failed.</summary>
    public Visibility WipUnavailableVisibility =>
        WipPresentation == GenericRequestPresentation.Unavailable ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    /// Whether the two columns are drawn at all: once a search has produced a card, or once one side has a failure of
    /// its own to report. Before the requester types there is nothing to say about either system.
    /// </summary>
    public bool HasCompletions =>
        VisualCompletions.Count > 0
        || WipCompletions.Count > 0
        || VisualPresentation == GenericRequestPresentation.Unavailable
        || WipPresentation == GenericRequestPresentation.Unavailable;

    /// <summary>Whether the two columns are drawn.</summary>
    public Visibility CompletionsVisibility => HasCompletions ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    /// Where the product is, as the requester chose it. Only a product part asks, and only a pickup uses the answer;
    /// the choices are the three the finished-product cards used to be.
    /// </summary>
    [ObservableProperty]
    public partial string ProductStateChoice { get; set; } = string.Empty;

    /// <summary>Whether the requester said the stock is at a non-conforming location.</summary>
    [ObservableProperty]
    public partial bool IsNonConforming { get; set; }

    /// <summary>
    /// Whether the requester is bringing the material that should have been there rather than the one that was.
    /// </summary>
    /// <remarks>
    /// Only Deliver carries an item for this, and only for a coil or a flatstock: it selects between the two
    /// wrong-material codes that already exist rather than raising a new kind of request. A component has no
    /// wrong-material counterpart, so the question is not asked for one.
    /// </remarks>
    [ObservableProperty]
    public partial bool IsWrongMaterial { get; set; }

    /// <summary>Whether the wrong-material question is drawn: a delivered material, and nothing else.</summary>
    public Visibility WrongMaterialVisibility =>
        AcceptedPart is not null && IsDeliver && IsMaterialPart ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>The product states a requester may choose, in the order the step offers them.</summary>
    public ObservableCollection<string> ProductStateChoices { get; } = new();

    /// <summary>
    /// Whether the state question is drawn: a product part on a pickup. A delivery carries no product row, so the
    /// question would have nowhere to go, and material or tooling has no state to state.
    /// </summary>
    public Visibility ProductStateVisibility =>
        IsProductPart && IsPickup ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    /// Whether the non-conforming checkbox is drawn: any product part, in either category. Non-conforming stock is a
    /// location state, so it is always the requester's to state; a delivery has no non-conforming row of its own and
    /// keeps the item it would otherwise have.
    /// </summary>
    public Visibility NonConformingVisibility =>
        IsProductPart ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>True when the part is known and no sequence can be attributed to it (FR-003).</summary>
    [ObservableProperty]
    public partial bool HasNoSequence { get; set; }

    /// <summary>True when the owning system answered with nothing on hand, which warns without blocking (FR-015).</summary>
    [ObservableProperty]
    public partial bool HasNothingOnHand { get; set; }

    /// <summary>
    /// The resource the part goes to after the chosen operation, which is the line a WIP tag prints. Empty for the
    /// last operation, which has nowhere further to go.
    /// </summary>
    [ObservableProperty]
    public partial string NextResourceDisplay { get; set; } = string.Empty;

    /// <summary>True when the chosen operation hands the part on to another resource.</summary>
    public bool HasNextResource => NextResourceDisplay.Length > 0;

    /// <summary>
    /// The qualifier that says this part came from the running job, or empty when it did not or the requester has
    /// changed it since (FR-006, FR-007).
    /// </summary>
    public string FromJobText => Draft.JobFill is { IsPartFromJob: true } fill
        ? string.Format(
            CultureInfo.CurrentCulture,
            "GenericRequest_JobFill_FromJob.Text".GetLocalized(),
            fill.WorkOrder)
        : string.Empty;

    /// <summary>Whether the qualifier is drawn at all.</summary>
    public bool HasFromJob => FromJobText.Length > 0;

    public Visibility FromJobVisibility => HasFromJob ? Visibility.Visible : Visibility.Collapsed;

    // The three reads draw independently, so each region's presence is its own projection rather than one state
    // standing for the whole body (plan OD-1).
    public Visibility NoMatchVisibility => HasNoMatch ? Visibility.Visible : Visibility.Collapsed;

    public Visibility NoSequenceVisibility => HasNoSequence ? Visibility.Visible : Visibility.Collapsed;

    public Visibility SequenceListVisibility => HasSequences ? Visibility.Visible : Visibility.Collapsed;

    public Visibility SequencesUnavailableVisibility => IsSequencesUnavailable ? Visibility.Visible : Visibility.Collapsed;

    public Visibility QuantityAnsweredVisibility => IsQuantityAnswered && !IsCoilOrFlatstock ? Visibility.Visible : Visibility.Collapsed;

    public Visibility NextResourceVisibility => HasNextResource ? Visibility.Visible : Visibility.Collapsed;

    public Visibility NothingOnHandVisibility => HasNothingOnHand && !IsCoilOrFlatstock ? Visibility.Visible : Visibility.Collapsed;

    public Visibility QuantityUnavailableVisibility => IsQuantityUnavailable ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    /// Whether the accepted part is a coil or a flatstock. Those two kinds are stocked as whole pieces and are not
    /// attributed to a work-order sequence, so the step states the part alone: the sequence list gives way to one
    /// detail card, and no sequence is recorded.
    /// </summary>
    /// <remarks>
    /// Read from the plant's own classification of the part — <c>PRODUCT_CODE</c> and <c>COMMODITY_CODE</c> through
    /// <c>waitlist_part_classifications</c> — and never from the number's prefix: on this install <c>MMC</c> also
    /// holds flatstock parts and <c>MMF</c> holds coils. A part the supplying system did not classify answers
    /// <see cref="RequestPartType.Unknown"/> and is treated as standing at a sequence.
    /// </remarks>
    public bool IsCoilOrFlatstock =>
        Draft.PartType is RequestPartType.Coil or RequestPartType.Flatstock;

    /// <summary>Whether the request is a pickup, which is the only category that asks for a sequence.</summary>
    /// <remarks>
    /// A sequence places the part in this plant's own build order, so it means something for stock the floor is
    /// collecting. A delivery is a statement about where a part goes, and the part alone names it, so the step asks no
    /// sequence and reads no quantity for those requests.
    /// </remarks>
    public bool IsPickup => string.Equals(
        Draft.Category?.Trim(),
        RequestCategory.Pickup.ToString(),
        StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether the step asks which sequence the part stands at.</summary>
    public bool NeedsSequence => IsPickup && !IsCoilOrFlatstock;

    /// <summary>Whether the request is a delivery, the only category with a wrong-material item.</summary>
    public bool IsDeliver => string.Equals(
        Draft.Category?.Trim(),
        RequestCategory.Deliver.ToString(),
        StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether the stated part is a material, which is the only kind that has a wrong-material item.</summary>
    public bool IsMaterialPart => IsCoilOrFlatstock;

    /// <summary>Whether the step reads a quantity at all, either at a sequence or across the whole part.</summary>
    public bool ReadsQuantity => IsCoilOrFlatstock || NeedsSequence;

    /// <summary>Whether the accepted part is one the plant makes, which is the part that has a state to state.</summary>
    public bool IsProductPart => GenericRequestPartKind.IsProductPart(Draft.PartType);

    /// <summary>Whether the sequence choices are drawn. None is drawn until a part is stated.</summary>
    public Visibility SequenceSectionVisibility =>
        NeedsSequence && AcceptedPart is not null ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Whether the one detail card is drawn in place of the sequence choices.</summary>
    public Visibility PartDetailVisibility => IsCoilOrFlatstock ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    /// Whether the on-hand heading is drawn. A coil's or a flatstock's figure is on the detail card, so the heading
    /// only stays for a read that failed and still needs its retry.
    /// </summary>
    public Visibility QuantityHeadingVisibility =>
        AcceptedPart is not null && (!IsCoilOrFlatstock || IsQuantityUnavailable)
            ? Visibility.Visible
            : Visibility.Collapsed;

    /// <summary>The part the detail card names.</summary>
    public string DetailPartNumber => AcceptedPart?.PartNumber ?? string.Empty;

    /// <summary>The part's own description, or empty when the supplying system holds none.</summary>
    public string DetailDescription => AcceptedPart?.Description ?? string.Empty;

    /// <summary>
    /// How much of the part is on hand across the whole part, rounded up, because a coil and a flatstock are counted
    /// in whole pieces. Empty until the read answers.
    /// </summary>
    public string DetailQuantityOnHand => QuantityReading?.Figure is { } figure
        ? Math.Ceiling(figure).ToString("0", CultureInfo.CurrentCulture)
        : string.Empty;

    public bool HasSequences => SequencesPresentation == GenericRequestPresentation.Populated;

    public bool IsSequencesUnavailable => SequencesPresentation == GenericRequestPresentation.Unavailable;

    public bool IsSequenceListed => SequencesPresentation == GenericRequestPresentation.Empty && AcceptedPart is not null;

    public bool IsQuantityUnavailable => QuantityPresentation == GenericRequestPresentation.Unavailable;

    public bool IsQuantityAnswered => QuantityPresentation == GenericRequestPresentation.Populated;

    /// <summary>When the sequence list was last attempted, for that list's own unavailable line.</summary>
    public string SequencesAttemptedAtDisplay => FormatAttempt(SequencesAttemptedAtUtc);

    /// <summary>When the quantity was last attempted, for that region's own unavailable line.</summary>
    public string QuantityAttemptedAtDisplay => FormatAttempt(QuantityAttemptedAtUtc);

    /// <summary>
    /// What decides this: an accepted part and, where the step reads one, a quantity that was actually read. A coil or
    /// a flatstock has no sequence to choose, so only the other pickups also require one. A figure of zero and a
    /// not-inventoried part both count as read, because the requester may still raise the request after being warned
    /// (FR-014, FR-015, FR-017).
    /// </summary>
    protected override bool CanAnswer =>
        AcceptedPart is not null
        && (!NeedsSequence || SelectedSequence is not null)
        && (!ReadsQuantity || QuantityReading is { Presentation: GenericRequestPresentation.Populated });

    /// <summary>
    /// The product state the requester chose, read back from the choice they made. An unreadable choice answers
    /// <see cref="GenericRequestProductState.Unknown"/> rather than a default that would silently pick a row.
    /// </summary>
    private GenericRequestProductState ChosenProductState
    {
        get
        {
            var index = ProductStateChoices.IndexOf(ProductStateChoice);

            return index >= 0 && index < GenericRequestProductStateNames.Choices.Count
                ? GenericRequestProductStateNames.Choices[index]
                : GenericRequestProductState.Unknown;
        }
    }

    /// <summary>
    /// Read the completions for the current term. Called on every keystroke and when the requester submits.
    /// </summary>
    /// <param name="cancellationToken">Stops waiting for an answer when the step is left.</param>
    /// <remarks>
    /// <para>
    /// A completion read is about one half-typed term, not about whether this step has anything to show. So a read
    /// that found nothing leaves the step populated and the box usable, because a number the requester has not
    /// finished typing legitimately matches nothing yet. Only a read that failed takes the body away, and then with
    /// the attempt time and a retry (FR-017). A term nobody knows is refused once it is submitted, by
    /// <see cref="RefuseTypedNumber"/> (FR-002).
    /// </para>
    /// <para>
    /// <b>Every keystroke asks, as the die step does.</b> The previous read is cancelled so a term nobody is waiting
    /// for stops asking, and the generation below discards an answer the plant had already given before the next
    /// keystroke arrived — so the cards always describe the term on screen.
    /// </para>
    /// </remarks>
    public async Task SearchAsync(CancellationToken cancellationToken = default)
    {
        // Every keystroke is the newest question, including one that erased the term: the generation moves before
        // anything is read so an answer for the erased term cannot repaint the cards.
        var generation = ++_searchGeneration;

        _searchCancellation?.Cancel();
        _searchCancellation?.Dispose();
        _searchCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var token = _searchCancellation.Token;

        HasNoMatch = false;
        CountText = string.Empty;

        var term = SearchText.Trim();
        if (term.Length < MinimumSearchLength)
        {
            ClearCompletions();
            VisualPresentation = GenericRequestPresentation.Empty;
            WipPresentation = GenericRequestPresentation.Empty;
            Presentation = GenericRequestPresentation.Populated;
            AttemptedAtUtc = null;
            NotifyCompletionColumnsChanged();
            return;
        }

        GenericRequestPartCompletions result;

        try
        {
            result = await _data.ReadCompletionsAsync(term, token).ConfigureAwait(true);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // A later keystroke asked a newer question, so this answer is no longer the one to draw.
            return;
        }

        // A read that lands after a later one describes a term the requester has already typed past. Applying it
        // would put the wrong suggestions on screen and, worse, could collapse the box while they are still typing.
        if (generation != _searchGeneration)
        {
            return;
        }

        ClearCompletions();

        // Each system's own answer fills its own column, and the two are then joined into the pool a typed number is
        // accepted against. The item decides which kinds of part it can be about, where it names one: a coil-or-
        // flatstock item offers only those two and a die or dunnage item offers neither. The inventoried-goods card
        // names no item yet, so every proved number is offered and the number itself decides what the request
        // becomes (owner decision, 2026-11-23).
        AddCompletions(VisualCompletions, result.Visual);
        AddCompletions(WipCompletions, result.Wip);
        FillAcceptedPool();

        VisualPresentation = result.Visual.Presentation;
        WipPresentation = result.Wip.Presentation;

        var failed = result.Presentation == GenericRequestPresentation.Unavailable;
        Presentation = failed ? GenericRequestPresentation.Unavailable : GenericRequestPresentation.Populated;
        AttemptedAtUtc = failed ? result.AttemptedAtUtc : null;

        // A search that answered and matched nothing says so now, as the die step does, rather than leaving the
        // requester looking at a blank space under the box and wondering whether it searched at all. One system
        // failing is not a miss: the other's cards are on screen and the failed column says so in its own place.
        if (!failed)
        {
            HasNoMatch = Completions.Count == 0 && !result.IsVisualUnavailable && !result.IsWipUnavailable;

            CountText = Completions.Count > 0
                ? string.Format(
                    CultureInfo.CurrentCulture,
                    "GenericRequest_Part_Count.Text".GetLocalized(),
                    Completions.Count)
                : string.Empty;
        }

        NotifyCompletionColumnsChanged();
        NotifyAnswerChanged();
    }

    /// <summary>Empty every completion collection, including the pool a typed number is accepted against.</summary>
    private void ClearCompletions()
    {
        Completions.Clear();
        VisualCompletions.Clear();
        WipCompletions.Clear();
    }

    /// <summary>Copy one system's answer into its own column, keeping only the kinds the item can be about.</summary>
    /// <param name="column">The column the rows are drawn in.</param>
    /// <param name="result">One system's answer.</param>
    private void AddCompletions(
        ObservableCollection<GenericRequestPartOption> column,
        GenericRequestStepResult<GenericRequestPartOption> result)
    {
        var options = new List<GenericRequestPartOption>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var part in result.Items)
        {
            // A Visual part is one card per part; a floor part is one card per operation it stands at, so the
            // operation is what keeps two of the floor's cards apart.
            if (seen.Add(part.PartNumber + "\u0000" + part.Operation)
                && GenericRequestPartKind.AllowsPart(Draft.ItemCode, PartTypeOf(part)))
            {
                column.Add(part);
            }
        }
    }

    /// <summary>
    /// Build the pool a typed number is accepted against: the system the item step named first, then the other. A
    /// number both systems hold is two parts here, so each keeps its own row and the requester's own system is the
    /// one a bare submission resolves to.
    /// </summary>
    private void FillAcceptedPool()
    {
        if (Draft.PartSystem == GenericRequestPartSystem.Wip)
        {
            foreach (var part in WipCompletions)
            {
                Completions.Add(part);
            }

            foreach (var part in VisualCompletions)
            {
                Completions.Add(part);
            }

            return;
        }

        foreach (var part in VisualCompletions)
        {
            Completions.Add(part);
        }

        foreach (var part in WipCompletions)
        {
            Completions.Add(part);
        }
    }

    /// <summary>Tell the page what the two columns now hold, and whether either has a failure of its own to state.</summary>
    private void NotifyCompletionColumnsChanged()
    {
        OnPropertyChanged(nameof(HasCompletions));
        OnPropertyChanged(nameof(CompletionsVisibility));
        OnPropertyChanged(nameof(VisualUnavailableVisibility));
        OnPropertyChanged(nameof(WipUnavailableVisibility));
    }

    /// <summary>
    /// Search for the term the requester typed, on every keystroke, as the die step does.
    /// </summary>
    /// <remarks>
    /// The box reports its own text as the requester types, and the read is driven from what the step holds. Taking
    /// the text here is what makes typing search at all: a read started before the term reached the step would ask
    /// about the previous term — an empty one, on the first keystroke. Setting it also withdraws an accepted part the
    /// term no longer names.
    /// </remarks>
    /// <param name="isUserInput">Whether the requester typed the change, as opposed to the control rewriting the box.</param>
    /// <param name="text">What the box holds now.</param>
    /// <returns>A task that completes when the read for the term has finished.</returns>
    public async Task RestartSearchAsync(bool isUserInput, string text)
    {
        if (!isUserInput)
        {
            return;
        }

        SearchText = text;

        await SearchAsync();
    }

    /// <summary>
    /// Take a number the requester submitted from the box, reading the typed term first so the acceptance is
    /// answered against the matching it produced.
    /// </summary>
    /// <param name="text">What the box holds.</param>
    /// <returns>A task that completes when the answer has been taken or refused.</returns>
    public async Task SubmitSearchAsync(string text)
    {
        // A submitted term is the term the requester is done typing, so its read is asked for before the answer is
        // taken rather than relying on the keystroke that typed it.
        await SearchAsync();

        await SubmitQueryAsync(null, text);
        await AdvanceIfAnswerableAsync();
    }

    /// <summary>Choose the sequence behind the item that was clicked, when it is one, and leave the step if that
    /// answered it.</summary>
    /// <param name="item">The item the list reported as clicked.</param>
    /// <returns>A task that completes when the choice has been taken.</returns>
    public async Task ChooseSequenceFromItemAsync(object? item)
    {
        await ChooseSequenceAsync(item as GenericRequestSequenceOption);
        await AdvanceIfAnswerableAsync();
    }

    /// <summary>
    /// Accept the part card the requester clicked, exactly as submitting the number would, and leave the step when
    /// that card is the whole answer.
    /// </summary>
    /// <param name="item">The card the grid reported as clicked.</param>
    /// <returns>A task that completes when the part has been taken and its sequences read.</returns>
    public async Task SelectPartFromItemAsync(object? item)
    {
        await AcceptPartAsync(item as GenericRequestPartOption);
        await AdvanceIfAnswerableAsync();
    }

    /// <summary>
    /// Leave the step when what was just done answered it, as the category step leaves when its card is clicked.
    /// </summary>
    /// <remarks>
    /// A click is the requester's decision, so a Continue beside the cards would only ask them to make the same
    /// decision twice. Advance is attempted rather than forced: a pickup whose part still has to be placed at a
    /// sequence, a screen that is asking a question a click cannot answer, and a step whose own read failed are not
    /// answered yet, and the step stays with what is left to do still on screen.
    /// </remarks>
    private async Task AdvanceIfAnswerableAsync()
    {
        if (ShowsContinue || !ContinueCommand.CanExecute(null))
        {
            return;
        }

        await ContinueCommand.ExecuteAsync(null).ConfigureAwait(true);
    }

    /// <summary>
    /// Whether the step draws its Continue button: only when a card click cannot be the way on.
    /// </summary>
    /// <remarks>
    /// The exceptions are the things a click cannot answer — the product's state, the non-conforming and
    /// wrong-material statements — and the states that leave nothing to click toward: no sequence to choose, or a
    /// read that failed and still has its own retry on screen.
    /// </remarks>
    public bool ShowsContinue =>
        ProductStateVisibility == Visibility.Visible
        || NonConformingVisibility == Visibility.Visible
        || WrongMaterialVisibility == Visibility.Visible
        || HasNoSequence
        || IsQuantityUnavailable
        || IsSequencesUnavailable;

    /// <inheritdoc />
    protected override void OnStepAnswerChanged() => OnPropertyChanged(nameof(ShowsContinue));

    /// <summary>
    /// Accept the part the requester picked. A different part clears the sequence and the reading it produced
    /// (FR-008).
    /// </summary>
    public async Task AcceptPartAsync(GenericRequestPartOption? part)
    {
        if (part is null)
        {
            return;
        }

        // The item decides which kinds of part it can be about, so a part the item cannot state is refused here as
        // well as being kept out of the completion list — the acceptance is where the draft would otherwise record it
        // (owner decision, 2026-11-23).
        if (!GenericRequestPartKind.AllowsPart(Draft.ItemCode, PartTypeOf(part)))
        {
            return;
        }

        var changed = !string.Equals(AcceptedPart?.PartNumber, part.PartNumber, StringComparison.OrdinalIgnoreCase);
        AcceptedPart = part;
        SearchText = part.PartNumber;
        HasNoMatch = false;

        // What kind of part this is comes from the plant's classification of the number, and the step, the flow and
        // the request all read it from here rather than each deciding for themselves.
        Draft.PartType = PartTypeOf(part);

        // A part other than the one the job carried is the requester's own statement, so the step stops saying the
        // job supplied it (FR-007).
        if (Draft.JobFill is { IsPartFromJob: true } fill
            && !string.Equals(fill.PartNumber, part.PartNumber, StringComparison.OrdinalIgnoreCase))
        {
            ForgetTheJobPart();
        }

        if (changed)
        {
            ClearSequenceAndReading();
        }

        Draft.PartNumber = part.PartNumber;

        // The part's own description travels with it, so the queue row says what the part is (owner direction,
        // 2026-12-07). A floor card's description is the operation's name, which is what Visual records for that
        // part at that operation.
        Draft.PartDescription = part.Description;

        // A floor card names the operation the part is standing at, and a sequence and an operation are the same
        // thing in this flow: taking that card states the sequence too, so the requester does not have to choose the
        // same number twice. A card that names no operation withdraws any sequence the requester had stated, because
        // what they just accepted does not say where the part stands.
        if (NeedsSequence)
        {
            if (part.HasOperation)
            {
                Draft.Sequence = part.Operation;
            }
            else if (!changed)
            {
                Draft.Sequence = string.Empty;
            }
        }

        // A product is the one kind of part whose state the number cannot carry: the same number is a finished good,
        // work in process, or work at a vendor. The step asks, and the card the requester clicked no longer does.
        if (IsProductPart && ProductStateChoice.Length == 0)
        {
            ProductStateChoice = ProductStateChoices.Count > 0 ? ProductStateChoices[0] : string.Empty;
        }

        // A coil or a flatstock states the part alone: there is no sequence to list, so the step reads what is on
        // hand across the whole part and draws it on the detail card instead (owner decision, 2026-11-23).
        if (IsCoilOrFlatstock)
        {
            await LoadPartDetailAsync();
            return;
        }

        // A delivery names where the part goes and not where it stands, so no sequence is read for it.
        if (!NeedsSequence)
        {
            ClearSequenceAndReading();
            return;
        }

        await LoadSequencesAsync();
    }

    private string _pendingJobPart = string.Empty;

    private string _pendingJobSequence = string.Empty;

    /// <summary>
    /// Put the part the running job carries into the search box and remember it as pending, without writing it to the
    /// draft.
    /// </summary>
    /// <remarks>
    /// The candidate is offered, never accepted: the completions read is what proves the part exists, and a part
    /// nobody proved must not reach the request (FR-010). A part the requester has already stated is never replaced
    /// (FR-007), and a candidate the completion read does not return leaves the draft exactly as it was.
    /// </remarks>
    private void SeedFromTheJobFill()
    {
        if (Draft.PartNumber.Length > 0 || Draft.JobFill is not { IsPartFromJob: true } fill)
        {
            return;
        }

        SearchText = fill.PartNumber;
        _pendingJobPart = fill.PartNumber;
        _pendingJobSequence = fill.IsSequenceFromJob ? fill.Sequence : string.Empty;
    }

    /// <summary>Stop claiming the part came from the job, and say so on screen.</summary>
    private void ForgetTheJobPart()
    {
        Draft.JobFill?.ClearPart();
        OnPropertyChanged(nameof(FromJobText));
        OnPropertyChanged(nameof(HasFromJob));
        OnPropertyChanged(nameof(FromJobVisibility));
    }

    /// <summary>
    /// Refuse the typed number, naming both sources searched (FR-002).
    /// </summary>
    public void RefuseTypedNumber()
    {
        HasNoMatch = true;
        ClearCompletions();
        NotifyCompletionColumnsChanged();
        NotifyAnswerChanged();
    }

    /// <summary>
    /// Take what the requester submitted from the search box: the suggestion they picked, or the number they typed.
    /// </summary>
    /// <remarks>
    /// This is the step's accept-or-refuse decision and it lives here, where the completions and the draft are
    /// (FR-012). The page hands over what the box reported and does nothing else with it: a typed number is
    /// accepted only when a source named exactly that number, which is what "one of the completions" means, and
    /// anything else is refused rather than taken as free text. A read that failed leaves the screen showing the
    /// attempt and a retry, and nothing is refused, because refusing a number nobody was asked about would blame
    /// the requester for the plant system being down.
    /// </remarks>
    /// <param name="chosen">The suggestion the requester picked, when they picked one.</param>
    /// <param name="typedNumber">What the box holds, when the submission was typed rather than picked.</param>
    /// <returns>A task that completes when the answer has been taken or refused.</returns>
    public async Task SubmitQueryAsync(GenericRequestPartOption? chosen, string? typedNumber)
    {
        if (chosen is not null)
        {
            await AcceptPartAsync(chosen);
            return;
        }

        if (!IsPopulated)
        {
            return;
        }

        var typed = (typedNumber ?? string.Empty).Trim();

        // A typed number states the part and nothing about where it stands, so a card that names no operation is
        // preferred; only when every card for the number came from the floor does its own operation answer.
        var exact = Completions.FirstOrDefault(
                part => !part.HasOperation
                    && string.Equals(part.PartNumber, typed, StringComparison.OrdinalIgnoreCase))
            ?? Completions.FirstOrDefault(
                part => string.Equals(part.PartNumber, typed, StringComparison.OrdinalIgnoreCase));

        if (exact is not null)
        {
            await AcceptPartAsync(exact);
            return;
        }

        if (typed.Length > 0)
        {
            RefuseTypedNumber();
        }
    }

    /// <summary>Choose the sequence the requester picked and read its quantity (FR-007).</summary>
    public async Task ChooseSequenceAsync(GenericRequestSequenceOption? sequence)
    {
        SelectedSequence = sequence;
        MarkChosenSequence();

        // A sequence other than the job's is the requester's own choice, so it stops reading as the job's.
        if (Draft.JobFill is { IsSequenceFromJob: true } fill
            && !string.Equals(fill.Sequence, sequence?.Sequence, StringComparison.OrdinalIgnoreCase))
        {
            Draft.JobFill.ClearSequence();
            OnPropertyChanged(nameof(FromJobText));
            OnPropertyChanged(nameof(HasFromJob));
            OnPropertyChanged(nameof(FromJobVisibility));
        }

        if (sequence is null)
        {
            ClearReading();
            NotifyAnswerChanged();
            return;
        }

        await LoadQuantityAsync();
    }

    protected override async Task LoadCoreAsync()
    {
        await EnsureClassificationsAsync();

        SeedFromTheJobFill();

        if (Draft.PartNumber.Length > 0)
        {
            SearchText = Draft.PartNumber;
        }

        if (SearchText.Trim().Length == 0)
        {
            // Nothing has been asked of either system yet, and the screen has to be usable so the requester can
            // type. The step is ready for input rather than reporting a read it has not made.
            Presentation = GenericRequestPresentation.Populated;
            AttemptedAtUtc = null;
            return;
        }

        // The same read the typing path makes, so the retry the frame offers after a failed read repeats the term
        // the requester was in the middle of rather than throwing it away.
        await SearchAsync();

        var wanted = _pendingJobPart.Length > 0 ? _pendingJobPart : Draft.PartNumber;
        if (wanted.Length == 0 || !IsPopulated)
        {
            return;
        }

        var candidates = Completions
            .Where(part => string.Equals(part.PartNumber, wanted, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        // A number both systems hold is offered twice — once as the part master's record and once per floor
        // operation — so the row that reproduces what the draft recorded is the one the requester accepted: the same
        // kind, and, for a floor card, the same operation. Falling back to the kind alone and then to the first match
        // keeps a number only one system answered restorable.
        var restored = candidates.FirstOrDefault(part =>
                PartTypeOf(part) == Draft.PartType
                && string.Equals(part.Operation, Draft.Sequence, StringComparison.OrdinalIgnoreCase))
            ?? candidates.FirstOrDefault(part => PartTypeOf(part) == Draft.PartType)
            ?? candidates.FirstOrDefault();

        if (restored is null)
        {
            // A candidate the completion read does not return is not proved, so it is dropped rather than accepted:
            // nothing is written to the draft and the step waits for the requester.
            _pendingJobPart = string.Empty;
            _pendingJobSequence = string.Empty;
            return;
        }

        AcceptedPart = restored;
        Draft.PartNumber = restored.PartNumber;
        Draft.PartType = PartTypeOf(restored);

        // The state and the non-conforming statement are the requester's, so returning to the step shows what they
        // said rather than resetting the question.
        var chosen = GenericRequestProductStateNames.Choices
            .Select((state, index) => (state, index))
            .FirstOrDefault(pair => pair.state == Draft.ProductState);
        if (chosen.state is not GenericRequestProductState.Unknown && chosen.index < ProductStateChoices.Count)
        {
            ProductStateChoice = ProductStateChoices[chosen.index];
        }

        IsNonConforming = Draft.IsNonConforming;
        IsWrongMaterial = Draft.IsWrongMaterial;

        if (_pendingJobSequence.Length > 0 && Draft.Sequence.Length == 0)
        {
            Draft.Sequence = _pendingJobSequence;
        }

        _pendingJobPart = string.Empty;
        _pendingJobSequence = string.Empty;

        if (NeedsSequence)
        {
            await LoadSequencesAsync();
        }
    }

    protected override void CommitToDraft()
    {
        if (AcceptedPart is { } part)
        {
            Draft.PartNumber = part.PartNumber;
            Draft.PartDescription = part.Description;
            Draft.PartType = PartTypeOf(part);
        }

        // What the requester said about the product's state, recorded even for a category that has nothing to do
        // with it, so the request carries the statement the person made rather than a default.
        Draft.ProductState = ChosenProductState;
        Draft.IsNonConforming = IsNonConforming;
        Draft.IsWrongMaterial = IsWrongMaterial;

        // A card that named no item — the part card — takes the catalogue item the plant's own classification of the
        // number selects, and for a product the state the requester stated selects which of the four product pickups
        // the request becomes. The four used to be cards of their own on the item step. On Deliver, the requester's
        // wrong-material answer selects between the two items that already exist for it.
        if (AcceptedPart is not null
            && string.IsNullOrWhiteSpace(Draft.ItemCode)
            && GenericRequestPartKind.ItemCodeFor(
                Draft.Category,
                Draft.PartType,
                Draft.ProductState,
                Draft.IsNonConforming,
                Draft.IsWrongMaterial) is { } itemCode)
        {
            Draft.ItemCode = itemCode;
            Draft.ItemName = RequestItemCatalog.ResolveCatalogItemName(itemCode);
        }

        if (SelectedSequence is { } sequence)
        {
            Draft.Sequence = sequence.Sequence;
            Draft.SequenceSource = sequence.SourceCodes;
        }

        if (QuantityReading is { } reading)
        {
            Draft.PartStage = reading.Stage;
            Draft.QuantityReading = reading;
        }
    }

    /// <summary>
    /// What kind of part the plant says this number is, read through the classification the application keeps in
    /// memory. A number the supplying system did not classify answers
    /// <see cref="RequestPartType.Unknown"/> rather than a guess.
    /// </summary>
    private RequestPartType PartTypeOf(GenericRequestPartOption part) =>
        _classifications.Current.Classify(part.ProductCode, part.CommodityCode, part.PartNumber, part.Description);

    /// <summary>
    /// Reads the plant's part-classification codes the first time a part is stated, so a part's kind is the plant's
    /// answer rather than the set this build ships with.
    /// </summary>
    /// <remarks>
    /// The read is one per session and its failure is not a failure of this step: the shipped rows answer the same
    /// codes, which is why a store that cannot be asked leaves the step working instead of unavailable.
    /// </remarks>
    private async Task EnsureClassificationsAsync()
    {
        if (!ReferenceEquals(_classifications.Current, PartClassificationMap.BuiltIn))
        {
            return;
        }

        try
        {
            await _classifications.RefreshAsync();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLog.Error("GenericRequestPart", ex, "The part-classification read failed; the shipped rows answer instead.");
        }
    }

    /// <summary>
    /// Editing the term withdraws the previous refusal, and a term that no longer names the accepted part means that
    /// part is not stated any more (FR-002, FR-008).
    /// </summary>
    partial void OnSearchTextChanged(string value)
    {
        HasNoMatch = false;

        if (AcceptedPart is not { } accepted
            || string.Equals(accepted.PartNumber, value.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        AcceptedPart = null;
        Draft.PartNumber = string.Empty;
        Draft.PartDescription = string.Empty;
        Draft.PartType = RequestPartType.Unknown;
        ClearSequenceAndReading();

        if (Draft.JobFill is { IsPartFromJob: true })
        {
            ForgetTheJobPart();
        }

        NotifyAnswerChanged();
    }

    partial void OnSequencesPresentationChanged(GenericRequestPresentation value)
    {
        OnPropertyChanged(nameof(HasSequences));
        OnPropertyChanged(nameof(IsSequencesUnavailable));
        OnPropertyChanged(nameof(IsSequenceListed));
        OnPropertyChanged(nameof(SequenceListVisibility));
        OnPropertyChanged(nameof(SequencesUnavailableVisibility));
    }

    partial void OnQuantityPresentationChanged(GenericRequestPresentation value)
    {
        OnPropertyChanged(nameof(IsQuantityUnavailable));
        OnPropertyChanged(nameof(IsQuantityAnswered));
        OnPropertyChanged(nameof(QuantityAnsweredVisibility));
        OnPropertyChanged(nameof(QuantityUnavailableVisibility));
        OnPropertyChanged(nameof(QuantityHeadingVisibility));
    }

    partial void OnAcceptedPartChanged(GenericRequestPartOption? value)
    {
        OnPropertyChanged(nameof(IsCoilOrFlatstock));
        OnPropertyChanged(nameof(IsProductPart));
        OnPropertyChanged(nameof(NeedsSequence));
        OnPropertyChanged(nameof(SequenceSectionVisibility));
        OnPropertyChanged(nameof(PartDetailVisibility));
        OnPropertyChanged(nameof(ProductStateVisibility));
        OnPropertyChanged(nameof(NonConformingVisibility));
        OnPropertyChanged(nameof(WrongMaterialVisibility));
        OnPropertyChanged(nameof(QuantityHeadingVisibility));
        OnPropertyChanged(nameof(DetailPartNumber));
        OnPropertyChanged(nameof(DetailDescription));
        OnPropertyChanged(nameof(QuantityAnsweredVisibility));
        OnPropertyChanged(nameof(NothingOnHandVisibility));
        NotifyAnswerChanged();
    }

    partial void OnQuantityReadingChanged(GenericRequestQuantityReading? value) =>
        OnPropertyChanged(nameof(DetailQuantityOnHand));

    partial void OnHasNoMatchChanged(bool value) => OnPropertyChanged(nameof(NoMatchVisibility));

    partial void OnCountTextChanged(string value) => OnPropertyChanged(nameof(HasCount));

    partial void OnHasNoSequenceChanged(bool value) => OnPropertyChanged(nameof(NoSequenceVisibility));

    partial void OnNextResourceDisplayChanged(string value)
    {
        OnPropertyChanged(nameof(HasNextResource));
        OnPropertyChanged(nameof(NextResourceVisibility));
    }

    partial void OnHasNothingOnHandChanged(bool value) => OnPropertyChanged(nameof(NothingOnHandVisibility));

    partial void OnSequencesAttemptedAtUtcChanged(DateTimeOffset? value) => OnPropertyChanged(nameof(SequencesAttemptedAtDisplay));

    partial void OnQuantityAttemptedAtUtcChanged(DateTimeOffset? value) => OnPropertyChanged(nameof(QuantityAttemptedAtDisplay));

    private async Task LoadSequencesAsync()
    {
        if (AcceptedPart is not { } part)
        {
            return;
        }

        var result = await _data.ReadSequencesAsync(part.PartNumber);

        Sequences.Clear();
        foreach (var sequence in result.Items)
        {
            Sequences.Add(sequence);
        }

        SequencesPresentation = result.Presentation;
        SequencesAttemptedAtUtc = result.AttemptedAtUtc;
        HasNoSequence = result.Presentation == GenericRequestPresentation.Empty;

        SelectedSequence = result.Items.FirstOrDefault(
            sequence => string.Equals(sequence.Sequence, Draft.Sequence, StringComparison.OrdinalIgnoreCase));
        MarkChosenSequence();

        if (SelectedSequence is null)
        {
            ClearReading();
        }
        else
        {
            await LoadQuantityAsync();
        }

        NotifyAnswerChanged();
    }

    /// <summary>
    /// Mark the card the requester picked, and clear every other card, so the accent outline follows the choice even
    /// when the card that was clicked was already the chosen one.
    /// </summary>
    private void MarkChosenSequence()
    {
        foreach (var candidate in Sequences)
        {
            candidate.IsSelected = ReferenceEquals(candidate, SelectedSequence);
        }
    }

    private async Task LoadQuantityAsync()
    {
        if (AcceptedPart is not { } part || SelectedSequence is not { } sequence)
        {
            return;
        }

        var reading = await _data.ReadQuantityAsync(part.PartNumber, sequence.Sequence);

        QuantityReading = reading;
        QuantityPresentation = reading.Presentation;
        QuantityAttemptedAtUtc = reading.AttemptedAtUtc;

        QuantityFigure = reading.FigureDisplay;
        QuantityAnsweredBy = reading.AnsweredByDisplay;
        StageLabel = StageKey(reading.Stage).GetLocalized();
        NextResourceDisplay = sequence.NextResource;
        HasNothingOnHand = reading.IsAnswered
            && reading.Kind == GenericRequestQuantityKind.OnHand
            && reading.Figure is 0m;

        NotifyAnswerChanged();
    }

    /// <summary>
    /// Read what is on hand across the whole part, for a coil or a flatstock, which has no sequence to read it
    /// against.
    /// </summary>
    /// <remarks>
    /// The figure is a whole-part total, so the sequence-derived details — the stage, the next resource — are empty
    /// here rather than borrowed from a sequence that was never chosen.
    /// </remarks>
    private async Task LoadPartDetailAsync()
    {
        if (AcceptedPart is not { } part)
        {
            return;
        }

        var reading = await _data.ReadPartQuantityAsync(part.PartNumber);

        Sequences.Clear();
        SequencesPresentation = GenericRequestPresentation.Empty;
        SequencesAttemptedAtUtc = null;
        HasNoSequence = false;
        SelectedSequence = null;

        QuantityReading = reading;
        QuantityPresentation = reading.Presentation;
        QuantityAttemptedAtUtc = reading.AttemptedAtUtc;

        QuantityFigure = reading.FigureDisplay;
        QuantityAnsweredBy = reading.AnsweredByDisplay;
        StageLabel = string.Empty;
        NextResourceDisplay = string.Empty;
        HasNothingOnHand = reading.IsAnswered
            && reading.Kind == GenericRequestQuantityKind.OnHand
            && reading.Figure is 0m;

        NotifyAnswerChanged();
    }

    /// <summary>
    /// Re-read whichever quantity this step asked for: the part's own total for a coil or a flatstock, and the
    /// chosen sequence's reading for every other part.
    /// </summary>
    private Task RetryQuantityAsync() => IsCoilOrFlatstock ? LoadPartDetailAsync() : LoadQuantityAsync();

    private void ClearSequenceAndReading()
    {
        Sequences.Clear();
        SequencesPresentation = GenericRequestPresentation.Empty;
        SequencesAttemptedAtUtc = null;
        HasNoSequence = false;
        SelectedSequence = null;

        Draft.Sequence = string.Empty;
        Draft.SequenceSource = string.Empty;

        ClearReading();
    }

    private void ClearReading()
    {
        QuantityReading = null;
        QuantityPresentation = GenericRequestPresentation.Empty;
        QuantityAttemptedAtUtc = null;
        QuantityFigure = string.Empty;
        QuantityAnsweredBy = string.Empty;
        StageLabel = string.Empty;
        NextResourceDisplay = string.Empty;
        HasNothingOnHand = false;

        Draft.PartStage = GenericRequestPartStage.Unknown;
        Draft.QuantityReading = null;
    }

    /// <summary>The resource key naming a derived stage, so the label says which of the two types the plant has it is.</summary>
    private static string StageKey(GenericRequestPartStage stage) => stage switch
    {
        GenericRequestPartStage.Wip => "GenericRequest_Part_Stage_Wip.Content",
        GenericRequestPartStage.FinishedGood => "GenericRequest_Part_Stage_FinishedGood.Content",
        _ => "GenericRequest_Part_Stage_Unknown.Content",
    };

    private static string FormatAttempt(DateTimeOffset? attemptedAtUtc) =>
        attemptedAtUtc is { } at ? at.ToLocalTime().ToString("g", CultureInfo.CurrentCulture) : string.Empty;
}
