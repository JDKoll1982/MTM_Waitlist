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
/// The part step: state the part, and see how much of it is on hand.
/// </summary>
/// <remarks>
/// <para>
/// The screen carries two independent reads, and the frame's state belongs to the first of them — the completion
/// columns. The quantity region reports its own failure with its own attempt time and retry, so a failed quantity
/// read leaves the cards the requester is looking at visible (plan OD-1).
/// </para>
/// <para>
/// Nothing is asked that the app can work out. The requester never says whether the part is work in progress or a
/// finished good, and never types a quantity. A floor card already names the operation the part stands at, and a
/// sequence and an operation are the same thing in this flow, so taking a floor card states the sequence with the
/// part; taking a part card states the part alone and nothing asks for a sequence afterwards (owner direction,
/// 2026-12-07).
/// </para>
/// <para>
/// <b>The box asks when the requester is done</b> (owner direction, 2026-12-07). Enter reads the term and states the
/// part, and losing focus reads it; typing only records what is in the box. A part number is typed in one go from a
/// tag, so a read per character spent two trips to the plant per letter to answer questions nobody asked. The
/// progress bar sits where the cards will land for the read in between. A read that is superseded is discarded by
/// its own generation number, so an answer for a replaced term cannot paint over the current one.
/// </para>
/// </remarks>
public sealed partial class GenericRequestPartViewModel : GenericRequestStepViewModel, IDisposable
{
    private readonly IGenericRequestPartData _data;
    private readonly IPartClassificationProvider _classifications;

    /// <summary>
    /// Which completion read is the newest. A read is judged by the attempt it belongs to and never by the order the
    /// answers happen to come back in (PERF-001). Two asks can overlap — Enter followed by the box losing focus — and
    /// only the newest one owns the cards and the progress bar.
    /// </summary>
    private long _searchGeneration;

    /// <summary>The term the cards on screen describe, so losing focus does not ask about it a second time.</summary>
    private string _lastReadTerm = string.Empty;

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

    /// <summary>
    /// What each system answered for the term, before the stock rule is applied. The stock box changes what is drawn
    /// without asking the plant again, so the answers are kept and the two columns are rebuilt from them.
    /// </summary>
    private readonly List<GenericRequestPartOption> _visualMatches = new();

    /// <summary>The floor's answer for the term, before the stock rule is applied.</summary>
    private readonly List<GenericRequestPartOption> _wipMatches = new();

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

    /// <summary>Re-read the quantity, which only the quantity region's own failure shows.</summary>
    public IAsyncRelayCommand RetryQuantityCommand { get; }

    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    /// <summary>
    /// Whether the columns also draw parts the supplying system holds none of. Off by default, because a part nobody
    /// can collect is noise in a list someone is reading on the floor; the box beside the search box turns it on for
    /// the parts whose stock has not reached Infor Visual or the floor yet.
    /// </summary>
    [ObservableProperty]
    public partial bool ShowZeroStock { get; set; }

    /// <summary>The part the requester picked. A number they typed but did not pick is never accepted (FR-002).</summary>
    [ObservableProperty]
    public partial GenericRequestPartOption? AcceptedPart { get; set; }

    /// <summary>Which presentation the quantity region draws, independent of the completion read (plan OD-1).</summary>
    [ObservableProperty]
    public partial GenericRequestPresentation QuantityPresentation { get; set; } = GenericRequestPresentation.Empty;

    [ObservableProperty]
    public partial DateTimeOffset? QuantityAttemptedAtUtc { get; set; }

    /// <summary>The reading the accepted part produced, or null before one is accepted or read.</summary>
    [ObservableProperty]
    public partial GenericRequestQuantityReading? QuantityReading { get; set; }

    /// <summary>The figure as a person reads it, or empty when there is no figure to read (FR-013).</summary>
    [ObservableProperty]
    public partial string QuantityFigure { get; set; } = string.Empty;

    /// <summary>The system that answered, or empty when nothing did.</summary>
    [ObservableProperty]
    public partial string QuantityAnsweredBy { get; set; } = string.Empty;

    /// <summary>The stage the named operation's state gave, derived and never asked (FR-012). Empty for a part card.</summary>
    [ObservableProperty]
    public partial string StageLabel { get; set; } = string.Empty;

    /// <summary>Whether the typed number is one neither system knows (FR-002).</summary>
    [ObservableProperty]
    public partial bool HasNoMatch { get; set; }

    /// <summary>
    /// Whether the term did match, but every match has no stock and the box that shows those is off. Saying the term
    /// matched nothing would be a lie about two systems that answered, so the step says why the list is empty.
    /// </summary>
    [ObservableProperty]
    public partial bool HasNoStockMatch { get; set; }

    /// <summary>
    /// Whether the plant is being asked for the current term. The box reads on Enter and on losing focus rather than
    /// on every keystroke, so this is what the progress bar in the card area follows (owner direction, 2026-12-07).
    /// </summary>
    [ObservableProperty]
    public partial bool IsSearching { get; set; }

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
    /// Whether the progress bar is drawn. The plant is asked when the requester is done — on Enter or when the box
    /// loses focus — so the bar is on screen for exactly those reads and says the step is working rather than empty.
    /// </summary>
    public Visibility SearchingVisibility => IsSearching ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    /// Whether Infor Visual's column is drawn: it keeps its place while it has cards, and while its own read failed
    /// and has a retry to offer. A system that answered with no part at all keeps no column, so the other takes the
    /// whole width (owner direction, 2026-12-07).
    /// </summary>
    public Visibility VisualColumnVisibility => ColumnVisibility(VisualCompletions.Count, VisualPresentation);

    /// <summary>Whether the WIP floor's column is drawn, by the same rule as Infor Visual's.</summary>
    public Visibility WipColumnVisibility => ColumnVisibility(WipCompletions.Count, WipPresentation);

    /// <summary>Where Infor Visual's column starts: the left, unless it is the only column left.</summary>
    public int VisualColumnIndex => 0;

    /// <summary>How many columns Infor Visual's panel takes: both when the floor has nothing to show.</summary>
    public int VisualColumnSpan => WipColumnIsDrawn ? 1 : 2;

    /// <summary>Where the floor's column starts: the right, or the left when Visual has nothing to show.</summary>
    public int WipColumnIndex => VisualColumnIsDrawn ? 1 : 0;

    /// <summary>How many columns the floor's panel takes: both when Visual has nothing to show.</summary>
    public int WipColumnSpan => VisualColumnIsDrawn ? 1 : 2;

    private bool VisualColumnIsDrawn => IsColumnDrawn(VisualCompletions.Count, VisualPresentation);

    private bool WipColumnIsDrawn => IsColumnDrawn(WipCompletions.Count, WipPresentation);

    private static bool IsColumnDrawn(int count, GenericRequestPresentation presentation) =>
        count > 0 || presentation == GenericRequestPresentation.Unavailable;

    private static Visibility ColumnVisibility(int count, GenericRequestPresentation presentation) =>
        IsColumnDrawn(count, presentation) ? Visibility.Visible : Visibility.Collapsed;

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

    /// <summary>True when the owning system answered with nothing on hand, which warns without blocking (FR-015).</summary>
    [ObservableProperty]
    public partial bool HasNothingOnHand { get; set; }

    /// <summary>
    /// The resource the part goes to after the operation the card named, which is the line a WIP tag prints. Empty
    /// for a part card, which names no operation, and for the last operation, which has nowhere further to go.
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

    // The reads draw independently, so each region's presence is its own projection rather than one state
    // standing for the whole body (plan OD-1).
    public Visibility NoMatchVisibility => HasNoMatch ? Visibility.Visible : Visibility.Collapsed;

    public Visibility NoStockMatchVisibility => HasNoStockMatch ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>The number beside Infor Visual's header, which is how many rows that system put on screen.</summary>
    public int VisualCount => VisualCompletions.Count;

    /// <summary>The number beside the floor's header, which is how many rows the floor put on screen.</summary>
    public int WipCount => WipCompletions.Count;

    public Visibility QuantityAnsweredVisibility => IsQuantityAnswered && !IsCoilOrFlatstock ? Visibility.Visible : Visibility.Collapsed;

    public Visibility StageVisibility => StageLabel.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    public Visibility NextResourceVisibility => HasNextResource ? Visibility.Visible : Visibility.Collapsed;

    public Visibility NothingOnHandVisibility => HasNothingOnHand && !IsCoilOrFlatstock ? Visibility.Visible : Visibility.Collapsed;

    public Visibility QuantityUnavailableVisibility => IsQuantityUnavailable ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    /// Whether the accepted part is a coil or a flatstock. Those two kinds are stocked as whole pieces and are not
    /// attributed to a work-order sequence, so the step states the part alone and draws its one detail card.
    /// </summary>
    /// <remarks>
    /// Read from the plant's own classification of the part — <c>PRODUCT_CODE</c> and <c>COMMODITY_CODE</c> through
    /// <c>waitlist_part_classifications</c> — and never from the number's prefix: on this install <c>MMC</c> also
    /// holds flatstock parts and <c>MMF</c> holds coils.
    /// </remarks>
    public bool IsCoilOrFlatstock =>
        Draft.PartType is RequestPartType.Coil or RequestPartType.Flatstock;

    /// <summary>Whether the request is a pickup, the only category whose parts stand at a sequence.</summary>
    /// <remarks>
    /// A sequence places the part in this plant's own build order, so it means something for stock the floor is
    /// collecting. A delivery is a statement about where a part goes, and the part alone names it, so the step reads
    /// no sequence and no quantity for those requests.
    /// </remarks>
    public bool IsPickup => string.Equals(
        Draft.Category?.Trim(),
        RequestCategory.Pickup.ToString(),
        StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether the part the requester states can stand at a sequence, which only a floor card names. The step never
    /// asks for one: a floor card carries its operation, and a part card states the part alone.
    /// </summary>
    public bool StatesSequence => IsPickup && !IsCoilOrFlatstock;

    /// <summary>Whether the request is a delivery, the only category with a wrong-material item.</summary>
    public bool IsDeliver => string.Equals(
        Draft.Category?.Trim(),
        RequestCategory.Deliver.ToString(),
        StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether the stated part is a material, which is the only kind that has a wrong-material item.</summary>
    public bool IsMaterialPart => IsCoilOrFlatstock;

    /// <summary>Whether the step reads a quantity at all, at an operation or across the whole part.</summary>
    public bool ReadsQuantity => IsCoilOrFlatstock || StatesSequence;

    /// <summary>Whether the accepted part is one the plant makes, which is the part that has a state to state.</summary>
    public bool IsProductPart => GenericRequestPartKind.IsProductPart(Draft.PartType);

    /// <summary>Whether the one detail card is drawn in place of the on-hand line.</summary>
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

    public bool IsQuantityUnavailable => QuantityPresentation == GenericRequestPresentation.Unavailable;

    public bool IsQuantityAnswered => QuantityPresentation == GenericRequestPresentation.Populated;

    /// <summary>When the quantity was last attempted, for that region's own unavailable line.</summary>
    public string QuantityAttemptedAtDisplay => FormatAttempt(QuantityAttemptedAtUtc);

    /// <summary>
    /// What decides this: an accepted part and, where the step reads one, a quantity that was actually read. A
    /// figure of zero and a not-inventoried part both count as read, because the requester may still raise the
    /// request after being warned (FR-014, FR-015, FR-017).
    /// </summary>
    protected override bool CanAnswer =>
        AcceptedPart is not null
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
    /// Read the completions for the term the box holds. Called when the requester presses Enter and when the box
    /// loses focus, which is the two moments they are done typing.
    /// </summary>
    /// <param name="cancellationToken">Stops waiting for an answer when the step is left.</param>
    /// <remarks>
    /// <para>
    /// A completion read is about one term, not about whether this step has anything to show. So a read that found
    /// nothing leaves the step populated and the box usable. Only a read that failed takes the body away, and then
    /// with the attempt time and a retry (FR-017). A term nobody knows is refused once it is submitted, by
    /// <see cref="RefuseTypedNumber"/> (FR-002).
    /// </para>
    /// <para>
    /// <b>The plant is asked once, not per keystroke</b> (owner direction, 2026-12-07). A part number is typed in one
    /// go by someone reading it off a tag, and asking on every character spent two reads per letter to answer
    /// questions nobody asked. Enter and losing focus are the two moments the requester is done; the progress bar is
    /// on screen for the read in between.
    /// </para>
    /// </remarks>
    public async Task SearchAsync(CancellationToken cancellationToken = default)
    {
        // The newest question wins: an answer for a term already replaced cannot repaint the cards.
        var generation = ++_searchGeneration;

        if (_searchCancellation is { } previous)
        {
            await previous.CancelAsync().ConfigureAwait(true);
            previous.Dispose();
        }

        _searchCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var token = _searchCancellation.Token;

        HasNoMatch = false;
        HasNoStockMatch = false;
        CountText = string.Empty;

        var term = SearchText.Trim();
        if (term.Length < MinimumSearchLength)
        {
            IsSearching = false;
            _lastReadTerm = string.Empty;
            ClearCompletions();
            VisualPresentation = GenericRequestPresentation.Empty;
            WipPresentation = GenericRequestPresentation.Empty;
            Presentation = GenericRequestPresentation.Populated;
            AttemptedAtUtc = null;
            NotifyCompletionColumnsChanged();
            return;
        }

        IsSearching = true;

        GenericRequestPartCompletions result;

        try
        {
            result = await _data.ReadCompletionsAsync(term, token).ConfigureAwait(true);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // A later ask (or the step being left) ended this read; only the newest one owns the progress bar.
            return;
        }
        finally
        {
            // The bar follows the newest read, so a superseded one leaves it to its successor.
            if (generation == _searchGeneration)
            {
                IsSearching = false;
            }
        }

        if (generation != _searchGeneration)
        {
            return;
        }

        _lastReadTerm = term;
        ClearCompletions();

        // Each system's own answer fills its own column, and the two are then joined into the pool a typed number is
        // accepted against. The item decides which kinds of part it can be about, where it names one: a coil-or-
        // flatstock item offers only those two and a die or dunnage item offers neither. The inventoried-goods card
        // names no item yet, so every proved number is offered and the number itself decides what the request
        // becomes (owner decision, 2026-11-23).
        AddCompletions(_visualMatches, result.Visual);
        AddCompletions(_wipMatches, result.Wip);

        VisualPresentation = result.Visual.Presentation;
        WipPresentation = result.Wip.Presentation;

        // The stock rule is applied after both answers are in, so the two columns and the pool a typed number is
        // accepted against are always the same list.
        ApplyStockFilter();

        var failed = result.Presentation == GenericRequestPresentation.Unavailable;
        Presentation = failed ? GenericRequestPresentation.Unavailable : GenericRequestPresentation.Populated;
        AttemptedAtUtc = failed ? result.AttemptedAtUtc : null;

        // A search that answered and matched nothing says so now, as the die step does, rather than leaving the
        // requester looking at a blank space under the box and wondering whether it searched at all. One system
        // failing is not a miss: the other's cards are on screen and the failed column says so in its own place.
        if (!failed)
        {
            UpdateMatchState();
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
        _visualMatches.Clear();
        _wipMatches.Clear();
    }

    /// <summary>Copy one system's answer into the rows the stock rule is applied to, keeping only the kinds the item can be about.</summary>
    /// <param name="matches">The system's rows, before the stock rule.</param>
    /// <param name="result">One system's answer.</param>
    private void AddCompletions(
        List<GenericRequestPartOption> matches,
        GenericRequestStepResult<GenericRequestPartOption> result)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var part in result.Items)
        {
            // A Visual part is one card per part; a floor part is one card per operation it stands at, so the
            // operation is what keeps two of the floor's cards apart.
            if (seen.Add(part.PartNumber + "\u0000" + part.Operation)
                && GenericRequestPartKind.AllowsPart(Draft.ItemCode, PartTypeOf(part)))
            {
                matches.Add(part);
            }
        }
    }

    /// <summary>
    /// Draw each system's answer with the stock rule the requester chose: a row the supplying system holds none of is
    /// kept out unless the box beside the search box asks for it. Both columns and the accepted pool are rebuilt from
    /// the same answers, so turning the box on or off never needs the plant asked again.
    /// </summary>
    private void ApplyStockFilter()
    {
        Completions.Clear();
        FillColumn(_visualMatches, VisualCompletions);
        FillColumn(_wipMatches, WipCompletions);
        FillAcceptedPool();
    }

    /// <summary>Copy one system's answer into its own column with the stock rule applied.</summary>
    /// <param name="matches">The system's rows, before the stock rule.</param>
    /// <param name="column">The column the rows are drawn in.</param>
    private void FillColumn(List<GenericRequestPartOption> matches, ObservableCollection<GenericRequestPartOption> column)
    {
        column.Clear();

        foreach (var part in matches)
        {
            if (ShowZeroStock || part.HasStock)
            {
                column.Add(part);
            }
        }
    }

    /// <summary>
    /// Say how many rows the term put on screen, and tell a term nothing matched apart from one whose matches all have
    /// no stock: the first is a number to check, and the second is a box to tick.
    /// </summary>
    private void UpdateMatchState()
    {
        var shown = Completions.Count;
        var matched = _visualMatches.Count + _wipMatches.Count;
        var answered = VisualPresentation != GenericRequestPresentation.Unavailable
            && WipPresentation != GenericRequestPresentation.Unavailable;

        HasNoStockMatch = answered && shown == 0 && matched > 0;
        HasNoMatch = answered && shown == 0 && matched == 0;

        CountText = shown > 0
            ? string.Format(
                CultureInfo.CurrentCulture,
                "GenericRequest_Part_Count.Text".GetLocalized(),
                shown)
            : string.Empty;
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
        OnPropertyChanged(nameof(VisualColumnVisibility));
        OnPropertyChanged(nameof(WipColumnVisibility));
        OnPropertyChanged(nameof(VisualColumnIndex));
        OnPropertyChanged(nameof(VisualColumnSpan));
        OnPropertyChanged(nameof(WipColumnIndex));
        OnPropertyChanged(nameof(WipColumnSpan));
        OnPropertyChanged(nameof(VisualCount));
        OnPropertyChanged(nameof(WipCount));
    }

    /// <summary>
    /// Take the term the requester has typed so far without asking the plant. The reads happen on Enter and when the
    /// box loses focus, so this only records what is in the box; a term that no longer names the accepted part
    /// withdraws that part.
    /// </summary>
    /// <param name="text">What the box holds now.</param>
    public void NoteTypedTerm(string text) => SearchText = text;

    /// <summary>
    /// Read the term the box holds when it loses focus, which is the other moment the requester is done typing.
    /// </summary>
    /// <returns>A task that completes when the read has landed.</returns>
    /// <remarks>
    /// Only a term the cards do not already describe is read. Clicking a card takes the focus out of the box, and
    /// re-asking about the number that is already on screen would send a read the click has already made pointless. A
    /// read still in flight never short-circuits: the newer term is what the step should be waiting for.
    /// </remarks>
    public Task SearchOnFocusLostAsync() =>
        !IsSearching && string.Equals(SearchText.Trim(), _lastReadTerm, StringComparison.Ordinal)
            ? Task.CompletedTask
            : SearchAsync(CancellationToken.None);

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
        await SearchAsync(CancellationToken.None);

        await SubmitQueryAsync(null, text);
        await AdvanceIfAnswerableAsync();
    }

    /// <summary>
    /// Accept the part card the requester clicked, exactly as submitting the number would, and leave the step when
    /// that card is the whole answer.
    /// </summary>
    /// <param name="item">The card the grid reported as clicked.</param>
    /// <returns>A task that completes when the part has been taken and its on-hand figure read.</returns>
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
    /// decision twice. Advance is attempted rather than forced: a screen that is asking a question a click cannot
    /// answer, and a step whose own read failed, are not answered yet, and the step stays with what is left to do
    /// still on screen.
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
    /// The exceptions are the things a click cannot answer — the wrong-material statement, which is off by default
    /// and would be lost — and a quantity read that failed and still has its own retry on screen. The non-conforming
    /// box and the state question are always on a step the requester works through in one click, so their default
    /// answer is taken when the card is clicked and they do not hold the step open.
    /// </remarks>
    public bool ShowsContinue =>
        WrongMaterialVisibility == Visibility.Visible
        || IsQuantityUnavailable;

    /// <inheritdoc />
    protected override void OnStepAnswerChanged() => OnPropertyChanged(nameof(ShowsContinue));

    /// <summary>
    /// Accept the part the requester picked. A different part clears the reading it produced, and the sequence
    /// unless the card that was clicked names one (FR-008).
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

        RecordAcceptedPartDetails(part);
        ChooseDefaultProductState();

        await LoadAcceptedPartQuantityAsync();
    }

    /// <summary>
    /// Record the part's description, and the sequence when this step states one.
    /// </summary>
    private void RecordAcceptedPartDetails(GenericRequestPartOption part)
    {
        // The part's own description travels with it, so the queue row says what the part is. A floor card's own
        // description is the operation's name — "Press Room 330 Ton Stamtec" is where the part stands, not what it is
        // — so the part master's word for the number is recorded and an absent one is left blank rather than putting
        // the press where the part's description belongs (owner direction, 2026-12-11).
        Draft.PartDescription = part.HasOperation ? PartMasterDescription(part) : part.Description;

        // The card's own column is where the part came from, whether or not this step states a sequence for it. The
        // quantity read may be answered by the other system, and a card with no operation states no sequence, so
        // neither of those can stand in for the system the requester actually chose.
        Draft.PartSource = part.Source;

        // A floor card names the operation the part is standing at, and a sequence and an operation are the same
        // thing in this flow: taking that card states the sequence too. A part card names no operation, so it states
        // the part alone and withdraws any sequence that was there — nothing on this screen asks for one any more
        // (owner direction, 2026-12-07).
        if (StatesSequence)
        {
            Draft.Sequence = part.HasOperation ? part.Operation : string.Empty;
            Draft.SequenceSource = part.HasOperation ? SequenceSource.WipFloor.ToString() : string.Empty;
        }
    }

    /// <summary>
    /// Answer a product's state from the first choice when the requester has not stated one.
    /// </summary>
    private void ChooseDefaultProductState()
    {
        // A product is the one kind of part whose state the number cannot carry: the same number is a finished good,
        // work in process, or work at a vendor. The step asks, and the card the requester clicked no longer does.
        if (IsProductPart && ProductStateChoice.Length == 0)
        {
            ProductStateChoice = ProductStateChoices.Count > 0 ? ProductStateChoices[0] : string.Empty;
        }
    }

    /// <summary>
    /// Read the accepted part's on-hand quantity, clearing the sequence a delivery does not state first.
    /// </summary>
    private async Task LoadAcceptedPartQuantityAsync()
    {
        // A delivery does not wait on a quantity — it names where the part goes, not where it stands — but the read
        // still happens, because the card draws how much of the part is in house and that figure is the same fact a
        // pickup's card shows (owner direction, 2026-12-11).
        if (!ReadsQuantity)
        {
            ClearSequenceAndReading();
        }

        // Everything that does read one reads it the same way: at the operation a floor card named, or across the
        // whole part when the card named none (owner direction, 2026-12-07).
        await LoadQuantityAsync();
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
        HasNoStockMatch = false;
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
        await SearchAsync(CancellationToken.None);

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
        // kind, the same system, and, for a floor card, the same operation. Falling back progressively keeps a
        // number only one system answered restorable.
        var restored = candidates.FirstOrDefault(part =>
                PartTypeOf(part) == Draft.PartType
                && (Draft.PartSource is null || part.Source == Draft.PartSource)
                && string.Equals(part.Operation, Draft.Sequence, StringComparison.OrdinalIgnoreCase))
            ?? candidates.FirstOrDefault(part =>
                PartTypeOf(part) == Draft.PartType
                && (Draft.PartSource is null || part.Source == Draft.PartSource))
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
        Draft.PartSource = restored.Source;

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

        await LoadQuantityAsync();
    }

    protected override void CommitToDraft()
    {
        if (AcceptedPart is { } part)
        {
            Draft.PartNumber = part.PartNumber;
            Draft.PartDescription = part.HasOperation ? PartMasterDescription(part) : part.Description;
            Draft.PartType = PartTypeOf(part);
            Draft.PartSource = part.Source;
        }

        // The product's state is derived from the part's available sequences by the same rule the work-order and
        // label flows use; the old manual state choice is no longer what records it.
        Draft.ProductState = ProductStateForStage(QuantityReading?.Stage);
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

        if (QuantityReading is { } reading)
        {
            Draft.PartStage = reading.Stage;
            Draft.QuantityReading = reading;
        }
    }

    /// <summary>
    /// The part master's own description for a floor card's number, or empty when it answered nothing for it.
    /// </summary>
    /// <remarks>
    /// The Visual answer is read before the stock rule hides a row with nothing on hand, because a part the floor
    /// holds with none in Visual is exactly the case this description is for.
    /// </remarks>
    private string PartMasterDescription(GenericRequestPartOption part) =>
        _visualMatches
            .FirstOrDefault(candidate => string.Equals(
                candidate.PartNumber,
                part.PartNumber,
                StringComparison.OrdinalIgnoreCase))
            ?.Description
        ?? string.Empty;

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
            await _classifications.RefreshAsync(CancellationToken.None);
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
        Draft.PartSource = null;
        ClearSequenceAndReading();

        if (Draft.JobFill is { IsPartFromJob: true })
        {
            ForgetTheJobPart();
        }

        NotifyAnswerChanged();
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
        OnPropertyChanged(nameof(StatesSequence));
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

    partial void OnHasNoStockMatchChanged(bool value) => OnPropertyChanged(nameof(NoStockMatchVisibility));

    partial void OnShowZeroStockChanged(bool value)
    {
        ApplyStockFilter();
        UpdateMatchState();
        NotifyCompletionColumnsChanged();
        NotifyAnswerChanged();
    }

    partial void OnIsSearchingChanged(bool value) => OnPropertyChanged(nameof(SearchingVisibility));

    partial void OnCountTextChanged(string value) => OnPropertyChanged(nameof(HasCount));

    partial void OnStageLabelChanged(string value) => OnPropertyChanged(nameof(StageVisibility));

    partial void OnNextResourceDisplayChanged(string value)
    {
        OnPropertyChanged(nameof(HasNextResource));
        OnPropertyChanged(nameof(NextResourceVisibility));
    }

    partial void OnHasNothingOnHandChanged(bool value) => OnPropertyChanged(nameof(NothingOnHandVisibility));

    partial void OnQuantityAttemptedAtUtcChanged(DateTimeOffset? value) => OnPropertyChanged(nameof(QuantityAttemptedAtDisplay));

    /// <summary>
    /// Read what is on hand for the accepted part: at the operation a floor card named, or across the whole part when
    /// the card named none — which is every part card, and every coil and flatstock (owner direction, 2026-12-07).
    /// </summary>
    /// <remarks>
    /// A part-wide figure has no operation behind it, so the operation-derived details — the stage, the next
    /// resource — are empty there rather than borrowed from a sequence that was never stated.
    /// </remarks>
    private async Task LoadQuantityAsync()
    {
        if (AcceptedPart is not { } part)
        {
            return;
        }

        var reading = part.HasOperation
            ? await _data.ReadQuantityAsync(part.PartNumber, part.Operation, CancellationToken.None)
            : await _data.ReadPartQuantityAsync(part.PartNumber, CancellationToken.None);

        QuantityReading = reading;
        QuantityPresentation = reading.Presentation;
        QuantityAttemptedAtUtc = reading.AttemptedAtUtc;

        QuantityFigure = reading.FigureDisplay;
        QuantityAnsweredBy = reading.AnsweredByDisplay;
        StageLabel = part.HasOperation && reading.IsAnswered ? StageKey(reading.Stage).GetLocalized() : string.Empty;
        NextResourceDisplay = part.HasOperation ? reading.NextResource : string.Empty;
        HasNothingOnHand = reading.IsAnswered
            && reading.Kind == GenericRequestQuantityKind.OnHand
            && reading.Figure is 0m;

        NotifyAnswerChanged();
    }

    /// <summary>Re-read the figure this step asked for, however it was asked.</summary>
    private Task RetryQuantityAsync() => LoadQuantityAsync();

    private void ClearSequenceAndReading()
    {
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
        GenericRequestPartStage.OutsideService => "GenericRequest_Part_Stage_OutsideService.Content",
        _ => "GenericRequest_Part_Stage_Unknown.Content",
    };

    private static GenericRequestProductState ProductStateForStage(GenericRequestPartStage? stage) => stage switch
    {
        GenericRequestPartStage.FinishedGood => GenericRequestProductState.Finished,
        GenericRequestPartStage.Wip => GenericRequestProductState.InProcess,
        GenericRequestPartStage.OutsideService => GenericRequestProductState.OutsideService,
        _ => GenericRequestProductState.Unknown,
    };

    private static string FormatAttempt(DateTimeOffset? attemptedAtUtc) =>
        attemptedAtUtc is { } at ? at.ToLocalTime().ToString("g", CultureInfo.CurrentCulture) : string.Empty;

    /// <summary>The step leaves the screen; the read it last asked for is cancelled and released.</summary>
    public void Dispose()
    {
        _searchCancellation?.Dispose();
        _searchCancellation = null;
    }
}
