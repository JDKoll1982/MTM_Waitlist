using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using MTM_Waitlist.Module_Startup.Models;

namespace MTM_Waitlist.Module_Startup.Services;

/// <summary>
/// Keeps this computer's connection details, encrypted for the account that supplied them, and hands them to the
/// process so the launch can use them.
/// </summary>
/// <remarks>
/// <para>
/// <b>The file is per computer and per account, and it is not in the repository.</b> It lives under
/// <c>%LOCALAPPDATA%\MTM_Waitlist\</c> and is encrypted with DPAPI at <see cref="DataProtectionScope.CurrentUser"/>,
/// so another account on the same machine cannot read it and a copy of it is worthless elsewhere. That is what
/// makes it safe to hold a password at all: nothing is written to <c>appsettings.json</c>, which ships in the
/// repository and is replaced by every build.
/// </para>
/// <para>
/// <b>Saving also applies.</b> A saved profile is written to this process's environment in the same call, using the
/// variable names the data-access seam already prefers. A launch that has just been given a connection therefore
/// uses it immediately, and the next launch loads it from the file before the pipeline runs.
/// </para>
/// </remarks>
public interface IConnectionProfileStore
{
    /// <summary>Whether this computer has a stored profile that could be read.</summary>
    bool HasStoredProfile { get; }

    /// <summary>
    /// Reads this computer's stored profile, or <c>null</c> when there is none or it cannot be decrypted.
    /// </summary>
    ConnectionProfile? Load();

    /// <summary>Encrypts and keeps the profile, and applies it to this process.</summary>
    /// <param name="profile">What the person supplied, already proved by connecting.</param>
    void Save(ConnectionProfile profile);

    /// <summary>
    /// Applies the stored profile to this process's environment, if there is one, and reports whether it did.
    /// </summary>
    bool ApplyStoredProfile();

    /// <summary>Removes this computer's stored profile. The environment is left as it is.</summary>
    void Clear();
}

/// <inheritdoc />
internal sealed class ConnectionProfileStore : IConnectionProfileStore
{
    /// <summary>The folder this computer's own settings live in, beside the application's other local state.</summary>
    internal static string DefaultFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MTM_Waitlist");

    /// <summary>The file the encrypted profile is kept in.</summary>
    internal const string FileName = "connection.json";

    /// <summary>
    /// Extra entropy mixed into the encryption, so a blob lifted from one place cannot be decrypted as another
    /// application's data with the same account.
    /// </summary>
    private static readonly byte[] s_entropy = Encoding.UTF8.GetBytes("MTM_Waitlist.ConnectionProfile.v1");

    private readonly string _path;

    public ConnectionProfileStore()
        : this(Path.Combine(DefaultFolder, FileName))
    {
    }

    internal ConnectionProfileStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        _path = path;
    }

    /// <inheritdoc />
    public bool HasStoredProfile => Load() is not null;

    /// <inheritdoc />
    public ConnectionProfile? Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return null;
            }

            var cipher = File.ReadAllBytes(_path);
            var plain = ProtectedData.Unprotect(cipher, s_entropy, DataProtectionScope.CurrentUser);

            return JsonSerializer.Deserialize<ConnectionProfile>(plain);
        }
        catch (Exception)
        {
            // A profile that cannot be read is treated as absent: the person is asked again rather than shown a
            // launch that fails somewhere further on with a message about a file they did not know about.
            return null;
        }
    }

    /// <inheritdoc />
    public void Save(ConnectionProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);

        var plain = JsonSerializer.SerializeToUtf8Bytes(profile);
        var cipher = ProtectedData.Protect(plain, s_entropy, DataProtectionScope.CurrentUser);

        File.WriteAllBytes(_path, cipher);

        Apply(profile);
    }

    /// <inheritdoc />
    public bool ApplyStoredProfile()
    {
        if (Load() is not { } profile)
        {
            return false;
        }

        Apply(profile);

        return true;
    }

    /// <inheritdoc />
    public void Clear()
    {
        try
        {
            if (File.Exists(_path))
            {
                File.Delete(_path);
            }
        }
        catch (Exception)
        {
            // Best effort: a profile that cannot be deleted is replaced by the next save.
        }
    }

    /// <summary>
    /// Writes the profile into this process's environment, under the names the data-access seam already reads.
    /// </summary>
    /// <remarks>
    /// Process scope on purpose. The launch, the store seam and the Visual provider all read
    /// <see cref="Environment.GetEnvironmentVariable(string)"/> during this run, and writing at User scope would
    /// only be picked up by the next launch — a person who has just supplied a working connection would still be
    /// told the store is unconfigured.
    /// </remarks>
    private static void Apply(ConnectionProfile profile)
    {
        if (profile.HasRecordsStore)
        {
            SetEnvironment("MTM_WAITLIST_DB_CONNECTION_STRING", profile.RecordsConnectionString);
        }

        if (!profile.HasVisual)
        {
            return;
        }

        SetEnvironment("INFOR_VISUAL_SQL_SERVER", profile.VisualServer);
        SetEnvironment(
            "INFOR_VISUAL_SQL_DATABASE",
            string.IsNullOrWhiteSpace(profile.VisualDatabase) ? ConnectionProfile.DefaultVisualDatabase : profile.VisualDatabase);
        SetEnvironment("INFOR_VISUAL_SQL_USER", profile.VisualUser);
        SetEnvironment("INFOR_VISUAL_SQL_PASSWORD", profile.VisualPassword);
    }

    private static void SetEnvironment(string name, string value) =>
        Environment.SetEnvironmentVariable(name, value, EnvironmentVariableTarget.Process);
}
