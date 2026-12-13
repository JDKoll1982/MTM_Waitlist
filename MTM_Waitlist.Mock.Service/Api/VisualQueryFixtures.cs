using static MTM_Waitlist.Mock.Service.Api.VisualQueryContracts;

namespace MTM_Waitlist.Mock.Service.Api;

/// <summary>
/// The fixture data the MTM WIP query surface answers with.
/// </summary>
/// <remarks>
/// <para>
/// <b>Every value here is deliberately obviously fake</b> — <c>MOCK-WH-01</c>, <c>MOCK-1001</c> — so nothing
/// downstream can mistake a mock identifier for a real part, die or warehouse, and no screenshot taken
/// against this surface can be read as production data.
/// </para>
/// <para>
/// The column names, though, are real: they are the aliases WIP's own Visual queries produce, because a
/// caller binds a table to a grid by column name. Only the values are fixtures.
/// </para>
/// <para>
/// Filling these from the mirrored cache is a later change, and it will be visible as a change to
/// <see cref="Tables"/> and <see cref="CoilFlatstock"/> alone.
/// </para>
/// </remarks>
internal static class VisualQueryFixtures
{
    /// <summary>The identifier families the caller asks for by name.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Values =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["warehouse-ids"] = ["MOCK-WH-01", "MOCK-WH-02"],
            ["location-ids"] = ["MOCK-LOC-A1", "MOCK-LOC-B1", "MOCK-LOC-B2"],
            ["part-ids"] = ["MOCK-1001", "MOCK-1002", "MOCK-1003"],
            ["die-ids"] = ["MOCK-DIE-01", "MOCK-DIE-02"],
            ["coil-flatstock-part-ids"] = ["MOCK-CFS-01", "MOCK-CFS-02"],
            ["user-ids"] = ["MOCK-JDOE", "MOCK-BSMITH"],
            ["analytics-users"] = ["MOCK-JDOE", "MOCK-BSMITH", "MOCK-MJONES"],
            ["work-orders"] = ["MOCK-WO-0001", "MOCK-WO-0002"],
            ["purchase-orders"] = ["MOCK-PO-0001"],
            ["customer-orders"] = ["MOCK-SO-0001"],
        };

    /// <summary>The table-shaped reads, keyed by the shape name the caller asks for.</summary>
    public static readonly IReadOnlyDictionary<string, TablePayload> Tables =
        new Dictionary<string, TablePayload>(StringComparer.OrdinalIgnoreCase)
        {
            ["dashboard"] = Table(
                "dashboard",
                Columns(("Part Number", "String"), ("Description", "String"), ("Die Number", "String"),
                    ("Die Location", "String"), ("Coil", "String")),
                Row("MOCK-1001", "MOCK bracket", "MOCK-DIE-01", "MOCK-LOC-A1", "MOCK-CFS-01"),
                Row("MOCK-1002", "MOCK washer", "MOCK-DIE-02", "MOCK-LOC-B1", "MOCK-CFS-02")),

            ["dies"] = Table(
                "dies",
                Columns(("Die Number", "String"), ("Description", "String"), ("Part Number", "String"),
                    ("Die Location", "String"), ("Coil", "String")),
                Row("MOCK-DIE-01", "MOCK die one", "MOCK-1001", "MOCK-LOC-A1", "MOCK-CFS-01"),
                Row("MOCK-DIE-02", "MOCK die two", "MOCK-1002", "MOCK-LOC-B1", "MOCK-CFS-02")),

            ["where-used"] = Table(
                "where-used",
                Columns(("Parent Part", "String"), ("Description", "String"), ("Qty Per", "Decimal")),
                Row("MOCK-1003", "MOCK assembly", "2.00000")),

            ["receiving-schedule"] = Table(
                "receiving-schedule",
                Columns(("PO Number", "String"), ("Vendor", "String"), ("Order Date", "DateTime"),
                    ("PO Desired Date", "DateTime"), ("PO Promise Date", "DateTime"), ("Line #", "Int32"),
                    ("Part Number", "String"), ("Service ID", "String"), ("Order Qty", "Decimal"),
                    ("Received Qty", "Decimal"), ("Remaining Qty", "Decimal"),
                    ("Line Desired Date", "DateTime"), ("Line Promise Date", "DateTime"),
                    ("PO Status", "String"), ("Line Status", "String"), ("Consignment", "Boolean"),
                    ("Internal", "Boolean"), ("Ship Via", "String"), ("Received By", "String")),
                Row("MOCK-PO-0001", "MOCK vendor", "2026-01-05", "2026-01-20", "2026-01-18", "1",
                    "MOCK-1001", "", "100.00000", "40.00000", "60.00000", "2026-01-20", "2026-01-18",
                    "Open", "Released", "False", "False", "MOCK-CARRIER", "MOCK-JDOE")),

            ["po-details"] = Table(
                "po-details",
                Columns(("Line #", "Int32"), ("Part Number", "String"), ("Description", "String"),
                    ("Ordered", "Decimal"), ("Received", "Decimal"), ("Remaining", "Decimal"),
                    ("Desired Date", "DateTime"), ("Promise Date", "DateTime"), ("Status", "String"),
                    ("Unit Price", "Decimal"), ("Total Amount", "Decimal"), ("Specs", "String")),
                Row("1", "MOCK-1001", "MOCK bracket", "100.00000", "40.00000", "60.00000",
                    "2026-01-20", "2026-01-18", "Released", "12.50000", "1250.00000", "MOCK-SPEC")),

            ["inventory"] = Table(
                "inventory",
                Columns(("Part Number", "String"), ("Description", "String"), ("Warehouse", "String"),
                    ("Location", "String"), ("On Hand", "Decimal"), ("Allocated", "Decimal"),
                    ("Available", "Decimal"), ("Product Code", "String"), ("Commodity Code", "String")),
                Row("MOCK-1001", "MOCK bracket", "MOCK-WH-01", "MOCK-LOC-A1", "250.00000", "25.00000",
                    "225.00000", "MOCK-PC", "MOCK-CC")),

            ["transactions"] = Table(
                "transactions",
                Columns(("TRANSACTION_ID", "String"), ("TRANSACTION_DATE", "DateTime"),
                    ("CREATE_DATE", "DateTime"), ("TYPE", "String"), ("QTY", "Decimal"),
                    ("WAREHOUSE_ID", "String"), ("LOCATION_ID", "String"), ("USER_ID", "String"),
                    ("DESCRIPTION", "String"), ("PART_ID", "String"), ("WORKORDER_BASE_ID", "String"),
                    ("WORKORDER_LOT_ID", "String"), ("CUST_ORDER_ID", "String"),
                    ("PURC_ORDER_ID", "String")),
                Row("MOCK-TXN-0001", "2026-01-06", "2026-01-06", "I", "40.00000", "MOCK-WH-01",
                    "MOCK-LOC-A1", "MOCK-JDOE", "Mock receipt", "MOCK-1001", "MOCK-WO-0001", "1", "",
                    "MOCK-PO-0001")),

            ["user-analytics"] = Table(
                "user-analytics",
                Columns(("Date", "DateTime"), ("Count", "Int32"), ("Type", "String"),
                    ("PartNumber", "String"), ("ReceivedBy", "String")),
                Row("2026-01-05", "1", "Part", "MOCK-1001", "MOCK-JDOE"),
                Row("2026-01-06", "2", "Part", "MOCK-1002", "MOCK-BSMITH")),

            ["user-shift"] = Table(
                "user-shift",
                Columns(("USER_ID", "String"), ("TRANSACTION_DATE", "DateTime")),
                Row("MOCK-JDOE", "2026-01-06"),
                Row("MOCK-BSMITH", "2026-01-06")),

            ["user-full-names"] = Table(
                "user-full-names",
                Columns(("USER_ID", "String"), ("FIRST_NAME", "String"), ("LAST_NAME", "String")),
                Row("MOCK-JDOE", "Mock", "Doe"),
                Row("MOCK-BSMITH", "Mock", "Smith")),
        };

    /// <summary>The coil and flatstock detail the typed reader expects.</summary>
    public static readonly CoilFlatstockPayload CoilFlatstock = new(
        PartId: "MOCK-CFS-01",
        Description: "MOCK coil stock",
        Thickness: "0.048",
        Width: "12.000",
        Length: "96.000",
        Gauge: "18",
        WhereUsed: "MOCK-1001",
        Progression: "MOCK-PROG",
        Customer: "MOCK-CUSTOMER",
        ScrapLocation: "MOCK-LOC-B2",
        GenericType: "MOCK-GENERIC",
        DetailedType: "MOCK-DETAILED",
        AutoIssueLocation: "MOCK-LOC-A1");

    /// <summary>The receiving history and forecast the typed reader expects.</summary>
    public static readonly ReceivingAnalyticsPayload ReceivingAnalytics = new(
        History:
        [
            new AnalyticsDataPointPayload(new DateTime(2026, 1, 5, 0, 0, 0, DateTimeKind.Utc), 40m, 1, "Part", "MOCK-1001", "MOCK-JDOE"),
            new AnalyticsDataPointPayload(new DateTime(2026, 1, 6, 0, 0, 0, DateTimeKind.Utc), 25m, 2, "Part", "MOCK-1002", "MOCK-BSMITH"),
        ],
        Forecast:
        [
            new AnalyticsDataPointPayload(new DateTime(2026, 1, 20, 0, 0, 0, DateTimeKind.Utc), 60m, 1, "Part", "MOCK-1001", "MOCK-JDOE"),
        ]);

    /// <summary>Builds a table payload.</summary>
    /// <param name="shape">The shape name.</param>
    /// <param name="columns">The columns.</param>
    /// <param name="rows">The rows.</param>
    /// <returns>The payload.</returns>
    private static TablePayload Table(
        string shape,
        TableColumnPayload[] columns,
        params string[][] rows) =>
        new(shape, columns, rows, "mock");

    /// <summary>Builds a column list.</summary>
    /// <param name="columns">Name and type pairs.</param>
    /// <returns>The columns.</returns>
    private static TableColumnPayload[] Columns(params (string Name, string Type)[] columns) =>
        [.. columns.Select(column => new TableColumnPayload(column.Name, column.Type))];

    /// <summary>Builds one row.</summary>
    /// <param name="values">The cell values, in column order.</param>
    /// <returns>The row.</returns>
    private static string[] Row(params string[] values) => values;
}
