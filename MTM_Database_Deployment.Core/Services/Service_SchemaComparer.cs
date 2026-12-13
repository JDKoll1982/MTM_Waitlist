using System.Text.RegularExpressions;
using MTM_Database_Deployment.Models;

namespace MTM_Database_Deployment.Services;

/// <summary>
/// Compares the SQL object tree against a live database.
///
/// The expected schema is materialised in a temporary scratch schema built from the same
/// table scripts that are deployed, so the comparison always uses real MySQL metadata
/// instead of a hand written DDL parser.
/// </summary>
public sealed class ServiceSchemaComparer
{
    private readonly ServiceMySqlGateway _gateway;
    private readonly Service_ObjectCatalog _catalog;

    public ServiceSchemaComparer(ServiceMySqlGateway gateway, Service_ObjectCatalog catalog)
    {
        _gateway = gateway;
        _catalog = catalog;
    }

    public async Task<Model_DeploymentPlan> BuildPlanAsync(
        string database,
        IProgress<string>? progress,
        CancellationToken cancellationToken)
    {
        var resolution = await _gateway.ResolveServerAsync(cancellationToken).ConfigureAwait(false);
        progress?.Report(resolution);

        var objects = _catalog.LoadObjects();
        var schemaObjects = objects.Where(item => item.Kind == Enum_SqlObjectKind.Schema).ToList();
        if (schemaObjects.Count == 0)
        {
            throw new InvalidOperationException($"No table scripts were found under {_catalog.SqlRoot}.");
        }

        var scratchDatabase = "mtm_expected_" + Guid.NewGuid().ToString("N")[..8];
        var changes = new List<Model_SchemaChange>();
        var scopedUse = false;

        try
        {
            progress?.Report("Building expected schema from table scripts...");
            await _gateway.ExecuteWithoutDatabaseAsync(
                $"DROP DATABASE IF EXISTS `{scratchDatabase}`; CREATE DATABASE `{scratchDatabase}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;",
                cancellationToken).ConfigureAwait(false);

            foreach (var schemaObject in schemaObjects)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var script = await File.ReadAllTextAsync(schemaObject.FullPath, cancellationToken).ConfigureAwait(false);
                try
                {
                    // The scripts open with `USE <their own database>;` so they can be pasted into a client. Left
                    // alone here, that line sends the expected-schema build into the real store — which both
                    // corrupts the comparison and writes to a database a check must never touch.
                    await _gateway.ExecuteStatementsAsync(
                        scratchDatabase,
                        ServiceDeploymentEngine.ScopeToDatabase(
                            ServiceSqlScriptParser.SplitStatements(script), scratchDatabase, ref scopedUse),
                        continueOnError: false,
                        onError: null,
                        disableForeignKeyChecks: true,
                        cancellationToken).ConfigureAwait(false);
                }
                catch (Exception exception)
                {
                    throw new InvalidOperationException($"Table script {schemaObject.RelativePath} could not be evaluated: {exception.Message}", exception);
                }
            }

            progress?.Report("Reading expected schema metadata...");
            var expectedTables = await _gateway.ReadTableSnapshotsAsync(scratchDatabase, cancellationToken).ConfigureAwait(false);

            // The maintained description file is part of the schema a deployment produces, so it belongs in the
            // expected schema too. Without it every documented column reads as "comment differs", the plan offers
            // to strip the wording the last run just wrote, and a store that was updated five minutes ago is
            // reported as needing the same work again.
            await ApplyDescriptionsToScratchAsync(scratchDatabase, cancellationToken).ConfigureAwait(false);
            expectedTables = await _gateway.ReadTableSnapshotsAsync(scratchDatabase, cancellationToken).ConfigureAwait(false);

            progress?.Report("Reading expected procedure and view text...");
            var unbuildable = await BuildExpectedObjectsAsync(objects, scratchDatabase, cancellationToken).ConfigureAwait(false);
            var expectedObjects = await _gateway.ReadObjectDefinitionsAsync(scratchDatabase, cancellationToken).ConfigureAwait(false);

            progress?.Report($"Reading {database} schema metadata...");
            var liveTables = await _gateway.ReadTableSnapshotsAsync(database, cancellationToken).ConfigureAwait(false);

            BuildTableChanges(expectedTables, liveTables, database, await ReadSeedWorkingTablesAsync(objects, cancellationToken).ConfigureAwait(false), changes);

            var liveObjects = await _gateway.ReadObjectDefinitionsAsync(database, cancellationToken).ConfigureAwait(false);

            var (alreadySeeded, _) = await AppliedSeedLedger
                .ResolveAsync(
                    _gateway,
                    database,
                    objects.Where(item => item.Kind == Enum_SqlObjectKind.Seed).Select(item => item.RelativePath).ToList(),
                    cancellationToken)
                .ConfigureAwait(false);

            // A clean seed shapes a database that is being created and may empty the tables it owns, so it is
            // offered only when the store holds no tables yet. A store that already holds data is a migration, and
            // only its migrate seeds belong to that.
            var cleanInstall = !await AppliedSeedLedger
                .StoreHasTablesAsync(_gateway, database, cancellationToken)
                .ConfigureAwait(false);

            BuildObjectChanges(
                objects,
                database,
                alreadySeeded,
                cleanInstall,
                new ObjectTexts(expectedObjects, liveObjects, unbuildable),
                changes);

            return new Model_DeploymentPlan
            {
                Server = _gateway.ActiveServer,
                Port = _gateway.Port,
                Database = database,
                GeneratedAt = DateTimeOffset.Now,
                Changes = changes
            };
        }
        finally
        {
            try
            {
                await _gateway.ExecuteWithoutDatabaseAsync($"DROP DATABASE IF EXISTS `{scratchDatabase}`;", CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Scratch cleanup is best effort.
            }
        }
    }

    internal static void BuildTableChanges(
        Dictionary<string, Model_TableSnapshot> expected,
        Dictionary<string, Model_TableSnapshot> live,
        string database,
        IReadOnlySet<string> seedWorkingTables,
        List<Model_SchemaChange> changes)
    {
        foreach (var (tableName, expectedTable) in expected.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
        {
            if (!live.TryGetValue(tableName, out var liveTable))
            {
                changes.Add(new Model_SchemaChange
                {
                    Kind = Enum_ChangeKind.CreateTable,
                    Target = tableName,
                    Detail = "table does not exist yet"
                });
                continue;
            }

            AddColumnChanges(changes, tableName, expectedTable, liveTable, database);
            AddIndexChanges(changes, tableName, expectedTable, liveTable, database);
            AddForeignKeyChanges(changes, tableName, expectedTable, liveTable, database);
            AddExtraColumnChanges(changes, tableName, expectedTable, liveTable, database);
        }

        AddExtraTableChanges(changes, expected, live, database, seedWorkingTables);
    }

    /// <summary>Offers every column the tables differ on: missing, and live but changed.</summary>
    private static void AddColumnChanges(
        List<Model_SchemaChange> changes,
        string tableName,
        Model_TableSnapshot expectedTable,
        Model_TableSnapshot liveTable,
        string database)
    {
        foreach (var column in expectedTable.Columns)
        {
            var liveColumn = liveTable.FindColumn(column.Name);
            var definition = column.ToColumnDefinitionSql();

            if (liveColumn is null)
            {
                changes.Add(new Model_SchemaChange
                {
                    Kind = Enum_ChangeKind.AddColumn,
                    Target = $"{tableName}.{column.Name}",
                    Detail = column.DataType,
                    Sql = $"ALTER TABLE `{database}`.`{tableName}` ADD COLUMN `{column.Name}` {definition};"
                });
                continue;
            }

            if (!string.Equals(liveColumn.Signature, column.Signature, StringComparison.Ordinal))
            {
                changes.Add(new Model_SchemaChange
                {
                    Kind = Enum_ChangeKind.AlterColumn,
                    Target = $"{tableName}.{column.Name}",
                    Detail = $"live: {liveColumn.DataType} -> expected: {column.DataType}",
                    Sql = $"ALTER TABLE `{database}`.`{tableName}` MODIFY COLUMN `{column.Name}` {definition};"
                });
            }
        }
    }

    /// <summary>Offers every index the tables differ on: missing, and live but changed.</summary>
    private static void AddIndexChanges(
        List<Model_SchemaChange> changes,
        string tableName,
        Model_TableSnapshot expectedTable,
        Model_TableSnapshot liveTable,
        string database)
    {
        foreach (var index in expectedTable.Indexes)
        {
            var liveIndex = liveTable.Indexes.FirstOrDefault(item => string.Equals(item.Name, index.Name, StringComparison.OrdinalIgnoreCase));
            if (liveIndex is null)
            {
                changes.Add(new Model_SchemaChange
                {
                    Kind = Enum_ChangeKind.AddIndex,
                    Target = $"{tableName}.{index.Name}",
                    Detail = (index.IsUnique ? "unique " : string.Empty) + string.Join(", ", index.Columns),
                    Sql = index.ToCreateSql(tableName, database)
                });
            }
            else if (!string.Equals(liveIndex.Signature, index.Signature, StringComparison.Ordinal))
            {
                changes.Add(new Model_SchemaChange
                {
                    Kind = Enum_ChangeKind.AddIndex,
                    Target = $"{tableName}.{index.Name}",
                    Detail = "definition differs",
                    Sql = $"ALTER TABLE `{database}`.`{tableName}` DROP INDEX `{index.Name}`;" + Environment.NewLine + index.ToCreateSql(tableName, database)
                });
            }
        }
    }

    /// <summary>Offers every foreign key the tables differ on: missing, and live but changed.</summary>
    private static void AddForeignKeyChanges(
        List<Model_SchemaChange> changes,
        string tableName,
        Model_TableSnapshot expectedTable,
        Model_TableSnapshot liveTable,
        string database)
    {
        foreach (var foreignKey in expectedTable.ForeignKeys)
        {
            var liveForeignKey = liveTable.ForeignKeys.FirstOrDefault(item => string.Equals(item.Name, foreignKey.Name, StringComparison.OrdinalIgnoreCase));
            if (liveForeignKey is null)
            {
                changes.Add(new Model_SchemaChange
                {
                    Kind = Enum_ChangeKind.AddForeignKey,
                    Target = $"{tableName}.{foreignKey.Name}",
                    Detail = $"references {foreignKey.ReferencedTable}",
                    Sql = foreignKey.ToCreateSql(tableName, database)
                });
            }
            else if (!string.Equals(liveForeignKey.Signature, foreignKey.Signature, StringComparison.Ordinal))
            {
                changes.Add(new Model_SchemaChange
                {
                    Kind = Enum_ChangeKind.AddForeignKey,
                    Target = $"{tableName}.{foreignKey.Name}",
                    Detail = "definition differs",
                    Sql = $"ALTER TABLE `{database}`.`{tableName}` DROP FOREIGN KEY `{foreignKey.Name}`;" + Environment.NewLine + foreignKey.ToCreateSql(tableName, database)
                });
            }
        }
    }

    /// <summary>Offers every live column the expected tables do not declare, stating when it blocks inserts.</summary>
    private static void AddExtraColumnChanges(
        List<Model_SchemaChange> changes,
        string tableName,
        Model_TableSnapshot expectedTable,
        Model_TableSnapshot liveTable,
        string database)
    {
        foreach (var liveColumn in liveTable.Columns)
        {
            if (expectedTable.FindColumn(liveColumn.Name) is null)
            {
                var blocksInserts = !liveColumn.IsNullable && string.IsNullOrWhiteSpace(liveColumn.DefaultValue);
                changes.Add(new Model_SchemaChange
                {
                    Kind = Enum_ChangeKind.ExtraColumn,
                    Target = $"{tableName}.{liveColumn.Name}",
                    Detail = blocksInserts
                        ? $"{liveColumn.DataType} exists in the database only; no default, so inserts that omit it fail"
                        : $"{liveColumn.DataType} exists in the database only",
                    Sql = $"ALTER TABLE `{database}`.`{tableName}` DROP COLUMN `{liveColumn.Name}`;",
                    IsBlocking = blocksInserts
                });
            }
        }
    }

    /// <summary>Offers every live table the expected tables do not declare, except the ledger and a seed's own records.</summary>
    private static void AddExtraTableChanges(
        List<Model_SchemaChange> changes,
        Dictionary<string, Model_TableSnapshot> expected,
        Dictionary<string, Model_TableSnapshot> live,
        string database,
        IReadOnlySet<string> seedWorkingTables)
    {
        foreach (var tableName in live.Keys
                     .Where(name => !expected.ContainsKey(name))
                     // The tool's own seed ledger is bookkeeping, not a leftover: it is never offered for removal.
                     .Where(name => !string.Equals(name, AppliedSeedLedger.TableName, StringComparison.OrdinalIgnoreCase))
                     // A table a seed creates and leaves behind is that seed's own record — one seed keeps a copy of
                     // the rows it changed so its rollback can put them back. Offering to drop it would break that
                     // rollback, and it would leave the plan non-empty on every run of a store that is up to date.
                     .Where(name => !seedWorkingTables.Contains(name))
                     .OrderBy(name => name, StringComparer.OrdinalIgnoreCase))
        {
            changes.Add(new Model_SchemaChange
            {
                Kind = Enum_ChangeKind.ExtraTable,
                Target = tableName,
                Detail = "table exists in the database only",
                Sql = $"DROP TABLE `{database}`.`{tableName}`;"
            });
        }
    }

    /// <summary>
    /// The tables the shipped seeds create for their own use. A seed that copies the rows it is about to change keeps
    /// that copy until its rollback has read it, so the table is the seed's record rather than a leftover.
    /// </summary>
    private static async Task<HashSet<string>> ReadSeedWorkingTablesAsync(
        IReadOnlyList<Model_SqlObject> objects,
        CancellationToken cancellationToken)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var seed in objects.Where(item => item.Kind == Enum_SqlObjectKind.Seed))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var script = await File.ReadAllTextAsync(seed.FullPath, cancellationToken).ConfigureAwait(false);

            foreach (Match match in s_createTablePattern.Matches(script))
            {
                names.Add(match.Groups["name"].Value);
            }
        }

        return names;
    }

    private static readonly Regex s_createTablePattern = new(
        @"CREATE\s+TABLE\s+(?:IF\s+NOT\s+EXISTS\s+)?`?(?<name>[A-Za-z0-9_]+)`?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    /// <summary>
    /// Applies the maintained description file to the scratch schema, so the expected column comments are the ones a
    /// deployment produces rather than the ones a table script happens to carry.
    /// </summary>
    private async Task ApplyDescriptionsToScratchAsync(string scratchDatabase, CancellationToken cancellationToken)
    {
        var path = Service_ObjectCatalog.DescriptionsScriptPath(_catalog.SqlRoot);
        if (!File.Exists(path))
        {
            return;
        }

        var script = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
        var scopedUse = false;

        await _gateway.ExecuteStatementsAsync(
            scratchDatabase,
            ServiceDeploymentEngine.ScopeToDatabase(
                ServiceSqlScriptParser.SplitStatements(script), scratchDatabase, ref scopedUse),
            continueOnError: true,
            onError: null,
            disableForeignKeyChecks: true,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Builds every view, procedure, function and trigger from its script into the scratch schema, so their stored
    /// text can be compared with what the store holds.
    /// </summary>
    /// <returns>The relative paths of the scripts that would not build, which are offered for deployment rather than
    /// assumed equal to what the store holds.</returns>
    private async Task<HashSet<string>> BuildExpectedObjectsAsync(
        IReadOnlyList<Model_SqlObject> objects,
        string scratchDatabase,
        CancellationToken cancellationToken)
    {
        var unbuildable = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // The same order the engine deploys in: a view may call a function, so the function has to exist first or the
        // view cannot be built here and would be offered as a change on every run.
        foreach (var kind in new[]
                 {
                     Enum_SqlObjectKind.Function,
                     Enum_SqlObjectKind.View,
                     Enum_SqlObjectKind.Procedure,
                     Enum_SqlObjectKind.Trigger
                 })
        {
            foreach (var sqlObject in objects.Where(item => item.Kind == kind))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var script = await File.ReadAllTextAsync(sqlObject.FullPath, cancellationToken).ConfigureAwait(false);
                var scopedUse = false;

                try
                {
                    await _gateway.ExecuteStatementsAsync(
                        scratchDatabase,
                        ServiceDeploymentEngine.ScopeToDatabase(
                            ServiceSqlScriptParser.SplitStatements(script), scratchDatabase, ref scopedUse),
                        continueOnError: false,
                        onError: null,
                        disableForeignKeyChecks: false,
                        cancellationToken).ConfigureAwait(false);
                }
                catch (Exception)
                {
                    unbuildable.Add(sqlObject.RelativePath);
                }
            }
        }

        return unbuildable;
    }

    /// <summary>
    /// True when the store already runs the object this script creates, so deploying it would change nothing.
    /// </summary>
    /// <remarks>
    /// Both sides are read back from MySQL: the expected copy was built by this same check, so a script and the object
    /// it built produce identical text. A procedure that was edited by hand, created by an older tool, or is missing
    /// from the store differs and is offered. A script that could not be built at all is offered too, because
    /// "cannot prove it matches" is not "matches".
    /// </remarks>
    private static bool AlreadyMatches(
        Model_SqlObject script,
        string kindName,
        ObjectTexts texts)
    {
        if (texts.Unbuildable.Contains(script.RelativePath))
        {
            return false;
        }

        var key = $"{kindName}:{script.Name}";
        return texts.Expected.TryGetValue(key, out var expectedText)
            && texts.Live.TryGetValue(key, out var liveText)
            && string.Equals(expectedText, liveText, StringComparison.Ordinal);
    }

    internal static void BuildObjectChanges(
        IReadOnlyList<Model_SqlObject> objects,
        string database,
        IReadOnlySet<string> alreadySeeded,
        bool cleanInstall,
        ObjectTexts texts,
        List<Model_SchemaChange> changes)
    {
        AddObjectUpdates(changes, objects, Enum_SqlObjectKind.View, "View", Enum_ChangeKind.UpdateView,
            "CREATE OR REPLACE VIEW", texts);
        AddObjectUpdates(changes, objects, Enum_SqlObjectKind.Procedure, "Procedure", Enum_ChangeKind.UpdateProcedure,
            "DROP + CREATE PROCEDURE", texts);
        AddObjectUpdates(changes, objects, Enum_SqlObjectKind.Function, "Function", Enum_ChangeKind.UpdateFunction,
            "DROP + CREATE FUNCTION", texts);
        AddObjectUpdates(changes, objects, Enum_SqlObjectKind.Trigger, "Trigger", Enum_ChangeKind.UpdateTrigger,
            "DROP + CREATE TRIGGER", texts);

        foreach (var seed in objects.Where(item => item.Kind == Enum_SqlObjectKind.Seed))
        {
            // A clean seed empties the tables it owns to establish a known starting state, so it is offered only
            // into a database that is being created. On a store that already holds data it is not a change to
            // make, so it is neither run nor reported as missing.
            if (seed.SeedScope == Enum_SeedScope.Clean && !cleanInstall)
            {
                continue;
            }

            // A store that has already received this seed is not offered it again: the safe update an operator uses
            // on a live store must not put a shipped default back over their own value.
            if (alreadySeeded.Contains(seed.RelativePath))
            {
                continue;
            }

            changes.Add(new Model_SchemaChange
            {
                Kind = Enum_ChangeKind.RunSeed,
                Target = seed.RelativePath,
                Detail = seed.SeedScope == Enum_SeedScope.Clean
                    ? "clean-install baseline, applied when the database is created"
                    : "seed data, applied once per database",
                SourcePath = seed.FullPath
            });
        }
    }

    /// <summary>Offers every object of one kind whose stored text no longer matches its script.</summary>
    private static void AddObjectUpdates(
        List<Model_SchemaChange> changes,
        IReadOnlyList<Model_SqlObject> objects,
        Enum_SqlObjectKind kind,
        string kindName,
        Enum_ChangeKind changeKind,
        string detail,
        ObjectTexts texts)
    {
        foreach (var sqlObject in objects.Where(item => item.Kind == kind))
        {
            if (AlreadyMatches(sqlObject, kindName, texts))
            {
                continue;
            }

            changes.Add(new Model_SchemaChange
            {
                Kind = changeKind,
                Target = sqlObject.RelativePath,
                Detail = detail,
                SourcePath = sqlObject.FullPath
            });
        }
    }
    /// <summary>The stored and expected object texts one comparison reads.</summary>
    internal sealed record ObjectTexts(
        IReadOnlyDictionary<string, string> Expected,
        IReadOnlyDictionary<string, string> Live,
        IReadOnlySet<string> Unbuildable);
}