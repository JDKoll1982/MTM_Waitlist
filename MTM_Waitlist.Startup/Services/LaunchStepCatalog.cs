using MTM_Waitlist.Module_Startup.Models;

namespace MTM_Waitlist.Module_Startup.Services;

/// <summary>
/// The launch sequence as data: every individual operation's name, description, category, stated maximum,
/// best-effort marker and target (`contracts/launch-step-contract.md` §1; plan D21; FR-002, FR-003, SC-002).
/// </summary>
/// <remarks>
/// <para>
/// <b>Steps are data, not a hard-coded five.</b> This catalogue is the list the pipeline walks, and the displayed
/// count is derived from it — <see cref="TotalCount"/> is the length of <see cref="Steps"/> and
/// <see cref="CompletedCount"/> counts the steps the feed says have ended. Nothing anywhere stores a total, so
/// adding or removing a step cannot leave a stale "of 5".
/// </para>
/// <para>
/// <b>One entry per operation, not one per phase.</b> A phase that bundled several distinct operations has been
/// split until each thing the launch does holds its own entry, so every one of them is individually reportable on
/// the splash rather than standing behind a group's single line. More, smaller entries is the deliberate
/// direction: a grouped step hides which part of it stalled, and the point of the feed is that a stall has a name.
/// </para>
/// <para>
/// <b>The catalogue is bounded, and it proves it.</b> The construction validates the shipped list, so a future
/// edit that adds a step without a maximum, or a best-effort step at the ceiling, fails immediately rather than
/// shipping an unbounded wait. <see cref="Ceiling"/> is the 45 seconds that bounds any single wait on the launch
/// path, and it is the launch's own budget; the two best-effort steps — the picture refresh and the external-system
/// priming — are bounded more tightly because neither may hold the launch (FR-026, FR-027).
/// </para>
/// <para>
/// <b>The sequence:</b> what this computer keeps locally; whether the store answers; this computer's own name and
/// hardware address, its record and its configuration; the save that configures it when it needs one; who is
/// signing in and the roles they hold; the credential check, the session, the machine gate and a temporary
/// credential's replacement when they apply; the picture copies and the external-system verdict, both best
/// effort; and finally the hand-over to the first screen.
/// </para>
/// </remarks>
public sealed class LaunchStepCatalog
{
    /// <summary>
    /// The ceiling for any single wait on the launch path: 45 seconds, which is also the whole launch's budget, so
    /// no one step is ever given more time than the launch has.
    /// </summary>
    /// <remarks>
    /// It moved from 30 seconds on 2026-10-26, when the picture refresh was given 30 seconds of its own: a
    /// best-effort step has to be bounded <b>more</b> tightly than the ceiling, so leaving the ceiling where it was
    /// would have refused the refresh's new allowance as the whole ceiling. The ceiling is still a ceiling — it is
    /// what <see cref="Validate"/> enforces — and the launch-wide budget remains the thing that stops a walk made of
    /// many bounded steps from adding up to an unbounded wait.
    /// </remarks>
    public static TimeSpan Ceiling { get; } = TimeSpan.FromSeconds(45);

    /// <summary>
    /// The launch sequence, in the order it runs. Declared after <see cref="Ceiling"/> so a ceiling-sized bound
    /// reads as the ceiling rather than as a second number.
    /// </summary>
    /// <remarks>
    /// <b>One entry per thing the launch does.</b> Where this list used to hold a phase — "reading this computer's
    /// configuration", "working out who is signed in" — that bundled several operations, each operation now holds
    /// its own entry, so a person watching the launch window sees every one of them progress rather than a single
    /// line standing for a group. The order is the launch order, and the straight runs are: what this computer
    /// keeps; whether the store answers and, once it does, the picture copies, which read their settings from it;
    /// this computer's identity and its record; this computer's configuration and the save that sets it; who is
    /// signing in and the roles they hold; the credential, the session, the machine gate and a temporary
    /// credential's replacement; the external-system verdict, also best effort; and the hand-over to the first
    /// screen.
    /// <para>
    /// <b>The picture copies run after the store answers, not before.</b> The refresh reads the image settings from
    /// the store, so putting it first made the launch's very first act a chain of remote reads on a cold
    /// connection — seconds of waiting, all of it shown under a step named for copying pictures. Running it after
    /// the store has been contacted charges that cost to the step that is named for the store, and the refresh then
    /// compares the pictures on a connection that is already open.
    /// </para>
    /// </remarks>
    private static readonly LaunchStep[] s_steps =
    [
        new(
            "read-local-settings",
            "Reading this computer's saved settings",
            "Reads what this computer keeps so it can reach the store.",
            LaunchStepCategory.Configuration,
            TimeSpan.FromSeconds(10),
            false),
        new(
            "store-reachability",
            "Contacting the store",
            "Confirms the store that holds the records answers.",
            LaunchStepCategory.Configuration,
            TimeSpan.FromSeconds(15),
            false,
            "the store"),
        new(
            "picture-cache",
            "Refreshing the picture copies",
            "Copies the shared pictures this computer keeps. Recorded, never blocking.",
            LaunchStepCategory.Pictures,
            TimeSpan.FromSeconds(30),
            true,
            "the picture share"),
        new(
            "read-hardware-identity",
            "Reading this computer's identity",
            "Reads this computer's name and the hardware address it presents.",
            LaunchStepCategory.Machine,
            TimeSpan.FromSeconds(5),
            false),
        new(
            "read-computer-record",
            "Reading this computer's record",
            "Finds this computer in the store by its name and hardware address.",
            LaunchStepCategory.Machine,
            TimeSpan.FromSeconds(10),
            false,
            "the store"),
        new(
            "read-machine-configuration",
            "Reading this computer's configuration",
            "Reads what this computer needs and whether it is configured.",
            LaunchStepCategory.Machine,
            TimeSpan.FromSeconds(10),
            false,
            "the store"),
        new(
            "save-machine-configuration",
            "Saving this computer's configuration",
            "Records this computer's name and the location it stands in.",
            LaunchStepCategory.Machine,
            Ceiling,
            false,
            "the store"),
        new(
            "resolve-person",
            "Working out who is signed in",
            "Resolves the person from the store by their sign-in name.",
            LaunchStepCategory.Session,
            TimeSpan.FromSeconds(15),
            false,
            "the store"),
        new(
            "resolve-roles",
            "Reading the roles they hold",
            "Reads every role the person holds, so their actions carry the right authority.",
            LaunchStepCategory.Session,
            TimeSpan.FromSeconds(15),
            false,
            "the store"),
        new(
            "check-credential",
            "Checking the sign-in",
            "Checks the credential the person presented against the store.",
            LaunchStepCategory.Session,
            Ceiling,
            false,
            "the store"),
        new(
            "judge-session",
            "Checking whether their session still stands",
            "Judges the session against the store's clock rather than this computer's.",
            LaunchStepCategory.Session,
            TimeSpan.FromSeconds(15),
            false,
            "the store"),
        new(
            "check-computer-against-store",
            "Checking this computer against the store",
            "Confirms the computer the person signed in on is one the store holds.",
            LaunchStepCategory.Session,
            TimeSpan.FromSeconds(15),
            false,
            "the store"),
        new(
            "check-temporary-credential",
            "Checking whether a new PIN is needed",
            "Checks whether the account is still on a temporary credential.",
            LaunchStepCategory.Session,
            TimeSpan.FromSeconds(15),
            false,
            "the store"),
        new(
            "set-new-password",
            "Setting a new PIN",
            "Replaces a temporary credential before the person carries on.",
            LaunchStepCategory.Session,
            Ceiling,
            false,
            "the store"),
        new(
            "visual-priming",
            "Asking whether the external system answers",
            "Settles whether the read-only external system can be reached. Recorded, never blocking.",
            LaunchStepCategory.ExternalSystem,
            TimeSpan.FromSeconds(5),
            true,
            "the external system"),
        new(
            "shell",
            "Opening the first screen",
            "Hands the launch over to the first screen.",
            LaunchStepCategory.Shell,
            TimeSpan.FromSeconds(10),
            false),
    ];

    /// <summary>
    /// Builds the catalogue and proves the shipped sequence is complete and bounded before a launch can use it.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// A step declares no maximum, exceeds the ceiling, is best effort at the ceiling, repeats another step's id,
    /// declares a blank target, or carries no name or description — each of which would leave the launch
    /// unbounded or unreadable.
    /// </exception>
    public LaunchStepCatalog()
    {
        Validate(s_steps);
        Steps = s_steps;
    }

    /// <summary>The sequence, in the order it runs.</summary>
    public IReadOnlyList<LaunchStep> Steps { get; }

    /// <summary>
    /// The number of steps the launch will run, derived from the list rather than stored, which is what keeps the
    /// displayed count from going stale when the list changes.
    /// </summary>
    public int TotalCount => Steps.Count;

    /// <summary>
    /// The step with the given id, or <c>null</c> when the sequence holds none.
    /// </summary>
    /// <param name="id">The step id a retry resumes at (FR-020).</param>
    public LaunchStep? Find(string? id)
    {
        var index = IndexOf(id);

        return index < 0 ? null : Steps[index];
    }

    /// <summary>
    /// Whether the sequence holds a step after the one with this id.
    /// </summary>
    /// <param name="id">The step id a resume starts at (FR-020).</param>
    /// <returns>
    /// <c>true</c> when the sequence holds at least one step after that id; <c>false</c> when it is the last entry,
    /// or when the sequence does not hold it at all.
    /// </returns>
    /// <remarks>
    /// A resume is not the end of a launch: the host asks this so it shows the launch surface again only when there
    /// is work left to watch, rather than flashing a splash that has nothing to report.
    /// </remarks>
    public bool HasStepsAfter(string? id)
    {
        var index = IndexOf(id);

        return index >= 0 && index < Steps.Count - 1;
    }

    /// <summary>
    /// How many of this catalogue's steps the feed says have ended, counted from the feed rather than tracked, so
    /// the progress shown cannot disagree with the lines the person is reading.
    /// </summary>
    /// <param name="feed">The activity feed for the launch in progress.</param>
    /// <remarks>
    /// A step that failed and was then repeated counts once: the count is of steps that have reached an end, not
    /// of lines. A terminal line for a step this catalogue does not hold is ignored, so a stray id cannot make
    /// the progress exceed the total.
    /// </remarks>
    public int CompletedCount(ILaunchActivityFeed feed)
    {
        ArgumentNullException.ThrowIfNull(feed);

        var ended = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in feed.Entries)
        {
            if (entry.Kind is LaunchFeedEntryKind.StepCompleted or LaunchFeedEntryKind.StepFailed
                && Find(entry.StepId) is not null)
            {
                ended.Add(entry.StepId);
            }
        }

        return ended.Count;
    }

    /// <summary>The position of the step with this id, or <c>-1</c> when the sequence holds none.</summary>
    /// <param name="id">The step id to look for.</param>
    private int IndexOf(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return -1;
        }

        for (var index = 0; index < Steps.Count; index++)
        {
            if (string.Equals(Steps[index].Id, id, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>
    /// Refuses a sequence that could leave the launch unbounded or unreadable (FR-002, FR-003, FR-026, FR-027,
    /// SC-002).
    /// </summary>
    /// <param name="steps">The sequence to check.</param>
    /// <exception cref="InvalidOperationException">The sequence breaks one of the rules above.</exception>
    internal static void Validate(IReadOnlyList<LaunchStep> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);

        if (steps.Count == 0)
        {
            throw new InvalidOperationException(
                "A launch with no steps cannot be watched or diagnosed, so the sequence must hold at least one.");
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var step in steps)
        {
            ValidateStep(step, seen);
        }
    }

    /// <summary>Refuses one step that could leave the launch unbounded or unreadable, recording its id as seen.</summary>
    private static void ValidateStep(LaunchStep step, HashSet<string> seen)
    {
        if (string.IsNullOrWhiteSpace(step.Id) || !seen.Add(step.Id))
        {
            throw new InvalidOperationException(
                $"'{step.Id}' is not a stable, unique step id, and an id is what a retry resumes at (FR-020).");
        }

        if (string.IsNullOrWhiteSpace(step.Name) || string.IsNullOrWhiteSpace(step.Description))
        {
            throw new InvalidOperationException(
                $"'{step.Id}' must carry a name and a description: both are shown before its work runs (FR-002).");
        }

        if (step.MaximumWait <= TimeSpan.Zero)
        {
            throw new InvalidOperationException(
                $"'{step.Id}' declares no maximum wait. Every wait on the launch path must have one, and none may be unbounded (FR-003).");
        }

        if (step.MaximumWait > Ceiling)
        {
            throw new InvalidOperationException(
                $"'{step.Id}' waits {step.MaximumWait.TotalSeconds:0.#} seconds, past the {Ceiling.TotalSeconds:0}-second ceiling for any single wait (FR-003, SC-002).");
        }

        if (step.Target is not null && string.IsNullOrWhiteSpace(step.Target))
        {
            throw new InvalidOperationException(
                $"'{step.Id}' declares a blank target, so its lines would name nothing where the whole point is that a line names what it is about (FR-002).");
        }

        if (step.IsBestEffort && step.MaximumWait >= Ceiling)
        {
            throw new InvalidOperationException(
                $"'{step.Id}' is best effort, so it must be bounded more tightly than the {Ceiling.TotalSeconds:0}-second ceiling: it may not hold the launch at all (FR-026, FR-027).");
        }
    }
}
