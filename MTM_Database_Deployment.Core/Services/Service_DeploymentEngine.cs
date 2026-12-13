using System.Diagnostics;
using MTM_Database_Deployment.Models;

namespace MTM_Database_Deployment.Services;

/// <summary>
/// Applies a deployment plan. Two modes are supported:
///  - UpdateInPlace: never drops data; adds missing tables/columns/indexes and refreshes code objects.
///  - FreshRebuild: drops and recreates the database, then deploys every object in order.
/// </summary>
public sealed class ServiceDeploymentEngine
{
    private readonly ServiceMySqlGateway _gateway;
    private readonly Service_ObjectCatalog _catalog;
    private readonly DatabaseBackup _backup;

    public ServiceDeploymentEngine(
        ServiceMySqlGateway gateway,
        Service_ObjectCatalog catalog,
        DatabaseBackup backup)
    {
        _gateway = gateway;
        _catalog = catalog;
        _backup = backup;
    }

    public async Task<Model_DeploymentResult> ApplyAsync(
        Model_DeploymentPlan plan,
        bool dropConfirmedExtras,
        IProgress<string>? progress,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var result = new Model_DeploymentResult();
        var objects = _catalog.LoadObjects();
        var scopedUse = false;

        await _gateway.ResolveServerAsync(cancellationToken).ConfigureAwait(false);
        progress?.Report(_gateway.ResolutionMessage);

        // 0. Copy what is there before the first statement runs, so an operator's own rows survive a run that
        //    turns out to be aimed at the wrong database, and a column removal can be undone by hand.
        result.AddMessage(await TakeBackupAsync(plan.Database, progress, cancellationToken).ConfigureAwait(false));

        // 0b. A database that does not exist yet is what a first install, a practice copy and a scratch store all
        //     look like. The copy step above already reports "does not exist yet, so there was nothing to copy", so
        //     the run has to create it: every table script is a CREATE TABLE against that schema, and without this
        //     the first one fails with "Unknown database" and the operator sees only "Something went wrong".
        await _gateway
            .ExecuteWithoutDatabaseAsync(
                $"CREATE DATABASE IF NOT EXISTS `{plan.Database}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;",
                cancellationToken)
            .ConfigureAwait(false);

        // Decided from the store as it is now, before this run creates anything: a store that already holds tables
        // and has no seed record was seeded by an earlier installer, so its seeds are recorded rather than re-run.
        var seeds = objects.Where(item => item.Kind == Enum_SqlObjectKind.Seed).ToList();
        var (alreadySeeded, needsSeedRecord) = await AppliedSeedLedger
            .ResolveAsync(_gateway, plan.Database, seeds.Select(seed => seed.RelativePath).ToList(), cancellationToken)
            .ConfigureAwait(false);

        // Read before step 1 creates a single table: a database with no tables is one this run is creating, which
        // is the only case a clean seed belongs to. A store that already holds data is a migration.
        var cleanInstall = !await AppliedSeedLedger
            .StoreHasTablesAsync(_gateway, plan.Database, cancellationToken)
            .ConfigureAwait(false);

        // 1. Create any missing tables first so later alterations can reference them.
        var schemaObjects = objects.Where(item => item.Kind == Enum_SqlObjectKind.Schema).ToList();
        scopedUse |= await EnsureSchemaTablesAsync(plan.Database, schemaObjects, progress, result, cancellationToken)
            .ConfigureAwait(false);

        // 2. Apply column, index, and foreign key changes computed by the comparer.
        await ApplyColumnAndIndexChangesAsync(plan, progress, result, cancellationToken).ConfigureAwait(false);

        // 2b. Blocking removals run before anything writes. A database-only NOT NULL column with no
        // default fails every insert that omits it, so a confirmed cleanup must land in this run
        // rather than after the seeds it would otherwise break.
        await ApplyRemovalsAsync(plan, dropConfirmedExtras, blocking: true, progress, result, cancellationToken)
            .ConfigureAwait(false);

        // A column that could not be added or altered invalidates every view, procedure, and seed
        // that depends on it. Stopping here keeps the real error visible instead of burying it under
        // a cascade of downstream failures.
        if (result.FailedCount > 0)
        {
            result.AddMessage(
                $"Stopped after schema reconciliation: {result.FailedCount} change(s) failed, so views, procedures, "
                + "triggers, seeds, and the remaining removals were not run.");
            stopwatch.Stop();
            result.Duration = stopwatch.Elapsed;
            return result;
        }

        // 2c. Descriptions, and the guarded column and table additions a store that already exists still needs.
        //     This runs before the routines are replaced, because a guarded block in it can add a column a routine
        //     in this same deployment reads.
        await ApplyDescriptionsAsync(plan.Database, progress, result, cancellationToken).ConfigureAwait(false);

        // 3. Refresh functions, then the objects that may call them: a view that ranks by a function, a procedure
        //    that calls one, a trigger that writes through one. Functions come first because a fresh deployment
        //    has none until they are created. Only the objects the check found different are deployed here: the plan
        //    is the work, so a procedure whose stored text already matches its script is not re-created and reported
        //    as a change that never happened.
        scopedUse |= await DeployPlannedObjectsAsync(plan.Database, objects, plan.Changes, progress, result, cancellationToken)
            .ConfigureAwait(false);

        // 4. Seed data. A seed runs at most once per database: the ledger says what this store has already
        //    received, so a safe update cannot put a shipped default back over an operator's own value.
        if (seeds.Count > 0)
        {
            await AppliedSeedLedger.EnsureAsync(_gateway, plan.Database, cancellationToken).ConfigureAwait(false);
        }

        if (needsSeedRecord)
        {
            // Nothing is run: this store was seeded before the tool kept a record, so every migrate seed it ships is
            // taken as already in place and the record is written now. The store already holds tables, so it is not a
            // clean install and its clean seeds are neither run nor recorded: they belong to a database that is
            // created from nothing, which this one is not.
            await RecordLegacySeedsAsync(plan.Database, seeds, result, cancellationToken).ConfigureAwait(false);
        }

        scopedUse |= await ApplySeedsAsync(plan.Database, seeds, alreadySeeded, cleanInstall, progress, result, cancellationToken)
            .ConfigureAwait(false);

        if (scopedUse)
        {
            result.AddMessage(
                $"Scripts that name a database were pointed at '{plan.Database}', the database chosen on the first "
                + "page, so nothing was written anywhere else.");
        }

        // 5. Remaining removals last, so a failed deploy never destroys anything early.
        await ApplyRemovalsAsync(plan, dropConfirmedExtras, blocking: false, progress, result, cancellationToken)
            .ConfigureAwait(false);

        stopwatch.Stop();
        result.Duration = stopwatch.Elapsed;
        return result;
    }

    /// <summary>Runs the table scripts, so later alterations can reference the tables they create.</summary>
    /// <returns>Whether any statement named a database and was re-pointed.</returns>
    private async Task<bool> EnsureSchemaTablesAsync(
        string database,
        IReadOnlyList<Model_SqlObject> schemaObjects,
        IProgress<string>? progress,
        Model_DeploymentResult result,
        CancellationToken cancellationToken)
    {
        var scopedUse = false;

        foreach (var schemaObject in schemaObjects)
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report($"Ensuring table: {schemaObject.RelativePath}");

            var script = await File.ReadAllTextAsync(schemaObject.FullPath, cancellationToken).ConfigureAwait(false);
            try
            {
                await _gateway.ExecuteStatementsAsync(
                    database,
                    ScopeToDatabase(
                        ServiceSqlScriptParser.SplitStatements(script), database, ref scopedUse),
                    continueOnError: false,
                    onError: null,
                    disableForeignKeyChecks: true,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                result.MarkFailed($"{schemaObject.RelativePath}: {exception.Message}");
                throw;
            }
        }

        result.MarkApplied($"{schemaObjects.Count} table script(s) ensured.");
        return scopedUse;
    }

    /// <summary>Applies the column, index and foreign-key changes the comparer found.</summary>
    private async Task ApplyColumnAndIndexChangesAsync(
        Model_DeploymentPlan plan,
        IProgress<string>? progress,
        Model_DeploymentResult result,
        CancellationToken cancellationToken)
    {
        foreach (var change in plan.Changes.Where(item => item.Kind is Enum_ChangeKind.AddColumn
                     or Enum_ChangeKind.AlterColumn or Enum_ChangeKind.AddIndex or Enum_ChangeKind.AddForeignKey))
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report($"{change.KindLabel}: {change.Target}");

            var failed = false;
            foreach (var statement in ServiceSqlScriptParser.SplitStatements(change.Sql ?? string.Empty))
            {
                try
                {
                    await _gateway.ExecuteAsync(plan.Database, statement, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception exception) when (IsBenign(exception))
                {
                    result.MarkBenignSkip($"{change.KindLabel} {change.Target}");
                }
                catch (Exception exception)
                {
                    failed = true;
                    result.MarkFailed($"{change.KindLabel} {change.Target}: {exception.Message}");
                }
            }

            if (!failed)
            {
                result.MarkApplied($"{change.KindLabel}: {change.Target}");
            }
        }
    }

    /// <summary>Deploys the planned functions, views, procedures and triggers, in that order.</summary>
    /// <returns>Whether any statement named a database and was re-pointed.</returns>
    private async Task<bool> DeployPlannedObjectsAsync(
        string database,
        IReadOnlyList<Model_SqlObject> objects,
        IReadOnlyList<Model_SchemaChange> changes,
        IProgress<string>? progress,
        Model_DeploymentResult result,
        CancellationToken cancellationToken)
    {
        var plannedObjects = changes
            .Where(change => change.Kind is Enum_ChangeKind.UpdateFunction
                or Enum_ChangeKind.UpdateView
                or Enum_ChangeKind.UpdateProcedure
                or Enum_ChangeKind.UpdateTrigger)
            .Select(change => change.SourcePath)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var scopedUse = false;

        foreach (var kind in new[]
                 {
                     Enum_SqlObjectKind.Function,
                     Enum_SqlObjectKind.View,
                     Enum_SqlObjectKind.Procedure,
                     Enum_SqlObjectKind.Trigger
                 })
        {
            foreach (var sqlObject in objects
                         .Where(item => item.Kind == kind)
                         .Where(item => plannedObjects.Contains(item.FullPath)))
            {
                cancellationToken.ThrowIfCancellationRequested();
                progress?.Report($"Deploying: {sqlObject.RelativePath}");

                var script = await File.ReadAllTextAsync(sqlObject.FullPath, cancellationToken).ConfigureAwait(false);
                var errors = new List<string>();

                await _gateway.ExecuteStatementsAsync(
                    database,
                    ScopeToDatabase(
                        ServiceSqlScriptParser.SplitStatements(script), database, ref scopedUse),
                    continueOnError: true,
                    onError: errors.Add,
                    disableForeignKeyChecks: false,
                    cancellationToken).ConfigureAwait(false);

                foreach (var error in errors)
                {
                    if (IsBenignMessage(error))
                    {
                        result.MarkBenignSkip(sqlObject.RelativePath);
                    }
                    else
                    {
                        result.MarkFailed($"{sqlObject.RelativePath}: {error}");
                    }
                }

                if (errors.Count == 0)
                {
                    result.MarkApplied(sqlObject.RelativePath);
                }
            }
        }

        return scopedUse;
    }

    /// <summary>Records the migrate seeds of a store that was set up before the ledger existed, without running them.</summary>
    private async Task RecordLegacySeedsAsync(
        string database,
        IReadOnlyList<Model_SqlObject> seeds,
        Model_DeploymentResult result,
        CancellationToken cancellationToken)
    {
        var migrateSeeds = seeds.Where(item => item.SeedScope == Enum_SeedScope.Migrate).ToList();

        foreach (var seed in migrateSeeds)
        {
            await RecordSeedAsync(database, seed.RelativePath, result, cancellationToken).ConfigureAwait(false);
        }

        result.AddMessage(
            $"{migrateSeeds.Count} seed script(s) were recorded as "
            + "already applied. This database was set up before the tool kept a record, so nothing was run over it.");
    }

    /// <summary>Runs the seeds this store still needs, recording each one that succeeds.</summary>
    /// <returns>Whether any statement named a database and was re-pointed.</returns>
    private async Task<bool> ApplySeedsAsync(
        string database,
        IReadOnlyList<Model_SqlObject> seeds,
        HashSet<string> alreadySeeded,
        bool cleanInstall,
        IProgress<string>? progress,
        Model_DeploymentResult result,
        CancellationToken cancellationToken)
    {
        var scopedUse = false;

        foreach (var seed in seeds)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (seed.SeedScope == Enum_SeedScope.Clean && !cleanInstall)
            {
                progress?.Report($"Not a clean install: {seed.RelativePath}");
                result.MarkSkipped(
                    $"{seed.RelativePath} - a clean-install baseline, and this database already holds tables, so it "
                    + "was left alone");
                continue;
            }

            if (alreadySeeded.Contains(seed.RelativePath))
            {
                progress?.Report($"Already seeded: {seed.RelativePath}");
                result.MarkSkipped($"{seed.RelativePath} - seeded by an earlier run, so it was left alone");
                continue;
            }

            progress?.Report($"Seeding: {seed.RelativePath}");

            var script = await File.ReadAllTextAsync(seed.FullPath, cancellationToken).ConfigureAwait(false);
            var errors = new List<string>();

            await _gateway.ExecuteStatementsAsync(
                database,
                ScopeToDatabase(ServiceSqlScriptParser.SplitStatements(script), database, ref scopedUse),
                continueOnError: true,
                onError: errors.Add,
                disableForeignKeyChecks: false,
                cancellationToken).ConfigureAwait(false);

            foreach (var error in errors)
            {
                if (IsBenignMessage(error))
                {
                    result.MarkBenignSkip(seed.RelativePath);
                }
                else
                {
                    result.MarkFailed($"{seed.RelativePath}: {error}");
                }
            }

            if (errors.Count == 0)
            {
                result.MarkApplied(seed.RelativePath);
                await RecordSeedAsync(database, seed.RelativePath, result, cancellationToken).ConfigureAwait(false);
            }
        }

        return scopedUse;
    }
    /// <summary>
    /// Points every <c>USE</c> statement in a script at the database the operator chose.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The repository's scripts open with <c>USE mtm_waitlist;</c> so they can be pasted into a client. In a
    /// deployment that line would override the picker: choosing the practice copy and silently writing to the live
    /// store is the one mistake this tool must not make, so the statement is kept but re-pointed.
    /// </para>
    /// <para>
    /// The line arrives here underneath the script's header comment — the splitter keeps comments inside the
    /// statement they precede — so the comment block is stepped over before the statement is recognised. Without
    /// that, every script with a header keeps its own <c>USE</c> and the deployment writes to the live store the
    /// moment one is named there.
    /// </para>
    /// </remarks>
    public static List<string> ScopeToDatabase(
        IReadOnlyList<string> statements,
        string database,
        ref bool scoped)
    {
        var result = new List<string>(statements.Count);
        foreach (var statement in statements)
        {
            var match = System.Text.RegularExpressions.Regex.Match(
                SkipLeadingComments(statement),
                @"^USE\s+`?([^`\s;]+)`?\s*$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase,
                TimeSpan.FromSeconds(1));

            if (match.Success)
            {
                if (!string.Equals(match.Groups[1].Value, database, StringComparison.OrdinalIgnoreCase))
                {
                    scoped = true;
                }

                result.Add($"USE `{database}`");
                continue;
            }

            result.Add(statement);
        }

        return result;
    }

    /// <summary>
    /// Returns a statement with the comment block and whitespace in front of its first keyword removed.
    /// </summary>
    private static string SkipLeadingComments(string statement)
    {
        var index = 0;

        while (index < statement.Length)
        {
            if (char.IsWhiteSpace(statement[index]))
            {
                index++;
                continue;
            }

            if (IsLineCommentAt(statement, index))
            {
                var lineEnd = statement.IndexOf('\n', index);
                index = lineEnd < 0 ? statement.Length : lineEnd + 1;
                continue;
            }

            if (IsBlockCommentAt(statement, index))
            {
                var blockEnd = statement.IndexOf("*/", index + 2, StringComparison.Ordinal);
                index = blockEnd < 0 ? statement.Length : blockEnd + 2;
                continue;
            }

            break;
        }

        return index == 0 ? statement : statement[index..];
    }

    /// <summary>
    /// Whether a <c>--</c> comment starts at <paramref name="index"/>. MySQL only reads '--' as a comment when
    /// whitespace follows it; otherwise it is a minus sign.
    /// </summary>
    private static bool IsLineCommentAt(string statement, int index)
        => statement[index] == '-'
            && index + 1 < statement.Length
            && statement[index + 1] == '-'
            && (index + 2 >= statement.Length || char.IsWhiteSpace(statement[index + 2]));

    /// <summary>Whether a <c>/*</c> comment starts at <paramref name="index"/>.</summary>
    private static bool IsBlockCommentAt(string statement, int index)
        => statement[index] == '/' && index + 1 < statement.Length && statement[index + 1] == '*';

    private async Task ApplyRemovalsAsync(
        Model_DeploymentPlan plan,
        bool dropConfirmedExtras,
        bool blocking,
        IProgress<string>? progress,
        Model_DeploymentResult result,
        CancellationToken cancellationToken)
    {
        if (!dropConfirmedExtras)
        {
            return;
        }

        foreach (var change in plan.Changes.Where(item =>
                     item.IsRemoval && item.IsBlocking == blocking && !string.IsNullOrWhiteSpace(item.Sql)))
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report($"Removing: {change.Target}");

            try
            {
                await _gateway.ExecuteAsync(plan.Database, change.Sql!, cancellationToken).ConfigureAwait(false);
                result.MarkApplied($"Removed {change.KindLabel}: {change.Target}");
            }
            catch (Exception exception)
            {
                result.MarkFailed($"Remove {change.Target}: {exception.Message}");
            }
        }
    }

    public async Task<Model_DeploymentResult> RebuildAsync(
        string database,
        IProgress<string>? progress,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var result = new Model_DeploymentResult();

        await _gateway.ResolveServerAsync(cancellationToken).ConfigureAwait(false);
        progress?.Report(_gateway.ResolutionMessage);
        progress?.Report($"Dropping and recreating {database}...");

        // The rebuild erases the database, so the copy is taken first — and if it cannot be taken, nothing is
        // dropped. A rebuild with no copy is the one path that cannot be walked back at all.
        result.AddMessage(await TakeBackupAsync(database, progress, cancellationToken).ConfigureAwait(false));

        await _gateway.ExecuteWithoutDatabaseAsync(
            $"DROP DATABASE IF EXISTS `{database}`; CREATE DATABASE `{database}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;",
            cancellationToken).ConfigureAwait(false);

        var objects = _catalog.LoadObjects();
        var scopedUse = false;
        var seeds = objects.Where(item => item.Kind == Enum_SqlObjectKind.Seed).ToList();

        // A rebuild has just created the database, so nothing has been seeded into it: the ledger is read for the
        // record only, and no seed is taken as already applied. That makes a rebuild a clean install by definition,
        // so its clean seeds run here as well as its migrate seeds, in that order.
        var alreadySeeded = seeds.Count == 0
            ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : await AppliedSeedLedger.ReadAsync(_gateway, database, cancellationToken).ConfigureAwait(false);

        if (seeds.Count > 0)
        {
            await AppliedSeedLedger.EnsureAsync(_gateway, database, cancellationToken).ConfigureAwait(false);
        }

        foreach (var kind in new[]
                 {
                     Enum_SqlObjectKind.Schema,
                     Enum_SqlObjectKind.Function,
                     Enum_SqlObjectKind.View,
                     Enum_SqlObjectKind.Procedure,
                     Enum_SqlObjectKind.Trigger,
                     Enum_SqlObjectKind.Seed
                 })
        {
            foreach (var sqlObject in objects.Where(item => item.Kind == kind))
            {
                scopedUse |= await DeployRebuildObjectAsync(
                        database, kind, sqlObject, alreadySeeded, progress, result, cancellationToken)
                    .ConfigureAwait(false);
            }

            // The description file carries the wording a column is documented with, plus the guarded column and
            // table blocks a store that already existed still needs. A rebuild creates the shape from the table
            // scripts, so this is what makes a fresh store read the same as one that has been updated in place.
            if (kind == Enum_SqlObjectKind.Schema)
            {
                scopedUse |= await ApplyDescriptionsAsync(database, progress, result, cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        if (scopedUse)
        {
            result.AddMessage(
                $"Scripts that name a database were pointed at '{database}', the database chosen on the first "
                + "page, so nothing was written anywhere else.");
        }

        stopwatch.Stop();
        result.Duration = stopwatch.Elapsed;
        return result;
    }

    /// <summary>
    /// Deploys one object during a rebuild, recording whether it named a database that had to be re-pointed.
    /// </summary>
    /// <returns>Whether the script named a database and was re-pointed.</returns>
    private async Task<bool> DeployRebuildObjectAsync(
        string database,
        Enum_SqlObjectKind kind,
        Model_SqlObject sqlObject,
        HashSet<string> alreadySeeded,
        IProgress<string>? progress,
        Model_DeploymentResult result,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // A rebuild that reuses an existing database name — the practice copy — keeps the ledger trimmed to
        // what survives the drop, and a seed already recorded must not be applied a second time.
        if (kind == Enum_SqlObjectKind.Seed && alreadySeeded.Contains(sqlObject.RelativePath))
        {
            progress?.Report($"Already seeded: {sqlObject.RelativePath}");
            result.MarkSkipped($"{sqlObject.RelativePath} - seeded by an earlier run, so it was left alone");
            return false;
        }

        progress?.Report($"Deploying: {sqlObject.RelativePath}");

        var script = await File.ReadAllTextAsync(sqlObject.FullPath, cancellationToken).ConfigureAwait(false);
        var errors = new List<string>();
        var scopedUse = false;

        // A script's own USE line names the live store so it can be pasted into a client. Left alone here it
        // would send this rebuild's procedures and seeds back to mtm_waitlist while the tables it just
        // created sit in the database the operator chose.
        await _gateway.ExecuteStatementsAsync(
            database,
            ScopeToDatabase(
                ServiceSqlScriptParser.SplitStatements(script), database, ref scopedUse),
            continueOnError: true,
            onError: errors.Add,
            disableForeignKeyChecks: kind == Enum_SqlObjectKind.Schema,
            cancellationToken).ConfigureAwait(false);

        foreach (var error in errors)
        {
            if (IsBenignMessage(error))
            {
                result.MarkBenignSkip(sqlObject.RelativePath);
            }
            else
            {
                result.MarkFailed($"{sqlObject.RelativePath}: {error}");
            }
        }

        if (errors.Count == 0)
        {
            result.MarkApplied(sqlObject.RelativePath);

            if (kind == Enum_SqlObjectKind.Seed)
            {
                await RecordSeedAsync(database, sqlObject.RelativePath, result, cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        return scopedUse;
    }

    /// <summary>
    /// Applies the repository's maintained description file, which also carries the guarded column and table
    /// additions a store that already exists still needs.
    /// </summary>
    /// <remarks>
    /// Without this step a deployment produces the right shape and the wrong documentation: 230 columns come out
    /// with the wording the table script was written with, while the store that has been updated in place carries
    /// the wording this file last set. The file is idempotent by construction — every block asks
    /// <c>information_schema</c> whether the change is needed and selects a no-op message when it is not — so it is
    /// applied on every run rather than tracked as a one-off.
    /// </remarks>
    private async Task<bool> ApplyDescriptionsAsync(
        string database,
        IProgress<string>? progress,
        Model_DeploymentResult result,
        CancellationToken cancellationToken)
    {
        var path = Service_ObjectCatalog.DescriptionsScriptPath(_catalog.SqlRoot);
        if (!File.Exists(path))
        {
            return false;
        }

        progress?.Report("Applying the column and table descriptions...");
        var script = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
        var errors = new List<string>();
        var scopedUse = false;

        await _gateway.ExecuteStatementsAsync(
            database,
            ScopeToDatabase(ServiceSqlScriptParser.SplitStatements(script), database, ref scopedUse),
            continueOnError: true,
            onError: errors.Add,
            disableForeignKeyChecks: true,
            cancellationToken).ConfigureAwait(false);

        foreach (var error in errors)
        {
            result.MarkFailed($"Descriptions: {error}");
        }

        if (errors.Count == 0)
        {
            result.MarkApplied("Column and table descriptions applied.");
        }

        return scopedUse;
    }

    /// <summary>
    /// Records a seed the store has now received. A failure to record is reported rather than thrown: the seed
    /// itself worked, and the worst outcome of a missing line is that the next run seeds again.
    /// </summary>
    private async Task RecordSeedAsync(
        string database,
        string seedName,
        Model_DeploymentResult result,
        CancellationToken cancellationToken)
    {
        try
        {
            await AppliedSeedLedger.RecordAsync(_gateway, database, seedName, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            result.AddMessage(
                $"'{seedName}' was applied but could not be recorded as applied ({exception.Message}), so a later "
                + "run will apply it again.");
        }
    }

    private async Task<string> TakeBackupAsync(        string database,
        IProgress<string>? progress,
        CancellationToken cancellationToken)
    {
        try
        {
            var outcome = await _backup.CreateAsync(database, progress, cancellationToken).ConfigureAwait(false);
            return outcome.Summary;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new InvalidOperationException(
                $"A copy of {database} could not be made, so nothing was changed. {exception.Message}",
                exception);
        }
    }

    private static bool IsBenign(Exception exception) => IsBenignMessage(exception.Message);

    private static bool IsBenignMessage(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return false;
        }

        var normalized = message.ToLowerInvariant();
        string[] benignPatterns =
        {
            "already exists",
            "duplicate column name",
            "duplicate key name",
            "duplicate foreign key constraint name",
            "multiple primary key defined",
            "check that column/key exists",
            "duplicate entry",
            "can't drop"
        };

        return benignPatterns.Any(normalized.Contains);
    }
}
