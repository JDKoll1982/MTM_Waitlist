using MTM_Waitlist.GenericRequest.Contracts;

namespace MTM_Waitlist.GenericRequest.Models;

/// <summary>
/// The parts a typed term completed to, each system's answer kept apart so the step can draw them side by side
/// (FR-001).
/// </summary>
/// <param name="Visual">What Infor Visual answered, drawn in the left column.</param>
/// <param name="Wip">What the WIP floor answered, drawn in the right column.</param>
/// <remarks>
/// <para>
/// The two answers are not merged. A number both systems hold is two different parts to this plant — the part master
/// entry and the floor's own record — so each keeps its own column rather than one shadowing the other
/// (owner direction, 2026-12-07).
/// </para>
/// <para>
/// The step is unavailable only when both systems failed. One system failing leaves the other's column readable and
/// reports its own failure in the column's place, because hiding a live answer behind a dead one would take away
/// parts the plant can still state.
/// </para>
/// </remarks>
public sealed record GenericRequestPartCompletions(
    GenericRequestStepResult<GenericRequestPartOption> Visual,
    GenericRequestStepResult<GenericRequestPartOption> Wip)
{
    /// <summary>Whether Infor Visual failed to answer.</summary>
    public bool IsVisualUnavailable => Visual.Presentation == GenericRequestPresentation.Unavailable;

    /// <summary>Whether the WIP floor failed to answer.</summary>
    public bool IsWipUnavailable => Wip.Presentation == GenericRequestPresentation.Unavailable;

    /// <summary>Whether neither system answered, which is the only case the step itself reports as unavailable.</summary>
    public bool IsUnavailable => IsVisualUnavailable && IsWipUnavailable;

    /// <summary>How many parts the two answers carry together.</summary>
    public int Count => Visual.Count + Wip.Count;

    /// <summary>
    /// What the step draws: populated whenever either system answered, because a partial answer is still an answer.
    /// </summary>
    public GenericRequestPresentation Presentation =>
        IsUnavailable ? GenericRequestPresentation.Unavailable : GenericRequestPresentation.Populated;

    /// <summary>When the reads were attempted, for the retry line the unavailable state draws.</summary>
    public DateTimeOffset AttemptedAtUtc =>
        Visual.AttemptedAtUtc >= Wip.AttemptedAtUtc ? Visual.AttemptedAtUtc : Wip.AttemptedAtUtc;
}
