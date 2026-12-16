using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Setup.Contracts.Services;
using MTM_Waitlist.Module_Setup.Models;
using MTM_Waitlist.Mock.Contracts;
using MTM_Waitlist.Mock.Models;

namespace MTM_Waitlist.Module_Setup.Services;

/// <summary>
/// Reads the work-order and selected-operation notes through read shape 13, then matches them against the
/// receiving dunnage catalogue and its configured aliases.
/// </summary>
public sealed class DunnageNotesService : ISetupDunnageNotesService
{
    private const string LogCategory = "SetupDunnageNotes";

    private readonly IVisualReadFallback<VisualWorkOrderNotesRequest, VisualWorkOrderNotesRow> _notesFallback;
    private readonly IDunnageWorkflowService _dunnageWorkflowService;
    private readonly IDunnageAliasService _aliasService;

    public DunnageNotesService(
        IVisualReadFallback<VisualWorkOrderNotesRequest, VisualWorkOrderNotesRow> notesFallback,
        IDunnageWorkflowService dunnageWorkflowService,
        IDunnageAliasService aliasService)
    {
        _notesFallback = notesFallback ?? throw new ArgumentNullException(nameof(notesFallback));
        _dunnageWorkflowService = dunnageWorkflowService ?? throw new ArgumentNullException(nameof(dunnageWorkflowService));
        _aliasService = aliasService ?? throw new ArgumentNullException(nameof(aliasService));
    }

    public async Task<SetupWorkOrderNotesScanResult> ScanAsync(
        string normalizedWorkOrder,
        string sequenceNumber,
        CancellationToken cancellationToken = default)
    {
        var workOrder = normalizedWorkOrder?.Trim() ?? string.Empty;
        var sequence = sequenceNumber?.Trim() ?? string.Empty;
        if (workOrder.Length == 0)
        {
            return Failed("Open a work order before checking its notes.");
        }

        IReadOnlyList<VisualWorkOrderNotesRow> rows;
        try
        {
            rows = await _notesFallback
                .ReadAsync(new VisualWorkOrderNotesRequest(workOrder, sequence), cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLog.Error(LogCategory, ex, $"Reading notes for '{workOrder}' operation '{sequence}' failed.");
            return Failed("The work order notes could not be read right now. Try again.");
        }

        var notes = rows
            .Where(row => row is not null && !string.IsNullOrWhiteSpace(row.NoteText))
            .Select(row => new SetupWorkOrderNote(SourceLabel(row.NoteSource, sequence), row.NoteText))
            .ToArray();

        if (notes.Length == 0)
        {
            return new SetupWorkOrderNotesScanResult
            {
                Status = SetupWorkOrderNotesScanStatus.NoNotes,
                Message = "No notes were found on this operation or the work order.",
            };
        }

        IReadOnlyList<SetupDunnagePart> parts;
        try
        {
            parts = await _dunnageWorkflowService.GetAllDunnagePartsAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            AppLog.Error(LogCategory, ex, "Reading the dunnage catalogue for the notes scan failed.");
            return Failed("The dunnage parts could not be read right now. Try again.");
        }

        IReadOnlyList<SetupDunnageAlias> aliases;
        try
        {
            aliases = await _aliasService.GetAliasesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // The part's own names can still answer the scan; aliases are an addition, not a prerequisite.
            AppLog.Warn(LogCategory, $"Reading dunnage aliases failed; scanning with part names only: {ex.Message}");
            aliases = Array.Empty<SetupDunnageAlias>();
        }

        var candidates = DunnageNotesMatcher.Match(parts, aliases, notes);
        if (candidates.Count == 0)
        {
            return new SetupWorkOrderNotesScanResult
            {
                Status = SetupWorkOrderNotesScanStatus.NoMatches,
                Message = "No dunnage parts matched the notes. Add an alias in Settings → Operations if a part is described differently in the notes.",
            };
        }

        return new SetupWorkOrderNotesScanResult
        {
            Status = SetupWorkOrderNotesScanStatus.Matched,
            Candidates = candidates,
            Notes = notes,
            Message = $"Found {candidates.Count} possible dunnage part match(es). Select the parts that match, then add them; View notes shows where each one came from.",
        };
    }

    private static string SourceLabel(string noteSource, string sequence) =>
        string.Equals(noteSource, "Operation", StringComparison.OrdinalIgnoreCase)
            ? $"Operation {sequence} note"
            : "Work order note";

    private static SetupWorkOrderNotesScanResult Failed(string message) => new()
    {
        Status = SetupWorkOrderNotesScanStatus.Failed,
        Message = message,
    };
}
