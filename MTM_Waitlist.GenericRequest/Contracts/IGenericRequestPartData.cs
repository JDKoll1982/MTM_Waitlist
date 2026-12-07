using MTM_Waitlist.GenericRequest.Models;

namespace MTM_Waitlist.GenericRequest.Contracts;

/// <summary>
/// The two questions the part step asks: what a typed term completes to, and how much of the stated part is on
/// hand.
/// </summary>
/// <remarks>
/// <para>
/// The seam is deliberately this narrow. Editing the wide <see cref="IGenericRequestStepData"/> would tie the
/// part step to every other step's answer, and faking nine methods to test two is not a test. When the flow's
/// live implementation needs the part's answers it forwards to the same data class through this interface.
/// </para>
/// <para>
/// Every read is answered live or reported unavailable — never estimated, and never a stored answer dressed up as
/// a live one. Infor Visual's reads travel the same read shapes as the rest of the flow, so the cached fallback
/// answers them when the plant system cannot be reached (FR-002/FR-004); the floor's reads are always live. A read
/// that cannot be answered reports <see cref="GenericRequestPresentation.Unavailable"/> with the attempt time, so
/// the screen offers a retry rather than a guess. Only a cancellation propagates.
/// </para>
/// </remarks>
public interface IGenericRequestPartData
{
    /// <summary>
    /// The parts a typed term completes to, each system's answer kept apart and named with the system that supplied
    /// it: Infor Visual's rows and the WIP floor's rows (FR-001).
    /// </summary>
    /// <param name="term">What the requester typed.</param>
    /// <param name="cancellationToken">A token to cancel the read.</param>
    /// <remarks>
    /// <para>
    /// Both systems are asked, together, on every term. The step draws them as two columns, so neither answer can
    /// stand in for the other: a number the plant's part master holds and a number the floor holds are two different
    /// parts here, and the requester is offered both rather than whichever system happened to answer first.
    /// </para>
    /// <para>
    /// Each row carries the plant's own classification of the part where the supplying system has one, because what
    /// kind of part the accepted number is decides whether it stands at a sequence at all. A failed read is reported
    /// on its own side; the step is unavailable only when both sides failed.
    /// </para>
    /// </remarks>
    Task<GenericRequestPartCompletions> ReadCompletionsAsync(
        string term,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// How much of <paramref name="partNumber"/> is on hand at <paramref name="sequence"/>, decided by that
    /// sequence's operation state read at this moment (FR-009, FR-011).
    /// </summary>
    Task<GenericRequestQuantityReading> ReadQuantityAsync(
        string partNumber,
        string sequence,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// How much of <paramref name="partNumber"/> is on hand across the whole part, with no sequence to read it
    /// against.
    /// </summary>
    /// <remarks>
    /// A coil and a flatstock are stocked as whole pieces and are not attributed to a work-order sequence, and a
    /// part card that names no operation states no sequence either, so both ask this instead of
    /// <see cref="ReadQuantityAsync"/>. The WIP floor is asked first and Infor Visual's part-wide total answers when
    /// the floor holds nothing, which is the same ownership rule the part-wide stock answer uses. An unreachable
    /// system answers <see cref="GenericRequestQuantityReading.Unavailable"/> with the attempt time rather than a
    /// figure.
    /// </remarks>
    Task<GenericRequestQuantityReading> ReadPartQuantityAsync(
        string partNumber,
        CancellationToken cancellationToken = default);
}
