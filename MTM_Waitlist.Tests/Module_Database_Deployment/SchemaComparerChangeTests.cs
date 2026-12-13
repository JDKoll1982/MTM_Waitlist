using Microsoft.VisualStudio.TestTools.UnitTesting;

using MTM_Database_Deployment.Models;
using MTM_Database_Deployment.Services;

namespace MTM_Waitlist.Tests.Module_Database_Deployment;

/// <summary>
/// The changes the schema comparer offers, proven against in-memory snapshots. The comparer's own reads need a live
/// server, but the decisions it draws from what it read are pure — and those decisions are the deployment plan.
/// </summary>
[TestClass]
public sealed class SchemaComparerChangeTests
{
    [TestMethod]
    public void Service_SchemaComparerChangeTests_BuildTableChanges_ATableTheStoreDoesNotHoldIsOfferedForCreation()
    {
        var changes = NewChanges();

        ServiceSchemaComparer.BuildTableChanges(
            Expected(Table("orders", Column("id", "int", nullable: false))),
            Live(),
            Database,
            NoSeedWorkingTables,
            changes);

        var change = changes.Single();
        Assert.AreEqual(Enum_ChangeKind.CreateTable, change.Kind);
        Assert.AreEqual("orders", change.Target);
    }

    [TestMethod]
    public void Service_SchemaComparerChangeTests_BuildTableChanges_AColumnTheStoreLacksIsOfferedAsAnAddition()
    {
        var changes = NewChanges();

        ServiceSchemaComparer.BuildTableChanges(
            Expected(Table("orders", Column("id", "int", nullable: false), Column("note", "varchar(40)"))),
            Live(Table("orders", Column("id", "int", nullable: false))),
            Database,
            NoSeedWorkingTables,
            changes);

        var change = changes.Single();
        Assert.AreEqual(Enum_ChangeKind.AddColumn, change.Kind);
        Assert.AreEqual("orders.note", change.Target);
        StringAssert.Contains(change.Sql, "ADD COLUMN `note` varchar(40) NULL");
    }

    [TestMethod]
    public void Service_SchemaComparerChangeTests_BuildTableChanges_AColumnWhoseDefinitionDiffersIsOfferedAsAnAlteration()
    {
        var changes = NewChanges();

        ServiceSchemaComparer.BuildTableChanges(
            Expected(Table("orders", Column("id", "bigint", nullable: false))),
            Live(Table("orders", Column("id", "int", nullable: false))),
            Database,
            NoSeedWorkingTables,
            changes);

        var change = changes.Single();
        Assert.AreEqual(Enum_ChangeKind.AlterColumn, change.Kind);
        Assert.AreEqual("orders.id", change.Target);
        StringAssert.Contains(change.Sql, "MODIFY COLUMN `id` bigint NOT NULL");
    }

    [TestMethod]
    public void Service_SchemaComparerChangeTests_BuildTableChanges_AnIndexTheStoreLacksIsOfferedAndAChangedOneIsReplaced()
    {
        var changes = NewChanges();
        var expectedIndex = new Model_IndexDefinition { Name = "ix_orders_note", IsUnique = true, Columns = ["note"] };

        ServiceSchemaComparer.BuildTableChanges(
            Expected(new Model_TableSnapshot
            {
                Name = "orders",
                Columns = [Column("id", "int", nullable: false), Column("note", "varchar(40)")],
                Indexes = [expectedIndex],
            }),
            Live(new Model_TableSnapshot
            {
                Name = "orders",
                Columns = [Column("id", "int", nullable: false), Column("note", "varchar(40)")],
                Indexes = [new Model_IndexDefinition { Name = "ix_orders_note", IsUnique = false, Columns = ["note"] }],
            }),
            Database,
            NoSeedWorkingTables,
            changes);

        var change = changes.Single();
        Assert.AreEqual(Enum_ChangeKind.AddIndex, change.Kind);
        Assert.AreEqual("orders.ix_orders_note", change.Target);
        Assert.AreEqual("definition differs", change.Detail);
        StringAssert.Contains(change.Sql, "DROP INDEX `ix_orders_note`");
        StringAssert.Contains(change.Sql, "UNIQUE INDEX `ix_orders_note`");
    }

    [TestMethod]
    public void Service_SchemaComparerChangeTests_BuildTableChanges_AForeignKeyTheStoreLacksIsOfferedWithItsReference()
    {
        var changes = NewChanges();

        ServiceSchemaComparer.BuildTableChanges(
            Expected(new Model_TableSnapshot
            {
                Name = "orders",
                Columns = [Column("id", "int", nullable: false), Column("customer_id", "int")],
                ForeignKeys =
                [
                    new Model_ForeignKeyDefinition
                    {
                        Name = "fk_orders_customer",
                        Columns = ["customer_id"],
                        ReferencedTable = "customers",
                        ReferencedColumns = ["id"],
                        UpdateRule = "CASCADE",
                        DeleteRule = "RESTRICT",
                    },
                ],
            }),
            Live(Table("orders", Column("id", "int", nullable: false), Column("customer_id", "int"))),
            Database,
            NoSeedWorkingTables,
            changes);

        var change = changes.Single();
        Assert.AreEqual(Enum_ChangeKind.AddForeignKey, change.Kind);
        Assert.AreEqual("orders.fk_orders_customer", change.Target);
        StringAssert.Contains(change.Detail, "references customers");
        StringAssert.Contains(change.Sql, "REFERENCES `customers` (`id`)");
    }

    [TestMethod]
    public void Service_SchemaComparerChangeTests_BuildTableChanges_ADatabaseOnlyColumnWithNoDefaultIsMarkedBlocking()
    {
        var changes = NewChanges();

        ServiceSchemaComparer.BuildTableChanges(
            Expected(Table("orders", Column("id", "int", nullable: false))),
            Live(Table(
                "orders",
                Column("id", "int", nullable: false),
                Column("legacy_code", "varchar(8)", nullable: false),
                Column("legacy_note", "varchar(40)"))),
            Database,
            NoSeedWorkingTables,
            changes);

        Assert.AreEqual(2, changes.Count);
        var blocking = changes.Single(change => change.Target == "orders.legacy_code");
        var harmless = changes.Single(change => change.Target == "orders.legacy_note");
        Assert.IsTrue(
            blocking.IsBlocking,
            "a NOT NULL column with no default fails every insert that omits it, so its removal must land first.");
        Assert.IsFalse(harmless.IsBlocking, "a nullable column left behind blocks nothing.");
    }

    [TestMethod]
    public void Service_SchemaComparerChangeTests_BuildTableChanges_ALeftoverTableIsOfferedButTheLedgerAndASeedsOwnRecordAreNot()
    {
        var changes = NewChanges();
        var seedWorkingTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "seed_rollback_copy" };

        ServiceSchemaComparer.BuildTableChanges(
            Expected(),
            Live(
                Table("leftover"),
                Table(AppliedSeedLedger.TableName),
                Table("seed_rollback_copy")),
            Database,
            seedWorkingTables,
            changes);

        var change = changes.Single();
        Assert.AreEqual(Enum_ChangeKind.ExtraTable, change.Kind);
        Assert.AreEqual("leftover", change.Target, "only a genuine leftover is offered; bookkeeping is not.");
    }

    [TestMethod]
    public void Service_SchemaComparerChangeTests_BuildObjectChanges_AnObjectWhoseStoredTextMatchesIsNotOfferedAgain()
    {
        var changes = NewChanges();
        var view = Script("v_orders", Enum_SqlObjectKind.View);

        ServiceSchemaComparer.BuildObjectChanges(
            [view],
            Database,
            AlreadySeeded(),
            cleanInstall: false,
            new ServiceSchemaComparer.ObjectTexts(
                Expected: new Dictionary<string, string>(StringComparer.Ordinal) { ["View:v_orders"] = "same text" },
                Live: new Dictionary<string, string>(StringComparer.Ordinal) { ["View:v_orders"] = "same text" },
                Unbuildable: new HashSet<string>(StringComparer.OrdinalIgnoreCase)),
            changes);

        Assert.AreEqual(0, changes.Count);
    }

    [TestMethod]
    public void Service_SchemaComparerChangeTests_BuildObjectChanges_AnObjectWhoseStoredTextDiffersIsOfferedWithItsScript()
    {
        var changes = NewChanges();
        var view = Script("v_orders", Enum_SqlObjectKind.View);

        ServiceSchemaComparer.BuildObjectChanges(
            [view],
            Database,
            AlreadySeeded(),
            cleanInstall: false,
            new ServiceSchemaComparer.ObjectTexts(
                Expected: new Dictionary<string, string>(StringComparer.Ordinal) { ["View:v_orders"] = "script text" },
                Live: new Dictionary<string, string>(StringComparer.Ordinal) { ["View:v_orders"] = "stored text" },
                Unbuildable: new HashSet<string>(StringComparer.OrdinalIgnoreCase)),
            changes);

        var change = changes.Single();
        Assert.AreEqual(Enum_ChangeKind.UpdateView, change.Kind);
        Assert.AreEqual(view.RelativePath, change.Target);
        Assert.AreEqual(view.FullPath, change.SourcePath);
    }

    [TestMethod]
    public void Service_SchemaComparerChangeTests_BuildObjectChanges_AScriptThatCouldNotBeBuiltIsOfferedBecauseItCannotBeProvenToMatch()
    {
        var changes = NewChanges();
        var procedure = Script("sp_orders", Enum_SqlObjectKind.Procedure);

        ServiceSchemaComparer.BuildObjectChanges(
            [procedure],
            Database,
            AlreadySeeded(),
            cleanInstall: false,
            new ServiceSchemaComparer.ObjectTexts(
                Expected: new Dictionary<string, string>(StringComparer.Ordinal) { ["Procedure:sp_orders"] = "same text" },
                Live: new Dictionary<string, string>(StringComparer.Ordinal) { ["Procedure:sp_orders"] = "same text" },
                Unbuildable: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { procedure.RelativePath }),
            changes);

        Assert.AreEqual(Enum_ChangeKind.UpdateProcedure, changes.Single().Kind);
    }

    [TestMethod]
    public void Service_SchemaComparerChangeTests_BuildObjectChanges_ACleanSeedIsOfferedOnlyIntoADatabaseBeingCreated()
    {
        var cleanSeed = Script("seed_baseline", Enum_SqlObjectKind.Seed, Enum_SeedScope.Clean);

        var onExistingStore = NewChanges();
        ServiceSchemaComparer.BuildObjectChanges(
            [cleanSeed], Database, AlreadySeeded(), cleanInstall: false, NoObjectTexts(), onExistingStore);

        var onCreate = NewChanges();
        ServiceSchemaComparer.BuildObjectChanges(
            [cleanSeed], Database, AlreadySeeded(), cleanInstall: true, NoObjectTexts(), onCreate);

        Assert.AreEqual(0, onExistingStore.Count, "a clean seed empties the tables it owns, so it never runs over data.");
        Assert.AreEqual(Enum_ChangeKind.RunSeed, onCreate.Single().Kind);
    }

    [TestMethod]
    public void Service_SchemaComparerChangeTests_BuildObjectChanges_ASeedTheStoreAlreadyReceivedIsNotOfferedAgain()
    {
        var migrateSeed = Script("seed_lookups", Enum_SqlObjectKind.Seed);
        var changes = NewChanges();

        ServiceSchemaComparer.BuildObjectChanges(
            [migrateSeed],
            Database,
            AlreadySeeded(migrateSeed.RelativePath),
            cleanInstall: true,
            NoObjectTexts(),
            changes);

        Assert.AreEqual(0, changes.Count, "a shipped default must never be put back over an operator's own value.");
    }

    private const string Database = "mtm_waitlist_test";

    private static IReadOnlySet<string> NoSeedWorkingTables => new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    private static List<Model_SchemaChange> NewChanges() => [];

    private static Dictionary<string, Model_TableSnapshot> Expected(params Model_TableSnapshot[] tables) =>
        tables.ToDictionary(table => table.Name, StringComparer.OrdinalIgnoreCase);

    private static Dictionary<string, Model_TableSnapshot> Live(params Model_TableSnapshot[] tables) =>
        tables.ToDictionary(table => table.Name, StringComparer.OrdinalIgnoreCase);

    private static Model_ColumnDefinition Column(string name, string dataType, bool nullable = true, string? defaultValue = null) =>
        new() { Name = name, DataType = dataType, IsNullable = nullable, DefaultValue = defaultValue };

    private static Model_TableSnapshot Table(string name, params Model_ColumnDefinition[] columns) =>
        new() { Name = name, Columns = columns };

    private static Model_SqlObject Script(
        string name,
        Enum_SqlObjectKind kind,
        Enum_SeedScope scope = Enum_SeedScope.Migrate) =>
        new()
        {
            Name = name,
            FullPath = $"/repo/Database/{name}.sql",
            RelativePath = $"Database/{name}.sql",
            Kind = kind,
            SeedScope = scope,
        };

    private static HashSet<string> AlreadySeeded(params string[] seedPaths) =>
        new(seedPaths, StringComparer.OrdinalIgnoreCase);

    private static ServiceSchemaComparer.ObjectTexts NoObjectTexts() =>
        new(
            Expected: new Dictionary<string, string>(StringComparer.Ordinal),
            Live: new Dictionary<string, string>(StringComparer.Ordinal),
            Unbuildable: new HashSet<string>(StringComparer.OrdinalIgnoreCase));
}
