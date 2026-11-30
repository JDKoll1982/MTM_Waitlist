namespace MTM_Waitlist.Module_Shared.Helpers;

/// <summary>
/// Where the local picture cache lives, what may go in it, and the one rule that decides whether a picture has to
/// be copied again.
/// </summary>
/// <remarks>
/// <para>
/// The application reads its pictures from the share, and a share can be slow, busy or briefly absent. The cache
/// is the local copy every screen draws from, refreshed at startup. This is the same arrangement the MTM Receiving
/// Application uses for Dunnage pictures
/// (<c>Module_Dunnage/Helpers/Helper_DunnageImagePaths.cs</c> and <c>Services/Service_DunnageImageStorage.cs</c>),
/// narrowed to the two sources this application reads: the waitlist picture root and the Dunnage image root.
/// </para>
/// <para>
/// Both sources keep their own folder under <see cref="LocalCacheRoot"/>, so the same file name in the two trees
/// cannot collide, and so one source being unreachable cannot disturb the other's copies.
/// </para>
/// </remarks>
public static class ImageCachePaths
{
    /// <summary>The folder under the application's local data that holds every cached picture.</summary>
    public const string CacheFolderName = "ImageCache";

    /// <summary>The cache folder holding the waitlist picture tree.</summary>
    public const string WaitlistFolderName = "waitlist";

    /// <summary>The cache folder holding the Dunnage picture tree.</summary>
    public const string DunnageFolderName = "dunnage";

    /// <summary>
    /// The extensions a picture can have. The cache carries only these, exactly as the image screens accept only
    /// these, so a stray file on the share is neither copied nor counted as something to keep.
    /// </summary>
    public static readonly IReadOnlyList<string> SupportedExtensions = (string[])[".png", ".jpg", ".jpeg"];

    /// <summary>
    /// A sub-folder the application owns for its own working files. It is never mirrored in the other direction:
    /// a working file left behind must not be mistaken for a picture, and must not be deleted as an orphan.
    /// </summary>
    public const string TempFolderName = "Temp";

    /// <summary>
    /// The cache folder this application uses when nobody has chosen another one:
    /// <c>%LOCALAPPDATA%\MTM_Waitlist\ImageCache</c>.
    /// </summary>
    /// <remarks>
    /// Per-user local application data rather than a folder beside the executable: the install folder is not
    /// writable for every account that runs the app, and an application update must not take the cache with it.
    /// </remarks>
    public static string DefaultCacheRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MTM_Waitlist",
        CacheFolderName);

    private static string? s_configuredCacheRoot;

    /// <summary>
    /// The root of the local cache: the configured folder when one has been set, and
    /// <see cref="DefaultCacheRoot"/> when none has.
    /// </summary>
    public static string LocalCacheRoot =>
        string.IsNullOrWhiteSpace(s_configuredCacheRoot) ? DefaultCacheRoot : s_configuredCacheRoot!;

    /// <summary>
    /// Adopts the configured cache folder, so every path this class builds agrees with the setting the IT
    /// Department or a Developer chose.
    /// </summary>
    /// <param name="configuredCacheRoot">The configured folder, or null or blank for the default.</param>
    /// <remarks>
    /// <para>
    /// Configured in one place at startup, before anything reads the cache, which is the same arrangement the
    /// Dunnage image root uses (<c>DunnageImagePathResolver.ConfigureRootFolder</c>).
    /// </para>
    /// <para>
    /// The configured value is expanded and then required to be absolute. A folder written as
    /// <c>%LOCALAPPDATA%\MTM_Waitlist\ImageCache</c> is a <b>relative</b> path as far as the file system is
    /// concerned, so taking it literally creates a folder <i>named</i> <c>%LOCALAPPDATA%</c> wherever the
    /// application happened to be started from — the cache lands beside the executable instead of in the
    /// account's own local application data, and the store's shared setting is what promises the latter. That is
    /// not hypothetical: it is how 156 cached pictures came to be committed to this repository under
    /// <c>%LOCALAPPDATA%/MTM_Waitlist/ImageCache</c>.
    /// </para>
    /// </remarks>
    public static void SetCacheRoot(string? configuredCacheRoot) =>
        s_configuredCacheRoot = string.IsNullOrWhiteSpace(configuredCacheRoot)
            ? null
            : ExpandConfiguredCacheRoot(configuredCacheRoot);

    /// <summary>
    /// Expands the environment variables in a configured cache folder, and answers the shipped default when what
    /// is left is not an absolute folder.
    /// </summary>
    /// <param name="configuredCacheRoot">The configured folder as it was written.</param>
    /// <returns>An absolute folder, or <see cref="DefaultCacheRoot"/>.</returns>
    private static string ExpandConfiguredCacheRoot(string configuredCacheRoot)
    {
        var expanded = Environment.ExpandEnvironmentVariables(configuredCacheRoot.Trim());

        // A variable that could not be resolved leaves its percent signs behind, and anything not rooted gets
        // resolved against the working directory — which is the defect this guards against. Both take the default:
        // an unexpected folder in the right place beats a correct-looking folder beside the executable.
        return expanded.Contains('%') || Path.IsPathFullyQualified(expanded) is false
            ? DefaultCacheRoot
            : expanded;
    }

    /// <summary>
    /// The places the MTM Receiving Application's own Dunnage cache can be, in the order they are looked in.
    /// </summary>
    /// <remarks>
    /// <para>
    /// That application caches Dunnage pictures into <c>{its application folder}\Assets\DunnageImages</c> and never
    /// lets the folder be configured (<c>SetLocalCacheRootFolder</c> is declared and never called), so the folder
    /// is found by looking where that application can be installed rather than by reading a setting. When one of
    /// these exists <b>and this account may write in it</b> it is <b>shared</b> rather than duplicated — one copy
    /// of a Dunnage picture per machine.
    /// </para>
    /// <para>
    /// <b>These are candidates, not answers.</b> Where that application is installed machine-wide its folder is
    /// under <c>Program Files</c>, which a standard account may read and may not write. Pointing the mirror there
    /// means every copy fails while the folder keeps only the pictures an elevated installer left behind — a
    /// handful of Dunnage pictures and no error that names the folder. <see cref="ResolveDunnageCacheFolder"/>
    /// therefore requires the folder to be writable and falls back to this application's own cache when it is not.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<string> ReceivingApplicationDunnageCaches { get; } =
    (string[])[
        Path.Combine(AppContext.BaseDirectory, "Assets", "DunnageImages"),
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MTM_Receiving_Application",
            "Assets",
            "DunnageImages"),
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs",
            "MTM_Receiving_Application",
            "Assets",
            "DunnageImages"),
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "MTM_Receiving_Application",
            "Assets",
            "DunnageImages"),
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            "MTM_Receiving_Application",
            "Assets",
            "DunnageImages"),
    ];

    /// <summary>
    /// The environment variable that names the folder to share the Dunnage copies with, when the receiving
    /// application's cache is somewhere none of the candidates below reach.
    /// </summary>
    /// <remarks>
    /// A per-user install location is the case this exists for: an application built or run from its own output
    /// folder caches beside its executable, under a folder this application cannot guess, so the same 170 pictures
    /// end up copied twice on one machine. Naming the folder here makes both applications share one copy.
    /// </remarks>
    public const string SharedDunnageCacheEnvironmentVariable = "MTM_DUNNAGE_IMAGE_CACHE";

    /// <summary>Whether the shared receiving-application folder has been settled for this process yet.</summary>
    private static bool s_sharedDunnageCacheDecided;

    /// <summary>The receiving-application folder this machine shares, or null when there is none it may write in.</summary>
    private static string? s_sharedDunnageCache;

    /// <summary>
    /// The Dunnage cache folder to write into: the receiving application's own cache when this machine already has
    /// one and this account may write in it, and this application's own folder when it does not.
    /// </summary>
    /// <returns>The folder to mirror the Dunnage pictures into.</returns>
    /// <remarks>
    /// Whether the shared folder can be written to is settled <b>once per process</b>, because this is read on the
    /// path that resolves a picture for a card and a menu that repainted would otherwise test the file system for
    /// every picture it drew. What is settled is a fact about this machine and this account rather than a setting,
    /// so deciding it once cannot go stale the way a cached setting could. The configured cache folder is read on
    /// every call rather than captured, so a change made in the settings panel is picked up without a restart.
    /// </remarks>
    public static string ResolveDunnageCacheFolder()
    {
        if (s_sharedDunnageCacheDecided is false)
        {
            s_sharedDunnageCache = FindNamedReceivingCache() ?? FindWritableReceivingCache();
            s_sharedDunnageCacheDecided = true;
        }

        return s_sharedDunnageCache ?? Path.Combine(LocalCacheRoot, DunnageFolderName);
    }

    /// <summary>
    /// The folder named by <see cref="SharedDunnageCacheEnvironmentVariable"/>, when it is absolute and this account
    /// may write in it, or <see langword="null"/>.
    /// </summary>
    /// <remarks>
    /// Checked before the candidates below because a named folder is an answer, not a guess: somebody has said where
    /// the two applications should keep one copy, so it is used if it can be written to. A name that is blank,
    /// relative (a literal <c>%VARIABLE%</c> that would not expand) or unwritable is ignored rather than preferred,
    /// because pointing the mirror at a folder that cannot be written leaves every copy failing silently.
    /// </remarks>
    private static string? FindNamedReceivingCache()
    {
        var named = Environment.GetEnvironmentVariable(SharedDunnageCacheEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(named))
        {
            return null;
        }

        var expanded = Environment.ExpandEnvironmentVariables(named.Trim());

        return expanded.Contains('%') || Path.IsPathFullyQualified(expanded) is false || IsFolderWritable(expanded) is false
            ? null
            : expanded;
    }

    /// <summary>
    /// Forgets the once-per-process answer above, so a test can set a machine up and ask again.
    /// </summary>
    internal static void ForgetSharedDunnageCacheDecision()
    {
        s_sharedDunnageCache = null;
        s_sharedDunnageCacheDecided = false;
    }

    /// <summary>The first receiving-application cache folder that exists and that this account may write in.</summary>
    private static string? FindWritableReceivingCache()
    {
        foreach (var candidate in ReceivingApplicationDunnageCaches)
        {
            if (IsFolderWritable(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>
    /// Whether this account may create a file in a folder.
    /// </summary>
    /// <param name="folder">The folder to test. A folder that is not there is not writable.</param>
    /// <returns><see langword="true"/> when a file could be created in it and removed again.</returns>
    /// <remarks>
    /// Asking costs one file, and it is the only answer that is true for the account the application is running as:
    /// a path's permissions, what it inherits, a read-only share and a full disk all arrive at the same yes or no
    /// without any of them having to be reasoned about. The probe names itself uniquely and is deleted as it closes,
    /// so two machines starting at the same moment cannot collide and nothing is left behind that a later run could
    /// take for a picture.
    /// </remarks>
    public static bool IsFolderWritable(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || Directory.Exists(folder) is false)
        {
            return false;
        }

        try
        {
            var probe = Path.Combine(folder, $".write-probe-{Guid.NewGuid():N}.tmp");

            using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose))
            {
            }

            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Brings a cache folder into being and answers whether copies can be written into it.
    /// </summary>
    /// <param name="cacheFolder">The folder the copies are to go into.</param>
    /// <returns><see langword="true"/> when the folder exists and this account may write in it.</returns>
    /// <remarks>
    /// Creating and verifying are one step because they answer one question — can the copies go here — and because
    /// separating them would leave a caller that created a folder believing it had done enough. The mirror asks
    /// this <b>before</b> it walks the source, so a destination this account cannot use is reported as itself
    /// rather than surfacing as the first <c>File.Copy</c> to fail.
    /// </remarks>
    public static bool TryPrepareCacheFolder(string? cacheFolder)
    {
        if (string.IsNullOrWhiteSpace(cacheFolder))
        {
            return false;
        }

        try
        {
            Directory.CreateDirectory(cacheFolder);
        }
        catch (Exception)
        {
            return false;
        }

        return IsFolderWritable(cacheFolder);
    }

    /// <summary>
    /// The local cache folder one part collection's copies live in, named for the collection itself.
    /// </summary>
    /// <param name="collectionFolder">The collection folder the picture belongs to, from the share layout.</param>
    /// <returns>The absolute cache folder.</returns>
    /// <remarks>
    /// One folder per collection is what keeps the two part systems apart on this machine as well as on the share:
    /// a Visual part and a WIP part that share a number are two parts, so the same file name under
    /// <c>Visual</c> and under <c>WIP</c> is two copies and can never resolve to one file (FR-002, FR-030).
    /// </remarks>
    public static string PartCollectionCacheFolder(string collectionFolder) =>
        Path.Combine(LocalCacheRoot, collectionFolder.Trim());

    /// <summary>Whether a file is one of the picture kinds the cache carries.</summary>
    /// <param name="path">The file name or path to test.</param>
    /// <returns><see langword="true"/> for a supported picture extension.</returns>
    public static bool IsSupportedPicture(string? path) =>
        !string.IsNullOrWhiteSpace(path)
        && SupportedExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Whether a path, relative to a cache or share root, is one the synchronisation must leave alone.
    /// </summary>
    /// <param name="relativePath">A path relative to the root being walked.</param>
    /// <returns><see langword="true"/> for the application's own working folder.</returns>
    public static bool ShouldSkipFromSync(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return false;
        }

        var normalized = relativePath.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);

        return normalized.StartsWith(TempFolderName + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalized, TempFolderName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The cached path for a file named relative to its source root.
    /// </summary>
    /// <param name="cacheRoot">The cache folder for that source.</param>
    /// <param name="relativePath">The file's path relative to the source root.</param>
    /// <returns>The path the cached copy has, or would have.</returns>
    public static string CachePathFor(string cacheRoot, string relativePath) =>
        Path.Combine(
            cacheRoot,
            relativePath.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar));

    /// <summary>
    /// The cached copy of a picture, when this computer holds one.
    /// </summary>
    /// <param name="sourceRoot">The root the picture was read from.</param>
    /// <param name="cacheRoot">The cache folder mirroring that root.</param>
    /// <param name="path">The picture's path: rooted under <paramref name="sourceRoot"/>, or relative to it.</param>
    /// <returns>The cached file's path when it exists, otherwise <see langword="null"/>.</returns>
    /// <remarks>
    /// This is the other half of the cache, and the half that makes it worth having: a screen asks here first and
    /// reads a local file, falling back to the share only when this computer has never managed to copy it. The MTM
    /// Receiving Application does the same thing (<c>Helper_DunnageImagePaths.GetDisplayAbsolutePath</c>).
    /// </remarks>
    public static string? TryGetCachedCopy(string? sourceRoot, string? cacheRoot, string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(cacheRoot))
        {
            return null;
        }

        var normalized = path.Trim()
            .Replace('/', Path.DirectorySeparatorChar)
            .Replace('\\', Path.DirectorySeparatorChar);

        string relativePath;

        if (Path.IsPathRooted(normalized))
        {
            if (string.IsNullOrWhiteSpace(sourceRoot))
            {
                return null;
            }

            var root = Path.GetFullPath(sourceRoot.Trim());
            var candidate = Path.GetFullPath(normalized);

            // A rooted path outside the source root is not one of this root's pictures, so there is no cached
            // copy to point at.
            if (candidate.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) is false)
            {
                return null;
            }

            relativePath = Path.GetRelativePath(root, candidate);
        }
        else
        {
            relativePath = normalized;
        }

        var cached = CachePathFor(cacheRoot, relativePath);

        return File.Exists(cached) ? cached : null;
    }

    /// <summary>
    /// Whether a picture has to be copied into the cache again.
    /// </summary>
    /// <param name="sharedPath">The picture on the share.</param>
    /// <param name="cachePath">Where its cached copy is, or would be.</param>
    /// <returns>
    /// <see langword="true"/> when there is no cached copy, or when the copy's size or last-written time differs
    /// from the share's.
    /// </returns>
    /// <remarks>
    /// Size and last-written time are the whole comparison, which is the rule the MTM Receiving Application uses
    /// (<c>Service_DunnageImageStorage.ShouldCopyToLocalCache</c>). It is deliberately not a hash: hashing every
    /// picture on every startup would read the entire share over the network, which is the cost the cache exists to
    /// avoid. The copy is stamped with the share's own last-written time so the two stay comparable — without that
    /// stamp every cached picture would look different on the next run and be copied again for ever.
    /// </remarks>
    public static bool ShouldCopyToCache(string? sharedPath, string? cachePath)
    {
        if (string.IsNullOrWhiteSpace(sharedPath) || string.IsNullOrWhiteSpace(cachePath))
        {
            return false;
        }

        // The copy is looked for first, and deliberately: with nothing cached the answer is "copy", whatever the
        // share says. A caller that then finds the original gone fails its own copy and reports that it copied
        // nothing, which is how a part drawn from a picture that has been removed ends at the placeholder rather
        // than at a cached path that holds no file (FR-044).
        if (new FileInfo(cachePath).Exists is false)
        {
            return true;
        }

        var shared = new FileInfo(sharedPath);
        return shared.Exists && ShouldCopyToCache(shared, cachePath);
    }

    /// <summary>
    /// Whether a picture has to be copied into the cache again, given the entry the share's own listing already
    /// produced.
    /// </summary>
    /// <param name="shared">The picture on the share, as the directory listing returned it.</param>
    /// <param name="cachePath">Where its cached copy is, or would be.</param>
    /// <returns>
    /// <see langword="true"/> when there is no cached copy, or when the copy's size or last-written time differs
    /// from the share's.
    /// </returns>
    /// <remarks>
    /// <b>Why this overload exists.</b> The comparison needs the share's size and last-written time, and asking a
    /// <see cref="FileInfo"/> built from a path pays a separate request to the server for each picture. An entry the
    /// directory listing already returned carries both figures with it, so a run over a share of a few hundred
    /// pictures costs one listing per folder instead of one extra round trip per file. On a fast network the
    /// difference is invisible; over a slow link it is the difference between a refresh that finishes and one that
    /// looks hung on the splash screen.
    /// </remarks>
    public static bool ShouldCopyToCache(FileInfo shared, string? cachePath)
    {
        ArgumentNullException.ThrowIfNull(shared);

        if (string.IsNullOrWhiteSpace(cachePath))
        {
            return false;
        }

        var cached = new FileInfo(cachePath);
        if (cached.Exists is false)
        {
            return true;
        }

        return shared.Length != cached.Length || shared.LastWriteTimeUtc != cached.LastWriteTimeUtc;
    }
}
