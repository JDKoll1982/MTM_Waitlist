namespace MTM_Database_Deployment.Services;

/// <summary>
/// Which artifact tree belongs to which database.
/// </summary>
/// <remarks>
/// <para>
/// The tool ships two sets of scripts: the waitlist store's under <c>Database/</c>, and the Infor Visual cache
/// mirror's under <c>Database/Mock/</c>. They describe different schemas, so applying the wrong one is not a small
/// mistake — deploying the waitlist tree into the mirror replaced a perfectly good cache with twenty-seven tables
/// the mirror does not use.
/// </para>
/// <para>
/// The family is decided by the database's name, because that is all the tool has before it connects. A name outside
/// both families returns null and the tool refuses to deploy rather than guessing: another application's store
/// (<c>mtm_receiving_application</c>, <c>mtm_wip_application_winforms</c>) is not this tool's to change.
/// </para>
/// </remarks>
public static class DeploymentScope
{
    /// <summary>The waitlist store's tree, which sits at the tool's SQL root itself.</summary>
    public const string WaitlistFolder = "";

    /// <summary>The cache mirror's tree, one folder down.</summary>
    public const string MockFolder = "Mock";

    /// <summary>
    /// The folder, under <paramref name="sqlRoot"/>, whose scripts the named database is deployed from, or null when
    /// this tool has no scripts for it.
    /// </summary>
    public static string? SqlRootFor(string sqlRoot, string database)
    {
        if (string.IsNullOrWhiteSpace(database))
        {
            return null;
        }

        var name = database.Trim();

        if (name.StartsWith("mtm_waitlist", StringComparison.OrdinalIgnoreCase))
        {
            return string.IsNullOrEmpty(WaitlistFolder) ? sqlRoot : Path.Combine(sqlRoot, WaitlistFolder);
        }

        if (name.StartsWith("mtm_mock", StringComparison.OrdinalIgnoreCase))
        {
            return Path.Combine(sqlRoot, MockFolder);
        }

        return null;
    }

    /// <summary>
    /// The sentence an operator is shown when the chosen database is not one this tool deploys.
    /// </summary>
    public static string UnsupportedDatabaseMessage(string database) =>
        $"This tool updates the waitlist database and the Infor Visual cache mirror. It has no scripts for "
        + $"'{database}', so nothing can be checked or saved while it is selected.";

    /// <summary>
    /// Whether a name is one of the safety copies the tool itself takes before it writes.
    /// </summary>
    /// <remarks>
    /// A copy is made as <c>{database}_backup</c> before a deployment's first statement, and it is the undo for that
    /// run. It is not a place to deploy, so it is never offered as a target.
    /// </remarks>
    public static bool IsBackupCopy(string database) =>
        !string.IsNullOrWhiteSpace(database)
        && database.Trim().EndsWith("_backup", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether the picker should offer this database: this tool has scripts for it, and it is not one of its own
    /// safety copies.
    /// </summary>
    public static bool IsOfferable(string sqlRoot, string database) =>
        SqlRootFor(sqlRoot, database) is not null && !IsBackupCopy(database);

    /// <summary>
    /// The databases from a server's own list that this tool can actually deploy, in the order the server gave them.
    /// </summary>
    /// <remarks>
    /// A plant server holds other applications' stores and this tool's own backup copies beside the four this tool
    /// belongs to. Offering all of them filled the picker with databases that can be selected and then refused at
    /// Check, which is what an operator read as "it is showing every database on the server".
    /// </remarks>
    public static IReadOnlyList<string> OfferableOnly(string sqlRoot, IEnumerable<string> names) =>
        names
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name.Trim())
            .Where(name => IsOfferable(sqlRoot, name))
            .ToList();
}
