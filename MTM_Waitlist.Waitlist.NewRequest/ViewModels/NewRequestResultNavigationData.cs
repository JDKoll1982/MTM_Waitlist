using MTM_Waitlist.Module_Waitlist.Models;

namespace MTM_Waitlist.Module_Waitlist.ViewModels;

/// <summary>
/// Navigation payload for the New Request result step. Carries the accumulated wizard
/// state plus the phase (Success / Duplicate / Failure) and a message to display.
/// </summary>
public sealed class NewRequestResultNavigationData
{
    public NewRequestFlowState State { get; init; } = new();

    public NewRequestResultPhase Phase { get; init; }

    public string Message { get; init; } = string.Empty;
}
