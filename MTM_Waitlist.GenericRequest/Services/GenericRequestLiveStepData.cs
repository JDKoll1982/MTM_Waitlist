using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.GenericRequest.Models;
using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Module_Settings.Models;
using MTM_Waitlist.Module_Settings.Services;
using MTM_Waitlist.Module_Shared.Helpers;
using MTM_Waitlist.Module_Shared.Models;
using MTM_Waitlist.Module_Shared.Services;

namespace MTM_Waitlist.GenericRequest.Services;

/// <summary>
/// The live answer behind every generic request screen: configured work centers, categories and items read from the
/// stores the work-order wizard already uses, and one request raised through the same write door as every other.
/// </summary>
/// <remarks>
/// <para>
/// Nothing here holds a value of its own. A read either asks a store and reports what came back, or reports that the
/// store could not be reached, which is what keeps a generic request as truthful as a work-order one (FR-028).
/// </para>
/// <para>
/// The die answer is read here (020) through <see cref="IGenericRequestDieData"/>: an Infor Visual search that
/// answers a die number or a part number, lists every die the match owns, and reports a failed read rather than
/// substituting one (FR-002, FR-005). Its read travels read shape 12, so an unreachable plant system is answered
/// from the mtm_mock mirror. The scrap type is read here (019): the plant's one shared list,
/// with any type the arrangement records appended, and no job consulted. Dunnage shipped with its own seam (018):
/// the dunnage step reads <see cref="IDunnageCatalogueReader"/> directly, and this class reads it only at raise time
/// to record whether the chosen part is still offered. The part answer ships too: it lives on
/// <see cref="IGenericRequestPartData"/>, which the part step asks directly.
/// </para>
/// </remarks>
public sealed class GenericRequestLiveStepData : IGenericRequestStepData
{
    private const string LogCategory = "WaitlistGenericRequest";

    private readonly IWorkCenterCatalogService _workCenterCatalogService;
    private readonly INewRequestPickerService _pickerService;
    private readonly IRequestItemConfigurationService _itemConfigurationService;
    private readonly IGenericRequestSubmitter _submitter;
    private readonly IPersonIdentity _personIdentity;
    private readonly IEmployeeDirectoryService _employeeDirectoryService;
    private readonly IGenericRequestDieData _dieData;
    private readonly IDunnageCatalogueReader _catalogueReader;
    private readonly ILuggerArrangementService _luggerArrangement;

    public GenericRequestLiveStepData(
        IWorkCenterCatalogService workCenterCatalogService,
        INewRequestPickerService pickerService,
        IRequestItemConfigurationService itemConfigurationService,
        IGenericRequestSubmitter submitter,
        IPersonIdentity personIdentity,
        IEmployeeDirectoryService employeeDirectoryService,
        IGenericRequestDieData dieData,
        IDunnageCatalogueReader catalogueReader,
        ILuggerArrangementService luggerArrangement)
    {
        _workCenterCatalogService = workCenterCatalogService ?? throw new ArgumentNullException(nameof(workCenterCatalogService));
        _pickerService = pickerService ?? throw new ArgumentNullException(nameof(pickerService));
        _itemConfigurationService = itemConfigurationService ?? throw new ArgumentNullException(nameof(itemConfigurationService));
        _submitter = submitter ?? throw new ArgumentNullException(nameof(submitter));
        _personIdentity = personIdentity ?? throw new ArgumentNullException(nameof(personIdentity));
        _employeeDirectoryService = employeeDirectoryService ?? throw new ArgumentNullException(nameof(employeeDirectoryService));
        _dieData = dieData ?? throw new ArgumentNullException(nameof(dieData));
        _catalogueReader = catalogueReader ?? throw new ArgumentNullException(nameof(catalogueReader));
        _luggerArrangement = luggerArrangement ?? throw new ArgumentNullException(nameof(luggerArrangement));
    }

    /// <inheritdoc />
    public async Task<GenericRequestStepResult<GenericRequestWorkCenterOption>> ReadWorkCentersAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var catalog = await _workCenterCatalogService
                .GetCatalogAsync(_workCenterCatalogService.GetCurrentComputerName(), cancellationToken)
                .ConfigureAwait(false);

            var options = catalog.WorkCenterDetails
                .Where(detail => detail.Value.IsGeneric)
                .OrderBy(detail => detail.Key, StringComparer.CurrentCultureIgnoreCase)
                .Select(detail => new GenericRequestWorkCenterOption(detail.Key, detail.Value.Building))
                .ToArray();

            return options.Length == 0
                ? GenericRequestStepResult<GenericRequestWorkCenterOption>.Empty(DateTimeOffset.UtcNow)
                : GenericRequestStepResult<GenericRequestWorkCenterOption>.Populated(options, DateTimeOffset.UtcNow);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLog.Error(LogCategory, ex, "Reading the generic work centers failed.");
            return GenericRequestStepResult<GenericRequestWorkCenterOption>.Unavailable(DateTimeOffset.UtcNow);
        }
    }

    /// <inheritdoc />
    public Task<GenericRequestStepResult<GenericRequestCategoryOption>> ReadCategoriesAsync(
        string workCenter,
        CancellationToken cancellationToken = default)
    {
        var attemptedAtUtc = DateTimeOffset.UtcNow;

        var offered = GenericRequestCategoryCatalog.All()
            .Where(category => TryResolveCategory(category.Code, out var requestCategory)
                && _pickerService.GetItems(requestCategory).Count > 0)
            .ToArray();

        return Task.FromResult(
            offered.Length == 0
                ? GenericRequestStepResult<GenericRequestCategoryOption>.Empty(attemptedAtUtc)
                : GenericRequestStepResult<GenericRequestCategoryOption>.Populated(offered, attemptedAtUtc));
    }

    /// <inheritdoc />
    public async Task<GenericRequestStepResult<GenericRequestItemOption>> ReadItemsAsync(
        string category,
        CancellationToken cancellationToken = default)
    {
        if (!TryResolveCategory(category, out var requestCategory))
        {
            return GenericRequestStepResult<GenericRequestItemOption>.Empty(DateTimeOffset.UtcNow);
        }

        var definitions = _pickerService.GetItems(requestCategory);
        if (definitions.Count == 0)
        {
            return GenericRequestStepResult<GenericRequestItemOption>.Empty(DateTimeOffset.UtcNow);
        }

        // The Other card is offered on every category, but the row that gives it its question lives under the Other
        // category rather than this one. Without it the card asks nothing, so a press would leave the step with no
        // description at all — which is exactly what the request is for (owner direction, 2026-12-11).
        IReadOnlyList<RequestItemDefinition> offered = definitions;
        var otherDefinition = requestCategory == RequestCategory.Other
            ? null
            : _pickerService.GetItems(RequestCategory.Other).FirstOrDefault(
                definition => string.Equals(definition.Id, "other", StringComparison.OrdinalIgnoreCase));

        if (otherDefinition is not null
            && !definitions.Any(
                definition => string.Equals(definition.Id, otherDefinition.Id, StringComparison.OrdinalIgnoreCase)))
        {
            offered = definitions.Append(otherDefinition).ToArray();
        }

        RequestItemConfigurationSet configurations;
        try
        {
            configurations = await _itemConfigurationService
                .GetConfigurationsAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLog.Error(LogCategory, ex, $"Reading the item configurations for '{category}' failed.");
            return GenericRequestStepResult<GenericRequestItemOption>.Unavailable(DateTimeOffset.UtcNow);
        }

        // An item whose configuration cannot be read cannot be offered, because the flow would then present it
        // without the question it was supposed to ask. The whole step reports unavailable rather than quietly
        // dropping the item, so the requester is told the source is not usable (FR-021, FR-029).
        foreach (var definition in offered)
        {
            if (!configurations.Contains(definition.Id))
            {
                AppLog.Info(LogCategory, $"Item '{definition.Id}' has no usable configuration, so the item step cannot be offered.");
                return GenericRequestStepResult<GenericRequestItemOption>.Unavailable(DateTimeOffset.UtcNow);
            }
        }

        var options = offered
            .Select(definition => ToOption(definition, configurations.Get(definition.Id)))
            .ToArray();

        return GenericRequestStepResult<GenericRequestItemOption>.Populated(options, DateTimeOffset.UtcNow);
    }

    /// <inheritdoc />
    public async Task<GenericRequestStepResult<GenericRequestScrapOption>> ReadScrapTypesAsync(
        CancellationToken cancellationToken = default)
    {
        var attemptedAtUtc = DateTimeOffset.UtcNow;

        try
        {
            // The plant's one scrap-type list, in the order that list holds, then whatever else the arrangement
            // records. The list is in memory, so it cannot fail; the arrangement only extends it (FR-002, research D1).
            var arrangement = await _luggerArrangement.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);

            var choices = new List<GenericRequestScrapOption>(ScrapTypeCatalog.All.Count);

            foreach (var scrapType in ScrapTypeCatalog.All)
            {
                choices.Add(new GenericRequestScrapOption(scrapType));
            }

            foreach (var scrapType in arrangement.ScrapTypes)
            {
                if (IsOfferable(scrapType) && !ScrapTypeCatalog.Contains(scrapType))
                {
                    choices.Add(new GenericRequestScrapOption(scrapType));
                }
            }

            return choices.Count == 0
                ? GenericRequestStepResult<GenericRequestScrapOption>.Empty(attemptedAtUtc)
                : GenericRequestStepResult<GenericRequestScrapOption>.Populated(choices, attemptedAtUtc);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLog.Error(LogCategory, ex, "The scrap types could not be read for the scrap step.");
            return GenericRequestStepResult<GenericRequestScrapOption>.Unavailable(attemptedAtUtc);
        }
    }

    /// <summary>
    /// Whether a type the arrangement records may be offered: the two answers that say <i>whether</i> there is scrap
    /// are not destinations (FR-003).
    /// </summary>
    private static bool IsOfferable(string? scrapType) =>
        !string.IsNullOrWhiteSpace(scrapType)
        && !ScrapDecisionRules.IsNoScrap(scrapType)
        && !ScrapDecisionRules.IsRequiredPlaceholder(scrapType);

    /// <inheritdoc />
    public Task<GenericRequestStepResult<GenericRequestDieOption>> ReadDiesAsync(
        string searchText,
        CancellationToken cancellationToken = default) =>
        _dieData.ReadDiesAsync(searchText, cancellationToken);

    public Task<GenericRequestStepResult<GenericRequestDiePartOption>> ReadDiePartsAsync(
        string searchText,
        CancellationToken cancellationToken = default) =>
        _dieData.ReadPartsAsync(searchText, cancellationToken);

    /// <summary>
    /// Whether a step that reads no rows can be shown.
    /// </summary>
    /// <remarks>
    /// Every step now has a live source of its own, so every step is ready. The die step stopped reporting
    /// unavailable when its Infor Visual search shipped (020): its own read decides the presentation, and an
    /// unreachable source is what the step's unavailable state is for.
    /// </remarks>
    public Task<GenericRequestStepAvailability> ReadStepAvailabilityAsync(
        GenericRequestStep step,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(GenericRequestStepAvailability.Ready(DateTimeOffset.UtcNow));

    /// <inheritdoc />
    public async Task<GenericRequestSubmission> SubmitAsync(
        GenericRequestDraft draft,
        CancellationToken cancellationToken = default)
    {
        var attemptedAtUtc = DateTimeOffset.UtcNow;

        if (draft is null)
        {
            return GenericRequestSubmission.Failed("A request has to be described before it can be raised.", attemptedAtUtc);
        }

        try
        {
            var verification = await VerifyRequesterAsync(cancellationToken).ConfigureAwait(false);

            if (!verification.IsValid)
            {
                return GenericRequestSubmission.Failed(verification.Message, attemptedAtUtc);
            }

            return await RaiseRequestsAsync(draft, verification, attemptedAtUtc, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLog.Error(LogCategory, ex, "Raising the generic request failed.");
            return GenericRequestSubmission.Failed(
                "The request could not be raised because the queue could not be reached. Try again.",
                attemptedAtUtc);
        }
    }

    /// <summary>
    /// Reads the signed-in person's employee record and checks that they may raise a request.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    private async Task<EmployeeVerificationResult> VerifyRequesterAsync(CancellationToken cancellationToken)
    {
        // The requester is the signed-in person and nobody else: the identity comes from the session and the
        // account records, never from anything the draft carries (FR-020).
        var employeeNumber = _personIdentity.EmployeeNumber ?? string.Empty;
        var storedEmployee = await _employeeDirectoryService
            .FindByEmployeeIdentifierAsync(employeeNumber, cancellationToken)
            .ConfigureAwait(false);
        return EmployeeIdentityVerification.Verify(employeeNumber, storedEmployee);
    }

    /// <summary>
    /// Raises every request the draft makes, accumulating what the queue answered, and reports the batch.
    /// </summary>
    private async Task<GenericRequestSubmission> RaiseRequestsAsync(
        GenericRequestDraft draft,
        EmployeeVerificationResult verification,
        DateTimeOffset attemptedAtUtc,
        CancellationToken cancellationToken)
    {
        // A die request may be for several dies, and each chosen die is its own request: the request's one value
        // column holds one die, so folding them together would collapse them on the queue (020 FR-011). Every
        // other answer raises exactly one request, as it always has.
        var dies = CapturedDies(draft);
        var raisedIds = new List<string>();
        var duplicateMessage = string.Empty;

        foreach (var die in dies)
        {
            var outcome = await RaiseRequestForDieAsync(draft, die, verification, attemptedAtUtc, cancellationToken)
                .ConfigureAwait(false);

            var raisedId = outcome.RaisedId;
            if (raisedId is not null)
            {
                raisedIds.Add(raisedId);
                continue;
            }

            // A duplicate is the queue saying the need is already covered, which is an answer rather than a
            // fault: the other chosen dies are still raised, and the result step shows the queue's own words
            // when none of them could be (FR-019).
            var duplicate = outcome.DuplicateMessage;
            if (duplicate is not null)
            {
                if (duplicateMessage.Length == 0)
                {
                    duplicateMessage = duplicate;
                }

                continue;
            }

            // A write that failed proves nothing about the remaining dies, so the walk stops here and says how
            // much of it landed rather than reporting a whole batch that partly did.
            var raisedNote = raisedIds.Count == 0
                ? string.Empty
                : $" {raisedIds.Count} of {dies.Count} requests were raised before it failed.";

            return GenericRequestSubmission.Failed(outcome.FailureMessage + raisedNote, attemptedAtUtc);
        }

        return ConcludeBatch(raisedIds, duplicateMessage, attemptedAtUtc);
    }

    /// <summary>
    /// Reports a batch in which nothing failed: what was raised, else the queue's duplicate, else its refusal.
    /// </summary>
    private static GenericRequestSubmission ConcludeBatch(
        List<string> raisedIds,
        string duplicateMessage,
        DateTimeOffset attemptedAtUtc)
    {
        if (raisedIds.Count > 0)
        {
            return GenericRequestSubmission.Raised(raisedIds, attemptedAtUtc);
        }

        if (duplicateMessage.Length > 0)
        {
            return GenericRequestSubmission.Duplicate(duplicateMessage, attemptedAtUtc);
        }

        return GenericRequestSubmission.Failed(
            "The request could not be raised because the queue did not accept it. Try again.",
            attemptedAtUtc);
    }

    /// <summary>
    /// Raises the one request a chosen die makes — the single request a non-die request makes — and reports what
    /// the queue answered.
    /// </summary>
    private async Task<DieRaiseOutcome> RaiseRequestForDieAsync(
        GenericRequestDraft draft,
        GenericRequestDieOption? die,
        EmployeeVerificationResult verification,
        DateTimeOffset attemptedAtUtc,
        CancellationToken cancellationToken)
    {
        // The answers a generic request records on itself: the part answer when the request states a proved
        // part, the dunnage answer when it asked for one, the scrap type when the requester stated it, and
        // the die when one was chosen. All of them ride the existing answers column.
        var answers = await AnswersForAsync(draft, die, cancellationToken).ConfigureAwait(false);

        var result = await _submitter
            .SubmitAsync(
                new GenericRequestSubmitRequest
                {
                    Building = draft.Building,
                    WorkCenter = draft.WorkCenter,
                    Category = draft.Category,
                    Item = draft.ItemCode,
                    InputValue = die?.DieNumber ?? CapturedValue(draft),
                    Description = draft.Description,
                    Answers = answers,
                    // The job a filled request took its values from is provenance, not identity: the request
                    // stays generic, keeps no work order as its own, and every row a die request raises
                    // records the same job because all of them were filled from it (021 FR-011, FR-013).
                    ProvenanceWorkOrder = draft.JobFill?.WorkOrder,
                    AcceptedWarnings = draft.AcceptedWarnings.Count == 0 ? null : draft.AcceptedWarnings.ToArray(),
                    WorkCenterName = _workCenterCatalogService.GetCurrentComputerName(),
                    RequesterEmployeeNumber = verification.EmployeeNumber,
                    RequesterEmployeeName = verification.EmployeeName,
                    RequestedUtc = attemptedAtUtc,
                    // The due time is deliberately left unset. The store derives it from this request's own
                    // creation time and the allotment its request type configures, through the same
                    // UrgencyDeadlineService the work-order flow uses, so one item waits the same length of
                    // time however the request was raised.
                    IsOverdue = false,
                },
                cancellationToken)
            .ConfigureAwait(false);

        if (result.Status == GenericRequestSubmitStatus.Raised && result.RequestId is { } raisedId)
        {
            AppLog.Info(
                LogCategory,
                $"Raised generic request '{raisedId}' for work center '{draft.WorkCenter}', item '{draft.ItemCode}'"
                + (die is null ? "." : $", die '{die.DieNumber}'."));

            return DieRaiseOutcome.Raised(raisedId.ToString());
        }

        AppLog.Info(LogCategory, $"The generic request was not raised: {result.Status} - {result.Message}");

        return result.Status == GenericRequestSubmitStatus.DuplicateWarningRequired
            ? DieRaiseOutcome.Duplicate(result.Message)
            : DieRaiseOutcome.Failed(result.Message);
    }

    /// <summary>What raising the request for one chosen die produced.</summary>
    private readonly record struct DieRaiseOutcome(string? RaisedId, string? DuplicateMessage, string? FailureMessage)
    {
        public static DieRaiseOutcome Raised(string raisedId) => new(raisedId, null, null);

        public static DieRaiseOutcome Duplicate(string message) => new(null, message, null);

        public static DieRaiseOutcome Failed(string message) => new(null, null, message);
    }

    /// <summary>
    /// The requests one draft raises: one per chosen die when the request states dies, and exactly one otherwise.
    /// </summary>
    /// <remarks>
    /// A die request is the only one that raises several, because the request's single value column holds one die.
    /// Every other request, and a die request that somehow states none, raises the single request the flow has
    /// always raised (FR-011).
    /// </remarks>
    private static IReadOnlyList<GenericRequestDieOption?> CapturedDies(GenericRequestDraft draft) =>
        draft.RequiresDie && draft.SelectedDies.Count > 0
            ? draft.SelectedDies.Cast<GenericRequestDieOption?>().ToArray()
            : new GenericRequestDieOption?[] { null };

    /// <summary>
    /// The one value the request is about, captured in <c>input_value</c>.
    /// </summary>
    /// <remarks>
    /// A dunnage request is about the part the requester picked, and the card's second line reads
    /// <c>{dunnage_part}</c> straight out of this column. Leaving it empty would raise a dunnage request whose card
    /// names nothing, so the chosen part wins over the configured answer whenever the item asked for dunnage. A
    /// scrap request is about the type the requester stated for the same two reasons, and that type is also the
    /// detail the queue tells one request from another by.
    /// </remarks>
    private static string? CapturedValue(GenericRequestDraft draft)
    {
        if (draft.RequiresDunnage && draft.DunnagePart.Length > 0)
        {
            return draft.DunnagePart;
        }

        // A scrap request is about the type the requester stated, and that type is the detail the queue tells one
        // request from another by. Leaving it empty made every scrap request at a work center a duplicate of the
        // first one, which the requester met as a refused raise (FR-005, FR-013).
        if (draft.RequiresScrap && draft.ScrapType.Length > 0)
        {
            return draft.ScrapType;
        }

        // A die request is about the die the requester chose, and that number is the detail the queue tells two
        // requests raised from one item apart (020 FR-011).
        if (draft.RequiresDie && draft.DieNumber.Length > 0)
        {
            return draft.DieNumber;
        }

        // A part request is about the part the requester stated, and that number is the detail the queue tells two
        // requests raised from one part item apart. Without it every pickup or deliver part at the same work center
        // looked like the same request, so a second part was refused as a duplicate.
        if (!draft.RequiresDunnage && !draft.RequiresScrap && !draft.RequiresDie && draft.PartNumber.Length > 0)
        {
            return draft.PartNumber;
        }

        return string.IsNullOrWhiteSpace(draft.Answer) ? null : draft.Answer;
    }

    /// <summary>
    /// Everything the raised request records on itself, or null when it records nothing.
    /// </summary>
    private async Task<IReadOnlyDictionary<string, string>?> AnswersForAsync(
        GenericRequestDraft draft,
        GenericRequestDieOption? die,
        CancellationToken cancellationToken)
    {
        var answers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var pair in PartAnswers(draft) ?? new Dictionary<string, string>())
        {
            answers[pair.Key] = pair.Value;
        }

        // The labels the Item declares, so the queue's own cells carry the values the flow proved about the part
        // instead of resolving nothing for want of a job (owner direction, 2026-12-07).
        foreach (var pair in GenericRequestDeclaredAnswers.For(draft))
        {
            answers[pair.Key] = pair.Value;
        }

        if (draft.RequiresDunnage && draft.DunnagePart.Length > 0)
        {
            foreach (var pair in await DunnageAnswersForAsync(draft, cancellationToken).ConfigureAwait(false))
            {
                answers[pair.Key] = pair.Value;
            }
        }

        // The scrap type the requester stated. Only the type is kept: the lugger it dumps into is resolved live from
        // the arrangement whenever the card is drawn, so a reassignment is followed (FR-005, FR-012, A2).
        if (draft.RequiresScrap)
        {
            foreach (var pair in new GenericRequestScrapAnswer { ScrapType = draft.ScrapType }.ToAnswers())
            {
                answers[pair.Key] = pair.Value;
            }
        }

        // The die this request is for, with where it lives. The card reads both from here because a generic request
        // has no job for the board to look a die up in (020 FR-012).
        if (die is { } chosen)
        {
            foreach (var pair in new GenericRequestDieAnswer
            {
                DieNumber = chosen.DieNumber,
                DieLocation = chosen.Location,
                DiePartNumber = chosen.PartNumber,
            }.ToAnswers())
            {
                answers[pair.Key] = pair.Value;
            }
        }

        return answers.Count == 0 ? null : answers;
    }

    /// <summary>
    /// The dunnage part, its type, its picture and whether the catalogue still offers it (FR-005, FR-008, FR-009).
    /// </summary>
    /// <remarks>
    /// The catalogue is read once more at raise time, which is the only way to know whether the part is still
    /// offered and what its picture is. A read that fails proves nothing, so the part is kept and recorded as
    /// offered rather than being marked gone on the strength of an outage.
    /// </remarks>
    private async Task<Dictionary<string, string>> DunnageAnswersForAsync(
        GenericRequestDraft draft,
        CancellationToken cancellationToken)
    {
        var offered = true;
        var picturePath = string.Empty;
        var waitlistName = string.Empty;

        try
        {
            var parts = await _catalogueReader.ReadAllAsync(cancellationToken).ConfigureAwait(false);
            var chosen = parts.FirstOrDefault(part =>
                string.Equals(part.PartNumber, draft.DunnagePart, StringComparison.OrdinalIgnoreCase));

            if (chosen is null)
            {
                offered = false;
            }
            else
            {
                picturePath = DunnageImagePathResolver.GetDisplayPath(chosen.ImagePath) ?? string.Empty;
                waitlistName = chosen.WaitlistDisplayName;
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLog.Error(LogCategory, ex, "Could not confirm the chosen dunnage part at raise time; keeping it.");
        }

        return new GenericRequestDunnageAnswer
        {
            PartNumber = draft.DunnagePart,
            TypeName = draft.DunnageType,
            WaitlistName = waitlistName,
            PicturePath = picturePath,
            Offered = offered,
        }.ToAnswers();
    }

    /// <summary>
    /// The part answer a generic part request records on itself, or null when the request states no part (FR-016).
    /// </summary>
    /// <remarks>
    /// The figure and the system that answered it travel with the part and the sequence, so the board can draw the
    /// same four facts the requester saw without asking either plant system again (FR-018).
    /// </remarks>
    private static IReadOnlyDictionary<string, string>? PartAnswers(GenericRequestDraft draft)
    {
        if (draft.PartNumber.Length == 0)
        {
            return null;
        }

        var reading = draft.QuantityReading;

        return new GenericRequestPartAnswer
        {
            PartNumber = draft.PartNumber,
            Sequence = draft.Sequence,
            SequenceSource = draft.SequenceSource,
            QuantityOnHand = reading?.Figure,
            AnsweredBy = reading?.AnsweredBy switch
            {
                SequenceSource.WipFloor => "WipFloor",
                SequenceSource.VisualOwnPart or SequenceSource.VisualRequirement => "InforVisual",
                _ => string.Empty,
            },
            // Which column the part was picked from, recorded so the card names that system even when the quantity
            // read was answered by the other one or did not answer at all.
            PartSource = draft.PartSource switch
            {
                SequenceSource.WipFloor => "WipFloor",
                SequenceSource.VisualOwnPart or SequenceSource.VisualRequirement => "InforVisual",
                _ => string.Empty,
            },
            Stage = draft.PartStage.ToString(),
        }.ToAnswers();
    }

    /// <summary>
    /// The category option for one catalogue definition, with every answer the item's own configuration declares.
    /// </summary>
    private static GenericRequestItemOption ToOption(RequestItemDefinition definition, RequestItemConfiguration configuration)
    {
        var (needsPart, needsDunnage, needsScrap, needsDie) = RequirementsFor(definition);

        // An enumerated answer carrying no options of its own names a list the requesting job supplies — the job's
        // components by fallback, or the dunnage, die or scrap list the row declares. A generic request has no job to
        // read that list from, so the item step would draw an empty list the requester cannot answer and could never
        // leave. Where the item has its own step for that answer — the part page, the dunnage catalogue page, the
        // scrap and die steps — that step is the answer, and asking it here as well would only be a second,
        // unanswerable copy of it (FR-007, FR-012, FR-035).
        var answersComeFromTheJob = configuration.AnswerValueType == RequestItemValueType.Enum
            && configuration.Options.Count == 0;
        var answeredOnItsOwnStep = needsPart || needsDunnage || needsScrap || needsDie;

        var answerKind = configuration.RequiresAnswer && !(answersComeFromTheJob && answeredOnItsOwnStep)
            ? configuration.AnswerValueType switch
            {
                RequestItemValueType.Enum => GenericRequestAnswerKind.Choice,
                _ => GenericRequestAnswerKind.Text,
            }
            : GenericRequestAnswerKind.None;

        return new GenericRequestItemOption(
            Code: definition.Id,
            Name: RequestItemCatalog.ResolveItemStepLabel(definition),
            NeedsPart: needsPart,
            NeedsDunnage: needsDunnage,
            NeedsScrap: needsScrap,
            NeedsDie: needsDie,
            PromptText: configuration.PromptText ?? string.Empty,
            AnswerKind: answerKind,
            AnswerOptions: answerKind == GenericRequestAnswerKind.Choice ? configuration.Options : Array.Empty<string>(),
            MinLength: configuration.MinLength,
            MaxLength: configuration.MaxLength,
            AllottedMinutes: configuration.AllottedMinutes);
    }

    /// <summary>
    /// Which answer an item's request has to state, read from the token its own card line declares.
    /// </summary>
    /// <remarks>
    /// The catalogue already says what each item's request is about: a <c>{part_number}</c> or <c>{component}</c> line
    /// names a proved part, <c>{die}</c> a die, <c>{dunnage_part}</c> a dunnage part and <c>{scrap_type}</c> a scrap
    /// type. A literal line, or <c>{answer}</c>, names none of the four, so that item's request is answered by its
    /// configured question and nothing else. Reading the declaration here is what keeps the flow's shape out of a
    /// second list in code (research R9).
    /// </remarks>
    private static (bool NeedsPart, bool NeedsDunnage, bool NeedsScrap, bool NeedsDie) RequirementsFor(RequestItemDefinition definition)
    {
        var template = definition.CardLine2Template ?? string.Empty;

        if (template.Contains("{die}", StringComparison.OrdinalIgnoreCase))
        {
            return (false, false, false, true);
        }

        if (template.Contains("{dunnage_part}", StringComparison.OrdinalIgnoreCase))
        {
            return (false, true, false, false);
        }

        if (template.Contains("{scrap_type}", StringComparison.OrdinalIgnoreCase))
        {
            return (false, false, true, false);
        }

        if (template.Contains("{part_number}", StringComparison.OrdinalIgnoreCase)
            || template.Contains("{component}", StringComparison.OrdinalIgnoreCase))
        {
            return (true, false, false, false);
        }

        return (false, false, false, false);
    }

    /// <summary>
    /// The catalogue category an offered category code names.
    /// </summary>
    private static bool TryResolveCategory(string code, out RequestCategory category)
    {
        foreach (var candidate in Enum.GetValues<RequestCategory>())
        {
            if (string.Equals(candidate.ToString(), code?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                category = candidate;
                return true;
            }
        }

        category = default;
        return false;
    }
}
