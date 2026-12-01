using Microsoft.VisualStudio.TestTools.UnitTesting;

using MySqlConnector;

using MTM_Waitlist.Module_Startup.Models;
using MTM_Waitlist.Module_Startup.Services;

namespace MTM_Waitlist.Tests.Module_Startup.Services;

/// <summary>
/// The first-run connection: what is kept, where, and what is never printed.
/// </summary>
/// <remarks>
/// The profile is the one thing on a computer that holds a password, so these cases pin three things the rest of
/// the launch relies on: the connection string is the one the data-access seam already reads, the file it is kept
/// in is encrypted for this account, and no message this type can produce carries a credential.
/// </remarks>
[TestClass]
public sealed class ConnectionProfileTests
{
    private static readonly string[] s_environmentNames =
    [
        "MTM_WAITLIST_DB_CONNECTION_STRING",
        "INFOR_VISUAL_SQL_SERVER",
        "INFOR_VISUAL_SQL_DATABASE",
        "INFOR_VISUAL_SQL_USER",
        "INFOR_VISUAL_SQL_PASSWORD",
    ];

    private readonly Dictionary<string, string?> _originalEnvironment = new(StringComparer.Ordinal);
    private string _path = string.Empty;

    [TestInitialize]
    public void TestInitialize()
    {
        foreach (var name in s_environmentNames)
        {
            _originalEnvironment[name] = Environment.GetEnvironmentVariable(name);
        }

        _path = Path.Combine(Path.GetTempPath(), "mtm-connection-" + Guid.NewGuid().ToString("N")[..8], "connection.json");
    }

    [TestCleanup]
    public void TestCleanup()
    {
        foreach (var entry in _originalEnvironment)
        {
            Environment.SetEnvironmentVariable(entry.Key, entry.Value);
        }

        var folder = Path.GetDirectoryName(_path);
        if (folder is not null && Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void Service_ConnectionProfileTests_TheRecordsConnection_IsTheOneTheStoreSeamReads()
    {
        var connection = Sample().RecordsConnectionString;

        StringAssert.Contains(connection, "Server=172.16.1.104");
        StringAssert.Contains(connection, "Port=3306");
        StringAssert.Contains(connection, "Database=mtm_waitlist");
        StringAssert.Contains(connection, "User ID=root");
        StringAssert.Contains(connection, "Password=secret", "the password has to reach the store or it cannot sign in");
        Assert.IsTrue(
            new MySqlConnectionStringBuilder(connection).AllowPublicKeyRetrieval,
            "the seam reads the string back, so the option has to survive its own rendering");
    }

    /// <summary>
    /// A password is never allowed to become another keyword in the string it is written into.
    /// </summary>
    /// <remarks>
    /// Composing the string by hand put whatever was typed straight after `Password=`, so a password containing
    /// `;` or `=` silently changed the connection — the store then refused a login whose password was correct.
    /// </remarks>
    [TestMethod]
    public void Service_ConnectionProfileTests_APasswordWithSeparators_IsReadBackUnchanged()
    {
        var profile = new ConnectionProfile
        {
            MySqlServer = "172.16.1.104",
            MySqlPort = 3306,
            MySqlUser = "root",
            MySqlPassword = "a;b=c;Server=hijacked",
        };

        var readBack = new MySqlConnectionStringBuilder(profile.RecordsConnectionString);

        Assert.AreEqual("a;b=c;Server=hijacked", readBack.Password);
        Assert.AreEqual("172.16.1.104", readBack.Server);
    }

    [TestMethod]
    public void Service_ConnectionProfileTests_WhenPrinted_NoCredentialAppears()
    {
        var profile = Sample();

        var printed = profile.ToString();

        StringAssert.Contains(printed, "172.16.1.104");
        StringAssert.Contains(printed, "VISUAL");
        Assert.IsFalse(printed.Contains("secret", StringComparison.Ordinal), "a password reached the profile's own text");
        Assert.IsFalse(
            profile.WithoutSecrets().ToString().Contains("secret", StringComparison.Ordinal),
            "a password survived the blanked copy");
    }

    [TestMethod]
    public void Service_ConnectionProfileTests_HalfAVisualLogin_IsNotACompleteOne()
    {
        var half = new ConnectionProfile { VisualServer = "VISUAL", VisualUser = string.Empty };

        Assert.IsFalse(half.HasVisual, "a host with no user is not a login");
    }

    /// <summary>
    /// Blank Infor Visual details are not an answer until the person says so.
    /// </summary>
    /// <remarks>
    /// This is the defect reported on 2026-11-30: a profile was saved with only the records store filled in, it was
    /// counted as complete, and the application then showed "cache data in use" on a machine whose plant system was
    /// reachable — with no page left that could add the login.
    /// </remarks>
    [TestMethod]
    public void Service_ConnectionProfileTests_RecordsStoreAlone_IsNotACompleteAnswer()
    {
        var unanswered = new ConnectionProfile { MySqlServer = "172.16.1.104", MySqlUser = "root" };

        Assert.IsTrue(unanswered.HasRecordsStore);
        Assert.IsFalse(unanswered.HasInforVisualAnswer, "blank Visual details are not a decision");
        Assert.IsFalse(unanswered.IsComplete, "the connection page must be able to ask again");
    }

    [TestMethod]
    public void Service_ConnectionProfileTests_StatingThatVisualIsNotUsed_CompletesTheAnswer()
    {
        var declared = new ConnectionProfile
        {
            MySqlServer = "172.16.1.104",
            MySqlUser = "root",
            InforVisualDeclined = true
        };

        Assert.IsTrue(declared.HasInforVisualAnswer);
        Assert.IsTrue(declared.IsComplete, "a stated decision is an answer, so the person is not asked again");
        StringAssert.Contains(declared.ToString(), "not used on this computer");
    }

    [TestMethod]
    public void Service_ConnectionProfileStoreTests_SaveThenLoad_ReturnsWhatWasSupplied()
    {
        var store = new ConnectionProfileStore(_path);

        Assert.IsFalse(store.HasStoredProfile, "an empty folder reported a profile");
        Assert.IsNull(store.Load());

        store.Save(Sample());

        Assert.IsTrue(store.HasStoredProfile);

        var loaded = store.Load();

        Assert.IsNotNull(loaded);
        Assert.AreEqual("172.16.1.104", loaded.MySqlServer);
        Assert.AreEqual("secret", loaded.MySqlPassword);
        Assert.AreEqual("VISUAL", loaded.VisualServer);
        Assert.AreEqual("SHOP", loaded.VisualPassword);
    }

    [TestMethod]
    public void Service_ConnectionProfileStoreTests_TheFileOnDiskCarriesNoReadableCredential()
    {
        var store = new ConnectionProfileStore(_path);

        store.Save(Sample());

        var raw = File.ReadAllText(_path);

        Assert.IsFalse(raw.Contains("secret", StringComparison.Ordinal), "the MySQL password is readable in the file");
        Assert.IsFalse(raw.Contains("SHOP", StringComparison.Ordinal), "the Visual password is readable in the file");
        Assert.IsFalse(raw.Contains("172.16.1.104", StringComparison.Ordinal), "the host is readable in the file");
    }

    [TestMethod]
    public void Service_ConnectionProfileStoreTests_Save_AppliesWhatTheLaunchReads()
    {
        var store = new ConnectionProfileStore(_path);

        store.Save(Sample());

        // Process scope, because the launch, the store seam and the Visual provider all read it this run.
        StringAssert.Contains(
            Environment.GetEnvironmentVariable("MTM_WAITLIST_DB_CONNECTION_STRING") ?? string.Empty,
            "Database=mtm_waitlist");
        Assert.AreEqual("VISUAL", Environment.GetEnvironmentVariable("INFOR_VISUAL_SQL_SERVER"));
        Assert.AreEqual("SHOP2", Environment.GetEnvironmentVariable("INFOR_VISUAL_SQL_USER"));
        Assert.AreEqual("SHOP", Environment.GetEnvironmentVariable("INFOR_VISUAL_SQL_PASSWORD"));
    }

    [TestMethod]
    public void Service_ConnectionProfileStoreTests_ApplyStoredProfile_ReportsWhenThereIsNothingToApply()
    {
        var store = new ConnectionProfileStore(_path);

        Assert.IsFalse(store.ApplyStoredProfile(), "a computer with no profile cannot have one applied");

        store.Save(Sample());

        Assert.IsTrue(store.ApplyStoredProfile());
    }

    [TestMethod]
    public void Service_ConnectionProfileStoreTests_Clear_RemovesWhatSaveKept()
    {
        var store = new ConnectionProfileStore(_path);

        store.Save(Sample());
        store.Clear();

        Assert.IsFalse(store.HasStoredProfile, "the profile survived being cleared");
    }

    [TestMethod]
    public void Service_ConnectionProfileStoreTests_AFileThatCannotBeRead_IsTreatedAsNone()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, "not a protected payload");

        var store = new ConnectionProfileStore(_path);

        Assert.IsNull(store.Load(), "an unreadable file must ask the person again rather than fail the launch");
    }

    private static ConnectionProfile Sample() => new()
    {
        MySqlServer = "172.16.1.104",
        MySqlPort = 3306,
        MySqlUser = "root",
        MySqlPassword = "secret",
        VisualServer = "VISUAL",
        VisualDatabase = "MTMFG",
        VisualUser = "SHOP2",
        VisualPassword = "SHOP"
    };
}
