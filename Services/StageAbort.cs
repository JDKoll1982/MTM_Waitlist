using Microsoft.UI.Xaml;

using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Startup.Services;
using MTM_Waitlist.Module_Startup.ViewModels;
using MTM_Waitlist.Module_Shared.Dialogs;

namespace MTM_Waitlist.Services;

/// <summary>
/// Ends a launch stage that was abandoned: it states why, on the surface, and then ends the process through the launch,
/// which is the only thing that may end it (FR-008).
/// </summary>
/// <remarks>
/// Every route out of the stage reaches this one ending — the screen's own control, Escape, Alt+F4 and the window's
/// close box — so a stage that is left is never reported as a crash and no two routes can state different reasons. A
/// second route is a no-op.
/// </remarks>
internal sealed class StageAbort
{
    private readonly ILaunchPipeline _pipeline;
    private readonly Window? _window;
    private readonly Func<string> _title;
    private readonly Func<string> _dismissLabel;
    private int _isEnding;

    /// <summary>Creates the ending for one stage.</summary>
    /// <param name="pipeline">The launch that owns the ending.</param>
    /// <param name="window">The window that would own the statement, or null when there is none.</param>
    /// <param name="title">The statement's own title.</param>
    /// <param name="dismissLabel">The statement's own dismissive button.</param>
    public StageAbort(ILaunchPipeline pipeline, Window? window, Func<string> title, Func<string> dismissLabel)
    {
        _pipeline = pipeline ?? throw new ArgumentNullException(nameof(pipeline));
        _window = window;
        _title = title ?? throw new ArgumentNullException(nameof(title));
        _dismissLabel = dismissLabel ?? throw new ArgumentNullException(nameof(dismissLabel));
    }

    /// <summary>States why the stage is being left, then ends the process through the launch.</summary>
    /// <param name="route">The route that is leaving the stage, which is what the statement names.</param>
    /// <returns>A task that completes when the process has ended.</returns>
    public async Task AbortAsync(MachineSetupAbortRoute route)
    {
        if (Interlocked.Exchange(ref _isEnding, 1) == 1)
        {
            return;
        }

        var statement = MachineSetupAbortRoutes.StatementFor(route);

        try
        {
            if (_window is { } owner)
            {
                await MessageDialogHost.AskAsync(owner, new MessageDialogRequest
                {
                    Kind = MessageKind.Acknowledge,
                    Title = _title(),
                    Message = statement,
                    CancelLabel = _dismissLabel(),
                }).ConfigureAwait(true);
            }
        }
        catch (Exception exception)
        {
            // The statement is not a prerequisite of the ending: if it could not be shown, the ending still has to be
            // stated through the launch rather than left unstated because a dialog failed.
            AppLog.Error("MachineSetup", exception, "The reason setup was ending could not be shown on the stage.");
        }

        _pipeline.End(statement);
    }
}
