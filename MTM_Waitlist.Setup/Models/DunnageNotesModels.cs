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

/// <summary>
/// One possible match the notes scan found, which the reader validates in the results window before it is added.
/// </summary>
public sealed partial class SetupDunnageNoteCandidate : ObservableObject
{
    public SetupDunnagePart Part { get; init; } = new();

    /// <summary>The phrase that matched (a configured alias, a part name, or a type name).</summary>
    public string MatchedText { get; init; } = string.Empty;

    /// <summary>Where the phrase came from: <c>Alias</c>, <c>Part number</c>, <c>Waitlist name</c> or <c>Dunnage type</c>.</summary>
    public string MatchKind { get; init; } = string.Empty;

    /// <summary>The note the phrase matched, for example <c>Operation 20 note</c> or <c>Work order note</c>.</summary>
    public string NoteSourceLabel { get; init; } = string.Empty;

    /// <summary>The single line of the note that contains the phrase.</summary>
    public string NoteLine { get; init; } = string.Empty;

    [ObservableProperty]
    public partial bool IsSelected
    {
        get; set;
    }

    public string PartName => Part.WaitlistDisplayName;

    public string PartNumber => Part.PartNumber;

    public string DunnageTypeName => Part.DunnageTypeName;

    public string MatchLabel => $"{MatchKind}: {MatchedText}";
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

    public string Message { get; init; } = string.Empty;

    public bool HasCandidates => Candidates.Count > 0;
}
