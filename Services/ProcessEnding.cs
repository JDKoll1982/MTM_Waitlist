using System.Threading;

using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Startup.Services;

namespace MTM_Waitlist.Services;

/// <summary>
/// Ends the process once, with its reason stated first.
/// </summary>
/// <remarks>
/// Two routes reach the same ending — the surface's own close control and the one window's close box — and a second
/// route is a no-op rather than a second ending, so the two cannot state different reasons or leave different things
/// running (FR-008).
/// </remarks>
internal static class ProcessEnding
{
    private static int s_isEnding;

    /// <summary>Ends the process through the launch, which is the only thing that may end it.</summary>
    /// <param name="pipeline">The launch that owns the ending.</param>
    /// <param name="reason">Why the process is ending, in the reader's words.</param>
    public static void EndOnce(ILaunchPipeline pipeline, string reason)
    {
        ArgumentNullException.ThrowIfNull(pipeline);

        if (Interlocked.Exchange(ref s_isEnding, 1) == 1)
        {
            return;
        }

        pipeline.End(reason);
    }

    /// <summary>
    /// Stops the host and ends the process, stating why. The host stop is awaited so no background service is still
    /// writing when the process goes away.
    /// </summary>
    /// <param name="host">The host that owns the background services.</param>
    /// <param name="reason">Why the process is ending, in the reader's words.</param>
    /// <returns>A task that completes when the process has ended.</returns>
    public static async Task EndOnceAsync(IApplicationHost host, string reason)
    {
        ArgumentNullException.ThrowIfNull(host);

        if (Interlocked.Exchange(ref s_isEnding, 1) == 1)
        {
            return;
        }

        AppLog.Info("StartupLaunch", reason);
        await host.ShutdownAsync().ConfigureAwait(true);
        host.ExitApplication();
    }
}
