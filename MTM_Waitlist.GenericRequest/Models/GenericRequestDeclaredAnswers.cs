using System.Globalization;

using MTM_Waitlist.GenericRequest.Contracts;
using MTM_Waitlist.Module_Settings.Models;

namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>
/// The values a generic Pickup or Deliver request records under the labels its Item declares.
/// </summary>
/// <remarks>
/// <para>
/// A work-order request's card cells read the requesting job. A generic request has no job, so the board falls back
/// to the answers the request captured, matched by the declared label (<c>RequestJobFieldValues</c>). Until this
/// existed the generic flow recorded only its own machine keys, so every declared cell of a generic item — Part
/// Type, # of Skids, Coil description, Quantity — resolved to nothing and the card drew blanks (owner direction,
/// 2026-12-07).
/// </para>
/// <para>
/// Only values the flow can stand behind are recorded. A declared label that names something neither Infor Visual
/// nor the WIP floor ever said about this part — a customer, a packlist, a traceability id — is left absent rather
/// than filled with a substitute, which is the same rule the board applies to a job that carries nothing for a
/// label.
/// </para>
/// </remarks>
internal static class GenericRequestDeclaredAnswers
{
    /// <summary>The label the four returning pickups declare their part under.</summary>
    private const string PartLabel = "Part";

    /// <summary>The label the coil items declare their part under.</summary>
    private const string CoilNumberLabel = "Coil number";

    /// <summary>The label the component items declare their part under.</summary>
    private const string ComponentLabel = "Component";

    /// <summary>The label both wrong-material deliveries declare the reason under.</summary>
    private const string ReasonLabel = "Reason";

    /// <summary>The label the four returning pickups declare the skid count under.</summary>
    private const string SkidCountLabel = "# of Skids";

    /// <summary>
    /// The declared-label answers this draft fills, keyed exactly as the Item's declaration spells the label, or an
    /// empty dictionary when the request states no part.
    /// </summary>
    /// <param name="draft">The request being raised.</param>
    public static IReadOnlyDictionary<string, string> For(GenericRequestDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);

        var answers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (draft.PartNumber.Trim().Length == 0)
        {
            return answers;
        }

        var part = draft.PartNumber.Trim();
        var description = draft.PartDescription.Trim();
        var stock = FigureText(draft.QuantityReading?.Figure);
        var requested = draft.Quantity.ToString("0.##", CultureInfo.InvariantCulture);
        var partType = RequestPartTypeLabels.Of(draft.PartType) ?? string.Empty;
        var disposition = DispositionWord(draft);

        switch ((draft.ItemCode ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "pickup-coil":
            case "deliver-coil":
                Add(answers, CoilNumberLabel, part);
                Add(answers, "Quantity in house", stock);
                Add(answers, "Coil description", description);
                break;

            case "pickup-fg":
                Add(answers, PartLabel, part);
                Add(answers, "Quantity remaining", stock);
                Add(answers, "Part description", description);
                Add(answers, "Part Type", partType);
                Add(answers, SkidCountLabel, draft.SkidCount);
                break;

            case "pickup-ncm":
            case "pickup-outside-service":
                Add(answers, PartLabel, part);
                Add(answers, "Quantity to move", stock);
                Add(answers, "Part description", description);
                Add(answers, "Part Type", partType);
                Add(answers, SkidCountLabel, draft.SkidCount);
                break;

            case "pickup-wip":
                Add(answers, PartLabel, part);
                Add(answers, "Part description", description);
                Add(answers, "Operation sequence", draft.Sequence);
                Add(answers, "Part Type", partType);
                Add(answers, SkidCountLabel, draft.SkidCount);
                break;

            case "pickup-component":
            case "deliver-component":
                Add(answers, ComponentLabel, part);
                Add(answers, "Part description", description);
                Add(answers, "Quantity", requested);
                Add(answers, "Total Qty In House", stock);

                // The item type is the state the floor named when the part was read there, and otherwise the plant's
                // own Visual classification of the number: a delivery has no operation behind it, so the state it
                // would show is the kind of part it is (owner direction, 2026-12-11).
                Add(answers, "Item Type", disposition.Length > 0 ? disposition : partType);
                break;

            case "deliver-flatstock":
                Add(answers, PartLabel, part);
                Add(answers, "Quantity", requested);
                break;

            // The two wrong-material deliveries state the material that should have been there, so it is the correct
            // one the request names. The incorrect one is the job's history, which a generic request does not have,
            // so that label is left absent rather than filled with the correct part under the wrong heading.
            case "deliver-wrong-coil":
                Add(answers, "Correct coil", part);
                Add(answers, ReasonLabel, draft.Reason);
                break;

            case "deliver-wrong-flatstock":
                Add(answers, "Correct flatstock", part);
                Add(answers, ReasonLabel, draft.Reason);
                break;
        }

        return answers;
    }

    /// <summary>
    /// The disposition word the component items show as their Item Type, taken from the same label source the board
    /// reads a job's disposition through.
    /// </summary>
    private static string DispositionWord(GenericRequestDraft draft)
    {
        var disposition = draft.IsNonConforming
            ? RequestDisposition.Ncm
            : draft.PartStage switch
            {
                GenericRequestPartStage.FinishedGood => RequestDisposition.FinishedGoods,
                GenericRequestPartStage.Wip or GenericRequestPartStage.OutsideService => RequestDisposition.WorkInProcess,
                _ => RequestDisposition.Unknown,
            };

        return RequestDispositionLabels.Of(disposition) ?? string.Empty;
    }

    private static string FigureText(decimal? figure) =>
        figure is { } value ? value.ToString("0.##", CultureInfo.InvariantCulture) : string.Empty;

    private static void Add(Dictionary<string, string> answers, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            answers[label] = value.Trim();
        }
    }
}
