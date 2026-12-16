using System.Collections.ObjectModel;
using System.ComponentModel;

using CommunityToolkit.Mvvm.ComponentModel;

using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Setup.Contracts.Services;
using MTM_Waitlist.Module_Setup.Models;

namespace MTM_Waitlist.Module_Setup.ViewModels;

/// <summary>
/// Shows the dunnage parts the work-order notes scan found as possible matches. The reader validates the
/// candidates by checking the lines that are real matches; the window returns those parts to the caller.
/// </summary>
public partial class SetupWorkOrderNotesDialogViewModel : ObservableRecipient
{
    private readonly ISetupDunnageNotesService _notesService;
    private bool _isClosed;

    [ObservableProperty]
    public partial ObservableCollection<SetupDunnageNoteCandidate> Candidates
    {
        get; set;
    } = new();

    [ObservableProperty]
    public partial bool IsBusy
    {
        get; set;
    }

    [ObservableProperty]
    public partial string Message
    {
        get; set;
    } = string.Empty;

    [ObservableProperty]
    public partial string WorkOrderText
    {
        get; set;
    } = string.Empty;

    [ObservableProperty]
    public partial string SequenceText
    {
        get; set;
    } = string.Empty;

    /// <summary>The notes the scan read, so a candidate's View notes button can show them with its phrases highlighted.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<SetupWorkOrderNote> Notes
    {
        get; set;
    } = Array.Empty<SetupWorkOrderNote>();

    public bool HasSelection => !IsBusy && Candidates.Any(candidate => candidate.IsSelected);

    public bool HasCandidates => Candidates.Count > 0;

    /// <summary>The candidates the reader checked, or <c>null</c> when the window was dismissed.</summary>
    public IReadOnlyList<SetupDunnagePart>? AcceptedParts { get; private set; }

    public string TitleText => LocalizeOrDefault("Setup_NotesScan.Title", "Work Order Notes");
    public string AcceptText => LocalizeOrDefault("Setup_NotesScan.Accept", "Add Selected");
    public string CancelText => LocalizeOrDefault("Setup_NotesScan.Cancel", "Cancel");

    public SetupWorkOrderNotesDialogViewModel(ISetupDunnageNotesService notesService)
    {
        _notesService = notesService ?? throw new ArgumentNullException(nameof(notesService));
    }

    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(HasSelection));

    public async Task InitializeAsync(
        string normalizedWorkOrder,
        string sequenceNumber,
        CancellationToken cancellationToken = default)
    {
        WorkOrderText = normalizedWorkOrder;
        SequenceText = sequenceNumber;
        IsBusy = true;
        Message = LocalizeOrDefault("Setup_NotesScan.Scanning", "Checking the work order notes...");

        try
        {
            var result = await _notesService
                .ScanAsync(normalizedWorkOrder, sequenceNumber, cancellationToken)
                .ConfigureAwait(true);

            if (_isClosed)
            {
                return;
            }

            ReplaceCandidates(result.Candidates);
            Notes = result.Notes;
            Message = result.Message;

            if (!result.HasCandidates)
            {
                Message = result.Status == SetupWorkOrderNotesScanStatus.NoNotes
                    ? LocalizeOrDefault("Setup_NotesScan.NoNotes", "No notes were found on this operation or the work order.")
                    : result.Message;
            }
        }
        catch (OperationCanceledException)
        {
            // The window closed while the scan was in flight; there is nobody to tell.
        }
        catch (Exception ex)
        {
            AppLog.Error("SetupNotesScan", ex, "The work order notes scan failed.");
            if (!_isClosed)
            {
                ReplaceCandidates(Array.Empty<SetupDunnageNoteCandidate>());
                Message = LocalizeOrDefault(
                    "Setup_NotesScan.Failed",
                    "The work order notes could not be read right now. Try again.");
            }
        }
        finally
        {
            if (!_isClosed)
            {
                IsBusy = false;
                OnPropertyChanged(nameof(HasCandidates));
                OnPropertyChanged(nameof(HasSelection));
            }
        }
    }

    /// <summary>Records the checked candidates as the answer when the host accepts the window.</summary>
    public void Complete(bool accepted)
    {
        if (!accepted)
        {
            AcceptedParts = null;
            return;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var parts = new List<SetupDunnagePart>();
        foreach (var candidate in Candidates.Where(candidate => candidate.IsSelected))
        {
            if (seen.Add(candidate.Part.Id))
            {
                parts.Add(candidate.Part);
            }
        }

        AcceptedParts = parts;
    }

    /// <summary>Tells the view model its window is gone, so an in-flight scan stops touching it.</summary>
    public void MarkClosed() => _isClosed = true;

    private void ReplaceCandidates(IReadOnlyList<SetupDunnageNoteCandidate> candidates)
    {
        foreach (var existing in Candidates)
        {
            existing.PropertyChanged -= OnCandidatePropertyChanged;
        }

        Candidates = new ObservableCollection<SetupDunnageNoteCandidate>(candidates);
        foreach (var candidate in Candidates)
        {
            candidate.PropertyChanged += OnCandidatePropertyChanged;
        }

        OnPropertyChanged(nameof(HasCandidates));
        OnPropertyChanged(nameof(HasSelection));
    }

    private void OnCandidatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SetupDunnageNoteCandidate.IsSelected))
        {
            OnPropertyChanged(nameof(HasSelection));
        }
    }

    private static string LocalizeOrDefault(string key, string fallback)
    {
        var localized = key.GetLocalized();
        return string.IsNullOrWhiteSpace(localized) || string.Equals(localized, key, StringComparison.Ordinal)
            ? fallback
            : localized;
    }
}
