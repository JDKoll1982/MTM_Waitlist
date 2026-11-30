using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Startup.Services;

namespace MTM_Waitlist.Services;

/// <summary>
/// Carries a launch on from a step it was waiting at, and records a resume that could not be started.
/// </summary>
/// <remarks>
/// A resume that fails leaves the stage where it is rather than throwing out of an event handler, so the person is never
/// left with a surface whose only action did nothing.
/// </remarks>
internal static class LaunchResume
{
    /// <summary>Resumes the launch at one step.</summary>
    /// <param name="pipeline">The launch to carry on.</param>
    /// <param name="stepId">The step the launch resumes at.</param>
    /// <returns>A task that completes when the launch has been carried on or the failure has been recorded.</returns>
    public static async Task FromAsync(ILaunchPipeline pipeline, string stepId)
    {
        ArgumentNullException.ThrowIfNull(pipeline);

        try
        {
            await pipeline.RetryFromAsync(stepId, CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception exception)
        {
            AppLog.Error("SignIn", exception, "The launch could not be carried on after the sign-in was accepted.");
        }
    }
}
