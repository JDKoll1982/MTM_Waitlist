using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Core.Services;
using MTM_Waitlist.Module_Shared.Dialogs;
using MTM_Waitlist.Module_Waitlist.Views;
using MTM_Waitlist.Mock.Contracts;
using MTM_Waitlist.Mock.Models;

namespace MTM_Waitlist.Services;

/// <summary>
/// App-side AIGA label decision, prompt and print flow. Lives in the composition root because it needs the live
/// main window, the Visual read fallbacks, the signed-in person and the print document.
/// </summary>
public sealed class AigaLabelService : IAigaLabelService
{
    private readonly IVisualReadFallback<VisualPartSequencesRequest, VisualPartSequencesRow> _partSequences;
    private readonly IVisualReadFallback<VisualPartMatchesRequest, VisualPartMatchesRow> _partMatches;
    private readonly IPersonIdentity _personIdentity;
    private readonly AigaLabelPrintService _printService;

    public AigaLabelService(
        IVisualReadFallback<VisualPartSequencesRequest, VisualPartSequencesRow> partSequences,
        IVisualReadFallback<VisualPartMatchesRequest, VisualPartMatchesRow> partMatches,
        IPersonIdentity personIdentity,
        AigaLabelPrintService printService)
    {
        _partSequences = partSequences;
        _partMatches = partMatches;
        _personIdentity = personIdentity;
        _printService = printService;
    }

    /// <inheritdoc />
    public async Task<AigaLabelResolution> ResolveAsync(
        AigaLabelContext context,
        CancellationToken cancellationToken = default)
    {
        context ??= new AigaLabelContext(string.Empty);
        var partNumber = Normalize(context.PartNumber);
        if (partNumber.Length == 0)
        {
            return AigaLabelResolver.Resolve(context, Array.Empty<AigaLabelSequenceCandidate>());
        }

        IReadOnlyList<VisualPartSequencesRow> rows;
        try
        {
            rows = await _partSequences.ReadAsync(
                new VisualPartSequencesRequest(partNumber),
                cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            AppLog.Warn(
                "AigaLabel",
                $"The sequences for part '{partNumber}' could not be read: {exception.GetType().Name}: {exception.Message}");
            return new AigaLabelResolution
            {
                IsAvailable = false,
                UnavailableReason = AigaLabelUnavailableReason.ReadFailed,
                PartNumber = partNumber,
            };
        }

        var candidates = (rows ?? Array.Empty<VisualPartSequencesRow>())
            .Where(row => row is not null)
            .Select(row => new AigaLabelSequenceCandidate
            {
                Sequence = row.Sequence,
                OperationStatus = row.OperationStatus,
                IsLastOperation = row.IsLastOperation != 0,
                NextSequence = row.NextSequence,
                NextResource = row.NextResource,
                NextResourceId = row.NextResourceId,
                WorkOrderType = row.WorkOrderType,
                WorkOrderBaseId = row.WorkOrderBaseId,
                WorkOrderLotId = row.WorkOrderLotId,
                WorkOrderSplitId = row.WorkOrderSplitId,
                WorkOrderSubId = row.WorkOrderSubId,
                CancelledOnly = row.CancelledOnly,
            })
            .ToList();

        var resolution = AigaLabelResolver.Resolve(
            context,
            candidates,
            signedInEmployeeNumber: _personIdentity.EmployeeNumber);
        if (!resolution.IsAvailable || !string.IsNullOrWhiteSpace(resolution.PartDescription))
        {
            return resolution;
        }

        var description = await ReadDescriptionAsync(partNumber, cancellationToken).ConfigureAwait(false);
        return string.IsNullOrWhiteSpace(description)
            ? resolution
            : resolution with { PartDescription = description };
    }

    /// <inheritdoc />
    public async Task<bool> ShowPrintPromptAsync(
        AigaLabelResolution resolution,
        CancellationToken cancellationToken = default)
    {
        if (resolution is null || !resolution.IsAvailable)
        {
            return false;
        }

        if (App.MainWindow is not { } owner)
        {
            return false;
        }

        var content = new AigaLabelPrintDialog();
        bool accepted;
        try
        {
            accepted = await content.ShowWindowedAsync(owner, resolution);
        }
        catch (Exception exception)
        {
            AppLog.Warn(
                "AigaLabel",
                $"The label prompt could not be shown: {exception.GetType().Name}: {exception.Message}");
            return false;
        }

        if (!accepted)
        {
            return false;
        }

        var employeeId = content.EmployeeId;
        var printed = await _printService.PrintAsync(
            owner,
            resolution,
            content.ParsedLoadQty.ToString(System.Globalization.CultureInfo.InvariantCulture),
            employeeId);
        if (!printed)
        {
            await MessageDialogHost.AskAsync(owner, new MessageDialogRequest
            {
                Kind = MessageKind.Acknowledge,
                Title = LocalizeOrDefault("AigaLabel_PrintFailed_Title", "Print Label"),
                Message = LocalizeOrDefault(
                    "AigaLabel_PrintFailed_Message",
                    "The label could not be printed. Check the printer and try again."),
                CancelLabel = LocalizeOrDefault("AigaLabel_Prompt_Close", "Close"),
            });
        }

        return printed;
    }

    private async Task<string> ReadDescriptionAsync(string partNumber, CancellationToken cancellationToken)
    {
        try
        {
            var matches = await _partMatches.ReadAsync(
                new VisualPartMatchesRequest(partNumber),
                cancellationToken).ConfigureAwait(false);
            var exact = matches?.FirstOrDefault(row =>
                row is not null && string.Equals(Normalize(row.PartNumber), partNumber, StringComparison.OrdinalIgnoreCase));
            return Normalize((exact ?? matches?.FirstOrDefault())?.Description);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            AppLog.Warn(
                "AigaLabel",
                $"The description for part '{partNumber}' could not be read: {exception.GetType().Name}: {exception.Message}");
            return string.Empty;
        }
    }

    private static string Normalize(string? value) => (value ?? string.Empty).Trim();

    private static string LocalizeOrDefault(string key, string fallback)
    {
        var localized = key.GetLocalized();
        return string.Equals(localized, key, StringComparison.Ordinal) ? fallback : localized;
    }
}
