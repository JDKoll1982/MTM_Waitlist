using System.Text;

namespace MTM_Waitlist.Module_Setup.Services;

internal static class SetupReceivingMySqlScriptStore
{
    private const string ScriptFolderName = "Database";
    private const string QueryFolderName = "MTMReceivingApp";
    private const string DatabaseFolderName = "Queues";
    private const string ModuleFolderName = "Module_Setup";
    private const string ScriptQueryFolderName = "Queues";

    public static async Task<string> LoadAsync(string scriptName, CancellationToken cancellationToken = default)
    {
        var scriptPath = GetScriptPath(scriptName);
        if (!File.Exists(scriptPath))
        {
            return string.Empty;
        }

        await using var stream = File.OpenRead(scriptPath);
        using var reader = new StreamReader(stream, Encoding.UTF8, true);
        cancellationToken.ThrowIfCancellationRequested();
        return await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string GetScriptPath(string scriptName)
    {
        var normalizedName = scriptName.EndsWith(".sql", StringComparison.OrdinalIgnoreCase)
            ? scriptName
            : $"{scriptName}.sql";

        return Path.Combine(
            AppContext.BaseDirectory,
            ScriptFolderName,
            QueryFolderName,
            DatabaseFolderName,
            ModuleFolderName,
            ScriptQueryFolderName,
            normalizedName);
    }
}

internal static class SetupWaitlistMySqlScriptStore
{
    private const string ScriptFolderName = "Database";
    private const string QueryFolderName = "StoredProcedures";
    private const string ProcedureFolderName = "sp_setup_save_setup";

    public static async Task<string> LoadAsync(string scriptName, CancellationToken cancellationToken = default)
    {
        var scriptPath = GetScriptPath(scriptName);
        if (!File.Exists(scriptPath))
        {
            return string.Empty;
        }

        await using var stream = File.OpenRead(scriptPath);
        using var reader = new StreamReader(stream, Encoding.UTF8, true);
        cancellationToken.ThrowIfCancellationRequested();
        return await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string GetScriptPath(string scriptName)
    {
        var normalizedName = scriptName.EndsWith(".sql", StringComparison.OrdinalIgnoreCase)
            ? scriptName
            : $"{scriptName}.sql";

        return Path.Combine(
            AppContext.BaseDirectory,
            ScriptFolderName,
            QueryFolderName,
            ProcedureFolderName,
            normalizedName);
    }
}

internal static class SetupReceivingStoredProcedureScriptStore
{
    private const string ScriptFolderName = "Database";
    private const string QueryFolderName = "MTMReceivingApp";
    private const string ProcedureFolderName = "StoredProcedures";

    public static async Task<string> LoadAsync(string scriptName, CancellationToken cancellationToken = default)
    {
        var scriptPath = GetScriptPath(scriptName);
        if (!File.Exists(scriptPath))
        {
            return string.Empty;
        }

        await using var stream = File.OpenRead(scriptPath);
        using var reader = new StreamReader(stream, Encoding.UTF8, true);
        cancellationToken.ThrowIfCancellationRequested();
        return await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string GetScriptPath(string scriptName)
    {
        var normalizedName = scriptName.EndsWith(".sql", StringComparison.OrdinalIgnoreCase)
            ? scriptName
            : $"{scriptName}.sql";

        var procedureFolder = Path.Combine(
            AppContext.BaseDirectory,
            ScriptFolderName,
            QueryFolderName,
            ProcedureFolderName);

        // 026 T005/T006 repacked the two receiving procedures into the folder convention the rest of the tree
        // uses, so a procedure's text now lives at <name>/create.sql. The loose <name>.sql path is still tried
        // second so a name that has not been repacked keeps resolving.
        var folderScriptPath = Path.Combine(
            procedureFolder,
            Path.GetFileNameWithoutExtension(normalizedName),
            "create.sql");

        return File.Exists(folderScriptPath) ? folderScriptPath : Path.Combine(procedureFolder, normalizedName);
    }
}
