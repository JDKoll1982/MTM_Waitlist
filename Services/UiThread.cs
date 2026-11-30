using Microsoft.UI.Dispatching;

namespace MTM_Waitlist.Services;

/// <summary>
/// Runs work on the thread that owns a UI element, which is the only thread that may touch it.
/// </summary>
/// <remarks>
/// A change can arrive from a background loop — a probe host publishing a read status, a launch step finishing off the
/// interface thread — and every bound member is thread-affine. Running the work through here is what keeps the surface
/// truthful instead of leaving it closed with nothing said.
/// </remarks>
internal static class UiThread
{
    /// <summary>Runs <paramref name="work"/> on the queue's own thread.</summary>
    /// <param name="queue">The queue that owns the element, or null when there is none.</param>
    /// <param name="work">The work to run.</param>
    public static void Run(DispatcherQueue? queue, Action work)
    {
        ArgumentNullException.ThrowIfNull(work);

        if (queue is null || queue.HasThreadAccess)
        {
            work();
            return;
        }

        _ = queue.TryEnqueue(() => work());
    }
}
