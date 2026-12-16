using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Waitlist.Mock.Models;
using MTM_Waitlist.Mock.Services;

namespace MTM_Waitlist.Tests.Module_Mock_Service;

/// <summary>
/// FR-020 / SC-012's no-downtime gate: adding a shape to the catalog must not change any existing shape's
/// procedure signature, contract, or result type, and the shipped catalog must agree with the artifacts on disk.
/// </summary>
/// <remarks>
/// The property that makes this true is that every artifact name is <b>derived from the shape key</b>
/// (<see cref="VisualReadShape.MirrorTableName"/> and friends). These tests pin that derivation, pin the
/// shipped seven, and prove the catalog and the database/test artifacts still line up — so renaming a
/// procedure, retyping a column, or editing the catalog without the artifact (or the other way round) fails
/// here instead of in production.
/// </remarks>
[TestClass]
public sealed class ShapeAdditionNoDowntimeTests
{
    /// <summary>The twelve shipped shape keys. A change here is a contract change and must be deliberate.</summary>
    private static readonly string[] s_shippedShapeKeys =
    [
        "work_order_lookup",
        "operation_sequences",
        "subordinate_parts",
        "inventory_locations",
        "disposition_input",
        "employee_by_number",
        "part_warehouse_quantities",
        "work_order_search",
        "part_matches",
        "part_sequences",
        "part_sequence_state",
        "die_search",
        "work_order_notes",
    ];

    [TestMethod]
    public void Service_ShapeAdditionNoDowntimeTests_ShippedCatalog_ContainsExactlyTheTwelvePublishedShapeKeys()
    {
        var keys = VisualReadShapeCatalog.Create().Select(shape => shape.Key).ToArray();

        CollectionAssert.AreEquivalent(s_shippedShapeKeys, keys);
        Assert.AreEqual(
            s_shippedShapeKeys.Length,
            keys.Distinct(StringComparer.Ordinal).Count(),
            "Shape keys must be unique: the key is the artifact-name root.");
    }

    [TestMethod]
    public void Service_ShapeAdditionNoDowntimeTests_AddingAShape_LeavesEveryExistingShapeDefinitionUnchanged()
    {
        var existing = VisualReadShapeCatalog.Create();
        var before = existing.Select(Describe).ToArray();

        var extended = existing
            .Append(new VisualReadShape
            {
                Key = "sixth_shape",
                Module = VisualReadShapeModule.ModuleWaitlist,
                SourceScriptRelativePath = "Database/InforVisual/Queues/Module_Waitlist/Queries/SixthShape.sql",
                PopulationScriptRelativePath = "Database/InforVisual/Queues/Module_Mock/Populations/sixth_shape_population.sql",
                InputParameters = (MTM_Waitlist.Mock.Models.VisualShapeParameter[])[new VisualShapeParameter("PartNumber", "nvarchar(60)", IsRequired: true)],
                OutputColumns = (MTM_Waitlist.Mock.Models.VisualShapeColumn[])[new VisualShapeColumn("Description", "nvarchar(255)")],
            })
            .ToArray();

        CollectionAssert.AreEqual(
            before,
            extended.Take(existing.Count).Select(Describe).ToArray(),
            "Adding a shape must not alter any existing shape's derived artifact names, inputs, or outputs.");

        // The added shape's artifacts are derived from its own key, so they cannot collide with an existing
        // shape's — which is why already-deployed clients keep serving the shapes they know.
        var added = extended[^1];
        var existingNames = existing
            .SelectMany(shape => new[]
            {
                shape.MirrorTableName,
                shape.StageTableName,
                shape.GetProcedureName,
                shape.RefreshProcedureName,
            })
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var name in new[]
                 {
                     added.MirrorTableName,
                     added.StageTableName,
                     added.GetProcedureName,
                     added.RefreshProcedureName,
                 })
        {
            Assert.IsFalse(existingNames.Contains(name), $"Derived artifact name '{name}' collides with an existing shape.");
        }
    }

    [TestMethod]
    public void Service_ShapeAdditionNoDowntimeTests_EveryShippedShape_HasItsMirrorTwinProceduresAndPopulationReadArtifactsOnDisk()
    {
        var repositoryRoot = FindRepositoryRoot();
        var missing = new List<string>();

        foreach (var shape in VisualReadShapeCatalog.Create())
        {
            foreach (var relativePath in new[]
                     {
                         $"Database/Mock/Tables/{shape.MirrorTableName}/create.sql",
                         $"Database/Mock/Tables/{shape.MirrorTableName}/rollback.sql",
                         $"Database/Mock/Tables/{shape.StageTableName}/create.sql",
                         $"Database/Mock/Tables/{shape.StageTableName}/rollback.sql",
                         $"Database/Mock/StoredProcedures/{shape.GetProcedureName}/create.sql",
                         $"Database/Mock/StoredProcedures/{shape.GetProcedureName}/rollback.sql",
                         $"Database/Mock/StoredProcedures/{shape.RefreshProcedureName}/create.sql",
                         $"Database/Mock/StoredProcedures/{shape.RefreshProcedureName}/rollback.sql",
                         shape.SourceScriptRelativePath,
                         shape.PopulationScriptRelativePath!,
                     })
            {
                var absolute = Path.Combine([repositoryRoot, .. relativePath.Split('/')]);
                if (!File.Exists(absolute))
                {
                    missing.Add($"{shape.Key}: {relativePath}");
                }
            }
        }

        Assert.AreEqual(
            0,
            missing.Count,
            "Every shipped shape must have its mirror table, stage twin, get/refresh procedures, source query, and "
                + "population read on disk under the names derived from its key (FR-020, playbook steps 1–3b):"
                + Environment.NewLine
                + string.Join(Environment.NewLine, missing));
    }

    /// <summary>
    /// The mirror's tables are exactly each shape's live table and its stage twin — nothing else.
    /// </summary>
    /// <remarks>
    /// <b>The `_prev` name is transient and must never be created as an artifact.</b> Every refresh procedure
    /// swaps three names in one statement (result -> prev, stage -> result, prev -> stage), so a table that
    /// exists under the `_prev` name before a refresh makes the swap fail with "table already exists" and that
    /// shape can never refresh again. Feature 011 shipped a `create.sql` for the sixth shape's `_prev` twin, so
    /// a host bootstrapped from <c>AllTables.sql</c> refreshed the first five shapes and failed the sixth
    /// forever — the failure the identifier-only sign-in would have shown as an unreachable plant system.
    /// </remarks>
    [TestMethod]
    public void Service_ShapeAdditionNoDowntimeTests_TheMirrorSchema_HoldsExactlyTheCatalogDerivedTablesAndNothingElse()
    {
        var repositoryRoot = FindRepositoryRoot();

        var expected = VisualReadShapeCatalog.Create()
            .SelectMany(shape => new[] { shape.MirrorTableName, shape.StageTableName })
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        var onDisk = Directory
            .EnumerateDirectories(Path.Combine(repositoryRoot, "Database", "Mock", "Tables"))
            .Select(directory => Path.GetFileName(directory))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        CollectionAssert.AreEqual(
            expected,
            onDisk,
            "The shipped tables must be exactly one live table and one stage twin per catalog shape.");
    }

    [TestMethod]
    public void Service_ShapeAdditionNoDowntimeTests_EveryShippedShape_HasAnInAppFallbackRegistered()
    {
        var registrationPath = Path.Combine(
            FindRepositoryRoot(),
            "MTM_Waitlist.Mock",
            "DependencyInjection",
            "MockServiceRegistrationExtensions.cs");
        Assert.IsTrue(File.Exists(registrationPath), $"The composition file was not found at '{registrationPath}'.");

        var source = File.ReadAllText(registrationPath);
        var registrationCount = CountOccurrences(source, "IVisualReadFallback<Visual");

        Assert.AreEqual(
            VisualReadShapeCatalog.Create().Count,
            registrationCount,
            "Each shipped shape registers exactly one IVisualReadFallback in the MTM_Waitlist.Mock composition "
                + "(playbook step 5); a shape without one has no in-app fallback.");
    }

    /// <summary>
    /// The freshness report must add one branch per catalog shape (playbook step 3b), by name and exactly once.
    /// </summary>
    /// <remarks>
    /// <b>Why this test exists.</b> <c>sp_visual_read_shape_freshness_get</c> is the only artifact that must
    /// enumerate the shapes: freshness is a per-table read, so it cannot be derived from
    /// <c>information_schema</c> the way the metadata procedure is. Shapes 6 and 7 were added to the catalog
    /// without their branch, and nothing failed — the service still refreshed them and still wrote their rows.
    /// What broke was the report: a shape with no branch is absent from the result set, so
    /// <c>ServiceApiOperations</c> falls through to <c>RefreshedUtc: null</c> / <c>IsSeedContentOnly: true</c>
    /// for it, and both the service status payload and the app's read-status indicator claimed a full, freshly
    /// refreshed mirror was seed-only content that had never been refreshed.
    /// </remarks>
    [TestMethod]
    public void Service_ShapeAdditionNoDowntimeTests_TheFreshnessReport_NamesEveryCatalogShapeExactlyOnce()
    {
        var path = Path.Combine(
            FindRepositoryRoot(),
            "Database",
            "Mock",
            "StoredProcedures",
            "sp_visual_read_shape_freshness_get",
            "create.sql");

        Assert.IsTrue(File.Exists(path), $"The freshness report was not found at '{path}'.");

        var source = File.ReadAllText(path);
        var wrong = VisualReadShapeCatalog.Create()
            .Select(shape => (shape.Key, Branches: CountOccurrences(source, $"'{shape.Key}' AS shape_key")))
            .Where(entry => entry.Branches != 1)
            .Select(entry => $"{entry.Key}: {entry.Branches} branch(es)")
            .ToArray();

        Assert.AreEqual(
            0,
            wrong.Length,
            "sp_visual_read_shape_freshness_get must add exactly one UNION ALL branch for every shape in the "
                + "catalog (playbook step 3b). A shape with no branch is silently absent from the freshness "
                + "report, so the service status payload and the app's read-status indicator report "
                + "refreshedUtc null / isSeedContentOnly true for it however successfully it refreshes:"
                + Environment.NewLine
                + string.Join(Environment.NewLine, wrong));
    }

    private static int CountOccurrences(string source, string value)
    {
        var count = 0;
        var index = source.IndexOf(value, StringComparison.Ordinal);
        while (index >= 0)
        {
            count++;
            index = source.IndexOf(value, index + value.Length, StringComparison.Ordinal);
        }

        return count;
    }

    /// <summary>
    /// Renders everything a shape contributes to a caller's contract — the derived artifact names plus the
    /// ordered inputs and outputs — so any change to one of them shows up as an inequality.
    /// </summary>
    private static string Describe(VisualReadShape shape)
        => string.Join(
            "|",
            shape.Key,
            shape.MirrorTableName,
            shape.StageTableName,
            shape.GetProcedureName,
            shape.RefreshProcedureName,
            string.Join(",", shape.InputParameters.Select(p => $"{p.Name}:{p.Type}:{p.IsRequired}")),
            string.Join(",", shape.OutputColumns.Select(c => $"{c.Name}:{c.Type}")));

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "MTM_Waitlist.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        Assert.Fail($"The repository root could not be located above '{AppContext.BaseDirectory}'.");
        return AppContext.BaseDirectory;
    }
}
