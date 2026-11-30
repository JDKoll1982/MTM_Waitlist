using Microsoft.Data.SqlClient;

using MTM_Waitlist.Module_Startup.Models;
using MTM_Waitlist.Module_Core.Models;

using MySqlConnector;

namespace MTM_Waitlist.Module_Startup.Services;

/// <summary>Whether a supplied set of details actually reached the system it names.</summary>
/// <param name="Succeeded">True when the connection opened and answered.</param>
/// <param name="Message">What to tell the person, in their words, whether it worked or not.</param>
public sealed record ConnectionProbeResult(bool Succeeded, string Message)
{
    /// <summary>The answer for a connection that opened and answered.</summary>
    /// <param name="message">What was reached, named for a reader.</param>
    public static ConnectionProbeResult Success(string message) => new(true, message);

    /// <summary>The answer for a connection that did not.</summary>
    /// <param name="message">Why it did not, and what to check.</param>
    public static ConnectionProbeResult Failure(string message) => new(false, message);
}

/// <summary>
/// Proves a set of connection details by connecting with them, before anything keeps them.
/// </summary>
/// <remarks>
/// <para>
/// <b>Proved, never assumed.</b> A page that accepted a typo and saved it would leave the person with a launch that
/// refuses on the next start and no way to tell which of the six fields was wrong. So each system is asked for one
/// answer of its own and the page only keeps details that both answered.
/// </para>
/// <para>
/// <b>A refusal names the field's purpose, not its value.</b> The message a failure carries is written for the
/// person at the machine; no credential is ever part of it.
/// </para>
/// </remarks>
public interface IConnectionProbe
{
    /// <summary>Opens the records store with these details and reports what happened.</summary>
    Task<ConnectionProbeResult> ProbeRecordsStoreAsync(ConnectionProfile profile, CancellationToken cancellationToken);

    /// <summary>Opens Infor Visual with these details, or reports why it could not be reached.</summary>
    Task<ConnectionProbeResult> ProbeInforVisualAsync(ConnectionProfile profile, CancellationToken cancellationToken);
}

/// <inheritdoc />
internal sealed class ConnectionProbe : IConnectionProbe
{
    /// <summary>How long a proof may take before it is reported as a failure.</summary>
    private const int ConnectTimeoutSeconds = 10;

    /// <inheritdoc />
    public async Task<ConnectionProbeResult> ProbeRecordsStoreAsync(
        ConnectionProfile profile,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(profile);

        if (!profile.HasRecordsStore)
        {
            return ConnectionProbeResult.Failure("The records store needs a host, a port and a user name.");
        }

        try
        {
            var builder = new MySqlConnectionStringBuilder(profile.RecordsConnectionString)
            {
                ConnectionTimeout = ConnectTimeoutSeconds
            };

            await using var connection = new MySqlConnection(builder.ConnectionString);
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

            // Opening is the proof: the host, port, login and database have all been accepted, and a database that
            // does not exist fails here. Nothing further is asked of the server, so no statement text lives in the
            // application (constitution III) — and a probe is the one caller that cannot go through a stored
            // procedure, because it runs before anything is known to be reachable.
            return ConnectionProbeResult.Success(
                $"The records store answered as '{profile.MySqlUser}' on {profile.MySqlServer}:{profile.MySqlPort}.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (MySqlException exception)
        {
            return ConnectionProbeResult.Failure($"The records store did not answer: {exception.Message}");
        }
        catch (Exception exception)
        {
            return ConnectionProbeResult.Failure($"The records store could not be opened: {exception.Message}");
        }
    }

    /// <inheritdoc />
    public async Task<ConnectionProbeResult> ProbeInforVisualAsync(
        ConnectionProfile profile,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(profile);

        if (!profile.HasVisual)
        {
            return ConnectionProbeResult.Failure("Infor Visual needs a host and a user name.");
        }

        try
        {
            var builder = new SqlConnectionStringBuilder
            {
                DataSource = profile.VisualServer,
                InitialCatalog = string.IsNullOrWhiteSpace(profile.VisualDatabase)
                    ? ConnectionProfile.DefaultVisualDatabase
                    : profile.VisualDatabase,
                UserID = profile.VisualUser,
                Password = profile.VisualPassword,
                Encrypt = false,
                TrustServerCertificate = true,
                ConnectTimeout = ConnectTimeoutSeconds
            };

            await using var connection = new SqlConnection(builder.ConnectionString);
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

            // As with the records store: a connection that opened has proved the server, the database and the login,
            // so no statement is sent. That keeps the probe free of inline SQL and works before anything is known to
            // be reachable.
            return ConnectionProbeResult.Success(
                $"Infor Visual answered as '{profile.VisualUser}' on {profile.VisualServer}.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (SqlException exception)
        {
            return ConnectionProbeResult.Failure($"Infor Visual did not answer: {exception.Message}");
        }
        catch (Exception exception)
        {
            return ConnectionProbeResult.Failure($"Infor Visual could not be opened: {exception.Message}");
        }
    }
}

/// <summary>
/// Whether this computer has a connection for the launch, asked before the launch decides what to show.
/// </summary>
/// <remarks>
/// <para>
/// <b>"Still at the default values" is answered here, once.</b> The application ships every connection value blank
/// (SEC-001), so a computer that has never been given one has nothing anywhere: no stored profile, no process
/// variable and nothing in its saved settings. That is the state this answers for.
/// </para>
/// <para>
/// <b>The launch's own requirement is reused rather than restated.</b> <see cref="ConfigurationRequirement"/> already
/// knows the variable names and their precedence; a second copy of that rule here would be the one that drifts.
/// </para>
/// </remarks>
public interface IConnectionSetupRequirement
{
    /// <summary>Whether this computer can reach the records store without being asked for its details.</summary>
    bool IsSatisfied();
}

/// <inheritdoc />
internal sealed class ConnectionSetupRequirement : IConnectionSetupRequirement
{
    private readonly IConnectionProfileStore _store;
    private readonly Microsoft.Extensions.Options.IOptions<WaitlistDatabaseOptions> _savedSettings;

    public ConnectionSetupRequirement(
        IConnectionProfileStore store,
        Microsoft.Extensions.Options.IOptions<WaitlistDatabaseOptions> savedSettings)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(savedSettings);

        _store = store;
        _savedSettings = savedSettings;
    }

    /// <inheritdoc />
    public bool IsSatisfied()
    {
        // A stored profile answers for itself, and it is only an answer when the Infor Visual question was answered
        // too: a login, or a stated decision not to use it. A profile saved with that question blank used to count as
        // complete, which left the application on its cache with no page that could put it right (2026-11-30).
        if (_store.Load() is { } stored)
        {
            return stored.IsComplete;
        }

        // No profile at all: this machine was configured some other way — an environment variable set by hand or by
        // an installer — and there is nothing here to judge its Infor Visual settings by.
        return ConfigurationRequirement.WaitlistStore(_savedSettings.Value).IsSatisfied;
    }
}
