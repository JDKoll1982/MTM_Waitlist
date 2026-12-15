namespace MTM_Waitlist.Module_Waitlist.Models;

using MTM_Waitlist.Module_Settings.Models;

/// <summary>
/// Accumulates the user's choices as they move through the New Request wizard.
/// A single instance is created when the green + button is tapped and is threaded
/// through the wizard pages as the navigation parameter so every step shares the
/// same in-progress request.
/// </summary>
/// <remarks>
/// Re-laid for specs/004-unified-card-item-picker (US1): the wizard asks for a work centre, a Category and an
/// Item, then at most the one answer the Item's stored configuration requires — so the accumulated choice is the
/// Category/Item pair rather than a request type and a subtype (FR-003, FR-004).
/// </remarks>
public sealed class NewRequestFlowState
{
    public string Building { get; set; } = string.Empty;

    public string WorkCenter { get; set; } = string.Empty;

    /// <summary>The umbrella Category the requester chose.</summary>
    public RequestCategory? Category { get; set; }

    /// <summary>The Item the requester chose under <see cref="Category"/>.</summary>
    public RequestItemDefinition? Item { get; set; }

    /// <summary>
    /// The chosen Item's stored behaviour, read once as the Item step was entered (FR-013, FR-024). It is what
    /// the Details step renders from — never the Item's identity (FR-013).
    /// </summary>
    public RequestItemConfiguration? ItemConfiguration { get; set; }

    /// <summary>
    /// What the requesting work centre's active setup job actually has, resolved <b>between</b> the Category and
    /// the Item step so an unsupported Item is never built, bound or offered (FR-002, contract §3).
    /// </summary>
    public RequestJobPartAvailability Availability { get; set; } = RequestJobPartAvailability.None;

    public string? InputValue { get; set; }

    /// <summary>
    /// The answers the flow captured <b>beyond</b> <see cref="InputValue"/>, keyed by the label the Item declares
    /// (<c>data-model.md</c> §10). A blank answer is never recorded, so no cell is added for it (FR-006).
    /// </summary>
    /// <remarks>
    /// One answer per Item stays in <see cref="InputValue"/> — the die, component and dunnage choices, the
    /// description, and the wrong-part Items' reason — while every further answer is a labelled entry here: the
    /// hopper's size, the die-shop flag, the incorrect part, the weight of coil, and the skid count. The labels are
    /// the ones the Item's configuration declares, because that is the label the card reads its cell back under
    /// (FR-073, FR-081).
    /// </remarks>
    public Dictionary<string, string> Answers { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Records an answer under the label the Item declares. A blank answer records nothing and clears a previously
    /// recorded one, because a blank answer is no answer (FR-006).
    /// </summary>
    /// <param name="label">The label the Item's configuration declares the field under.</param>
    /// <param name="value">The answer, or null/blank for none.</param>
    public void RecordAnswer(string label, string? value)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            return;
        }

        var declared = label.Trim();

        if (string.IsNullOrWhiteSpace(value))
        {
            Answers.Remove(declared);
            return;
        }

        Answers[declared] = value.Trim();
    }

    /// <summary>Whether an answer was captured under the label the Item declares.</summary>
    /// <param name="label">The label the Item's configuration declares the field under.</param>
    public bool HasAnswer(string label) =>
        !string.IsNullOrWhiteSpace(label) && Answers.ContainsKey(label.Trim());

    /// <summary>The answer captured under the label the Item declares, or null when none was.</summary>
    /// <param name="label">The label the Item's configuration declares the field under.</param>
    public string? AnswerFor(string label)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            return null;
        }

        return Answers.TryGetValue(label.Trim(), out var value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : null;
    }

    /// <summary>
    /// The dies the operator chose at the die step, in the job's own order, when the Item they picked asks which
    /// die the request is for (FR-054). Empty for every other Item, and for a request raised before the step
    /// existed — so the ordinary one-request wizard is untouched.
    /// </summary>
    /// <remarks>
    /// The request's one value column holds one die, so several dies can never be folded into one entry: this list
    /// is what the confirmation step reads to raise one request per die (D22).
    /// </remarks>
    public IReadOnlyList<RequestDiePart> SelectedDies { get; set; } = Array.Empty<RequestDiePart>();

    /// <summary>
    /// The dunnage part the operator ended on at the dunnage step, when it is <b>not</b> one the job carries —
    /// their substitute (FR-049). It is kept so returning to the step still shows the card they chose; the value
    /// the request stores is <see cref="InputValue"/>, assigned or substituted alike.
    /// </summary>
    public RequestDunnagePart? SelectedDunnagePart { get; set; }

    public string RequesterEmployeeNumber { get; set; } = string.Empty;

    public string RequesterEmployeeName { get; set; } = string.Empty;

    /// <summary>
    /// Builds the <see cref="WaitlistRequestDraft"/>s the accumulated wizard state produces: <b>one per die</b>
    /// the operator chose, and exactly one for every other Item — so the change adds requests rather than
    /// replacing the single-request path the wizard always had (FR-054).
    /// </summary>
    public IReadOnlyList<WaitlistRequestDraft> ToDrafts()
    {
        var dies = SelectedDies ?? Array.Empty<RequestDiePart>();

        return dies.Count == 0
            ? [ToDraftFor(InputValue)]
            : dies.Select(die => ToDraftFor(die.Label)).ToArray();
    }

    /// <summary>
    /// The single draft the rest of the wizard reads. It is the first of <see cref="ToDrafts"/> so the two entry
    /// points can never disagree about what the request carries.
    /// </summary>
    public WaitlistRequestDraft ToDraft() => ToDrafts()[0];

    /// <summary>
    /// What the wizard will raise, one line per entry, in the order it will be raised — the value each request
    /// carries (FR-054).
    /// </summary>
    /// <remarks>
    /// The confirmation step renders <b>this</b> rather than the request's single <see cref="InputValue"/>, which is
    /// what it did until 2026-09-20: with two dies chosen the review showed one die, so it understated a run that was
    /// about to raise two requests. Reading the same list the submission reads is what stops the two from drifting
    /// apart again.
    /// </remarks>
    public IReadOnlyList<string> DetailLines() =>
        ToDrafts()
            .Select(draft => draft.InputValue)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => DisplayValueFor(value!.Trim()))
            .ToArray();

    /// <summary>
    /// The words the confirmation lists for a captured value. A dunnage answer is stored as the part number, but
    /// the confirmation shows the part's waitlist name so no waitlist surface prints the raw part number.
    /// </summary>
    private string DisplayValueFor(string value) =>
        SelectedDunnagePart is { } part
            && string.Equals(value, part.PartNumber?.Trim(), StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(part.WaitlistDisplayName)
                ? part.WaitlistDisplayName
                : value;

    /// <summary>
    /// Builds one final draft carrying the Category and the Item the requester chose (FR-004) and the one value
    /// that entry is for — the die it is about, or the answer the Item's configuration required. The two legacy
    /// members are left empty because no wizard step produces them any more.
    /// </summary>
    private WaitlistRequestDraft ToDraftFor(string? inputValue) => new()
    {
        Building = Building.Trim(),
        WorkCenter = WorkCenter.Trim(),
        Category = Category?.ToString() ?? string.Empty,
        Item = Item?.Id ?? string.Empty,
        InputValue = inputValue,
        Answers = CapturedAnswers(),
        // The job's own work order, not the work centre. This column is named for the job the request was raised
        // against, and until 2026-10-16 it was fed `WorkCenter` — so every stored request carried its press where
        // its work order belongs, and the details page printed `100-03` in the Work order row. The job snapshot
        // the flow resolved between the Category and Item steps is what knows the real `WO-######`; a work centre
        // with no active job leaves it blank rather than filled with the press, and the page then draws no Work
        // order row instead of a wrong one (FR-002, FR-053).
        ActiveSetupJobId = (Availability.WorkOrder ?? string.Empty).Trim(),
        WorkCenterName = WorkCenter.Trim(),
        RequesterEmployeeNumber = RequesterEmployeeNumber.Trim(),
        RequesterEmployeeName = RequesterEmployeeName.Trim(),
        RequestedUtc = DateTimeOffset.UtcNow,
    };

    /// <summary>
    /// The answers the flow captured as a label-to-value map, with a blank one left out and no answers payload at
    /// all when nothing was captured — so a request that captured none reads back as capturing none (FR-006).
    /// </summary>
    private IReadOnlyDictionary<string, string>? CapturedAnswers()
    {
        var captured = Answers
            .Where(answer => !string.IsNullOrWhiteSpace(answer.Key) && !string.IsNullOrWhiteSpace(answer.Value))
            .ToDictionary(
                answer => answer.Key.Trim(),
                answer => answer.Value.Trim(),
                StringComparer.Ordinal);

        return captured.Count == 0 ? null : captured;
    }
}
