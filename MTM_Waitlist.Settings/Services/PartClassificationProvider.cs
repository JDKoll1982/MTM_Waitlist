using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Module_Settings.Models;

namespace MTM_Waitlist.Module_Settings.Services;

/// <summary>
/// Hands out the plant's part-classification codes: what kind of part each code names, and the words a person reads
/// for it.
/// </summary>
/// <remarks>
/// One read per session and no read per keystroke: a part step, a card and a job snapshot all classify the same part
/// number the same way because they all ask this one answer. A store that cannot be asked leaves
/// <see cref="Current"/> on the mapping the application ships with rather than failing a screen.
/// </remarks>
public interface IPartClassificationProvider
{
    /// <summary>The mapping in force: the store's rows once they have been read, the shipped rows before then.</summary>
    PartClassificationMap Current { get; }

    /// <summary>
    /// Reads the store's rows and makes them current. A failed read leaves the previous answer in place and is
    /// recorded rather than raised, because a classification is not worth taking a screen down for.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the read.</param>
    /// <returns>The mapping in force after the attempt.</returns>
    Task<PartClassificationMap> RefreshAsync(CancellationToken cancellationToken = default);
}

/// <inheritdoc cref="IPartClassificationProvider" />
public sealed class PartClassificationProvider : IPartClassificationProvider
{
    private const string ClassificationsProcedure = "sp_waitlist_part_classifications_get";
    private const string LogCategory = "PartClassification";

    private readonly IMySqlHelperServer _mySqlHelperServer;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile PartClassificationMap _current = PartClassificationMap.BuiltIn;

    /// <summary>Creates the provider.</summary>
    /// <param name="mySqlHelperServer">Runs the stored-procedure read.</param>
    public PartClassificationProvider(IMySqlHelperServer mySqlHelperServer)
    {
        ArgumentNullException.ThrowIfNull(mySqlHelperServer);

        _mySqlHelperServer = mySqlHelperServer;
    }

    /// <inheritdoc />
    public PartClassificationMap Current => _current;

    /// <inheritdoc />
    public async Task<PartClassificationMap> RefreshAsync(CancellationToken cancellationToken = default)
    {
        // One read at a time: two callers arriving together ask the store once, which is what keeps this off the
        // part step's critical path when several screens open at once.
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            var rows = await _mySqlHelperServer
                .ExecuteStoredProcedureQueryAsync(
                    ClassificationsProcedure,
                    new Dictionary<string, object?>(),
                    MySqlDatabaseTarget.MtmWaitlist,
                    cancellationToken)
                .ConfigureAwait(false);

            var classifications = rows?
                .Select(MapRow)
                .OfType<PartClassification>()
                .ToArray() ?? [];

            if (classifications.Length == 0)
            {
                AppLog.Info(
                    LogCategory,
                    "The part-classification read answered nothing, so the mapping the application ships with stays in force.");
                return _current;
            }

            _current = new PartClassificationMap(classifications);
            return _current;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLog.Error(
                LogCategory,
                ex,
                "The part-classification read failed, so the mapping the application ships with stays in force.");
            return _current;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Reads one row of the procedure's answer, or null when the row names no usable code.</summary>
    private static PartClassification? MapRow(Dictionary<string, object?> row)
    {
        var kind = ReadText(row, "code_kind") switch
        {
            "Product" => (PartCodeKind?)PartCodeKind.Product,
            "Commodity" => PartCodeKind.Commodity,
            _ => null,
        };

        var displayName = ReadText(row, "display_name");

        if (kind is not { } codeKind || displayName.Length == 0)
        {
            return null;
        }

        return new PartClassification(
            codeKind,
            ReadText(row, "code"),
            displayName,
            ParsePartType(ReadText(row, "part_type")));
    }

    /// <summary>The kind a stored name spells, or Unknown for a name this build does not know.</summary>
    private static RequestPartType ParsePartType(string value) =>
        Enum.TryParse<RequestPartType>(value, ignoreCase: true, out var partType)
            ? partType
            : RequestPartType.Unknown;

    /// <summary>One column of the answer as trimmed text, with a null column reading empty.</summary>
    private static string ReadText(IReadOnlyDictionary<string, object?> row, string column) =>
        row.TryGetValue(column, out var value) && value is not null && value is not DBNull
            ? Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)?.Trim() ?? string.Empty
            : string.Empty;
}
