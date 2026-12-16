namespace MTM_Waitlist.Module_Setup.Models;

/// <summary>Which subordinate-part field a scrap name was read from.</summary>
public enum SetupScrapNameSource
{
    /// <summary>PART.USER_8, the scrap type field the plant sets on the base material (for example "Scrap = Skeleton").</summary>
    User8,

    /// <summary>PART.USER_10, the material description (for example "Aluminum 5052-H32").</summary>
    User10,
}

/// <summary>
/// One subordinate-part text that names a scrap type, as the work order scrap check found it. The reader picks one of
/// these in the results window to set the Scrap Type for the job.
/// </summary>
public sealed class SetupScrapNameMatch
{
    /// <summary>The scrap type the text names, spelled the way the picker lists it.</summary>
    public string ScrapType { get; init; } = string.Empty;

    public string PartNumber { get; init; } = string.Empty;

    public string PartDescription { get; init; } = string.Empty;

    public string Category { get; init; } = string.Empty;

    /// <summary>The operation sequence the part was read for.</summary>
    public string SequenceNumber { get; init; } = string.Empty;

    public SetupScrapNameSource Source { get; init; }

    /// <summary>The field's own text, exactly as VISUAL carries it.</summary>
    public string SourceText { get; init; } = string.Empty;

    /// <summary>The phrase inside <see cref="SourceText"/> that named the scrap type.</summary>
    public string MatchedText { get; init; } = string.Empty;

    public string SourceLabel => Source == SetupScrapNameSource.User8
        ? "Scrap type (USER 8)"
        : "Description (USER 10)";

    /// <summary>The one line the results window shows so the reader sees why this scrap type was named.</summary>
    public string Basis => $"{SourceLabel}: {SourceText}";

    public string AutomationName => $"{ScrapType} from {PartNumber}";
}

public enum SetupScrapCheckStatus
{
    Matched,
    NoSubordinateParts,
    NoMatches,
    Failed,
}

/// <summary>The outcome of checking the whole work order's subordinate parts for a scrap name.</summary>
public sealed class SetupScrapCheckResult
{
    public SetupScrapCheckStatus Status { get; init; }

    public IReadOnlyList<SetupScrapNameMatch> Matches { get; init; } = Array.Empty<SetupScrapNameMatch>();

    public string Message { get; init; } = string.Empty;

    public bool HasMatches => Matches.Count > 0;
}
