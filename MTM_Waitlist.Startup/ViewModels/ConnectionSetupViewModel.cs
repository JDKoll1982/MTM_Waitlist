using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using MTM_Waitlist.Module_Core.Contracts.Services;
using MTM_Waitlist.Module_Startup.Models;
using MTM_Waitlist.Module_Startup.Services;

namespace MTM_Waitlist.Module_Startup.ViewModels;

/// <summary>
/// The first-run surface: it asks for the connection this computer needs, proves it by connecting, and keeps it.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why a surface rather than a message.</b> Every connection value ships blank (SEC-001), and until this page
/// existed that state ended on the stopped-launch surface telling the person to set an environment variable — with
/// no screen to set it on. The launch reaches this surface when
/// <c>read-local-settings</c> finds nothing to read.
/// </para>
/// <para>
/// <b>Nothing is kept until it has answered.</b> The records store must connect, because the launch cannot run
/// without it. Infor Visual is optional — the application falls back to its cache — but details that were supplied
/// must connect too, or a typo would be stored and only discovered later, on a screen that says the plant system is
/// unreachable.
/// </para>
/// <para>
/// <b>The view model decides; the page does the asking.</b> It holds the fields and the proof, and reports that the
/// details are kept. Carrying the launch on is the page's job, because that needs the launch pipeline the page was
/// handed.
/// </para>
/// </remarks>
public sealed partial class ConnectionSetupViewModel : ObservableObject
{
    private readonly IConnectionProbe _probe;
    private readonly IConnectionProfileStore _store;
    private readonly IVisualVerdictPrimer _verdictPrimer;

    [ObservableProperty]
    public partial string MySqlServer { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string MySqlPort { get; set; } = "3306";

    [ObservableProperty]
    public partial string MySqlUser { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string MySqlPassword { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string VisualServer { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string VisualDatabase { get; set; } = ConnectionProfile.DefaultVisualDatabase;

    [ObservableProperty]
    public partial string VisualUser { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string VisualPassword { get; set; } = string.Empty;

    /// <summary>
    /// Whether this computer does not use Infor Visual at all.
    /// </summary>
    /// <remarks>
    /// Blank Visual details are not an answer on their own. This is what makes them one, so a computer that genuinely
    /// has no Infor Visual stops being asked, and one whose form was left half filled is asked again.
    /// </remarks>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEditVisualFields))]
    public partial bool InforVisualNotUsed { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    public partial string StatusMessage { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStatusAFailure))]
    public partial bool StatusIsFailure { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    public partial bool IsBusy { get; set; }

    /// <summary>Whether the Infor Visual fields may be typed into.</summary>
    public bool CanEditVisualFields => CanEdit && !InforVisualNotUsed;

    /// <summary>Creates the view model over the probe and the store the launch was given.</summary>
    /// <param name="probe">Proves the details by connecting with them.</param>
    /// <param name="store">Keeps the details once they have answered.</param>
    /// <param name="verdictPrimer">Re-settles the Infor Visual verdict once a login has been supplied.</param>
    public ConnectionSetupViewModel(
        IConnectionProbe probe,
        IConnectionProfileStore store,
        IVisualVerdictPrimer verdictPrimer)
    {
        ArgumentNullException.ThrowIfNull(probe);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(verdictPrimer);

        _probe = probe;
        _store = store;
        _verdictPrimer = verdictPrimer;

        // A second visit — the one that happens when the Infor Visual question was never answered — shows what is
        // already kept, so the person adds the missing part instead of retyping a connection that already works.
        if (store.Load() is { } stored)
        {
            MySqlServer = stored.MySqlServer;
            MySqlPort = stored.MySqlPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
            MySqlUser = stored.MySqlUser;
            MySqlPassword = stored.MySqlPassword;
            VisualServer = stored.VisualServer;
            VisualDatabase = stored.VisualDatabase;
            VisualUser = stored.VisualUser;
            VisualPassword = stored.VisualPassword;
            InforVisualNotUsed = stored.InforVisualDeclined;
        }
    }

    /// <summary>Whether there is anything to show under the form.</summary>
    public bool HasStatus => !string.IsNullOrWhiteSpace(StatusMessage);

    /// <summary>Whether what is shown is a failure rather than a success.</summary>
    public bool IsStatusAFailure => StatusIsFailure;

    /// <summary>Whether the fields may be typed into, which they may not be while a proof is running.</summary>
    public bool CanEdit => !IsBusy;

    /// <summary>
    /// Raised once the details are kept, which is the page's cue to carry the launch on.
    /// </summary>
    /// <remarks>
    /// Resuming needs the launch pipeline the page was handed, so the view model reports what happened rather
    /// than doing it.
    /// </remarks>
    public event EventHandler? DetailsKept;

    /// <summary>
    /// Proves the details and keeps them when both systems answered.
    /// </summary>
    /// <param name="cancellationToken">Cancels a proof that is still running.</param>
    /// <returns>True when the details were kept, so the caller may carry the launch on.</returns>
    public async Task<bool> ProveAndSaveAsync(CancellationToken cancellationToken)
    {
        if (IsBusy)
        {
            return false;
        }

        if (!TryReadProfile(out var profile, out var problem))
        {
            ShowFailure(problem);

            return false;
        }

        IsBusy = true;
        StatusIsFailure = false;
        StatusMessage = "Checking the details by connecting…";

        try
        {
            var records = await _probe.ProbeRecordsStoreAsync(profile, cancellationToken).ConfigureAwait(true);
            if (!records.Succeeded)
            {
                ShowFailure(records.Message);

                return false;
            }

            var visualProved = string.Empty;
            if (profile.HasVisual)
            {
                var visual = await _probe.ProbeInforVisualAsync(profile, cancellationToken).ConfigureAwait(true);
                if (!visual.Succeeded)
                {
                    ShowFailure(visual.Message);

                    return false;
                }

                visualProved = " " + visual.Message;
            }
            else if (profile.InforVisualDeclined)
            {
                visualProved = " This computer is set not to use Infor Visual, so the application works from its cache.";
            }

            _store.Save(profile);

            // The verdict was settled at startup, when there was no Infor Visual login to reach with, so it still
            // says "cached". Priming it now is what makes the indicator tell the truth in this run: retrying the
            // launch does not reach the priming step, because a launch with nobody signed in stops at the sign-in
            // surface first — which is why the message used to survive until a restart (reported 2026-11-30).
            if (profile.HasVisual)
            {
                await _verdictPrimer.RefreshAsync(cancellationToken).ConfigureAwait(true);
            }

            StatusIsFailure = false;
            StatusMessage = records.Message + visualProved;

            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            ShowFailure($"The details could not be kept: {exception.Message}");

            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Proves the details and reports that they are kept, so the page can carry the launch on.
    /// </summary>
    /// <remarks>
    /// The generator names this <c>ContinueCommand</c>: a trailing <c>Async</c> is stripped.
    /// </remarks>
    [RelayCommand]
    private async Task ContinueAsync()
    {
        if (await ProveAndSaveAsync(CancellationToken.None))
        {
            DetailsKept?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Reads what was typed into a profile, or states which field is missing.</summary>
    private bool TryReadProfile(out ConnectionProfile profile, out string problem)
    {
        profile = new ConnectionProfile();

        var port = 0;
        if (!int.TryParse(MySqlPort?.Trim(), out port) || port < 1 || port > 65535)
        {
            problem = "The port must be a number between 1 and 65535.";

            return false;
        }

        var candidate = new ConnectionProfile
        {
            MySqlServer = MySqlServer?.Trim() ?? string.Empty,
            MySqlPort = port,
            MySqlUser = MySqlUser?.Trim() ?? string.Empty,
            MySqlPassword = MySqlPassword ?? string.Empty,
            VisualServer = InforVisualNotUsed ? string.Empty : VisualServer?.Trim() ?? string.Empty,
            VisualDatabase = string.IsNullOrWhiteSpace(VisualDatabase)
                ? ConnectionProfile.DefaultVisualDatabase
                : VisualDatabase.Trim(),
            VisualUser = InforVisualNotUsed ? string.Empty : VisualUser?.Trim() ?? string.Empty,
            VisualPassword = InforVisualNotUsed ? string.Empty : VisualPassword ?? string.Empty,
            InforVisualDeclined = InforVisualNotUsed
        };

        if (!candidate.HasRecordsStore)
        {
            problem = "The records store needs a host, a port and a user name.";

            return false;
        }

        // Blank Visual details used to be accepted as though they were an answer, which saved a half-filled
        // configuration and left the application on its cache for ever. Now the form asks for the login or for the
        // decision that this computer has none.
        if (!candidate.HasInforVisualAnswer)
        {
            problem = "Enter the Infor Visual host, user name and password, or tick that this computer does not use "
                + "Infor Visual. Live plant data needs the login.";

            return false;
        }

        // Half a Visual login is a mistake worth naming here rather than a machine that silently falls back to its
        // cache for ever because a password field was left blank.
        if (!candidate.HasVisual
            && (!string.IsNullOrWhiteSpace(candidate.VisualServer) || !string.IsNullOrWhiteSpace(candidate.VisualUser)))
        {
            problem = "Infor Visual needs both a host and a user name, or neither if this computer does not use it.";

            return false;
        }

        profile = candidate;
        problem = string.Empty;

        return true;
    }

    private void ShowFailure(string message)
    {
        StatusIsFailure = true;
        StatusMessage = message;
    }
}
