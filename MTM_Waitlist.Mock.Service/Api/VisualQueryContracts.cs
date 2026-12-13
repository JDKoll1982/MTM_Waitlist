namespace MTM_Waitlist.Mock.Service.Api;

/// <summary>
/// The payloads the MTM WIP query surface answers with.
/// </summary>
/// <remarks>
/// <para>
/// <b>These are separate from <see cref="ServiceApiContracts"/> on purpose.</b> The waitlist's own payloads
/// describe refreshes, backups and shape status; these describe the reads a second application makes when it
/// has no live Infor Visual connection. Keeping them in their own file is what lets a change here be
/// reviewed without opening a contract the waitlist depends on.
/// </para>
/// <para>
/// The column names below are the ones WIP's own queries alias, because a caller binding a table to a grid
/// matches on those names. A mock that renamed them would answer 200 and still break the screen it exists to
/// serve.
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

    /// <summary>One column of a table-shaped read.</summary>
    /// <param name="Name">The column name, aliased as the caller expects it.</param>
    /// <param name="Type">The .NET type name the caller should expect the value to arrive as.</param>
    public sealed record TableColumnPayload(string Name, string Type);

    /// <summary>
    /// A table-shaped read, as the caller would receive it from a data reader.
    /// </summary>
    /// <param name="Shape">Which shape answered.</param>
    /// <param name="Columns">The columns, in order.</param>
    /// <param name="Rows">The rows, each value aligned with the columns by position.</param>
    /// <param name="Source">Where the answer came from.</param>
    public sealed record TablePayload(
        string Shape,
        IReadOnlyList<TableColumnPayload> Columns,
        IReadOnlyList<IReadOnlyList<string>> Rows,
        string Source);

    /// <summary>The coil and flatstock detail WIP's typed reader expects.</summary>
    /// <param name="PartId">The part.</param>
    /// <param name="Description">Its description.</param>
    /// <param name="Thickness">Visual user field 1.</param>
    /// <param name="Width">Visual user field 2.</param>
    /// <param name="Length">Visual user field 3.</param>
    /// <param name="Gauge">Visual user field 4.</param>
    /// <param name="WhereUsed">Visual user field 5.</param>
    /// <param name="Progression">Visual user field 6.</param>
    /// <param name="Customer">Visual user field 7.</param>
    /// <param name="ScrapLocation">Visual user field 8.</param>
    /// <param name="GenericType">Visual user field 9.</param>
    /// <param name="DetailedType">Visual user field 10.</param>
    /// <param name="AutoIssueLocation">The auto-issue location from PART_SITE.</param>
    public sealed record CoilFlatstockPayload(
        string PartId,
        string Description,
        string Thickness,
        string Width,
        string Length,
        string Gauge,
        string WhereUsed,
        string Progression,
        string Customer,
        string ScrapLocation,
        string GenericType,
        string DetailedType,
        string AutoIssueLocation);

    /// <summary>One point on a receiving analytics series.</summary>
    /// <param name="Date">The day.</param>
    /// <param name="Quantity">The quantity received.</param>
    /// <param name="Count">How many receipts make it up.</param>
    /// <param name="Type">The series type.</param>
    /// <param name="PartNumber">The part.</param>
    /// <param name="ReceivedBy">Who received it.</param>
    public sealed record AnalyticsDataPointPayload(
        DateTime Date,
        decimal Quantity,
        int Count,
        string Type,
        string PartNumber,
        string ReceivedBy);

    /// <summary>A receiving history and its forecast.</summary>
    /// <param name="History">The history series.</param>
    /// <param name="Forecast">The forecast series.</param>
    public sealed record ReceivingAnalyticsPayload(
        IReadOnlyList<AnalyticsDataPointPayload> History,
        IReadOnlyList<AnalyticsDataPointPayload> Forecast);
}
