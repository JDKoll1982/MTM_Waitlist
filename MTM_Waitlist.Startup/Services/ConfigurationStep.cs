using Microsoft.Extensions.Options;

using MTM_Waitlist.Module_Core.Models;
using MTM_Waitlist.Module_Startup.Models;

namespace MTM_Waitlist.Module_Startup.Services;

/// <summary>
/// The launch's first step: it reads what this computer keeps so it can reach the store, and it answers for the
/// catalogue's <c>read-local-settings</c> entry (`contracts/launch-step-contract.md` §1.1, S8.4; FR-002).
/// </summary>
/// <remarks>
/// <para>
/// <b>It reads; it does not reach.</b> The step proves this computer's own settings could be read and reports what
/// they hold. Contacting the store is the next step's work, so a store that is configured but down is reported
/// where the store is actually consulted rather than here, and a machine whose connection comes from the
/// environment rather than from its saved settings is not refused for it.
/// </para>
/// <para>
/// <b>A step never announces itself.</b> The runner names the descriptor before it calls <see cref="RunAsync"/>,
/// so a step that named itself would write the line twice (FR-002). A step reports an outcome; what the launch
/// does about it belongs to the pipeline (FR-001).
/// </para>
/// </remarks>
public sealed class ConfigurationStep : ILaunchStep
{
    /// <summary>The catalogue entry this step answers for.</summary>
    private const string StepId = "read-local-settings";

    private readonly LaunchStep _descriptor;
    private readonly IOptions<WaitlistDatabaseOptions> _savedSettings;
    private readonly IConnectionSetupRequirement? _setupRequirement;

    /// <summary>Creates the step over this computer's own saved settings.</summary>
    /// <param name="catalog">The sequence, which is where the step takes its descriptor from rather than restating it.</param>
    /// <param name="savedSettings">The local settings that let this computer reach the store (S8.4).</param>
    /// <param name="setupRequirement">
    /// Whether this computer has been told everything the launch needs — a store, and an answer about Infor Visual.
    /// It is optional only for a caller that constructs the step by hand without one, which then gets the
    /// records-store rule alone; the composition root always supplies it.
    /// </param>
    public ConfigurationStep(
        LaunchStepCatalog catalog,
        IOptions<WaitlistDatabaseOptions> savedSettings,
        IConnectionSetupRequirement? setupRequirement = null)
    {
        ArgumentNullException.ThrowIfNull(savedSettings);

        _descriptor = LaunchStepSupport.DescriptorFor(catalog, StepId);
        _savedSettings = savedSettings;
        _setupRequirement = setupRequirement;
    }

    /// <inheritdoc />
    public LaunchStep Descriptor => _descriptor;

    /// <inheritdoc />
    public Task<LaunchStepOutcome> RunAsync(LaunchStepContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        return LaunchStepSupport.RunGuardedAsync(
            "This computer's saved settings could not be read",
            _ => Task.FromResult(ReadSavedSettings()),
            cancellationToken);
    }

    /// <summary>Reads the saved settings and reports what they hold.</summary>
    /// <remarks>
    /// A machine whose connection comes from the environment rather than from its saved settings is still
    /// satisfied, because the requirement accepts either. What is no longer reported as a success is a machine
    /// that has neither: the launch stops here, naming the variable that would supply the connection, instead of
    /// going on to a store read that has nothing to open (FR-019).
    /// </remarks>
    private LaunchStepOutcome ReadSavedSettings()
    {
        var requirement = ConfigurationRequirement.WaitlistStore(_savedSettings.Value);
        var satisfied = _setupRequirement?.IsSatisfied() ?? requirement.IsSatisfied;

        if (satisfied)
        {
            return new LaunchStepOutcome(
                LaunchStepStatus.Succeeded,
                "This computer's settings name the store it reaches.",
                LaunchRemedySet.None);
        }

        // Two states look alike from here and are worth telling apart: nothing at all supplies a connection, or a
        // connection is there but the Infor Visual question was never answered — which used to leave the application
        // on its cache with no page that could put it right.
        return new LaunchStepOutcome(
            LaunchStepStatus.Failed,
            requirement.IsSatisfied
                ? "This computer has a records-store connection, but nobody has said which Infor Visual login it uses, "
                    + "or that it uses none."
                : requirement.RefusalMessage,
            LaunchRemedySet.RetryOnly);
    }
}

/// <summary>
/// The sign-in the launch holds: what the sign-in surface captured when it had to ask.
/// </summary>
/// <remarks>
/// <para>
/// <b>The launch needs one answer from this before it can go on: may it resolve a person without asking?</b>
/// <see cref="HasSignInToPresent"/> is that answer. The pipeline reads it to decide between carrying on and
/// ending at the sign-in surface (FR-001), and it is answered here rather than read back out of a step's
/// prose diagnosis, which no caller could rely on.
/// </para>
/// <para>
/// <b>It holds a sign-in, not a stored value.</b> Nothing here is written to the store or to the machine, and
/// the credential is cleared the moment it has been checked, so a sign-in lives in memory for one launch and
/// nowhere else (FR-025).
/// </para>
/// </remarks>
internal interface IPendingSignIn
{
    /// <summary>Whether the launch holds a sign-in it can present without asking the person (FR-014).</summary>
    bool HasSignInToPresent { get; }

    /// <summary>The sign-in name to resolve, or <c>null</c> when the launch holds no sign-in.</summary>
    string? SignInName { get; }

    /// <summary>The credential to check, or <c>null</c> when the launch holds no sign-in.</summary>
    string? Secret { get; }

    /// <summary>Keeps the sign-in the person presented, ready for the steps that check it.</summary>
    /// <param name="signInName">The name the person gave.</param>
    /// <param name="secret">The credential the person gave.</param>
    void Hold(string signInName, string secret);

    /// <summary>Clears what was held, once it has been checked.</summary>
    void Clear();
}

/// <inheritdoc />
internal sealed class PendingSignIn : IPendingSignIn
{
    private readonly object _gate = new();

    private string? _signInName;
    private string? _secret;

    /// <inheritdoc />
    public bool HasSignInToPresent
    {
        get
        {
            lock (_gate)
            {
                return !string.IsNullOrWhiteSpace(_signInName) && _secret is not null;
            }
        }
    }

    /// <inheritdoc />
    public string? SignInName
    {
        get
        {
            lock (_gate)
            {
                return _signInName;
            }
        }
    }

    /// <inheritdoc />
    public string? Secret
    {
        get
        {
            lock (_gate)
            {
                return _secret;
            }
        }
    }

    /// <inheritdoc />
    public void Hold(string signInName, string secret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(signInName);
        ArgumentNullException.ThrowIfNull(secret);

        lock (_gate)
        {
            _signInName = signInName;
            _secret = secret;
        }
    }

    /// <inheritdoc />
    public void Clear()
    {
        lock (_gate)
        {
            _signInName = null;
            _secret = null;
        }
    }
}

/// <summary>
/// The two things every pre-sign-in step needs and none of them should restate: where its descriptor comes from,
/// and how a dependency's failure is turned into a reported outcome.
/// </summary>
/// <remarks>
/// <para>
/// <b>A descriptor is never copied.</b> <see cref="DescriptorFor"/> resolves the step's entry from the shipped
/// catalogue, so a step cannot drift from the sequence the launch walks: the id, the name, the category, the
/// stated maximum, the best-effort marker and the target are the catalogue's, and a catalogue that lost the entry
/// fails immediately rather than naming a step the launch no longer holds (FR-002, FR-003).
/// </para>
/// <para>
/// <b>A failure is reported, never raised.</b> A step calls a service, and a service that cannot answer throws;
/// <see cref="RunGuardedAsync"/> turns that into a <see cref="LaunchStepStatus.Failed"/> outcome carrying the
/// plain-language diagnosis and the remedies, because an exception escaping a step would reach the person as an
/// unattributed crash instead of a named line (FR-004). Abandoning the launch is not a step failure, so a
/// cancelled caller's token is let through rather than recorded as one.
/// </para>
/// </remarks>
internal static class LaunchStepSupport
{
    /// <summary>
    /// The catalogue's entry for a step id, or an exception when the sequence no longer declares it.
    /// </summary>
    /// <param name="catalog">The sequence the launch walks.</param>
    /// <param name="stepId">The entry the step answers for.</param>
    /// <exception cref="InvalidOperationException">
    /// The catalogue holds no entry for <paramref name="stepId"/>, so the step could not be named before it runs.
    /// </exception>
    internal static LaunchStep DescriptorFor(LaunchStepCatalog catalog, string stepId)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentException.ThrowIfNullOrWhiteSpace(stepId);

        return catalog.Find(stepId)
            ?? throw new InvalidOperationException(
                $"The launch catalogue no longer declares '{stepId}', so the step could not be named before it runs (FR-002).");
    }

    /// <summary>
    /// Runs a step's work and reports a failure rather than letting it escape.
    /// </summary>
    /// <param name="whatCouldNotFinish">What the step was doing, in plain language, for the diagnosis (FR-004).</param>
    /// <param name="work">The step's work.</param>
    /// <param name="cancellationToken">Cancelled when the launch is abandoned, and when the step passes its stated maximum.</param>
    internal static async Task<LaunchStepOutcome> RunGuardedAsync(
        string whatCouldNotFinish,
        Func<CancellationToken, Task<LaunchStepOutcome>> work,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(work);

        try
        {
            return await work(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Abandoning the launch is not a step failure, so it is not reported as one (`contracts/launch-step-contract.md` §2).
            throw;
        }
        catch (Exception exception)
        {
            // Every failed step is repeatable (FR-016), and no reset is offered here: a reset could not remove
            // the cause of a step that could not reach what it needed (FR-017).
            return new LaunchStepOutcome(
                LaunchStepStatus.Failed,
                $"{whatCouldNotFinish}: {exception.Message}",
                LaunchRemedySet.RetryOnly);
        }
    }
}
