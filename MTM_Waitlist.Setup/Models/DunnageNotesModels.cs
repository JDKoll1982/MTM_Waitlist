using CommunityToolkit.Mvvm.ComponentModel;

namespace MTM_Waitlist.Module_Setup.Models;

/// <summary>One decoded work-order or operation note, with the label the notes scan shows for where it came from.</summary>
public sealed record SetupWorkOrderNote(string SourceLabel, string Text);

/// <summary>One configured phrase a dunnage part is known by in work-order notes.</summary>
public sealed class SetupDunnageAlias
{
    public int Id { get; set; }

    public int DunnagePartId { get; set; }

    public string PartNumber { get; set; } = string.Empty;

    public string WaitlistName { get; set; } = string.Empty;

    public string DunnageTypeName { get; set; } = string.Empty;

    public string Alias { get; set; } = string.Empty;

    public string CreatedBy { get; set; } = string.Empty;

    public string CreatedDate { get; set; } = string.Empty;

    /// <summary>The part name a person reads for this alias, using the waitlist name when the part has one.</summary>
    public string PartDisplayName => !string.IsNullOrWhiteSpace(WaitlistName) ? WaitlistName : PartNumber;

    public string Summary => $"{PartDisplayName} — {Alias}";
}

/// <summary>One place in the notes a dunnage part was named: the phrase, the kind of name it was and the line it was on.</summary>
public sealed record SetupDunnageNoteMatch(string MatchedText, string MatchKind, string NoteSourceLabel, string NoteLine);

/// <summary>
/// One dunnage part the notes scan found, listed once however many lines name it, which the reader validates in the
/// results window before it is added. The View notes button opens the notes with the phrases that named this part
/// highlighted.
/// </summary>
public sealed partial class SetupDunnageNoteCandidate : ObservableObject
{
    public SetupDunnagePart Part { get; init; } = new();

    /// <summary>Every place in the notes that named this part (a configured alias, a part name, or a type name).</summary>
    public IReadOnlyList<SetupDunnageNoteMatch> Matches { get; init; } = Array.Empty<SetupDunnageNoteMatch>();

    [ObservableProperty]
    public partial bool IsSelected
    {
        get; set;
    }

    public string PartName => Part.WaitlistDisplayName;

    public string PartNumber => Part.PartNumber;

    public string DunnageTypeName => Part.DunnageTypeName;

    /// <summary>The distinct phrases that named this part, which the notes window highlights.</summary>
    public IReadOnlyList<string> HighlightPhrases => Matches
        .Select(match => match.MatchedText)
        .Where(text => !string.IsNullOrWhiteSpace(text))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();

    /// <summary>How many places in the notes name this part, for the View notes button's tooltip.</summary>
    public string NotesSummary => Matches.Count == 1
        ? "1 place in the notes names this part"
        : $"{Matches.Count} places in the notes name this part";
}

public enum SetupWorkOrderNotesScanStatus
{
    Matched,
    NoNotes,
    NoMatches,
    Failed,
}

public sealed class SetupWorkOrderNotesScanResult
{
    public SetupWorkOrderNotesScanStatus Status { get; init; }

    public IReadOnlyList<SetupDunnageNoteCandidate> Candidates { get; init; } = Array.Empty<SetupDunnageNoteCandidate>();

    /// <summary>The notes the scan read, so the View notes window can show them beside the candidates.</summary>
    public IReadOnlyList<SetupWorkOrderNote> Notes { get; init; } = Array.Empty<SetupWorkOrderNote>();

    public string Message { get; init; } = string.Empty;

    public bool HasCandidates => Candidates.Count > 0;
}
