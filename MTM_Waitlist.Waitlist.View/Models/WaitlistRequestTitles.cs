using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Module_Settings.Services;

namespace MTM_Waitlist.Module_Waitlist.Models;

/// <summary>
/// The two lines every waitlist card reads.
/// <para>
/// <b>Line 1</b> is the card's heading — the Category and, where the Item's identifier is a value, the Item itself —
/// and <b>Line 2</b> is the Item's identifier. Both are resolved from the Item the request was raised with, through
/// the catalog and <see cref="RequestItemLine2Resolver"/> — so the card reads <c>category</c> + <c>item</c> and
/// nothing else (<c>contracts/card-and-identifier.md</c> §2–§3, FR-005).
/// </para>
/// <para>
/// There is deliberately <b>no legacy fallback</b>: the retired type/subtype pair is not read here, not stored
/// on the request, and not consulted when an Item cannot be resolved (FR-003, FR-023). An Item the catalog does
/// not describe yields an empty first line and the resolver's configuration report on the second, never an
/// invented phrase.
/// </para>
/// </summary>
public static class WaitlistRequestTitles
{
    private static readonly RequestItemLine2Resolver s_resolver = new();

    /// <summary>
    /// Card Line 1 — the heading: the Category's word and, where the Item's identifier is a value rather than the
    /// Item's own name, the Item itself, followed by a colon (`Pickup Finished Goods (FG):`). An Item that defines its
    /// own first line — a die writes its part beside its number — keeps that line
    /// (<c>contracts/card-and-identifier.md</c> §2). Empty when the stored Item code is not catalogued; a missing
    /// code is reported through Line 2 rather than papered over here.
    /// </summary>
    public static string ResolveLine1(RequestItemDefinition? item, RequestItemLine2Context? context = null)
        => item is null ? string.Empty : s_resolver.ResolveLine1(item, context);

    /// <summary>
    /// Card Line 2 — the identifier, resolved from the Item's <see cref="RequestItemDefinition.CardLine2Template"/>
    /// against the job snapshot and the captured answer (<c>contracts/card-and-identifier.md</c> §3). An
    /// unresolvable token renders the Item's own display name and reports the configuration problem: never a
    /// blank, never a fabricated value (FR-026).
    /// </summary>
    public static RequestItemLine2Result ResolveLine2(RequestItemDefinition? item, RequestItemLine2Context context)
        => item is null
            ? new RequestItemLine2Result(
                string.Empty,
                false,
                RequestItemLine2Resolver.ProblemKey,
                RequestItemLine2Resolver.ResolveProblemMessage(null!, null))
            : s_resolver.Resolve(item, context ?? new RequestItemLine2Context());

    /// <summary>
    /// The values the Item's templates resolve against, taken from what the request carries and from the
    /// requesting job.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The request holds one captured answer, and where the Item's identifier <b>is</b> that answer the template
    /// says so: a template naming <c>{dunnage_part}</c> is filled from the captured answer, which is the dunnage
    /// part the operator ended on — one the job carried, or their substitute — and a template naming
    /// <c>{component}</c> is filled from it for the same reason, because the component Items ask the operator
    /// which component they need just as the dunnage Items ask which part. The stored request cannot tell those
    /// apart and does not need to: the request stores what the operator said they needed (FR-035, FR-048, FR-051).
    /// </para>
    /// <para>
    /// A template naming <c>{part_number}</c> is filled with the <b>part the request is about</b> — see
    /// <see cref="PartNumberFor"/> — and a template naming <c>{scrap_type}</c> with the scrap type the request is
    /// about: the type the requester stated on a generic request, and otherwise the one the job has already decided
    /// (FR-030). Both are job values the request never stored, so both come from the job snapshot
    /// the composition root hands in, except the stated scrap type, which the request is the only record of. Each one
    /// is filled only when the Item's templates actually name it, so an
    /// Item that asks for none of them is handed none of them and its card is unchanged (FR-053). Every token left
    /// unfilled stays unresolved, with the Item's own display name shown — never a substituted value, never a blank
    /// (<c>contracts/card-and-identifier.md</c> §3).
    /// </para>
    /// <para>
    /// A die request is the one place where the captured answer <b>is</b> a die: <c>input_value</c> carries which
    /// die the request is for, which is what keeps two entries raised from one job apart (FR-054, D22). So where
    /// the request stored a die, that die is the one the card names — matched against the job's own list so its
    /// number and its location are read apart from the stored label rather than guessed at — and the job's primary
    /// die stands in only when nothing was stored, so a request raised before the picker learned to record its die
    /// still renders (FR-057).
    /// </para>
    /// </remarks>
    public static RequestItemLine2Context ResolveContext(
        WaitlistRequest? request,
        RequestJobPartAvailability? jobAvailability = null)
    {
        var answer = request?.InputValue;
        var item = request?.ItemDefinition;
        var job = jobAvailability;

        // The die is handed over when a template names the die at all — as its own composed value, as the part and
        // the die written together, or as either half of it — so an Item that writes `{die}` is not left unresolved
        // while one that writes `{die_number}` still resolves (FR-053, FR-056).
        var namesDie = NamesDie(item);

        var storedDie = namesDie ? answer : null;
        var choseADie = !string.IsNullOrWhiteSpace(storedDie);
        var chosen = choseADie ? FindDie(job, storedDie) : null;

        // A generic request has no job, so the die and where it lives are the two answers the request stored when
        // it was raised. Without them the card could name the die from its value alone but never its location
        // (020 FR-012).
        var statedDie = StatedDie(request);

        // A generic request has no job, so the part it proved is recorded on the request itself rather than on a job
        // snapshot. Without it a generic part request's card names no part at all: the value column carries the
        // answer only for the items that are one answer, and a proved part is not (owner report, 2026-12-11).
        var statedPart = StatedPart(request, answer);

        return new RequestItemLine2Context(
            Answer: answer,
            // The component the operator picked is the one answer the request carries, exactly as the dunnage part
            // they picked is — so a component Item's identifier is that answer and never a word for the kind of
            // thing it is (FR-035).
            Component: NamesToken(item, "component") ? Trimmed(answer) ?? statedPart : null,
            PartNumber: NamesToken(item, "part_number") ? PartNumberFor(item, job) ?? statedPart : null,
            ScrapType: NamesToken(item, "scrap_type") ? StatedScrapType(request) ?? job?.ScrapType : null,
            DunnagePart: NamesToken(item, "dunnage_part") ? answer : null,
            JobPartNumber: NamesToken(item, "job_part_number") ? job?.JobPartNumber : null,
            DieNumber: namesDie
                ? DieNumberText(choseADie, chosen, statedDie, storedDie, job)
                : null,
            DieLocation: namesDie
                ? DieLocationText(choseADie, chosen, statedDie, job)
                : null,
            // The part the die is for: what a generic request recorded when it was raised — the part the die was
            // found through — or, for a work-order request, the job's own part. The card's first line writes the two
            // together, so a handler reads which part the die makes without opening anything (owner decision).
            DiePartNumber: namesDie
                ? statedDie?.DiePartNumber ?? job?.JobPartNumber
                : null,
            // The waitlist name the job records for the dunnage part, so the card names it by its waitlist name
            // rather than by its internal part number; the part number stays in DunnagePart for the picture match.
            DunnageDisplayName: NamesToken(item, "dunnage_part")
                ? FindDunnageWaitlistName(job, answer) ?? RecordedDunnageWaitlistName(request, answer)
                : null);
    }

    /// <summary>The waitlist name the job records for the chosen dunnage part, or null when it records none.</summary>
    private static string? FindDunnageWaitlistName(RequestJobPartAvailability? job, string? partNumber)
    {
        var trimmed = Trimmed(partNumber);
        if (trimmed is null || job is null)
        {
            return null;
        }

        var part = job.DunnageParts.FirstOrDefault(candidate =>
            string.Equals(candidate?.PartNumber?.Trim(), trimmed, StringComparison.OrdinalIgnoreCase));
        return Trimmed(part?.WaitlistName);
    }

    /// <summary>The waitlist name a generic request recorded for the chosen dunnage part, or null when it recorded none.</summary>
    private static string? RecordedDunnageWaitlistName(WaitlistRequest? request, string? partNumber)
    {
        var trimmed = Trimmed(partNumber);
        if (trimmed is null || request is not { IsGeneric: true })
        {
            return null;
        }

        var recorded = GenericRequestDunnageAnswer.TryRead(request.Answers);
        return recorded is not null
            && string.Equals(recorded.PartNumber?.Trim(), trimmed, StringComparison.OrdinalIgnoreCase)
                ? Trimmed(recorded.WaitlistName)
                : null;
    }

    /// <summary>Whether an Item's template names the die at all, in any of the four forms it can be written.</summary>
    private static bool NamesDie(RequestItemDefinition? item) =>
        NamesToken(item, "die")
        || NamesToken(item, "die_number")
        || NamesToken(item, "die_location")
        || NamesToken(item, "die_with_part");

    /// <summary>The die the request stated, for a generic request that recorded one, or <see langword="null"/>.</summary>
    private static GenericRequestDieAnswer? StatedDie(WaitlistRequest? request) =>
        request is { IsGeneric: true } ? GenericRequestDieAnswer.TryRead(request.Answers) : null;

    /// <summary>The part a generic request proved, or <see langword="null"/> for a work-order request.</summary>
    private static string? StatedPart(WaitlistRequest? request, string? answer) =>
        request is { IsGeneric: true }
            ? Trimmed(GenericRequestPartAnswer.TryRead(request.Answers)?.PartNumber) ?? Trimmed(answer)
            : null;

    /// <summary>The die the card names: the one chosen when one was stored, otherwise the job's own die.</summary>
    private static string? DieNumberText(
        bool choseADie,
        RequestDiePart? chosen,
        GenericRequestDieAnswer? statedDie,
        string? storedDie,
        RequestJobPartAvailability? job) =>
        choseADie ? chosen?.PartNumber ?? statedDie?.DieNumber ?? storedDie : job?.DieNumber;

    /// <summary>Where the die lives: its own location when one was chosen, otherwise the job's die location.</summary>
    private static string? DieLocationText(
        bool choseADie,
        RequestDiePart? chosen,
        GenericRequestDieAnswer? statedDie,
        RequestJobPartAvailability? job) =>
        choseADie ? chosen?.Location ?? statedDie?.DieLocation : job?.DieLocation;

    /// <summary>
    /// The scrap type a generic request states on itself, or <see langword="null"/> when it states none or is a
    /// work-order request.
    /// </summary>
    /// <remarks>
    /// A work-order request reads the type its job decided, which is the value the job snapshot carries. A generic
    /// request has no job at all, so its own answer is the only place the type can come from, and a card whose
    /// identifier names the type would otherwise fall back to the Item's display name (FR-005).
    /// </remarks>
    private static string? StatedScrapType(WaitlistRequest? request) =>
        request is { IsGeneric: true }
            ? GenericRequestScrapAnswer.TryRead(request.Answers)?.ScrapType
            : null;

    /// <summary>
    /// The <b>material part</b> the request is about, or <see langword="null"/> when the request names no
    /// material at all.
    /// </summary>
    /// <param name="request">The request, whose stored Item and captured answer are read.</param>
    /// <param name="jobAvailability">The requesting job, which is where a material the request never stored comes from.</param>
    /// <returns>The part number, or <see langword="null"/>.</returns>
    /// <remarks>
    /// This is the same value the card's identifier resolves from — the component the operator chose for a
    /// component Item, the coil or the flatstock the job holds, or the job's own part number for an Item that is
    /// about no particular material — stated once so the picture the card draws and the part the card names can
    /// never disagree (FR-005, FR-019). A request that names no material answers null rather than a guess, and its
    /// card draws the one shared placeholder instead of artwork chosen on its behalf (FR-014, FR-020).
    /// </remarks>
    public static string? ResolveMaterialPartNumber(
        WaitlistRequest? request,
        RequestJobPartAvailability? jobAvailability = null)
    {
        var item = request?.ItemDefinition;
        if (item is null)
        {
            return null;
        }

        // A generic request states the part on itself, so that answer is what its picture is looked up by when there
        // is no job to ask — the same value its identifier names (owner report, 2026-12-11).
        var statedPart = request is { IsGeneric: true }
            ? Trimmed(GenericRequestPartAnswer.TryRead(request.Answers)?.PartNumber) ?? Trimmed(request.InputValue)
            : null;

        // A component Item asks which component the operator needs, so the part it is about is the answer they gave
        // and not a job value: its identifier names `{component}`, never `{part_number}`, and the two are answered
        // here so the card's picture and its second line cannot name two parts (FR-035, FR-019).
        if (NamesToken(item, "component"))
        {
            return Trimmed(request!.InputValue) ?? statedPart;
        }

        if (NamesToken(item, "part_number") is false)
        {
            return null;
        }

        return Trimmed(PartNumberFor(item, jobAvailability)) ?? statedPart;
    }

    /// <summary>
    /// The picture of the <b>dunnage part</b> the operator chose, or <see langword="null"/> when the request names
    /// no dunnage part or its part carries no picture.
    /// </summary>
    /// <param name="context">The values the Item's templates resolve against, whose <c>dunnage_part</c> answer is
    /// the part the operator ended on.</param>
    /// <param name="jobAvailability">The requesting job, which is where a dunnage part's picture is held.</param>
    /// <returns>The chosen part's picture as an absolute path, or <see langword="null"/>.</returns>
    /// <remarks>
    /// <para>
    /// A dunnage request is about the dunnage part the operator picked, so the card draws that part's picture —
    /// the same part its second line names. Without this the dunnage Items resolve to no picture at all: their
    /// identifier names <c>{dunnage_part}</c> and not <c>{part_number}</c>, so
    /// <see cref="ResolveMaterialPartNumber"/> answers nothing for them and the card always drew the placeholder
    /// even when the part had a picture (FR-019).
    /// </para>
    /// <para>
    /// The path is read from the job rather than resolved by the part-picture resolver, because a dunnage part's
    /// picture is stored against the receiving store's dunnage catalogue and lives under the dunnage picture root,
    /// not under the part-picture storage the resolver owns. The job snapshot already carries it, resolved and
    /// checked, so this costs no read of its own.
    /// </para>
    /// </remarks>
    public static string? ResolveDunnagePartPicturePath(
        RequestItemLine2Context? context,
        RequestJobPartAvailability? jobAvailability,
        IReadOnlyDictionary<string, string>? answers = null)
    {
        var dunnagePartNumber = Trimmed(context?.DunnagePart);
        if (dunnagePartNumber is null)
        {
            return null;
        }

        if (jobAvailability is not null)
        {
            var part = jobAvailability.DunnageParts.FirstOrDefault(candidate =>
                string.Equals(candidate?.PartNumber?.Trim(), dunnagePartNumber, StringComparison.OrdinalIgnoreCase));

            var fromTheJob = Trimmed(part?.ImagePath);
            if (fromTheJob is not null)
            {
                return fromTheJob;
            }
        }

        // A generic request has no job, so the picture it recorded for itself is the only one there is. A job
        // snapshot that carries the part but no picture is not improved by this: the record answers nothing for it
        // either, and the card stays on the shared placeholder.
        return Trimmed(GenericRequestDunnageAnswer.TryRead(answers)?.PicturePath);
    }

    /// <summary>
    /// The sentence a request carries when the dunnage part it names has left the catalogue, or <c>null</c> when
    /// the part is still offered or the request states no dunnage.
    /// </summary>
    /// <param name="answers">The request's stored answers.</param>
    /// <returns>The marker's words, or <see langword="null"/>.</returns>
    /// <remarks>
    /// The part is kept on the request rather than dropped or replaced, so the confirmation, the card and the
    /// detail go on naming it and say that the catalogue no longer offers it (FR-009). One sentence, with no part
    /// number in it: the part number is the line above on every surface that shows this, and repeating it would
    /// let the two readings disagree.
    /// </remarks>
    public static string? ResolveDunnageGoneMarker(IReadOnlyDictionary<string, string>? answers) =>
        GenericRequestDunnageAnswer.TryRead(answers) is { Offered: false }
            ? DunnageGoneMarkerKey.GetLocalized()
            : null;

    /// <summary>The resource key the gone marker's words come from.</summary>
    public const string DunnageGoneMarkerKey = "WaitlistRequest_Dunnage_Gone.Text";

    /// <summary>
    /// The same rule for the Items whose part comes from the job alone, so a surface that has no request in hand
    /// — the confirmation step before the request exists — can still ask it. A component Item answers nothing
    /// here: its part is the operator's answer, which only the request carries.
    /// </summary>
    /// <param name="item">The catalogued Item the request was raised with.</param>
    /// <param name="jobAvailability">The requesting job.</param>
    /// <returns>The part number, or <see langword="null"/>.</returns>
    public static string? ResolveMaterialPartNumber(
        RequestItemDefinition? item,
        RequestJobPartAvailability? jobAvailability = null)
    {
        if (item is null || NamesToken(item, "part_number") is false)
        {
            return null;
        }

        return Trimmed(PartNumberFor(item, jobAvailability));
    }

    /// <summary>
    /// The part a request is <b>about</b>, for the Items whose identifier names <c>{part_number}</c>.
    /// <para>
    /// An Item that is about a material the job holds names <b>that material's own number</b> — the coil or the
    /// flatstock the job carries, which is the part a handler goes and gets — and an Item that is about no
    /// particular material (a table assist, and the finished-goods, non-conforming, work-in-process and
    /// outside-service Items) names the <b>job's own part number</b>, which is the part the request is run
    /// against. That is the same value the request page shows for a declared <c>Part</c> row, so the two surfaces
    /// cannot disagree about the same request.
    /// </para>
    /// <para>
    /// Which material an Item is about comes from the same rule that decides whether the Item is offered at all
    /// (<see cref="RequestItemPickerRules.RequiredJobPart"/>), so the picker and the card cannot disagree about
    /// what an Item is about (FR-002, FR-013). An Item the job cannot supply a part for yields nothing, and its
    /// card reports the configuration problem rather than showing a name in place of a part (FR-026).
    /// </para>
    /// </summary>
    private static string? PartNumberFor(RequestItemDefinition? item, RequestJobPartAvailability? job)
    {
        if (item is null || job is null)
        {
            return null;
        }

        // The merged Pickup Item covers a coil or a flatstock, so the material the job actually holds decides
        // (D21); every other material Item names the one material it is about.
        return RequestItemPickerRules.RequiredJobPart(item) switch
        {
            RequestJobPartKind.Coil => Trimmed(job.CoilPartNumber),
            RequestJobPartKind.CoilOrFlatstock => Trimmed(job.CoilPartNumber) ?? Trimmed(job.FlatstockPartNumber),
            RequestJobPartKind.Flatstock => Trimmed(job.FlatstockPartNumber),
            _ => Trimmed(job.JobPartNumber),
        };
    }

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// The die the request stored, found among the dies the job carries so its number and its location can be read
    /// apart. A stored value the job no longer carries — or a job snapshot that was not handed in — resolves to
    /// <see langword="null" />, and the stored value is then treated as the die's number alone rather than being
    /// split at a separator that also occurs inside a die's own number.
    /// </summary>
    private static RequestDiePart? FindDie(RequestJobPartAvailability? job, string? storedDie) =>
        job?.Dies.FirstOrDefault(die => NamesThisDie(die, storedDie));

    /// <summary>
    /// Whether a stored answer names this die. <b>Every spelling the app has ever composed is accepted on purpose:</b>
    /// the die's number alone (<c>FGT0002000</c>, what it composes today), the bracketed form
    /// (<c>FGT0002000 - (DIE SHOP)</c>, shipped briefly on 2026-09-20) and the hyphen-joined form
    /// (<c>FGT0002000-DIE SHOP</c>, the original). A request raised under an earlier rule still carries that
    /// spelling in <c>input_value</c>, and it must keep naming its own die — losing that would silently fall the
    /// card back to the job's primary die, which is the very failure the stored value exists to prevent
    /// (FR-054, FR-057).
    /// </summary>
    private static bool NamesThisDie(RequestDiePart die, string? storedDie)
    {
        var stored = storedDie?.Trim();
        if (string.IsNullOrEmpty(stored))
        {
            return false;
        }

        if (string.Equals(die.Label, stored, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!die.HasLocation)
        {
            return false;
        }

        // The two retired spellings, both of which folded the location into the name.
        return string.Equals($"{die.PartNumber} - ({die.Location})", stored, StringComparison.OrdinalIgnoreCase)
            || string.Equals($"{die.PartNumber}-{die.Location}", stored, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Whether an Item's identifier names the component it is about, which is what makes its card able to open the
    /// part's stock window.
    /// </summary>
    /// <remarks>
    /// A pickup's component is as much a part to look up as a delivery's, so both open the window from the same rule
    /// rather than from a list of Item codes (owner direction, 2026-12-11).
    /// </remarks>
    public static bool NamesComponent(RequestItemDefinition? item) => NamesToken(item, "component");

    /// <summary>
    /// Whether an Item's identifier names the part it is about, which is what makes its card able to open the part's
    /// stock window.
    /// </summary>
    public static bool NamesPart(RequestItemDefinition? item) => NamesToken(item, "part_number");

    /// <summary>
    /// Whether an Item's templates ask for the named token. Both lines are consulted: an Item's first line may
    /// name a job value its identifier does not (the die Items name the job's part number on Line 1 and the die
    /// itself on Line 2), and a value is only handed over where something actually asks for it.
    /// </summary>
    private static bool NamesToken(RequestItemDefinition? item, string token) =>
        NamesTokenIn(item?.CardLine1Template, token) || NamesTokenIn(item?.CardLine2Template, token);

    private static bool NamesTokenIn(string? template, string token) =>
        template?.Contains($"{{{token}}}", StringComparison.OrdinalIgnoreCase) == true;
}
