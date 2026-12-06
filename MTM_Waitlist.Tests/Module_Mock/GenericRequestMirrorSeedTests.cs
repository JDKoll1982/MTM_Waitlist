using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Mock.Services;

namespace MTM_Waitlist.Tests.Module_Mock;

/// <summary>
/// The generic work centre request reads Infor Visual through five shapes: 7 (part_warehouse_quantities),
/// 9 (part_matches), 10 (part_sequences), 11 (part_sequence_state) and 12 (die_search). While the plant system
/// is unreachable those shapes answer from <c>mtm_mock</c>, so a mirror without rows for them makes the part,
/// sequence, quantity and die steps answer "nothing matches" — the whole request becomes untestable off the
/// plant network.
/// </summary>
/// <remarks>
/// <para>
/// This is the guard for that gap. The shape definitions and the read procedures shipped, but the baseline
/// seed is a capture of shapes 1-7 only, and the capture script still enumerates just those seven. A later
/// shape therefore deploys with an empty mirror and no seed artifact, and nothing failed: the artifacts were
/// registered, the procedures existed, and every parity test read them from disk.
/// </para>
/// <para>
/// The check reads the aggregate an installer actually applies, not the per-seed folders, so a seed that is
/// written but never registered is reported the same way as one that does not exist.
/// </para>
/// </remarks>
[TestClass]
public sealed class GenericRequestMirrorSeedTests
{
    /// <summary>The shapes the generic request's part and die data read (see <c>GenericRequestPartData</c> and <c>GenericRequestDieData</c>).</summary>
    private static readonly string[] s_genericRequestShapeKeys =
    [
        "part_warehouse_quantities",
        "part_matches",
        "part_sequences",
        "part_sequence_state",
        "die_search",
    ];

    [TestMethod]
    public void Audit_GenericRequestMirrorSeedTests_EveryShapeTheGenericRequestReads_IsSeededInTheAggregate()
    {
        var repositoryRoot = RepositoryPatternScan.FindRepositoryRoot();
        var aggregatePath = Path.Combine(repositoryRoot, "Database", "Mock", "AllSeeds.sql");
        Assert.IsTrue(File.Exists(aggregatePath), $"The mock seed aggregate is missing: {aggregatePath}");

        var aggregate = File.ReadAllText(aggregatePath);
        var missing = new List<string>();

        foreach (var shapeKey in s_genericRequestShapeKeys)
        {
            // Resolve the shape from the shipped catalog so the mirror table name cannot drift out of this test.
            var shape = VisualReadShapeCatalog.FindByKey(shapeKey)
                ?? throw new AssertFailedException($"Read shape '{shapeKey}' is no longer in the shape catalog; update this guard.");

            var insert = $"INTO `{shape.MirrorTableName}`";
            if (!aggregate.Contains(insert, StringComparison.Ordinal))
            {
                missing.Add($"{shapeKey} ({shape.MirrorTableName})");
            }
        }

        Assert.AreEqual(
            0,
            missing.Count,
            "The generic work centre request answers from these mirrors when Infor Visual is unreachable, but the "
            + "applied seed aggregate has no rows for them, so the request cannot be exercised offline. Add a seed "
            + "artifact under Database/Mock/Seeds/ and regenerate AllSeeds.sql with build_mtm_mock_masters.ps1."
            + Environment.NewLine
            + string.Join(Environment.NewLine, missing));
    }
}
