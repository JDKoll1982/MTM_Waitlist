namespace MTM_Waitlist.Module_Settings.Models;

/// <summary>
/// One plant classification code, named in words a person reads, with the part kind it means.
/// </summary>
/// <param name="Kind">Which Visual column the code is read from.</param>
/// <param name="Code">The code exactly as the plant spells it, or empty for the "not set" code.</param>
/// <param name="DisplayName">What a person reads for the code.</param>
/// <param name="PartType">The kind the code names, or <see cref="RequestPartType.Unknown"/> when it names none.</param>
/// <remarks>
/// Mirrors one row of <c>waitlist_part_classifications</c>. <see cref="RequestPartType.Unknown"/> is a real answer:
/// it says this code does not name a kind, which is what lets the other column decide instead of one column
/// silently overriding the other.
/// </remarks>
public sealed record PartClassification(
    PartCodeKind Kind,
    string Code,
    string DisplayName,
    RequestPartType PartType);
