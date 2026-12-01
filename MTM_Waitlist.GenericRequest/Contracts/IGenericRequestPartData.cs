using MTM_Waitlist.GenericRequest.Models;

namespace MTM_Waitlist.GenericRequest.Contracts;

/// <summary>
/// The three questions the part step asks: what a typed term completes to, what sequences a part carries, and how
/// much is on hand at a chosen sequence.
/// </summary>
/// <remarks>
/// <para>
/// The seam is deliberately this narrow. Editing the wide <see cref="IGenericRequestStepData"/> would tie the
/// part step to every other step's answer, and faking nine methods to test three is not a test. When the flow's
/// live implementation needs the part's answers it forwards to the same data class through this interface.
/// </para>
/// <para>
/// Every read is live and none is cached, mirrored or estimated: FR-017 forbids substituting a stored sequence
/// list or quantity. An unreachable system answers <see cref="GenericRequestStepResult{T}.Unavailable"/> with the
/// attempt time, so the screen offers a retry rather than a guess. Only a cancellation propagates.
/// </para>
/// </remarks>
public interface IGenericRequestPartData
{
    /// <summary>
    /// The parts a typed term completes to, drawn from <paramref name="system"/> and named with the system that
    /// supplied each row (FR-001). A term that system does not hold is asked of the other one before the answer is
    /// that nothing matched.
    /// </summary>
    /// <param name="term">What the requester typed.</param>
    /// <param name="system">
    /// Which plant system to search first. The item step asked it, so it is the one the requester's own number is
    /// expected to be in, and its rows are always offered first. It is not the only system read: a term it has never
    /// heard of is asked of the other one before the step says nothing matched, because the number in the
    /// requester's hand is still the part they are collecting.
    /// </param>
    /// <param name="cancellationToken">A token to cancel the read.</param>
    /// <remarks>
    /// Each row carries the plant's own classification of the part as well, because what kind of part the accepted
    /// number is decides whether it stands at a sequence at all.
    /// </remarks>
    Task<GenericRequestStepResult<GenericRequestPartOption>> ReadCompletionsAsync(
        string term,
        GenericRequestPartSystem system,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Every sequence attributable to <paramref name="partNumber"/>, each number once, with every source that
    /// supplied it (FR-004). A sequence whose every operation is cancelled is not offered (FR-005).
    /// </summary>
    Task<GenericRequestStepResult<GenericRequestSequenceOption>> ReadSequencesAsync(
        string partNumber,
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
    /// A coil and a flatstock are stocked as whole pieces and are not attributed to a work-order sequence, so their
    /// part step asks this instead of <see cref="ReadQuantityAsync"/>. The WIP floor is asked first and Infor Visual's
    /// part-wide total answers when the floor holds nothing, which is the same ownership rule the part-wide stock
    /// answer uses. An unreachable system answers <see cref="GenericRequestQuantityReading.Unavailable"/> with the
    /// attempt time rather than a figure.
    /// </remarks>
    Task<GenericRequestQuantityReading> ReadPartQuantityAsync(
        string partNumber,
        CancellationToken cancellationToken = default);
}
