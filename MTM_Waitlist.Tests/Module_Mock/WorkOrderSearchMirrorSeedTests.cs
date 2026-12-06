using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Mock.Services;

namespace MTM_Waitlist.Tests.Module_Mock;

/// <summary>
/// Two mirrored reads happen before either workflow's first step: the "Find a Work Order" dialog, which is how
/// the setup flow picks a job, and the employee-number lookup behind signing in with a four-digit number. Both
/// answer from <c>mtm_mock</c> while Infor Visual is unreachable, and both were empty on every mirror that had
/// never been refreshed — so the dialog said "No open work orders match those filters" whatever was typed, and
/// no employee number could be resolved.
/// </summary>
/// <remarks>
/// The check reads the aggregate an installer applies rather than the per-seed folder, so a seed that is written
/// but never registered fails here in the same way as one that does not exist. That is what
/// <c>seed_work_order_search_mirror</c> exists to answer.
/// </remarks>
[TestClass]
public sealed class WorkOrderSearchMirrorSeedTests
{
    /// <summary>The shapes read before the first step of either workflow, resolved from the shipped catalog.</summary>
    private static readonly string[] s_entryShapeKeys =
    [
        "work_order_search",
        "employee_by_number",
    ];

    [TestMethod]
    public void Audit_WorkOrderSearchMirrorSeedTests_EveryShapeReadBeforeTheFirstStep_IsSeededInTheAggregate()
    {
        var repositoryRoot = RepositoryPatternScan.FindRepositoryRoot();
        var aggregatePath = Path.Combine(repositoryRoot, "Database", "Mock", "AllSeeds.sql");
        Assert.IsTrue(File.Exists(aggregatePath), $"The mock seed aggregate is missing: {aggregatePath}");

        var aggregate = File.ReadAllText(aggregatePath);
        var missing = new List<string>();

        foreach (var shapeKey in s_entryShapeKeys)
        {
            var shape = VisualReadShapeCatalog.FindByKey(shapeKey)
                ?? throw new AssertFailedException($"Read shape '{shapeKey}' is no longer in the shape catalog; update this guard.");

            if (!aggregate.Contains($"INTO `{shape.MirrorTableName}`", StringComparison.Ordinal))
            {
                missing.Add($"{shapeKey} ({shape.MirrorTableName})");
            }
        }

        Assert.AreEqual(
            0,
            missing.Count,
            "These shapes are read before the first step of a workflow, but the applied seed aggregate has no rows "
            + "for them, so the dialog or the sign-in lookup cannot answer offline. Add a seed artifact under "
            + "Database/Mock/Seeds/ and regenerate AllSeeds.sql with build_mtm_mock_masters.ps1."
            + Environment.NewLine
            + string.Join(Environment.NewLine, missing));
    }

    [TestMethod]
    public void Audit_WorkOrderSearchMirrorSeedTests_EverySeededRowIsMarkedAsSeedContent()
    {
        var repositoryRoot = RepositoryPatternScan.FindRepositoryRoot();
        var seedPath = Path.Combine(
            repositoryRoot, "Database", "Mock", "Seeds", "seed_work_order_search_mirror", "create.sql");

        Assert.IsTrue(File.Exists(seedPath), $"The work order search seed is missing: {seedPath}");

        var seed = File.ReadAllText(seedPath);

        // `is_seed_content = 1` is what stops the read-status surface reporting an invented cache age for content
        // that was never captured. A seed that leaves it at the table default would claim it was refreshed.
        Assert.IsTrue(
            seed.Contains("`is_seed_content`)", StringComparison.Ordinal),
            "the seed no longer names the seed-content column, so its rows cannot be told apart from refreshed ones");

        foreach (var row in seed.Split("VALUES", StringSplitOptions.None).Skip(1))
        {
            var marked = row.Contains(", 1),", StringComparison.Ordinal) || row.Contains(", 1);", StringComparison.Ordinal);
            Assert.IsTrue(marked, "a seeded row does not end with is_seed_content = 1");
        }
    }
}
