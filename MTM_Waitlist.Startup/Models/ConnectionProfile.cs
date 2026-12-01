namespace MTM_Waitlist.Module_Startup.Models;

/// <summary>
/// The connection details a person supplies the first time this computer runs, before anything else can happen.
/// </summary>
/// <remarks>
/// <para>
/// <b>Two systems, one page.</b> The records store is what the launch cannot run without: nothing can be read, and
/// nobody can sign in, until it answers. Infor Visual is what live reads and the cache refresh need, and the
/// application falls back to the mirror without it, so its details are asked for on the same page and may be left
/// out — but when they are supplied they are proved by connecting before they are kept.
/// </para>
/// <para>
/// <b>This type carries credentials, so it never prints them.</b> <see cref="ToString"/> names the hosts and the
/// users only. The password fields are read by the store that encrypts them and by the connection strings built
/// here, and nothing else.
/// </para>
/// </remarks>
public sealed class ConnectionProfile
{
    /// <summary>The records store every read and every sign-in goes through.</summary>
    public const string RecordsDatabase = "mtm_waitlist";

    /// <summary>What the Infor Visual login is proved by when no database was typed.</summary>
    public const string DefaultVisualDatabase = "MTMFG";

    /// <summary>The MySQL host the records store lives on.</summary>
    public string MySqlServer { get; init; } = string.Empty;

    /// <summary>The MySQL port, <c>3306</c> unless the site says otherwise.</summary>
    public int MySqlPort { get; init; } = 3306;

    /// <summary>The MySQL login.</summary>
    public string MySqlUser { get; init; } = string.Empty;

    /// <summary>The MySQL password. Never printed, never logged.</summary>
    public string MySqlPassword { get; init; } = string.Empty;

    /// <summary>The Infor Visual host, or blank when this computer does not use it.</summary>
    public string VisualServer { get; init; } = string.Empty;

    /// <summary>The Infor Visual database, <c>MTMFG</c> unless the site says otherwise.</summary>
    public string VisualDatabase { get; init; } = DefaultVisualDatabase;

    /// <summary>The Infor Visual login.</summary>
    public string VisualUser { get; init; } = string.Empty;

    /// <summary>The Infor Visual password. Never printed, never logged.</summary>
    public string VisualPassword { get; init; } = string.Empty;

    /// <summary>
    /// Whether the person said this computer does not use Infor Visual at all.
    /// </summary>
    /// <remarks>
    /// Blank Visual details are ambiguous on their own: they can mean "this site has no Infor Visual" or "the form
    /// was left half filled". Without this flag the second case was saved as though it were answered, the application
    /// ran on its cache, and the page could never be reached again to put it right (reported 2026-11-30). A profile
    /// is only complete when the login was supplied or this was ticked.
    /// </remarks>
    public bool InforVisualDeclined { get; init; }

    /// <summary>
    /// Whether the Infor Visual question has an answer: either a login, or a stated decision not to use it.
    /// </summary>
    public bool HasInforVisualAnswer => HasVisual || InforVisualDeclined;

    /// <summary>Whether this profile answers everything the connection page asks.</summary>
    public bool IsComplete => HasRecordsStore && HasInforVisualAnswer;

    /// <summary>Whether the records store details are complete enough to open a connection with.</summary>
    public bool HasRecordsStore =>
        !string.IsNullOrWhiteSpace(MySqlServer)
        && !string.IsNullOrWhiteSpace(MySqlUser)
        && MySqlPort > 0;

    /// <summary>Whether Infor Visual details were supplied at all.</summary>
    public bool HasVisual =>
        !string.IsNullOrWhiteSpace(VisualServer)
        && !string.IsNullOrWhiteSpace(VisualUser);

    /// <summary>
    /// The records store connection, written the way the data-access seam reads it from the environment.
    /// </summary>
    public string RecordsConnectionString
    {
        get
        {
            // Built through the builder rather than by hand: a password containing ';' or '=' would otherwise
            // land in the string as another keyword and break the connection it is meant to open.
            var builder = new MySqlConnector.MySqlConnectionStringBuilder
            {
                Server = MySqlServer.Trim(),
                Port = (uint)MySqlPort,
                Database = RecordsDatabase,
                UserID = MySqlUser.Trim(),
                Password = MySqlPassword,
                AllowPublicKeyRetrieval = true
            };

            return builder.ConnectionString;
        }
    }

    /// <summary>A copy of this profile with the two passwords blanked, for anything that only wants the shape.</summary>
    public ConnectionProfile WithoutSecrets() => new()
    {
        MySqlServer = MySqlServer,
        MySqlPort = MySqlPort,
        MySqlUser = MySqlUser,
        MySqlPassword = string.Empty,
        VisualServer = VisualServer,
        VisualDatabase = VisualDatabase,
        VisualUser = VisualUser,
        VisualPassword = string.Empty,
        InforVisualDeclined = InforVisualDeclined
    };

    /// <summary>What this computer's connection is, in the reader's words, with no credential in it.</summary>
    public override string ToString() =>
        $"Records: {MySqlUser}@{MySqlServer}:{MySqlPort}"
        + (HasVisual
            ? $"; Infor Visual: {VisualUser}@{VisualServer}/{VisualDatabase}"
            : InforVisualDeclined ? "; Infor Visual: not used on this computer" : "; Infor Visual: not answered");
}
