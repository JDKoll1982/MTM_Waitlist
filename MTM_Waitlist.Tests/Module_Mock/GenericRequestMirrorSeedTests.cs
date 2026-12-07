using System.Reflection;
using System.Runtime.CompilerServices;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Mock.Models;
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

    /// <summary>The fallback that serves each of those shapes, as the application registers it.</summary>
    private static readonly (string ShapeKey, Type FallbackType)[] s_genericRequestFallbacks =
    [
        ("part_warehouse_quantities", typeof(VisualPartWarehouseQuantitiesFallback)),
        ("part_matches", typeof(VisualPartMatchesFallback)),
        ("part_sequences", typeof(VisualPartSequencesFallback)),
        ("part_sequence_state", typeof(VisualPartSequenceStateFallback)),
        ("die_search", typeof(VisualDieSearchFallback)),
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

    /// <summary>
    /// Every Visual read the generic workflow makes is mockable: each one resolves to the shape it declares, that
    /// shape's fallback carries the shared live-then-cached algorithm, and the mirror's tables, procedures and
    /// refresh population are all on disk under the names derived from the shape's key.
    /// </summary>
    /// <remarks>
    /// This is the generic workflow's own answer to "can this be exercised with Infor Visual down". The global
    /// artifact audit proves each shape has its files; this proves the shapes the request actually depends on are
    /// the ones covered, and that a fallback rather than a bare <c>IVisualQueryExecutor</c> serves each of them —
    /// which is what makes the read fall back to <c>mtm_mock</c> instead of failing.
    /// </remarks>
    [TestMethod]
    public void Audit_GenericRequestMirrorSeedTests_EveryVisualReadTheWorkflowMakes_IsMockableThroughASharedFallback()
    {
        var repositoryRoot = RepositoryPatternScan.FindRepositoryRoot();
        var offenders = new List<string>();

        foreach (var (shapeKey, fallbackType) in s_genericRequestFallbacks)
        {
            var shape = VisualReadShapeCatalog.FindByKey(shapeKey);
            if (shape is null)
            {
                offenders.Add($"{shapeKey}: no such read shape in the catalog");
                continue;
            }

            if (!DerivesFromSharedAlgorithm(fallbackType))
            {
                offenders.Add($"{fallbackType.Name}: does not carry the shared live-then-cached algorithm");
                continue;
            }

            var servedKey = ShapeServedBy(fallbackType)?.Key;
            if (!string.Equals(servedKey, shapeKey, StringComparison.Ordinal))
            {
                offenders.Add($"{fallbackType.Name}: serves shape '{servedKey ?? "(none)"}' rather than '{shapeKey}'");
            }

            foreach (var relativePath in new[]
                     {
                         $"Database/Mock/Tables/{shape.MirrorTableName}/create.sql",
                         $"Database/Mock/Tables/{shape.StageTableName}/create.sql",
                         $"Database/Mock/StoredProcedures/{shape.GetProcedureName}/create.sql",
                         $"Database/Mock/StoredProcedures/{shape.RefreshProcedureName}/create.sql",
                         shape.SourceScriptRelativePath,
                         shape.PopulationScriptRelativePath!,
                     })
            {
                var absolute = Path.Combine([repositoryRoot, .. relativePath.Split('/')]);
                if (!File.Exists(absolute))
                {
                    offenders.Add($"{shapeKey}: missing {relativePath}");
                }
            }
        }

        Assert.AreEqual(
            0,
            offenders.Count,
            "One or more of the generic workflow's Infor Visual reads cannot be answered from the mtm_mock mirror, "
            + "so the request stops working when the plant system is down:"
            + Environment.NewLine
            + string.Join(Environment.NewLine, offenders));
    }

    private static bool DerivesFromSharedAlgorithm(Type type)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(VisualReadFallback<,>))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The catalog shape a fallback answers, read from the shape property it overrides.</summary>
    private static VisualReadShape? ShapeServedBy(Type fallbackType)
    {
        for (var current = fallbackType; current is not null; current = current.BaseType)
        {
            var property = current.GetProperty("Shape", BindingFlags.Instance | BindingFlags.NonPublic);
            if (property is null)
            {
                continue;
            }

            var instance = RuntimeHelpers.GetUninitializedObject(fallbackType);
            return property.GetValue(instance) as VisualReadShape;
        }

        return null;
    }
}
