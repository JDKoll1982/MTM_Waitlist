using System.Diagnostics;

namespace MTM_Waitlist.Module_Core.Helpers;

/// <summary>
/// The verbose, debug-build-only account of a launch, from the application object being constructed to the main
/// window showing the shell.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why this is separate from <see cref="AppLog"/>.</b> The logging seam records what a shipped build has to be
/// able to answer for: a fault, a gap, a launch's outcome. It is deliberately unconditional, so a Release build
/// records exactly what a Debug build records. This type is the opposite kind of record — a step-by-step trace
/// that is only worth having while somebody is watching the launch — so every write it makes is inside
/// <c>#if DEBUG</c> and a Release build emits nothing from it. Nothing about the seam changes: it still records
/// a Release build's faults, and a trace line never stands in for one.
/// </para>
/// <para>
/// <b>Two destinations, neither of them a file.</b> Each line goes to the debugger's own output channel first,
/// because that is the one channel available before the container exists (the constructor of the application
/// object runs first) and it is where a person debugging the launch is already looking. Once <see cref="AppLog"/>
/// has a sink, the same line is also recorded through it, so a workstation that has its log-store level widened
/// to <c>Info</c> keeps the trace in <c>ops_startup_logs</c> beside everything else. The machine keeps no log
/// file: nothing may be kept on a computer but the picture copy (FR-025, SC-016).
/// </para>
/// <para>
/// <b>Never a credential.</b> A trace line states what the launch did, not what it was given. A connection
/// profile is recorded as "applied", never by value, and no PIN, token, key material or connection string is ever
/// passed here.
/// </para>
/// </remarks>
public static class StartupTrace
{
    /// <summary>The prefix every store entry from this type carries, so the trace can be told from the seam's own entries.</summary>
    private const string LogModule = "Startup";

    /// <summary>
    /// A phase of the launch beginning or ending: something a person reading the trace would call a step of the
    /// startup itself rather than a fact noticed inside one.
    /// </summary>
    /// <param name="stage">The part of the startup the line came from, for example <c>App</c> or <c>Launch</c>.</param>
    /// <param name="message">What happened, in the reader's words.</param>
    public static void Stage(string stage, string message) => Emit(warning: false, stage, message);

    /// <summary>
    /// A fact noticed inside a phase, which is only interesting when the phase around it goes wrong.
    /// </summary>
    /// <param name="stage">The part of the startup the line came from.</param>
    /// <param name="message">What was noticed.</param>
    public static void Detail(string stage, string message) => Emit(warning: false, stage, message);

    /// <summary>
    /// Something the launch expected to be readable was not, and the launch carried on without it.
    /// </summary>
    /// <param name="stage">The part of the startup the line came from.</param>
    /// <param name="message">What could not be read, and what was used instead.</param>
    public static void Gap(string stage, string message) => Emit(warning: true, stage, message);

    /// <summary>
    /// Writes one line to the debugger and, once the seam is attached, to the store. Silent in a Release build.
    /// </summary>
    /// <param name="warning">Whether the line is a gap the launch carried on from rather than ordinary progress.</param>
    /// <param name="stage">The part of the startup the line came from.</param>
    /// <param name="message">What the line says.</param>
    /// <remarks>
    /// A fault is not written here: a fault goes through <see cref="AppLog"/>'s error member at the call site that
    /// caught it, so the store holds one account of it rather than two.
    /// </remarks>
    private static void Emit(bool warning, string stage, string message)
    {
#if DEBUG
        var line = $"[startup {DateTime.Now:HH:mm:ss.fff} +{(DateTime.Now - s_processStart).TotalSeconds:0.000}s T{Environment.CurrentManagedThreadId}] {stage}: {message}";

        Trace.WriteLine(line);

        // The seam is null until the host has built it, so the earliest lines reach the debugger only. Once it is
        // attached the same line is kept in the store, where a widened level makes it readable afterwards.
        var module = $"{LogModule}/{stage}";

        if (warning)
        {
            AppLog.Warn(module, message);
            return;
        }

        AppLog.Info(module, message);
#endif
    }

#if DEBUG
    /// <summary>
    /// Puts the debugger's own listener on the trace channel.
    /// </summary>
    /// <remarks>
    /// A .NET process no longer ships that listener, so without this every line is written to a collection nobody
    /// reads and the debugger's Output window stays empty. The listener is the platform's own, and it is given no
    /// log file name on purpose: the channel it writes to is the debugger's, never the machine's disk (FR-025).
    /// </remarks>
    static StartupTrace()
    {
        if (!Trace.Listeners.OfType<DefaultTraceListener>().Any())
        {
            Trace.Listeners.Add(new DefaultTraceListener());
        }
    }

    /// <summary>
    /// When this process started, so every line carries how long the launch has been running.
    /// </summary>
    /// <remarks>
    /// Read once, on the first trace line, which is the first statement of the application object's constructor.
    /// A process whose start time cannot be read falls back to that moment, which makes the first elapsed figure
    /// zero rather than making the trace throw.
    /// </remarks>
    private static readonly DateTime s_processStart = ResolveProcessStart();

    private static DateTime ResolveProcessStart()
    {
        try
        {
            return Process.GetCurrentProcess().StartTime;
        }
        catch (Exception)
        {
            return DateTime.Now;
        }
    }
#endif
}
