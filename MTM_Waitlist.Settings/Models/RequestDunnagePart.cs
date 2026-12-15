namespace MTM_Waitlist.Module_Settings.Models;

/// <summary>
/// One dunnage part the requesting job has assigned, as the New Request wizard reads it.
/// <para>
/// The wizard cannot see <c>Module_Setup</c>'s own part type, so the composition root maps the active-job
/// snapshot onto this value — the same arrangement that carries the job's component part numbers
/// (<see cref="RequestJobPartAvailability.ComponentPartNumbers"/>). It is a pure value: no connection, no read
/// of its own.
/// </para>
/// </summary>
public sealed class RequestDunnagePart
{
    private readonly string _waitlistName = string.Empty;

    /// <summary>The receiving store's dunnage part identifier.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The dunnage type the part belongs to.</summary>
    public string TypeId { get; init; } = string.Empty;

    /// <summary>The internal part number used to match a saved selection; never shown as the part's name.</summary>
    public string PartNumber { get; init; } = string.Empty;

    /// <summary>The receiving store's raw part name; waitlist surfaces show <see cref="WaitlistDisplayName"/> instead.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Whether the receiving store marks this part as a waitlist item.</summary>
    public bool WaitlistItem { get; init; }

    /// <summary>The waitlist display name the receiving store records, trimmed; empty when the part is not a waitlist item.</summary>
    public string WaitlistName
    {
        get => _waitlistName;
        init => _waitlistName = value?.Trim() ?? string.Empty;
    }

    /// <summary>The name every waitlist surface shows for this part, with a safe fallback only when the data is blank.</summary>
    public string WaitlistDisplayName
    {
        get
        {
            if (_waitlistName.Length > 0)
            {
                return _waitlistName;
            }

            var displayName = DisplayName?.Trim() ?? string.Empty;
            return displayName.Length > 0 ? displayName : PartNumber?.Trim() ?? string.Empty;
        }
    }

    /// <summary>
    /// Where the part lives — the home location the receiving store records for it. Empty when the store records
    /// none, so the card can leave its <c>Home Location</c> cell out rather than show a blank one (FR-033,
    /// FR-045, FR-089).
    /// </summary>
    public string HomeLocation { get; init; } = string.Empty;

    /// <summary>
    /// The part's picture as an absolute path, or empty when it has none. Resolved by the composition root, so
    /// the wizard never has to know where the shared dunnage image root lives.
    /// </summary>
    public string ImagePath { get; init; } = string.Empty;

    /// <summary>Whether the part has a picture — drives the card's image and its no-image placeholder.</summary>
    public bool HasImage => !string.IsNullOrWhiteSpace(ImagePath);

    /// <summary>Whether this part is one the job has assigned, rather than the operator's substitute.</summary>
    public bool IsAssignedToJob { get; init; }

    /// <summary>The secondary line under the name — its waitlist name, marked as a substitute when the job does not carry it.</summary>
    public string Summary => IsAssignedToJob
        ? WaitlistName
        : string.IsNullOrWhiteSpace(WaitlistName) ? "Substitute" : $"{WaitlistName} · substitute";
}
