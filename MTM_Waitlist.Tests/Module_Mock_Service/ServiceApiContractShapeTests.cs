using System.Reflection;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Mock.Service.Api;

namespace MTM_Waitlist.Tests.Module_Mock_Service;

/// <summary>
/// Fails if any payload the waitlist's own endpoints answer with changes shape.
/// </summary>
/// <remarks>
/// <para>
/// The node at <c>/api/visual</c> is added for the MTM WIP application, which has no Infor Visual
/// connection of its own. The owner's constraint on that addition is absolute: it must never change how the
/// waitlist's own queries behave. That is why the new surface lives in its own group and its own files —
/// and it is also why this test exists, because "in its own files" is a claim a reviewer has to re-verify
/// on every future change while a test verifies it once.
/// </para>
/// <para>
/// The shape list below is frozen deliberately. If a waitlist payload gains, loses, renames or retypes a
/// property, this test fails and names the difference, so the failure lands on the person changing the
/// contract rather than on the caller who depended on it.
/// </para>
/// </remarks>
[TestClass]
public sealed class ServiceApiContractShapeTests
{
    /// <summary>The waitlist's own payloads, as they are allowed to look.</summary>
    private static readonly string[] s_waitlistShapes =
    [
        "ApiErrorPayload(String Error, String Message)",
        "ArtifactPayload(Boolean IsRetained, Boolean IsSafetySnapshot, DateTime CreatedUtc, Guid ArtifactId, Int64 SizeBytes, String FilePath, String Store)",
        "AutoStartStatusPayload(Boolean IsReconciled, Boolean IsRegistered, Boolean SettingEnabled, String Message)",
        "BackupListPayload(IReadOnlyList<ArtifactPayload> Artifacts)",
        "BackupResponsePayload(ArtifactPayload Artifact, String Outcome, String Store)",
        "BackupStatusPayload(Boolean IsEnabled, Boolean IsStoreReachable, Boolean ToolAvailable, Int32 ArtifactCount, Nullable<DateTime> LastRunUtc, String LastArtifactPath, String LastOutcome, String Store, String UnreachableReason)",
        "RefreshResponsePayload(DateTimeOffset FinishedUtc, DateTimeOffset StartedUtc, IReadOnlyList<RefreshShapeOutcomePayload> Results, String RunId)",
        "RefreshShapeOutcomePayload(Int64 DurationMs, Nullable<Int32> RowCount, String ErrorMessage, String Outcome, String ShapeKey)",
        "ServiceStatusPayload(AutoStartStatusPayload AutoStart, Boolean RefreshEnabled, Boolean VisualSourceReachable, DateTimeOffset StartedUtc, IReadOnlyList<BackupStatusPayload> Backups, IReadOnlyList<ShapeStatusPayload> Shapes, Int32 RefreshIntervalMinutes, String OperatorAccessPermission, String RefreshDisabledReason, String ServiceVersion)",
        "ShapeStatusPayload(Boolean IsEnabled, Boolean IsSeedContentOnly, Nullable<DateTime> LastRunUtc, Nullable<DateTime> RefreshedUtc, Nullable<Int32> LastRowCount, String LastOutcome, String ShapeKey, String ValidationError)",
    ];

    /// <summary>The payloads added for the WIP query surface.</summary>
    private static readonly string[] s_visualShapes =
    [
        "AnalyticsDataPointPayload(DateTime Date, Decimal Quantity, Int32 Count, String PartNumber, String ReceivedBy, String Type)",
        "CoilFlatstockPayload(String AutoIssueLocation, String Customer, String Description, String DetailedType, String Gauge, String GenericType, String Length, String PartId, String Progression, String ScrapLocation, String Thickness, String WhereUsed, String Width)",
        "ConnectionPayload(Boolean Reachable, String Source)",
        "ReceivingAnalyticsPayload(IReadOnlyList<AnalyticsDataPointPayload> Forecast, IReadOnlyList<AnalyticsDataPointPayload> History)",
        "TableColumnPayload(String Name, String Type)",
        "TablePayload(IReadOnlyList<IReadOnlyList<String>> Rows, IReadOnlyList<TableColumnPayload> Columns, String Shape, String Source)",
        "ValuesPayload(IReadOnlyList<String> Values, String Kind)",
    ];

    /// <summary>The waitlist's endpoint payloads are unchanged.</summary>
    [TestMethod]
    public void WaitlistPayloadShapes_AreUnchanged()
    {
        string[] actual = PayloadShapes(typeof(ServiceApiContracts));

        CollectionAssert.AreEqual(s_waitlistShapes, actual, string.Join(" | ", actual));
    }

    /// <summary>The WIP query surface's payloads are unchanged.</summary>
    [TestMethod]
    public void VisualQueryPayloadShapes_AreUnchanged()
    {
        string[] actual = PayloadShapes(typeof(VisualQueryContracts));

        CollectionAssert.AreEqual(s_visualShapes, actual, string.Join(" | ", actual));
    }

    /// <summary>Reads a contract holder's payloads as <c>Name(Property Type, ...)</c> strings.</summary>
    /// <param name="holder">The static class holding the payload records.</param>
    /// <returns>The payload shapes, ordered by name.</returns>
    private static string[] PayloadShapes(Type holder) =>
        [.. holder
            .GetNestedTypes(BindingFlags.Public)
            .Where(type => type.IsNestedPublic && !type.Name.StartsWith('<'))
            .OrderBy(type => type.Name, StringComparer.Ordinal)
            .Select(type => $"{type.Name}({string.Join(", ", type
                .GetProperties()
                .Select(property => $"{TypeName(property.PropertyType)} {property.Name}")
                .OrderBy(member => member, StringComparer.Ordinal))})")];

    /// <summary>Renders a type name without its namespace or assembly culture.</summary>
    /// <param name="type">The type to render.</param>
    /// <returns>The rendered name.</returns>
    private static string TypeName(Type type) =>
        type.IsGenericType
            ? $"{type.Name.Split('`')[0]}<{string.Join(",", type.GetGenericArguments().Select(TypeName))}>"
            : type.Name;
}
