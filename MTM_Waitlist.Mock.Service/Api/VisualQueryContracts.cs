namespace MTM_Waitlist.Mock.Service.Api;

/// <summary>
/// The payloads the MTM WIP query surface answers with.
/// </summary>
/// <remarks>
/// <para>
/// <b>These are separate from <see cref="ServiceApiContracts"/> on purpose.</b> The waitlist's own payloads
/// describe refreshes, backups and shape status; these describe the read shapes a second application asks
/// for when it has no live Infor Visual connection. Keeping them in their own file is what lets a change
/// here be reviewed without opening a contract the waitlist depends on.
/// </para>
/// <para>
/// Every payload carries the value and the source, so a caller can tell a mock answer from a live one
/// without inferring it from configuration.
/// </para>
/// </remarks>
public static class VisualQueryContracts
{
    /// <summary>Answers whether the query surface is reachable.</summary>
    /// <param name="Reachable">Whether the surface answers.</param>
    /// <param name="Source">Where the answer came from, always <c>mock</c> for this surface.</param>
    public sealed record ConnectionPayload(bool Reachable, string Source);

    /// <summary>A named list of identifier values.</summary>
    /// <param name="Kind">The value family that was asked for.</param>
    /// <param name="Values">The values, in the order the caller should present them.</param>
    public sealed record ValuesPayload(string Kind, IReadOnlyList<string> Values);
}
