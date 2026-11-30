namespace MTM_Database_Deployment.Models;

/// <summary>
/// Folder-driven classification of every script that the deployment tool ships.
/// </summary>
public enum Enum_SqlObjectKind
{
    Schema = 0,
    View = 1,
    Procedure = 2,
    Function = 3,
    Trigger = 4,
    Seed = 5
}

/// <summary>
/// Which deployments a seed belongs to.
/// </summary>
/// <remarks>
/// A <see cref="Clean"/> seed shapes a database that is being created from nothing and may empty tables to do it;
/// a <see cref="Migrate"/> seed is brought to a database that already holds data and only ever inserts what is
/// missing. The scope decides both when the tool runs a seed and whether it may rewrite what is already there.
/// </remarks>
public enum Enum_SeedScope
{
    /// <summary>Runs against any database, once, and never empties a table.</summary>
    Migrate = 0,

    /// <summary>Runs only into a database the tool is creating, and may reset the tables it owns.</summary>
    Clean = 1
}

/// <summary>
/// One script file from the SQL object tree.
/// </summary>
public sealed class Model_SqlObject
{
    public required string Name { get; init; }
    public required string FullPath { get; init; }
    public required string RelativePath { get; init; }
    public required Enum_SqlObjectKind Kind { get; init; }

    /// <summary>
    /// The deployment this seed belongs to. It is <see cref="Enum_SeedScope.Migrate"/> for every other kind, which
    /// has no scope.
    /// </summary>
    public Enum_SeedScope SeedScope { get; init; } = Enum_SeedScope.Migrate;

    /// <summary>
    /// Deployment order, as a number: every kind in its own band, and inside the seed band a clean seed before a
    /// migrate seed, because the clean baseline is what the migrate seeds then build on.
    /// </summary>
    public int SortOrder => ((int)Kind * 10)
        + (Kind == Enum_SqlObjectKind.Seed && SeedScope == Enum_SeedScope.Migrate ? 1 : 0);
}
