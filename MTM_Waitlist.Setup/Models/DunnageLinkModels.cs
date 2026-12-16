namespace MTM_Waitlist.Module_Setup.Models;

/// <summary>
/// One one-way link between two non-inventoried dunnage parts. When Setup adds the source part to the job it also
/// adds the linked part; adding the linked part on its own does not add the source.
/// </summary>
public sealed class SetupDunnagePartLink
{
    public int Id { get; set; }

    public int SourceDunnagePartId { get; set; }

    public string SourcePartNumber { get; set; } = string.Empty;

    public string SourceWaitlistName { get; set; } = string.Empty;

    public string SourceDunnageTypeName { get; set; } = string.Empty;

    public int LinkedDunnagePartId { get; set; }

    public string LinkedPartNumber { get; set; } = string.Empty;

    public string LinkedWaitlistName { get; set; } = string.Empty;

    public string LinkedDunnageTypeName { get; set; } = string.Empty;

    public string CreatedBy { get; set; } = string.Empty;

    public string CreatedDate { get; set; } = string.Empty;

    /// <summary>The name a person reads for the source part, using the waitlist name when the part has one.</summary>
    public string SourceDisplayName => !string.IsNullOrWhiteSpace(SourceWaitlistName) ? SourceWaitlistName : SourcePartNumber;

    /// <summary>The name a person reads for the linked part, using the waitlist name when the part has one.</summary>
    public string LinkedDisplayName => !string.IsNullOrWhiteSpace(LinkedWaitlistName) ? LinkedWaitlistName : LinkedPartNumber;

    public string Summary => $"{SourceDisplayName} — {LinkedDisplayName}";

    /// <summary>The remove button's accessible name, so a screen reader says what the button removes.</summary>
    public string RemoveAutomationName => $"Remove {LinkedDisplayName}";
}
