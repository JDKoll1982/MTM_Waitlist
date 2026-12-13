using System.Net.Sockets;
using MTM_Database_Deployment.Models;
using MySqlConnector;

namespace MTM_Database_Deployment.Services;

/// <summary>
/// Connection resolution (preferred server, then localhost) and all MySQL access used by the tool.
/// </summary>
public sealed class ServiceMySqlGateway
{
    private readonly Model_ConnectionSettings _settings;

    public ServiceMySqlGateway(Model_ConnectionSettings settings)
    {
        _settings = settings;
    }

    public string ActiveServer { get; private set; } = string.Empty;

    public int Port => _settings.Port;

    public bool UsingFallback { get; private set; }

    public string ResolutionMessage { get; private set; } = string.Empty;

    /// <summary>
    /// Probes the configured server, then the local fallback. Throws when neither answers.
    /// </summary>
    public async Task<string> ResolveServerAsync(CancellationToken cancellationToken)
    {
        var preferred = _settings.PreferredServer?.Trim() ?? string.Empty;
        var fallback = _settings.FallbackServer?.Trim() ?? string.Empty;

        if (await CanConnectAsync(preferred, cancellationToken).ConfigureAwait(false))
        {
            ActiveServer = preferred;
            UsingFallback = false;
            ResolutionMessage = $"Connected to {preferred}:{_settings.Port}.";
            return ResolutionMessage;
        }

        if (!string.Equals(preferred, fallback, StringComparison.OrdinalIgnoreCase)
            && await CanConnectAsync(fallback, cancellationToken).ConfigureAwait(false))
        {
            ActiveServer = fallback;
            UsingFallback = true;
            ResolutionMessage = $"{preferred}:{_settings.Port} is unavailable. Using local server {fallback}:{_settings.Port}.";
            return ResolutionMessage;
        }

        throw new InvalidOperationException(
            $"Neither {preferred}:{_settings.Port} nor the local fallback {fallback}:{_settings.Port} is reachable. Start MySQL Server and retry.");
    }

    private async Task<bool> CanConnectAsync(string host, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return false;
        }

        using var client = new TcpClient();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(2));

        try
        {
            await client.ConnectAsync(host, _settings.Port, timeout.Token).ConfigureAwait(false);
            return client.Connected;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public string BuildConnectionString(string? database)
    {
        var builder = new MySqlConnectionStringBuilder
        {
            Server = string.IsNullOrWhiteSpace(ActiveServer) ? _settings.PreferredServer : ActiveServer,
            Port = (uint)_settings.Port,
            UserID = _settings.User,
            Password = _settings.Password,
            CharacterSet = "utf8mb4",
            ConnectionTimeout = (uint)Math.Max(3, _settings.ConnectTimeoutSeconds),
            SslMode = MySqlSslMode.Preferred,
            AllowUserVariables = true,
            // MySQL 8's default authentication plugin needs this when no certificate is configured, which is how
            // every MTM host is set up. Without it the first sign-in fails on a server that is working perfectly.
            AllowPublicKeyRetrieval = true
        };

        if (!string.IsNullOrWhiteSpace(database))
        {
            builder.Database = database;
        }

        return builder.ConnectionString;
    }

    public async Task<MySqlConnection> OpenAsync(string? database, CancellationToken cancellationToken)
    {
        var connection = new MySqlConnection(BuildConnectionString(database));
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        return connection;
    }

    public async Task ExecuteAsync(string database, string sql, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(database, cancellationToken).ConfigureAwait(false);
        await using var command = new MySqlCommand(sql, connection) { CommandTimeout = 0 };
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task ExecuteWithoutDatabaseAsync(string sql, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(null, cancellationToken).ConfigureAwait(false);
        await using var command = new MySqlCommand(sql, connection) { CommandTimeout = 0 };
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Executes a batch of statements on a single connection so session settings (such as
    /// FOREIGN_KEY_CHECKS) stay in effect for the whole batch.
    /// </summary>
    public async Task ExecuteStatementsAsync(
        string database,
        IReadOnlyList<string> statements,
        bool continueOnError,
        Action<string>? onError,
        bool disableForeignKeyChecks,
        CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(database, cancellationToken).ConfigureAwait(false);

        if (disableForeignKeyChecks)
        {
            await using var toggleOff = new MySqlCommand("SET FOREIGN_KEY_CHECKS = 0;", connection) { CommandTimeout = 0 };
            await toggleOff.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        try
        {
            foreach (var statement in statements)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    await using var command = new MySqlCommand(statement, connection) { CommandTimeout = 0 };
                    await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (Exception exception) when (continueOnError)
                {
                    onError?.Invoke(exception.Message);
                }
            }
        }
        finally
        {
            if (disableForeignKeyChecks)
            {
                try
                {
                    await using var toggleOn = new MySqlCommand("SET FOREIGN_KEY_CHECKS = 1;", connection) { CommandTimeout = 0 };
                    await toggleOn.ExecuteNonQueryAsync(CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception)
                {
                    // The connection is closing anyway.
                }
            }
        }
    }

    public async Task<List<string[]>> QueryAsync(string database, string sql, CancellationToken cancellationToken)
    {
        var rows = new List<string[]>();
        await using var connection = await OpenAsync(database, cancellationToken).ConfigureAwait(false);
        await using var command = new MySqlCommand(sql, connection) { CommandTimeout = 0 };
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);

        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var values = new string[reader.FieldCount];
            for (var field = 0; field < reader.FieldCount; field++)
            {
                values[field] = reader.IsDBNull(field) ? string.Empty : Convert.ToString(reader.GetValue(field)) ?? string.Empty;
            }

            rows.Add(values);
        }

        return rows;
    }

    public async Task<Dictionary<string, Model_TableSnapshot>> ReadTableSnapshotsAsync(
        string database,
        CancellationToken cancellationToken)
    {
        var snapshots = new Dictionary<string, Model_TableSnapshot>(StringComparer.OrdinalIgnoreCase);

        var tableRows = await QueryAsync(
            "information_schema",
            $"SELECT TABLE_NAME FROM TABLES WHERE TABLE_SCHEMA = '{Escape(database)}' AND TABLE_TYPE = 'BASE TABLE' ORDER BY TABLE_NAME;",
            cancellationToken).ConfigureAwait(false);

        foreach (var tableRow in tableRows)
        {
            snapshots[tableRow[0]] = new Model_TableSnapshot { Name = tableRow[0] };
        }

        if (snapshots.Count == 0)
        {
            return snapshots;
        }

        var columnsByTable = await ReadColumnsByTableAsync(database, cancellationToken).ConfigureAwait(false);
        var (indexesByTable, indexUniqueByTable) = await ReadIndexesByTableAsync(database, cancellationToken)
            .ConfigureAwait(false);
        var foreignKeys = await ReadForeignKeysByTableAsync(database, cancellationToken).ConfigureAwait(false);

        return BuildSnapshots(snapshots, columnsByTable, indexesByTable, indexUniqueByTable, foreignKeys);
    }

    /// <summary>Reads every table's columns, grouped by table.</summary>
    private async Task<Dictionary<string, List<Model_ColumnDefinition>>> ReadColumnsByTableAsync(
        string database,
        CancellationToken cancellationToken)
    {
        var columnRows = await QueryAsync(
            "information_schema",
            "SELECT TABLE_NAME, COLUMN_NAME, COLUMN_TYPE, IS_NULLABLE, COLUMN_DEFAULT, EXTRA, COLUMN_COMMENT, " +
            "CHARACTER_SET_NAME, COLLATION_NAME, ORDINAL_POSITION FROM COLUMNS " +
            $"WHERE TABLE_SCHEMA = '{Escape(database)}' ORDER BY TABLE_NAME, ORDINAL_POSITION;",
            cancellationToken).ConfigureAwait(false);

        var columnsByTable = new Dictionary<string, List<Model_ColumnDefinition>>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in columnRows)
        {
            var table = row[0];
            if (!columnsByTable.TryGetValue(table, out var list))
            {
                list = new List<Model_ColumnDefinition>();
                columnsByTable[table] = list;
            }

            list.Add(new Model_ColumnDefinition
            {
                Name = row[1],
                DataType = row[2],
                IsNullable = string.Equals(row[3], "YES", StringComparison.OrdinalIgnoreCase),
                DefaultValue = string.IsNullOrEmpty(row[4]) ? null : row[4],
                Extra = row[5],
                Comment = row[6],
                CharacterSet = string.IsNullOrEmpty(row[7]) ? null : row[7],
                Collation = string.IsNullOrEmpty(row[8]) ? null : row[8],
                OrdinalPosition = int.TryParse(row[9], out var position) ? position : 0
            });
        }

        return columnsByTable;
    }

    /// <summary>Reads every table's indexes, grouped by table, with each index's uniqueness.</summary>
    private async Task<(
        Dictionary<string, Dictionary<string, List<string>>> IndexesByTable,
        Dictionary<string, Dictionary<string, bool>> IndexUniqueByTable)> ReadIndexesByTableAsync(
        string database,
        CancellationToken cancellationToken)
    {
        var indexRows = await QueryAsync(
            "information_schema",
            "SELECT TABLE_NAME, INDEX_NAME, NON_UNIQUE, COLUMN_NAME FROM STATISTICS " +
            $"WHERE TABLE_SCHEMA = '{Escape(database)}' ORDER BY TABLE_NAME, INDEX_NAME, SEQ_IN_INDEX;",
            cancellationToken).ConfigureAwait(false);

        var indexesByTable = new Dictionary<string, Dictionary<string, List<string>>>(StringComparer.OrdinalIgnoreCase);
        var indexUniqueByTable = new Dictionary<string, Dictionary<string, bool>>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in indexRows)
        {
            var table = row[0];
            var indexName = row[1];

            var indexMap = GetOrAdd(indexesByTable, table, () => new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase));
            var columnList = GetOrAdd(indexMap, indexName, () => new List<string>());
            if (!string.IsNullOrWhiteSpace(row[3]))
            {
                columnList.Add(row[3]);
            }

            var uniqueMap = GetOrAdd(indexUniqueByTable, table, () => new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase));
            uniqueMap[indexName] = string.Equals(row[2], "0", StringComparison.Ordinal);
        }

        return (indexesByTable, indexUniqueByTable);
    }

    /// <summary>Reads every table's foreign keys, grouped by table.</summary>
    private async Task<Dictionary<string, List<Model_ForeignKeyDefinition>>> ReadForeignKeysByTableAsync(
        string database,
        CancellationToken cancellationToken)
    {
        var keyRows = await QueryAsync(
            "information_schema",
            "SELECT k.TABLE_NAME, k.CONSTRAINT_NAME, k.COLUMN_NAME, k.REFERENCED_TABLE_NAME, k.REFERENCED_COLUMN_NAME, " +
            "r.UPDATE_RULE, r.DELETE_RULE FROM KEY_COLUMN_USAGE k JOIN REFERENTIAL_CONSTRAINTS r " +
            "ON r.CONSTRAINT_SCHEMA = k.CONSTRAINT_SCHEMA AND r.CONSTRAINT_NAME = k.CONSTRAINT_NAME " +
            $"WHERE k.TABLE_SCHEMA = '{Escape(database)}' AND k.REFERENCED_TABLE_NAME IS NOT NULL " +
            "ORDER BY k.TABLE_NAME, k.CONSTRAINT_NAME, k.ORDINAL_POSITION;",
            cancellationToken).ConfigureAwait(false);

        var foreignKeys = new Dictionary<string, List<Model_ForeignKeyDefinition>>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in keyRows)
        {
            var table = row[0];
            if (!foreignKeys.TryGetValue(table, out var list))
            {
                list = new List<Model_ForeignKeyDefinition>();
                foreignKeys[table] = list;
            }

            list.Add(new Model_ForeignKeyDefinition
            {
                Name = row[1],
                Columns = new[] { row[2] },
                ReferencedTable = row[3],
                ReferencedColumns = new[] { row[4] },
                UpdateRule = row[5],
                DeleteRule = row[6]
            });
        }

        return foreignKeys;
    }

    /// <summary>Joins the per-table rows into the snapshots the comparer reads.</summary>
    private static Dictionary<string, Model_TableSnapshot> BuildSnapshots(
        Dictionary<string, Model_TableSnapshot> snapshots,
        Dictionary<string, List<Model_ColumnDefinition>> columnsByTable,
        Dictionary<string, Dictionary<string, List<string>>> indexesByTable,
        Dictionary<string, Dictionary<string, bool>> indexUniqueByTable,
        Dictionary<string, List<Model_ForeignKeyDefinition>> foreignKeys)
    {
        var result = new Dictionary<string, Model_TableSnapshot>(StringComparer.OrdinalIgnoreCase);
        foreach (var (tableName, snapshot) in snapshots)
        {
            var columns = columnsByTable.TryGetValue(tableName, out var columnList)
                ? (IReadOnlyList<Model_ColumnDefinition>)columnList
                : Array.Empty<Model_ColumnDefinition>();

            var tableForeignKeys = foreignKeys.TryGetValue(tableName, out var foreignKeyList)
                ? (IReadOnlyList<Model_ForeignKeyDefinition>)MergeForeignKeyColumns(foreignKeyList)
                : Array.Empty<Model_ForeignKeyDefinition>();

            result[tableName] = new Model_TableSnapshot
            {
                Name = tableName,
                Columns = columns,
                Indexes = BuildIndexes(tableName, indexesByTable, indexUniqueByTable),
                ForeignKeys = tableForeignKeys
            };
        }

        return result;
    }

    /// <summary>Answers one table's indexes, leaving out the primary key the table scripts declare themselves.</summary>
    private static List<Model_IndexDefinition> BuildIndexes(
        string tableName,
        Dictionary<string, Dictionary<string, List<string>>> indexesByTable,
        Dictionary<string, Dictionary<string, bool>> indexUniqueByTable)
    {
        var indexes = new List<Model_IndexDefinition>();
        if (!indexesByTable.TryGetValue(tableName, out var indexMap))
        {
            return indexes;
        }

        foreach (var (indexName, indexColumns) in indexMap)
        {
            if (string.Equals(indexName, "PRIMARY", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            indexes.Add(new Model_IndexDefinition
            {
                Name = indexName,
                IsUnique = indexUniqueByTable.TryGetValue(tableName, out var uniqueMap)
                    && uniqueMap.TryGetValue(indexName, out var unique)
                    && unique,
                Columns = indexColumns
            });
        }

        return indexes;
    }

    private static TValue GetOrAdd<TKey, TValue>(Dictionary<TKey, TValue> map, TKey key, Func<TValue> create)
        where TKey : notnull
    {
        if (!map.TryGetValue(key, out var value))
        {
            value = create();
            map[key] = value;
        }

        return value;
    }
    /// <summary>
    /// Every view, procedure, function and trigger in one schema, keyed <c>Kind:name</c> and valued with the text
    /// MySQL itself stored for it.
    /// </summary>
    /// <remarks>
    /// Comparing a script with the object it built needs no client-side formatting guesswork: the expected schema is
    /// built by running the same scripts on the same server, so when the store already carries that object the two
    /// stored texts are identical. Each definition is read with the schema's own name removed, because a view or a
    /// body that names its database would otherwise differ between the scratch schema and the real one for no reason.
    /// </remarks>
    public async Task<Dictionary<string, string>> ReadObjectDefinitionsAsync(
        string database,
        CancellationToken cancellationToken)
    {
        var definitions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var parameterRows = await QueryAsync(
            "information_schema",
            "SELECT SPECIFIC_NAME, COALESCE(PARAMETER_MODE, ''), COALESCE(PARAMETER_NAME, ''), DTD_IDENTIFIER " +
            $"FROM PARAMETERS WHERE SPECIFIC_SCHEMA = '{Escape(database)}' " +
            "ORDER BY SPECIFIC_NAME, ORDINAL_POSITION;",
            cancellationToken).ConfigureAwait(false);

        var parameters = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in parameterRows)
        {
            if (!parameters.TryGetValue(row[0], out var list))
            {
                list = [];
                parameters[row[0]] = list;
            }

            list.Add($"{row[1]} {row[2]} {row[3]}".Trim());
        }

        var routineRows = await QueryAsync(
            "information_schema",
            "SELECT ROUTINE_TYPE, ROUTINE_NAME, COALESCE(ROUTINE_DEFINITION, '') FROM ROUTINES " +
            $"WHERE ROUTINE_SCHEMA = '{Escape(database)}';",
            cancellationToken).ConfigureAwait(false);

        foreach (var row in routineRows)
        {
            var kind = string.Equals(row[0], "FUNCTION", StringComparison.OrdinalIgnoreCase) ? "Function" : "Procedure";
            var arguments = parameters.TryGetValue(row[1], out var list) ? string.Join(", ", list) : string.Empty;
            definitions[$"{kind}:{row[1]}"] = Unqualify(row[2], database) + "(" + arguments + ")";
        }

        var viewRows = await QueryAsync(
            "information_schema",
            "SELECT TABLE_NAME, COALESCE(VIEW_DEFINITION, '') FROM VIEWS " +
            $"WHERE TABLE_SCHEMA = '{Escape(database)}';",
            cancellationToken).ConfigureAwait(false);

        foreach (var row in viewRows)
        {
            definitions[$"View:{row[0]}"] = Unqualify(row[1], database);
        }

        var triggerRows = await QueryAsync(
            "information_schema",
            "SELECT TRIGGER_NAME, ACTION_TIMING, EVENT_MANIPULATION, EVENT_OBJECT_TABLE, " +
            "COALESCE(ACTION_STATEMENT, '') FROM TRIGGERS " +
            $"WHERE TRIGGER_SCHEMA = '{Escape(database)}';",
            cancellationToken).ConfigureAwait(false);

        foreach (var row in triggerRows)
        {
            definitions[$"Trigger:{row[0]}"] = $"{row[1]}|{row[2]}|{row[3]}|{Unqualify(row[4], database)}";
        }

        return definitions;
    }

    private static string Unqualify(string text, string database) =>
        text.Replace("`" + database + "`.", string.Empty, StringComparison.Ordinal);

    private static List<Model_ForeignKeyDefinition> MergeForeignKeyColumns(List<Model_ForeignKeyDefinition> source)
    {
        return source
            .GroupBy(foreignKey => foreignKey.Name, StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var first = group.First();
                return new Model_ForeignKeyDefinition
                {
                    Name = first.Name,
                    Columns = group.Select(item => item.Columns[0]).ToArray(),
                    ReferencedTable = first.ReferencedTable,
                    ReferencedColumns = group.Select(item => item.ReferencedColumns[0]).ToArray(),
                    UpdateRule = first.UpdateRule,
                    DeleteRule = first.DeleteRule
                };
            })
            .ToList();
    }

    private static string Escape(string value) => value.Replace("'", "''", StringComparison.Ordinal);
}
