using System.Text;
using System.Text.RegularExpressions;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MTM_Waitlist.Tests.Module_Mock;

/// <summary>
/// SC-013's SP-first gate: fails if MySQL statement text survives in application code (constitution III —
/// "Every data operation MUST go through a stored procedure; inline or hard-coded SQL statement text MUST
/// NOT remain in application code").
/// </summary>
/// <remarks>
/// <para>
/// <b>What "application code" means here.</b> Every <c>.cs</c> file in the repository except the test
/// project. The integration suites under <c>MTM_Waitlist.Tests/</c> deliberately seed and inspect rows with
/// raw statements so a converted call site can be proven against the live server; that is test fixture
/// setup, not application behaviour, and it is excluded for the same reason the retired-symbol audit keeps
/// its own file out of scope.
/// </para>
/// <para>
/// <b>Why markers rather than call sites.</b> A stored-procedure invocation carries no statement text at
/// all — it is a procedure-name constant passed with <c>CommandType.StoredProcedure</c> — so the presence of
/// a statement marker is the property to forbid, and it is the property that survives every refactor (a new
/// helper, a raw <c>MySqlCommand</c>, a script loaded and executed). Markers are matched case-sensitively:
/// SQL keywords are written upper-case throughout this repository, while prose and identifiers that merely
/// start with the same letters ("Select a workstation…", "selected_dunnage_parts_json") are not statements
/// and must not be reported.
/// </para>
/// <para>
/// <b>The wrong-helper-for-DML shape.</b> A marker scan alone will not catch a <c>rows.Count</c> read taken
/// from a row-returning helper after a <c>DELETE</c>/<c>UPDATE</c> (a defect found three times during the
/// SP-first conversion). That shape is only reachable when a DML statement exists somewhere to be routed —
/// so the second assertion below pins the seam's two non-procedure routes, the reviewed queue-script read and
/// the test assembly's fixture statement route, to a reviewed allowlist. A new call site fails this audit
/// instead of silently reopening the defect.
/// </para>
/// </remarks>
[TestClass]
public sealed class InlineSqlAuditTests
{
    /// <summary>MySQL statement markers that must not appear in application code.</summary>
    private static readonly (string Description, Regex Pattern)[] s_statementMarkers =
    [
        ("SELECT statement", new Regex(@"(?<![A-Za-z0-9_])SELECT\s", RegexOptions.Compiled)),
        ("INSERT statement", new Regex(@"(?<![A-Za-z0-9_])INSERT\s+INTO\b", RegexOptions.Compiled)),
        ("UPDATE statement", new Regex(@"(?<![A-Za-z0-9_])UPDATE\s+[A-Za-z_][A-Za-z0-9_]*\s+SET\b", RegexOptions.Compiled)),
        ("DELETE statement", new Regex(@"(?<![A-Za-z0-9_])DELETE\s+FROM\b", RegexOptions.Compiled)),
        ("CALL statement", new Regex(@"(?<![A-Za-z0-9_])CALL\s+[A-Za-z_]", RegexOptions.Compiled)),
        ("DDL statement", new Regex(@"(?<![A-Za-z0-9_])(CREATE|DROP|ALTER|TRUNCATE|RENAME)\s+(TABLE|DATABASE|PROCEDURE|FUNCTION|INDEX|VIEW)\b", RegexOptions.Compiled)),
    ];

    /// <summary>Directories that hold build output, documentation, or tooling rather than application code.</summary>
    private static readonly string[] s_excludedDirectories =
    [
        $"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}",
        $"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}",
        $"{Path.DirectorySeparatorChar}.git{Path.DirectorySeparatorChar}",
        $"{Path.DirectorySeparatorChar}specs{Path.DirectorySeparatorChar}",
        $"{Path.DirectorySeparatorChar}WeekendProject{Path.DirectorySeparatorChar}",
        $"{Path.DirectorySeparatorChar}.github{Path.DirectorySeparatorChar}",
        $"{Path.DirectorySeparatorChar}.specify{Path.DirectorySeparatorChar}",
        $"{Path.DirectorySeparatorChar}tools{Path.DirectorySeparatorChar}",
        $"{Path.DirectorySeparatorChar}MTM_Waitlist.Tests{Path.DirectorySeparatorChar}",
    ];

    /// <summary>
    /// The reviewed non-procedure routes: the only application files allowed to reference the reviewed
    /// queue-script read or the test assembly's fixture statement route. Everything else must go through a
    /// stored procedure.
    /// </summary>
    private static readonly Dictionary<string, string> s_rawSqlSeamAllowlist = new(StringComparer.OrdinalIgnoreCase)
    {
        ["MTM_Waitlist.Core/Contracts/Services/IReviewedQueueScriptReader.cs"] =
            "the reviewed queue-script route's contract: it accepts a script name from the reviewed set and "
            + "nothing else, so no caller can supply statement text through it.",
        ["MTM_Waitlist.Core/Services/MySqlHelperServer.cs"] =
            "the seam's implementation: it carries the reviewed queue-script route and, for the test "
            + "assembly's database fixtures only, a statement route reachable through InternalsVisibleTo.",
        ["MTM_Waitlist.Core/Services/WipFloorInventoryService.cs"] =
            "names the checked-in MTMWipApp queue scripts GetWipFloorQuantities, GetWipInventoryPartNumbers "
            + "and GetWipInventoryLocations and asks the reviewed route for them; the C# carries the script "
            + "names only and never statement text (Discovery/03 §C — stays live).",
    };

    /// <summary>
    /// The per-statement account of every statement the schema tool still carries, keyed by file and the
    /// statement's own ordinal in that file.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The file allowlist above is the outer gate: it decides which files may carry statement text at all. This
    /// register is the inner one, and it is deliberately finer: a file that is allowed to carry statements is not
    /// thereby allowed to carry <i>any</i> statement. Each row names the statement by the words it opens with, says
    /// in one line what it is for, and records whether it lives in code because no artifact can carry it
    /// (<c>justified-in-code</c>) or because it has since moved behind a reviewed artifact (<c>artifact</c>).
    /// </para>
    /// <para>
    /// <b>The criterion is that every statement is accounted for, never that the count in code reaches zero.</b> The
    /// tool's job is to discover and copy a schema whose contents it does not know in advance, so most of these can
    /// never be procedures; what the build holds is that none of them is unaccounted for. A statement added to one of
    /// these files without a row fails the audit, and a row whose statement has gone fails it too.
    /// </para>
    /// </remarks>
    private static readonly StatementAccount[] s_statementRegister =
    [
        // AppliedSeedLedger — the tool's record of which seeds a store has received.
        new("MTM_Database_Deployment.Core/Services/AppliedSeedLedger.cs", 1, "SELECT seed_name FROM",
            "Lists the seeds the chosen store has already received.", "justified-in-code", s_seedLedgerReason),
        new("MTM_Database_Deployment.Core/Services/AppliedSeedLedger.cs", 2, "SELECT COUNT(*) FROM TABLES",
            "Decides whether the ledger table exists in the chosen database yet.", "justified-in-code", s_seedLedgerReason),
        new("MTM_Database_Deployment.Core/Services/AppliedSeedLedger.cs", 3, "CREATE TABLE IF NOT EXISTS",
            "Creates the ledger table on first use in a store that has never run a seed.", "justified-in-code", s_seedLedgerReason),
        new("MTM_Database_Deployment.Core/Services/AppliedSeedLedger.cs", 4, "INSERT INTO",
            "Records a seed as applied, moving the timestamp when the same seed is run again.", "justified-in-code", s_seedLedgerReason),

        // DatabaseBackup — the copy that is the only undo this tool has on a host with binary logging off.
        new("MTM_Database_Deployment.Core/Services/DatabaseBackup.cs", 1, "DROP DATABASE IF EXISTS",
            "Empties the rebuild target before it is created again.", "justified-in-code", s_backupReason),
        new("MTM_Database_Deployment.Core/Services/DatabaseBackup.cs", 2, "CREATE DATABASE",
            "Creates the empty target a rebuild fills.", "justified-in-code", s_backupReason),
        new("MTM_Database_Deployment.Core/Services/DatabaseBackup.cs", 3, "INSERT INTO",
            "Copies one discovered table's rows into the rebuilt target.", "justified-in-code", s_backupReason),
        new("MTM_Database_Deployment.Core/Services/DatabaseBackup.cs", 4, "SELECT DEFAULT_CHARACTER_SET_NAME, DEFAULT_COLLATION_NAME FROM SCHEMATA",
            "Reads the source's character set and collation so the copy matches it.", "justified-in-code", s_backupReason),
        new("MTM_Database_Deployment.Core/Services/DatabaseBackup.cs", 5, "SELECT ROUTINE_NAME FROM ROUTINES",
            "Lists the source's stored procedures so the copy carries them.", "justified-in-code", s_backupReason),
        new("MTM_Database_Deployment.Core/Services/DatabaseBackup.cs", 6, "SELECT ROUTINE_NAME FROM ROUTINES",
            "Lists the source's stored functions so the copy carries them.", "justified-in-code", s_backupReason),
        new("MTM_Database_Deployment.Core/Services/DatabaseBackup.cs", 7, "SELECT TABLE_NAME FROM VIEWS",
            "Lists the source's views so the copy carries them.", "justified-in-code", s_backupReason),
        new("MTM_Database_Deployment.Core/Services/DatabaseBackup.cs", 8, "SELECT TRIGGER_NAME FROM TRIGGERS",
            "Lists the source's triggers so the copy carries them.", "justified-in-code", s_backupReason),
        new("MTM_Database_Deployment.Core/Services/DatabaseBackup.cs", 9, "DROP DATABASE IF EXISTS",
            "Empties the backup copy before it is written, so a partial copy cannot be read as a whole one.",
            "justified-in-code", s_backupReason),
        new("MTM_Database_Deployment.Core/Services/DatabaseBackup.cs", 10, "CREATE DATABASE",
            "Creates the backup copy's own database.", "justified-in-code", s_backupReason),
        new("MTM_Database_Deployment.Core/Services/DatabaseBackup.cs", 11, "CREATE TABLE",
            "Makes each backup table match the live one's columns and indexes.", "justified-in-code", s_backupReason),
        new("MTM_Database_Deployment.Core/Services/DatabaseBackup.cs", 12, "INSERT INTO",
            "Copies each live table's rows into the backup.", "justified-in-code", s_backupReason),
        new("MTM_Database_Deployment.Core/Services/DatabaseBackup.cs", 13, "SELECT SCHEMA_NAME FROM SCHEMATA",
            "Answers whether the database the operator named exists, before anything is read from it.",
            "justified-in-code", s_backupReason),
        new("MTM_Database_Deployment.Core/Services/DatabaseBackup.cs", 14, "SELECT TABLE_NAME FROM TABLES",
            "Lists the tables a backup has to copy.", "justified-in-code", s_backupReason),
        new("MTM_Database_Deployment.Core/Services/DatabaseBackup.cs", 15, "SELECT COUNT(*) FROM",
            "Compares each table's row count in the backup with the live one after the copy.",
            "justified-in-code", s_backupReason),

        // Service_MySqlGateway — what the target already holds, read from the server's own catalogue.
        new("MTM_Database_Deployment.Core/Services/Service_MySqlGateway.cs", 1, "SELECT TABLE_NAME FROM TABLES",
            "Reads the target's base tables so a plan can be built without knowing them in advance.",
            "justified-in-code", s_gatewayReason),
        new("MTM_Database_Deployment.Core/Services/Service_MySqlGateway.cs", 2, "SELECT TABLE_NAME, COLUMN_NAME, COLUMN_TYPE",
            "Reads every column's type, nullability, default, comment and character set.",
            "justified-in-code", s_gatewayReason),
        new("MTM_Database_Deployment.Core/Services/Service_MySqlGateway.cs", 3, "SELECT TABLE_NAME, INDEX_NAME",
            "Reads every index so a difference in one is reported rather than discovered at deploy time.",
            "justified-in-code", s_gatewayReason),
        new("MTM_Database_Deployment.Core/Services/Service_MySqlGateway.cs", 4, "SELECT k.TABLE_NAME",
            "Reads every foreign key and its update and delete rules.",
            "justified-in-code", s_gatewayReason),
        new("MTM_Database_Deployment.Core/Services/Service_MySqlGateway.cs", 5, "SELECT SPECIFIC_NAME",
            "Reads each routine's parameter list, so a change to the arguments is not mistaken for an unchanged routine.",
            "justified-in-code", s_gatewayReason),
        new("MTM_Database_Deployment.Core/Services/Service_MySqlGateway.cs", 6, "SELECT ROUTINE_TYPE, ROUTINE_NAME",
            "Reads the stored procedure and function bodies the store actually holds.",
            "justified-in-code", s_gatewayReason),
        new("MTM_Database_Deployment.Core/Services/Service_MySqlGateway.cs", 7, "SELECT TABLE_NAME, COALESCE(VIEW_DEFINITION",
            "Reads the stored view definitions the store actually holds.",
            "justified-in-code", s_gatewayReason),
        new("MTM_Database_Deployment.Core/Services/Service_MySqlGateway.cs", 8, "SELECT TRIGGER_NAME, ACTION_TIMING",
            "Reads each trigger's timing, event, table and body so a changed trigger is offered and an unchanged one is not.",
            "justified-in-code", s_gatewayReason),
    ];

    /// <summary>
    /// Why the seed ledger stays in code: the ledger is created in whichever database the tool is pointed at, which
    /// may be the one it is about to recreate, so the record has to be readable before any procedure could be
    /// installed there — and it has to survive the rebuild that deletes everything.
    /// </summary>
    private const string s_seedLedgerReason =
        "the ledger lives in the database being deployed into, which may be mid-rebuild or may not exist yet, so no "
        + "procedure can be installed in it first and none would survive the rebuild that empties it.";

    /// <summary>
    /// Why the backup's statements stay in code: a backup copies a set of tables the tool discovers at run time, one
    /// table at a time, into a database it creates. No procedure can be parameterised by a table name without dynamic
    /// SQL, and none can exist in a database that is being created or emptied by the same run.
    /// </summary>
    private const string s_backupReason =
        "the statement is issued against a database this run creates or empties, across a table list discovered at run "
        + "time, so no procedure can be installed there first and none could take a table name without dynamic SQL.";

    /// <summary>
    /// Why the gateway's statements stay in code: they read the server's own catalogue for a target whose contents are
    /// unknown, which is exactly what a procedure installed into that target could not be asked to do.
    /// </summary>
    private const string s_gatewayReason =
        "it reads the server's own catalogue about a target whose contents are unknown, and the catalogue cannot be "
        + "wrapped by a procedure installed into a database that may not exist.";

    /// <summary>
    /// The schema deployment tool's reviewed statement-text exemptions: the files that carry
    /// <c>information_schema</c> reads and the DDL the tool exists to issue.
    /// </summary>
    /// <remarks>
    /// The stored-procedure rule governs how the application reaches its own stores. This tool is the one that
    /// <i>creates</i> those procedures, and the rule is unreachable for it in both directions: a fresh database has
    /// no procedure to call yet, and no procedure can be installed into an arbitrary target to read that target's
    /// catalogue. Each entry names exactly what is there, and the accuracy test below fails once an entry no longer
    /// describes its file.
    /// </remarks>
    private static readonly Dictionary<string, string> s_schemaToolAllowlist = new(StringComparer.OrdinalIgnoreCase)
    {
        ["MTM_Database_Deployment.Core/Models/Model_TableSnapshot.cs"] =
            "the comparison model renders CREATE INDEX and ADD CONSTRAINT text for a difference it has already "
            + "found; the text is the requested change, not a statement against a known store.",
        ["MTM_Database_Deployment.Core/Services/Service_DeploymentEngine.cs"] =
            "the fresh-rebuild path drops and recreates the database the operator named on the review screen. "
            + "That statement is the deployment; there is no procedure to call, because a database being created "
            + "cannot already hold one.",
        ["MTM_Database_Deployment.Core/Services/AppliedSeedLedger.cs"] =
            "reads, creates and fills the tool's own record of which seeds a store has received. It is this tool's "
            + "bookkeeping rather than application data, so no application procedure owns it, and it has to work "
            + "against a database that may be mid-rebuild.",
        ["MTM_Database_Deployment.Core/Services/DatabaseBackup.cs"] =
            "copies every table of the chosen database into {database}_backup before a run writes anything, "
            + "with CREATE TABLE ... LIKE and INSERT ... SELECT. A copy of the store is the only undo this tool "
            + "has on a host with binary logging off, so it cannot be deferred to a procedure in a database that "
            + "may be mid-rebuild.",
        ["MTM_Database_Deployment.Core/Services/Service_MySqlGateway.cs"] =
            "reads TABLE/COLUMNS/STATISTICS/KEY_COLUMN_USAGE from information_schema to learn what the target "
            + "already holds. The catalogue is read-only server metadata and cannot be wrapped by a procedure "
            + "installed into a database that may not exist.",
        ["MTM_Database_Deployment.Core/Services/Service_SchemaComparer.cs"] =
            "builds the ALTER TABLE / DROP statements that turn a difference into a change, and the throw-away "
            + "scratch database used to read a script's own definition. Issuing those statements is the "
            + "deployment, so they cannot be routed to a stored procedure.",
    };

    /// <summary>
    /// Fails when any MySQL statement marker survives in application code (SC-013).
    /// </summary>
    [TestMethod]
    public void Audit_InlineSqlAuditTests_NoMySqlStatementTextRemainsInApplicationCode()
    {
        var repositoryRoot = FindRepositoryRoot();
        var violations = new List<string>();

        foreach (var file in EnumerateApplicationSourceFiles(repositoryRoot))
        {
            if (s_schemaToolAllowlist.ContainsKey(ToRelativePath(repositoryRoot, file)))
            {
                continue;
            }

            // Comments are removed first: a doc comment that explains which statement an artifact
            // replaced is documentation of the removal, not statement text in application code.
            var code = StripComments(File.ReadAllText(file));
            var relativePath = ToRelativePath(repositoryRoot, file);

            foreach (var (description, pattern) in s_statementMarkers)
            {
                if (pattern.IsMatch(code))
                {
                    violations.Add($"{relativePath}: {description} ({pattern})");
                }
            }
        }

        Assert.AreEqual(
            0,
            violations.Count,
            "SC-013 / constitution III require every data operation to go through a stored procedure; "
                + "application code must carry no inline or hard-coded statement text:"
                + Environment.NewLine
                + string.Join(Environment.NewLine, violations));
    }

    /// <summary>
    /// Every schema-tool exemption must still describe a real file that still carries a statement marker, so an
    /// exemption cannot outlive the code it was written for and quietly cover a file that has since changed shape.
    /// </summary>
    [TestMethod]
    public void Audit_InlineSqlAuditTests_EverySchemaToolAllowlistEntryIsStillAccurate()
    {
        var repositoryRoot = FindRepositoryRoot();
        var stale = new List<string>();

        foreach (var entry in s_schemaToolAllowlist)
        {
            var path = Path.Combine([repositoryRoot, .. entry.Key.Split('/')]);
            if (!File.Exists(path))
            {
                stale.Add($"{entry.Key}: file no longer exists.");
                continue;
            }

            var code = StripComments(File.ReadAllText(path));
            if (!s_statementMarkers.Any(marker => marker.Pattern.IsMatch(code)))
            {
                stale.Add($"{entry.Key}: no longer carries statement text — remove the exemption.");
            }
        }

        Assert.AreEqual(
            0,
            stale.Count,
            "Stale schema-tool statement-text exemptions:" + Environment.NewLine + string.Join(Environment.NewLine, stale));
    }

    /// <summary>
    /// Every statement in the register must still be the statement the file actually carries: the register is the
    /// account, so it fails both ways — a row whose statement has gone, and a statement that arrived with no row.
    /// </summary>
    /// <remarks>
    /// The statement's own ordinal is the key, and the words it opens with are what the row is checked against, so a
    /// row cannot silently start describing whichever statement moved into its place.
    /// </remarks>
    [TestMethod]
    public void Audit_InlineSqlAuditTests_EveryRegisteredStatementStillExistsInItsFile()
    {
        var repositoryRoot = FindRepositoryRoot();
        var problems = new List<string>();

        foreach (var file in s_statementRegister.Select(row => row.File).Distinct(StringComparer.Ordinal).OrderBy(f => f, StringComparer.Ordinal))
        {
            var path = Path.Combine([repositoryRoot, .. file.Split('/')]);
            if (!File.Exists(path))
            {
                problems.Add($"{file}: the registered file no longer exists.");
                continue;
            }

            var statements = ExtractStatements(StripComments(File.ReadAllText(path)));
            var rows = s_statementRegister.Where(row => string.Equals(row.File, file, StringComparison.Ordinal)).ToArray();

            if (statements.Count != rows.Length)
            {
                problems.Add(
                    $"{file}: the file carries {statements.Count} statement(s) but {rows.Length} row(s) are registered —"
                    + " register the new statement, or remove the row whose statement has gone.");
            }

            foreach (var row in rows)
            {
                if (row.Ordinal > statements.Count)
                {
                    problems.Add($"{file}: ordinal {row.Ordinal} is registered but the file carries {statements.Count} statement(s).");
                    continue;
                }

                var statement = statements[row.Ordinal - 1];
                if (!statement.StartsWith(row.OpensWith, StringComparison.Ordinal))
                {
                    problems.Add(
                        $"{file} statement {row.Ordinal}: registered as '{row.OpensWith}', but the statement there is"
                        + $" '{Truncate(statement)}'.");
                }
            }
        }

        foreach (var row in s_statementRegister)
        {
            if (row.Disposition is not ("artifact" or "justified-in-code"))
            {
                problems.Add($"{row.File} statement {row.Ordinal}: disposition '{row.Disposition}' is not `artifact` or `justified-in-code`.");
            }

            if (string.IsNullOrWhiteSpace(row.Purpose) || string.IsNullOrWhiteSpace(row.Reason))
            {
                problems.Add($"{row.File} statement {row.Ordinal}: every row carries a purpose and a reason.");
            }
        }

        Assert.AreEqual(
            0,
            problems.Count,
            "The per-statement account of the schema tool's SQL no longer matches the code:"
                + Environment.NewLine
                + string.Join(Environment.NewLine, problems));
    }

    /// <summary>
    /// One statement in the schema tool's per-statement account.
    /// </summary>
    /// <param name="File">The repository-relative file the statement is in, with forward slashes.</param>
    /// <param name="Ordinal">The statement's one-based position in that file's own statement order.</param>
    /// <param name="OpensWith">The words the statement opens with, which is how the row is matched to the code.</param>
    /// <param name="Purpose">What the statement is for, in one line.</param>
    /// <param name="Disposition">`artifact` once it lives behind a reviewed artifact, else `justified-in-code`.</param>
    /// <param name="Reason">Why the disposition is true of this statement.</param>
    private sealed record StatementAccount(
        string File,
        int Ordinal,
        string OpensWith,
        string Purpose,
        string Disposition,
        string Reason);

    /// <summary>
    /// Every statement the code carries, in the order it carries them, from comment-free source.
    /// </summary>
    /// <remarks>
    /// A statement starts at one of the audit's own markers and ends at the next semicolon, so a marker inside a doc
    /// comment is gone before this sees it and an <c>INSERT … SELECT</c> written as one command counts once.
    /// </remarks>
    private static List<string> ExtractStatements(string code)
    {
        var statements = new List<string>();
        var position = 0;

        while (true)
        {
            var start = FindStatementStart(code, position);
            if (start < 0)
            {
                return statements;
            }

            var end = code.IndexOf(';', start);
            if (end < 0)
            {
                end = Math.Min(start + 160, code.Length) - 1;
            }

            statements.Add(Regex.Replace(code[start..(end + 1)], @"\s+", " ").Trim());
            position = end + 1;
        }
    }

    private static int FindStatementStart(string code, int from)
    {
        var earliest = -1;

        foreach (var (_, pattern) in s_statementMarkers)
        {
            var match = pattern.Match(code, from);
            if (match.Success && (earliest < 0 || match.Index < earliest))
            {
                earliest = match.Index;
            }
        }

        return earliest;
    }

    private static string Truncate(string statement) =>
        statement.Length <= 80 ? statement : statement[..80] + "…";

    /// <summary>
    /// Fails when a raw-SQL seam is referenced by application code that is not on the reviewed allowlist,
    /// which is what keeps a DML statement out of the row-returning helper (the wrong-helper-for-DML shape).
    /// </summary>
    [TestMethod]
    public void Audit_InlineSqlAuditTests_RawSqlSeamIsConfinedToItsReviewedAllowlist()
    {
        var repositoryRoot = FindRepositoryRoot();
        var violations = new List<string>();

        foreach (var file in EnumerateApplicationSourceFiles(repositoryRoot))
        {
            var content = File.ReadAllText(file);
            if (!ReferencesANonProcedureSeam(content))
            {
                continue;
            }

            var relativePath = ToRelativePath(repositoryRoot, file);
            if (!s_rawSqlSeamAllowlist.ContainsKey(relativePath))
            {
                violations.Add(relativePath);
            }
        }

        Assert.AreEqual(
            0,
            violations.Count,
            "These application files call a raw-SQL seam without being reviewed and recorded in "
                + $"{nameof(InlineSqlAuditTests)}.{nameof(s_rawSqlSeamAllowlist)}. DML must go through "
                + "ExecuteStoredProcedureNonQueryAsync (which reports the affected-row count); route the "
                + "operation to a stored procedure instead of widening this list:"
                + Environment.NewLine
                + string.Join(Environment.NewLine, violations));
    }

    /// <summary>
    /// Every allowlist entry must still be a real file that still uses a seam, so the exemption cannot
    /// linger after the call site it describes is gone.
    /// </summary>
    [TestMethod]
    public void Audit_InlineSqlAuditTests_EveryRawSqlSeamAllowlistEntryIsStillAccurate()
    {
        var repositoryRoot = FindRepositoryRoot();
        var stale = new List<string>();

        foreach (var entry in s_rawSqlSeamAllowlist)
        {
            var path = Path.Combine([repositoryRoot, .. entry.Key.Split('/')]);
            if (!File.Exists(path))
            {
                stale.Add($"{entry.Key}: file no longer exists.");
                continue;
            }

            var content = File.ReadAllText(path);
            if (!ReferencesANonProcedureSeam(content))
            {
                stale.Add($"{entry.Key}: no longer references a non-procedure seam — remove the exemption.");
            }
        }

        Assert.AreEqual(
            0,
            stale.Count,
            "Stale raw-SQL seam exemptions:" + Environment.NewLine + string.Join(Environment.NewLine, stale));
    }

    /// <summary>
    /// Whether a file references one of the seam's two non-procedure routes: the reviewed queue-script read or
    /// the test assembly's fixture statement route.
    /// </summary>
    /// <param name="content">The file's text.</param>
    private static bool ReferencesANonProcedureSeam(string content) =>
        content.Contains("ExecuteReviewedScriptQueryAsync", StringComparison.Ordinal)
        || content.Contains("ExecuteFixtureQueryAsync", StringComparison.Ordinal)
        || content.Contains("ExecuteFixtureStatementAsync", StringComparison.Ordinal);

    private static IEnumerable<string> EnumerateApplicationSourceFiles(string repositoryRoot)    {
        foreach (var file in Directory.EnumerateFiles(repositoryRoot, "*.cs", SearchOption.AllDirectories))
        {
            if (s_excludedDirectories.Any(excluded => file.Contains(excluded, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            // This audit necessarily contains the marker patterns it forbids.
            if (string.Equals(Path.GetFileName(file), "InlineSqlAuditTests.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            yield return file;
        }
    }

    private static string ToRelativePath(string repositoryRoot, string file)
        => Path.GetRelativePath(repositoryRoot, file).Replace('\\', '/');

    /// <summary>
    /// Removes C# comments while preserving string-literal contents, so a marked statement is found
    /// wherever it is written in code but never reported from prose.
    /// </summary>
    /// <param name="source">The raw file text.</param>
    /// <returns>The file text with every comment removed.</returns>
    private static string StripComments(string source)
    {
        var builder = new StringBuilder(source.Length);
        var index = 0;

        while (index < source.Length)
        {
            var current = source[index];

            if (current == '/' && index + 1 < source.Length && source[index + 1] == '/')
            {
                while (index < source.Length && source[index] != '\n')
                {
                    index++;
                }

                continue;
            }

            if (current == '/' && index + 1 < source.Length && source[index + 1] == '*')
            {
                index += 2;
                while (index + 1 < source.Length && !(source[index] == '*' && source[index + 1] == '/'))
                {
                    index++;
                }

                index = Math.Min(index + 2, source.Length);
                continue;
            }

            // @"..." and @$"..." verbatim strings; "" is an escaped quote inside them.
            if (current == '@' && index + 1 < source.Length && source[index + 1] == '"')
            {
                builder.Append(' ');
                index = CopyQuoted(source, index + 1, builder, escapesBackslash: false);
                continue;
            }

            if (current == '$')
            {
                var quoteIndex = index + 1;
                if (quoteIndex < source.Length && source[quoteIndex] == '@')
                {
                    quoteIndex++;
                }

                if (quoteIndex < source.Length && source[quoteIndex] == '"')
                {
                    // Both $@"..." and @$"..." are verbatim, so "" is the escape inside them.
                    var verbatim = quoteIndex > 0 && source[quoteIndex - 1] == '@';
                    builder.Append(' ');
                    index = IsRawStringStart(source, quoteIndex)
                        ? CopyRawString(source, quoteIndex, builder)
                        : CopyQuoted(source, quoteIndex, builder, escapesBackslash: !verbatim);
                    continue;
                }

                builder.Append(current);
                index++;
                continue;
            }

            if (current == '"')
            {
                builder.Append(' ');
                index = IsRawStringStart(source, index)
                    ? CopyRawString(source, index, builder)
                    : CopyQuoted(source, index, builder, escapesBackslash: true);
                continue;
            }

            // A character literal may contain a quote or a slash; copying it verbatim keeps the
            // scanner from mistaking its interior for a string or a comment.
            if (current == '\'')
            {
                builder.Append(current);
                index++;
                while (index < source.Length)
                {
                    if (source[index] == '\\' && index + 1 < source.Length)
                    {
                        builder.Append(source[index]).Append(source[index + 1]);
                        index += 2;
                        continue;
                    }

                    builder.Append(source[index]);
                    if (source[index] == '\'')
                    {
                        index++;
                        break;
                    }

                    index++;
                }

                continue;
            }

            builder.Append(current);
            index++;
        }

        return builder.ToString();
    }

    private static bool IsRawStringStart(string source, int quoteIndex)
        => quoteIndex + 2 < source.Length && source[quoteIndex + 1] == '"' && source[quoteIndex + 2] == '"';

    /// <summary>
    /// Copies a string literal's contents (the statement text lives here) and returns the index just
    /// past its closing quote.
    /// </summary>
    private static int CopyQuoted(string source, int quoteIndex, StringBuilder builder, bool escapesBackslash)
    {
        var index = quoteIndex + 1;

        while (index < source.Length)
        {
            var current = source[index];

            if (escapesBackslash && current == '\\' && index + 1 < source.Length)
            {
                builder.Append(current).Append(source[index + 1]);
                index += 2;
                continue;
            }

            if (current == '"')
            {
                if (index + 1 < source.Length && source[index + 1] == '"'
                    && !escapesBackslash)
                {
                    builder.Append('"');
                    index += 2;
                    continue;
                }

                return index + 1;
            }

            builder.Append(current);
            index++;
        }

        return index;
    }

    /// <summary>
    /// Copies a raw string literal's contents and returns the index just past its closing quotes.
    /// </summary>
    private static int CopyRawString(string source, int quoteIndex, StringBuilder builder)
    {
        var contentStart = quoteIndex + 3;
        var terminator = source.IndexOf("\"\"\"", contentStart, StringComparison.Ordinal);

        if (terminator < 0)
        {
            builder.Append(source, contentStart, source.Length - contentStart);
            return source.Length;
        }

        builder.Append(source, contentStart, terminator - contentStart);
        return terminator + 3;
    }

    /// <summary>
    /// Walks up from the test binaries until the solution file is found.
    /// </summary>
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
