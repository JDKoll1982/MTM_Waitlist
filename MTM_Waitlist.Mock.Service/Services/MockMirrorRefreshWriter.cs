using MySqlConnector;
using MTM_Waitlist.Mock.Models;
using MTM_Waitlist.Mock.Service.Contracts;

namespace MTM_Waitlist.Mock.Service.Services;

/// <summary>
/// Replaces a shape's live mirror by calling its refresh procedure.
/// </summary>
/// <remarks>
/// The procedure owns the atomic swap (research.md R1, data-model.md §3.6), so a reader addressing
/// the live table name always sees either the complete previous snapshot or the complete new one —
/// never a partial set and never an empty table (FR-006, SC-005).
/// </remarks>
public sealed class MockMirrorRefreshWriter : IMockMirrorRefreshWriter
{
    private readonly string _mockConnectionString;

    /// <summary>
    /// Creates a writer over the <c>mtm_mock</c> cache database.
    /// </summary>
    /// <param name="mockConnectionString">
    /// Connection string whose default database is <c>mtm_mock</c>; the procedures resolve their own
    /// schema through <c>DATABASE()</c>.
    /// </param>
    public MockMirrorRefreshWriter(string mockConnectionString)
    {
        // Deliberately permissive, for the same reason as the metadata reader: a missing connection is
        // reported when a refresh runs, not thrown while the service is starting (FR-012).
        _mockConnectionString = mockConnectionString ?? string.Empty;
    }

    /// <inheritdoc />
    public async Task<int> RefreshAsync(
        VisualReadShape shape,
        string jsonPayload,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(shape);
        ArgumentNullException.ThrowIfNull(jsonPayload);

        if (string.IsNullOrWhiteSpace(_mockConnectionString))
        {
            throw new InvalidOperationException(MySqlConnectionStringResolver.NotConfiguredMessage);
        }

        await using var connection = new MySqlConnection(_mockConnectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

        // The procedure name comes from the catalog (derived from the shape key); it is a procedure
        // invocation, never inline statement text.
        await using var command = new MySqlCommand(shape.RefreshProcedureName, connection)
        {
            CommandType = System.Data.CommandType.StoredProcedure
        };
        command.Parameters.Add("@p_rows", MySqlDbType.JSON).Value = jsonPayload;

        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

        return CountPayloadRows(jsonPayload);
    }

    /// <summary>
    /// Counts the payload's top-level elements so the caller can record how many rows the new
    /// snapshot holds. The procedure independently validates the same count before swapping.
    /// </summary>
    internal static int CountPayloadRows(string jsonPayload)
    {
        var trimmed = jsonPayload.AsSpan().Trim();

        if (trimmed.Length < 2 || trimmed[0] != '[')
        {
            return 0;
        }

        return CountTopLevelElements(trimmed[1..^1]);
    }

    /// <summary>
    /// Counts the elements at the array body's own depth, ignoring the brackets inside string literals.
    /// </summary>
    /// <param name="body">The payload without its outer brackets.</param>
    private static int CountTopLevelElements(ReadOnlySpan<char> body)
    {
        var count = 0;
        var depth = 0;
        var inString = false;
        var escaped = false;

        foreach (var character in body)
        {
            if (inString)
            {
                inString = IsStillInsideString(character, ref escaped);
                continue;
            }

            if (character == '"')
            {
                inString = true;
                continue;
            }

            if (IsContainerOpener(character) && depth == 0)
            {
                count++;
            }

            depth += DepthStep(character);
        }

        return count;
    }

    /// <summary>
    /// Applies one character of a string literal to the scan, reporting whether the literal is still open.
    /// </summary>
    private static bool IsStillInsideString(char character, ref bool escaped)
    {
        if (escaped)
        {
            escaped = false;
            return true;
        }

        if (character == '\\')
        {
            escaped = true;
            return true;
        }

        return character != '"';
    }

    /// <summary>Whether the character opens an object or an array.</summary>
    private static bool IsContainerOpener(char character) => character is '{' or '[';

    /// <summary>Whether the character opens or closes a container.</summary>
    private static int DepthStep(char character) => character switch
    {
        '{' or '[' => 1,
        '}' or ']' => -1,
        _ => 0,
    };
}
