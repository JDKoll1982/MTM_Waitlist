using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;

using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Setup.Models;

namespace MTM_Waitlist.Module_Setup.ViewModels;

/// <summary>One note as the viewer shows it: its text and the phrases the suggestion was derived from.</summary>
public sealed class SetupWorkOrderNoteBlock
{
    public string SourceLabel { get; init; } = string.Empty;

    public string Text { get; init; } = string.Empty;

    /// <summary>The phrases from the candidate's matches, which the view highlights inside <see cref="Text"/>.</summary>
    public IReadOnlyList<string> HighlightPhrases { get; init; } = Array.Empty<string>();
}

/// <summary>
/// Shows one dunnage candidate's notes: the work order notes in one card and the operation notes in a card below
/// it, with the text the suggestion was derived from highlighted.
/// </summary>
public partial class SetupWorkOrderNoteViewerDialogViewModel : ObservableRecipient
{
    public ObservableCollection<SetupWorkOrderNoteBlock> WorkOrderNotes { get; } = new();

    public ObservableCollection<SetupWorkOrderNoteBlock> OperationNotes { get; } = new();

    [ObservableProperty]
    public partial string PartName
    {
        get; set;
    } = string.Empty;

    [ObservableProperty]
    public partial string PartNumber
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

    public bool HasWorkOrderNotes => WorkOrderNotes.Count > 0;

    public bool HasNoWorkOrderNotes => !HasWorkOrderNotes;

    public bool HasOperationNotes => OperationNotes.Count > 0;

    public bool HasNoOperationNotes => !HasOperationNotes;

    public string TitleText => LocalizeOrDefault("Setup_NotesViewer.Title", "Work order notes");

    public string CloseText => LocalizeOrDefault("Setup_NotesViewer.Close", "Close");

    public string WorkOrderHeader => LocalizeOrDefault("Setup_NotesViewer.WorkOrderHeader", "Work order notes");

    public string OperationHeader => LocalizeOrDefault("Setup_NotesViewer.OperationHeader", "Operation notes");

    public string NoNoteText => LocalizeOrDefault("Setup_NotesViewer.None", "No note of this kind was found.");

    public string HighlightNoteText => LocalizeOrDefault(
        "Setup_NotesViewer.HighlightNote",
        "The highlighted text is where the dunnage suggestion was derived from.");

    public void Initialize(
        string normalizedWorkOrder,
        string sequenceNumber,
        SetupDunnageNoteCandidate candidate,
        IReadOnlyList<SetupWorkOrderNote> notes)
    {
        WorkOrderText = normalizedWorkOrder;
        SequenceText = sequenceNumber;
        PartName = candidate?.PartName ?? string.Empty;
        PartNumber = candidate?.PartNumber ?? string.Empty;

        var phrases = candidate?.HighlightPhrases ?? Array.Empty<string>();

        WorkOrderNotes.Clear();
        OperationNotes.Clear();

        foreach (var note in notes ?? Array.Empty<SetupWorkOrderNote>())
        {
            if (note is null || string.IsNullOrWhiteSpace(note.Text))
            {
                continue;
            }

            var label = string.IsNullOrWhiteSpace(note.SourceLabel) ? "Work order note" : note.SourceLabel.Trim();
            var block = new SetupWorkOrderNoteBlock
            {
                SourceLabel = label,
                Text = note.Text,
                HighlightPhrases = phrases,
            };

            if (label.StartsWith("Operation", StringComparison.OrdinalIgnoreCase))
            {
                OperationNotes.Add(block);
            }
            else
            {
                WorkOrderNotes.Add(block);
            }
        }

        OnPropertyChanged(nameof(HasWorkOrderNotes));
        OnPropertyChanged(nameof(HasNoWorkOrderNotes));
        OnPropertyChanged(nameof(HasOperationNotes));
        OnPropertyChanged(nameof(HasNoOperationNotes));
    }

    private static string LocalizeOrDefault(string key, string fallback)
    {
        var localized = key.GetLocalized();
        return string.IsNullOrWhiteSpace(localized) || string.Equals(localized, key, StringComparison.Ordinal)
            ? fallback
            : localized;
    }
}
