using System.Diagnostics;
using System.Globalization;
using MTM_Waitlist.Module_Core.Helpers;
using MTM_Waitlist.Module_Shared.Helpers;

namespace MTM_Waitlist.Module_Shared.Services;

/// <summary>
/// One picture source to mirror locally: where the pictures are, and where their copies go.
/// </summary>
/// <param name="Label">
/// A short name for the source, used in the run's report and in a log line. Diagnostic, not user-facing copy:
/// the words a person reads on the splash screen come from the startup step's own resource key.
/// </param>
/// <param name="SourceRoot">The root on the share. A folder per kind of picture lives beneath it.</param>
/// <param name="CacheRoot">The local folder this source is mirrored into.</param>
/// <param name="ExcludedTopLevelFolders">
/// Folders directly under <paramref name="SourceRoot"/> that this mirror leaves alone, by name. The two part
/// collections are named here because their pictures are this computer's business one part at a time
/// (<see cref="PartPictureCacheStore"/>) rather than something to be copied in one pass at startup (FR-030).
/// </param>
/// <param name="ArchiveKeepDays">
/// How long a replaced picture is kept under this root before it is removed, or zero to leave the archive alone.
/// The period is the store's setting, supplied when a run starts rather than compiled here (FR-011, FR-037).
/// </param>
public sealed record ImageCacheSource(
    string Label,
    string SourceRoot,
    string CacheRoot,
    IReadOnlyList<string>? ExcludedTopLevelFolders = null,
    int ArchiveKeepDays = 0);

/// <summary>
/// Mirrors every picture source onto the local computer, carrying the MTM Receiving Application's Dunnage cache
/// rule so the two applications behave alike on the same machine.
/// </summary>
/// <remarks>
/// <para>
/// Per run, and per source: copy a picture when the cached copy is missing or its size or last-written time
/// differs; stamp the copy with the share's own last-written time; delete a cached picture whose original is gone;
/// remove folders left empty. Nothing else is touched.
/// </para>
/// <para>
/// A source that cannot be read — an unreachable share, or a walk that fails part way — is reported and left
/// <b>exactly as it is</b>. Emptying the cache on a network blip would take the pictures away precisely when the
/// cache is the only thing still working.
/// </para>
/// <para>
/// <b>A cancelled run stops quietly and reports what it did.</b> The launch stops this step the moment it passes
/// its stated maximum, and the walk answers that by returning the counts it has reached rather than by throwing:
/// the refresh is best effort by contract, and an exception escaping a thread-pool thread is reported as a crash
/// in a step that cannot be allowed to fail (FR-026). A cancelled walk never deletes anything, because the share
/// was only half read and every copy it had not compared yet would look like a copy whose original is gone.
/// </para>
/// <para>
/// The sources are supplied as a factory rather than as values because both roots are settings that a person can
/// change while the application is running: the run reads them when it starts, not when the service is built.
/// </para>
/// </remarks>
public sealed class ImageCacheSyncService : IImageCacheSyncService
{
    /// <summary>The area this service's own lines are recorded under, the same one the launch step uses.</summary>
    private const string LogModule = "PictureCache";

    private readonly Func<CancellationToken, Task<IReadOnlyList<ImageCacheSource>>> _sources;

    /// <summary>Initializes a new ImageCacheSyncService.</summary>
    /// <param name="sources">Supplies the picture sources for a run.</param>
    /// <exception cref="ArgumentNullException">If <paramref name="sources"/> is null.</exception>
    public ImageCacheSyncService(Func<CancellationToken, Task<IReadOnlyList<ImageCacheSource>>> sources)
    {
        _sources = sources ?? throw new ArgumentNullException(nameof(sources));
    }

    /// <inheritdoc />
    public Task<ImageCacheSyncResult> SynchronizeAsync(CancellationToken cancellationToken = default) =>
        SynchronizeAsync(null, cancellationToken);

    /// <inheritdoc />
    public async Task<ImageCacheSyncResult> SynchronizeAsync(
        IProgress<ImageCacheSyncProgress>? progress,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ImageCacheSource> sources;

        try
        {
            // Resolved now rather than when the service was built: the picture root is a setting, and one of the
            // sources may be a folder that only exists on some machines.
            sources = await _sources(cancellationToken).ConfigureAwait(false) ?? Array.Empty<ImageCacheSource>();
        }
        catch (OperationCanceledException)
        {
            AppLog.Info(LogModule, "The picture refresh was stopped before its sources were read.");

            throw;
        }
        catch (Exception exception)
        {
            // A root that cannot be resolved at all — a store that will not answer the setting, or a share that
            // has gone — is the same answer as an unreachable source, and must never reach the caller as a
            // failure: this runs during startup, and a cache is not worth losing the shell for.
            AppLog.Error(
                LogModule,
                exception,
                "The picture sources could not be resolved, so no copy was refreshed and the pictures already on this computer are the ones being used.");

            return ImageCacheSyncResult.NothingToDo;
        }

        if (sources.Count == 0)
        {
            AppLog.Warn(
                LogModule,
                "The picture refresh was given no sources, so there was nothing to copy. Check the picture folder settings for this machine.");

            return ImageCacheSyncResult.NothingToDo;
        }

        AppLog.Info(
            LogModule,
            $"The picture refresh started over {sources.Count} source(s): "
            + string.Join(
                "; ",
                sources.Select(source =>
                    $"'{source.Label}' reads '{source.SourceRoot}' and writes '{source.CacheRoot}'"
                    + (source.ExcludedTopLevelFolders is { Count: > 0 } excluded
                        ? $" (leaving {string.Join(", ", excluded)} to their own stores)"
                        : string.Empty))));

        // Off the calling thread: this walks two folder trees over the network, and the caller is the splash
        // screen's own thread. The token stops the walk as soon as it is cancelled, before it starts as well as
        // during, and a stopped walk answers with what it managed to do: an exception raised on a thread-pool
        // thread would be reported as an unhandled fault, and this step's whole contract is that it cannot fail
        // (FR-026).
        try
        {
            return await Task.Run(() => Synchronize(sources, progress, cancellationToken), cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Stopped before the walk began, so nothing was done — which is exactly what this result says.
            AppLog.Info(LogModule, "The picture refresh was stopped before its walk began, so nothing was copied or removed.");

            return ImageCacheSyncResult.NothingToDo;
        }
    }

    /// <summary>
    /// The whole synchronisation, over an explicit set of sources, so the rule can be tested without a share.
    /// </summary>
    /// <param name="sources">The picture sources to mirror.</param>
    /// <param name="cancellationToken">
    /// Stops the walk. A cancelled walk returns the counts it reached rather than throwing, and never deletes
    /// anything it has not yet compared against the share.
    /// </param>
    /// <returns>A summary of what was copied and removed.</returns>
    /// <remarks>
    /// Every source is logged twice — as it is reached and as it answers — so a refresh that stops short can be
    /// read back to the source it was stopped on, and a source that was left alone says which of the two reasons
    /// left it alone. The counts are the same numbers the result carries, so the log and the splash cannot tell two
    /// different stories about one run.
    /// </remarks>
    public static ImageCacheSyncResult Synchronize(
        IReadOnlyList<ImageCacheSource> sources,
        CancellationToken cancellationToken = default) =>
        Synchronize(sources, progress: null, cancellationToken);

    /// <summary>
    /// The whole synchronisation, reporting each source's walk as it advances.
    /// </summary>
    /// <param name="sources">The picture sources to mirror.</param>
    /// <param name="progress">
    /// Receives a line per source as its walk advances, or <see langword="null"/> when the caller has no surface.
    /// </param>
    /// <param name="cancellationToken">
    /// Stops the walk. A cancelled walk returns the counts it reached rather than throwing, and never deletes
    /// anything it has not yet compared against the share.
    /// </param>
    /// <returns>A summary of what was copied and removed.</returns>
    public static ImageCacheSyncResult Synchronize(
        IReadOnlyList<ImageCacheSource> sources,
        IProgress<ImageCacheSyncProgress>? progress,
        CancellationToken cancellationToken = default)
    {
        var copied = 0;
        var removed = 0;
        var archivesRemoved = 0;
        var notCopied = 0;
        var skipped = new List<string>();
        var destinationsUnavailable = new List<string>();

        var started = Stopwatch.GetTimestamp();

        foreach (var source in sources)
        {
            // A stopped run ends here rather than throwing. The launch cancels this step the moment it passes its
            // stated maximum, and an exception escaping a thread-pool thread is what the debugger reports as an
            // unhandled fault in a step that is best effort by contract (FR-026). What is already copied stays
            // copied: the next run compares against it and finishes the job.
            if (cancellationToken.IsCancellationRequested)
            {
                // Recorded as a warning rather than as progress: the store keeps warnings by default, and a refresh
                // that was cut off is exactly the thing a person comes back to the log to explain. The counts are
                // what it managed, so the next run's starting point is readable.
                AppLog.Warn(
                    LogModule,
                    $"The picture refresh was stopped after {Elapsed(started)} with '{source.Label}' not begun, so "
                    + $"{copied} picture(s) had been copied and {removed} removed by then. The copies on this computer "
                    + "were left as they stood.");

                break;
            }

            if (string.IsNullOrWhiteSpace(source.SourceRoot) || !Directory.Exists(source.SourceRoot))
            {
                // The share is named, because "the pictures could not be read" with no folder in it is a fault
                // nobody can act on: the reader needs to know which root was missing to see whether the setting or
                // the share is the thing that moved.
                AppLog.Warn(
                    LogModule,
                    $"Source '{source.Label}' was left exactly as it is: '{source.SourceRoot}' is "
                    + (string.IsNullOrWhiteSpace(source.SourceRoot) ? "not set for this machine." : "not there or not readable."));

                skipped.Add(source.Label);
                continue;
            }

            if (!ImageCachePaths.TryPrepareCacheFolder(source.CacheRoot))
            {
                // The pictures are readable and this account cannot write where the copies go. Settling that here,
                // before the walk, is what keeps the two faults apart: reporting this one as an unreachable share
                // sends an administrator to look at a share that is perfectly healthy, and says nothing about the
                // folder that actually needs fixing.
                AppLog.Warn(
                    LogModule,
                    $"Source '{source.Label}' was readable but no copy could be written: the folder '{source.CacheRoot}' "
                    + "could not be created or written to by this account.");

                destinationsUnavailable.Add(source.Label);
                continue;
            }

            AppLog.Info(
                LogModule,
                $"Source '{source.Label}' is being walked: reading '{source.SourceRoot}' into '{source.CacheRoot}'.");

            var sourceStarted = Stopwatch.GetTimestamp();

            try
            {
                var sourceResult = SynchronizeSource(source, progress, cancellationToken);
                copied += sourceResult.Copied;
                removed += sourceResult.Removed;
                archivesRemoved += sourceResult.ArchivesRemoved;
                notCopied += sourceResult.NotCopied;

                // The same four numbers the result carries, plus how long the source took: a share that answers in
                // a second and one that takes twenty-five look identical in the counts, and the second is what a
                // stopped refresh is read against.
                AppLog.Info(
                    LogModule,
                    $"Source '{source.Label}' finished in {Elapsed(sourceStarted)}: {sourceResult.Copied} copied, "
                    + $"{sourceResult.Removed} removed, {sourceResult.ArchivesRemoved} replaced copies cleaned up, "
                    + $"{sourceResult.NotCopied} could not be copied.");
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                // Reported rather than thrown, and reported *after* the walk: a source that failed half way is not
                // pruned, because the files it would have been compared against were never all read.
                AppLog.Error(
                    LogModule,
                    exception,
                    $"Source '{source.Label}' could not be read, so nothing under it was touched and the pictures already "
                    + $"on this computer are the ones being used. It was left after {Elapsed(sourceStarted)}.");

                skipped.Add(source.Label);
            }
        }

        AppLog.Info(
            LogModule,
            $"The picture refresh finished in {Elapsed(started)}: {copied} copied, {removed} removed, "
            + $"{archivesRemoved} replaced copies cleaned up, {notCopied} could not be copied, "
            + $"{skipped.Count} source(s) left alone and {destinationsUnavailable.Count} whose folder could not be written.");

        return new ImageCacheSyncResult(copied, removed, skipped, archivesRemoved)
        {
            DestinationsUnavailable = destinationsUnavailable,
            NotCopied = notCopied,
        };
    }

    /// <summary>How long something took, said the way the rest of the launch says it.</summary>
    /// <param name="started">The timestamp taken with <see cref="Stopwatch.GetTimestamp"/> before the work.</param>
    private static string Elapsed(long started) =>
        Stopwatch.GetElapsedTime(started).TotalSeconds.ToString("0.0", CultureInfo.CurrentCulture) + " second(s)";

    /// <summary>
    /// How many pictures are compared between two progress lines. Coarse on purpose: a surface wants to see
    /// movement, not a line per file, and the feed is the debugging record rather than a transcript.
    /// </summary>
    private const int ProgressEveryFiles = 25;

    /// <summary>Reports the source's progress when the throttle allows it.</summary>
    private static void ReportProgressIfDue(
        IProgress<ImageCacheSyncProgress>? progress,
        string label,
        int examined,
        int copied,
        int total)
    {
        if (progress is null || examined % ProgressEveryFiles != 0)
        {
            return;
        }

        progress.Report(new ImageCacheSyncProgress(label, examined, copied, total));
    }

    /// <summary>Mirrors one source, returning what it did.</summary>
    /// <remarks>
    /// The caller has already established that the source can be read and that the copies can be written: this walk
    /// is only ever entered for a source that has a readable root and a usable destination. A cancelled walk leaves
    /// before the deletion pass, because a half-read share cannot tell a copy whose original is gone from one whose
    /// original was in the part it never reached.
    /// </remarks>
    private static (int Copied, int Removed, int ArchivesRemoved, int NotCopied) SynchronizeSource(
        ImageCacheSource source,
        IProgress<ImageCacheSyncProgress>? progress,
        CancellationToken cancellationToken)
    {
        // What the share holds, gathered before anything is deleted, so the deletion pass can only ever remove a
        // copy whose original was genuinely looked for and not found.
        var onShare = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var (copied, examined, notCopied, completed, total) = CopyFromShare(source, onShare, progress, cancellationToken);
        if (!completed)
        {
            return (copied, 0, 0, notCopied);
        }

        // The walk is over, so the last number is the whole of what this source held: reported even when the
        // throttle above has not come round, because a surface showing "174 checked" is the proof it finished.
        progress?.Report(new ImageCacheSyncProgress(source.Label, examined, copied, total));

        var (removed, removalCompleted) = RemoveStaleCopies(source, onShare, cancellationToken);
        if (!removalCompleted)
        {
            return (copied, removed, 0, notCopied);
        }

        RemoveEmptyFolders(source.CacheRoot);

        // The archive cleanup runs as part of the same visit to the root rather than in a step of its own: the run
        // is already there, the period is already in hand, and a picture that was replaced stops taking up space
        // without anybody having to remember to tidy up (FR-011, FR-037).
        var archivesRemoved = RemoveExpiredArchives(source, cancellationToken);

        return (copied, removed, archivesRemoved, notCopied);
    }

    /// <summary>Copies the share's pictures into the cache, gathering what the share holds as it goes.</summary>
    /// <returns>The counts reached, and whether the walk ran to the end.</returns>
    private static (int Copied, int Examined, int NotCopied, bool Completed, int Total) CopyFromShare(
        ImageCacheSource source,
        HashSet<string> onShare,
        IProgress<ImageCacheSyncProgress>? progress,
        CancellationToken cancellationToken)
    {
        var copied = 0;
        var notCopied = 0;
        var examined = 0;

        // The listing is asked for entries rather than names, because an entry carries the size and the last-written
        // time the copy decision needs. A name would have to be turned back into a file — one extra request to the
        // server per picture — and the cache exists to keep this machine off the share, not to hammer it at every
        // launch (FR-002, FR-026).
        var share = new DirectoryInfo(source.SourceRoot);
        var candidates = new List<(FileInfo Shared, string RelativePath)>();

        foreach (var shared in share.EnumerateFiles("*", SearchOption.AllDirectories))
        {
            if (cancellationToken.IsCancellationRequested)
            {
                // The share was only half read, so the deletion pass below must not run: every copy whose original
                // sits in the part that was never read would look like a copy whose original is gone, and the
                // pictures this machine is still drawing would be deleted out from under it.
                AppLog.Warn(
                    LogModule,
                    $"Source '{source.Label}' was stopped after reading part of '{source.SourceRoot}': {copied} picture(s) "
                    + $"had been copied and {notCopied} could not be. Nothing was removed, because the share was only "
                    + "half read.");

                return (copied, examined, notCopied, false, candidates.Count);
            }

            var sharedPath = shared.FullName;

            if (!ImageCachePaths.IsSupportedPicture(sharedPath))
            {
                continue;
            }

            var relativePath = Path.GetRelativePath(source.SourceRoot, sharedPath);
            if (ImageCachePaths.ShouldSkipFromSync(relativePath) || IsExcluded(source, relativePath))
            {
                continue;
            }

            candidates.Add((shared, relativePath));
        }

        // Listing before copying is what gives the walk a total, so the splash bar shows how far through the
        // source it is instead of an unknowable count.
        var total = candidates.Count;

        foreach (var (shared, relativePath) in candidates)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                AppLog.Warn(
                    LogModule,
                    $"Source '{source.Label}' was stopped after reading part of '{source.SourceRoot}': {copied} picture(s) "
                    + $"had been copied and {notCopied} could not be. Nothing was removed, because the share was only "
                    + "half read.");

                return (copied, examined, notCopied, false, total);
            }

            onShare.Add(relativePath);
            examined++;

            if (MirrorPicture(source, shared, relativePath, out var failed))
            {
                copied++;
            }
            else if (failed)
            {
                notCopied++;
            }

            ReportProgressIfDue(progress, source.Label, examined, copied, total);
        }

        return (copied, examined, notCopied, true, total);
    }

    /// <summary>Mirrors one picture into the cache when the cached copy is missing or out of date.</summary>
    /// <param name="failed">Whether a copy was needed and could not be written.</param>
    /// <returns><see langword="true"/> when a copy was written.</returns>
    private static bool MirrorPicture(
        ImageCacheSource source,
        FileInfo shared,
        string relativePath,
        out bool failed)
    {
        failed = false;

        var cachePath = ImageCachePaths.CachePathFor(source.CacheRoot, relativePath);
        var cacheDirectory = Path.GetDirectoryName(cachePath);
        if (!string.IsNullOrWhiteSpace(cacheDirectory))
        {
            Directory.CreateDirectory(cacheDirectory);
        }

        if (!ImageCachePaths.ShouldCopyToCache(shared, cachePath))
        {
            return false;
        }

        try
        {
            File.Copy(shared.FullName, cachePath, overwrite: true);

            // The copy carries the share's own last-written time. Without that stamp every cached picture would
            // differ from its original on the next run and be copied again for ever.
            File.SetLastWriteTimeUtc(cachePath, shared.LastWriteTimeUtc);
            return true;
        }
        catch (Exception exception)
        {
            // One picture that will not copy — held open on this machine, or a name the file system refuses —
            // must not abandon the other hundred and forty and leave the cache half built with nothing said.
            // The count carries the fault out to the caller, which reports it; the picture's own path and fault
            // are recorded here, because a count on its own cannot say which picture to go and look at.
            failed = true;

            AppLog.Warn(
                LogModule,
                $"The picture '{shared.FullName}' could not be copied to '{cachePath}': {exception.GetType().Name}: {exception.Message}");
            return false;
        }
    }

    /// <summary>Deletes the cached copies whose originals are no longer on the share.</summary>
    /// <returns>How many copies were removed, and whether the pass ran to the end.</returns>
    private static (int Removed, bool Completed) RemoveStaleCopies(
        ImageCacheSource source,
        HashSet<string> onShare,
        CancellationToken cancellationToken)
    {
        var removed = 0;

        foreach (var cachePath in Directory.EnumerateFiles(source.CacheRoot, "*", SearchOption.AllDirectories))
        {
            if (cancellationToken.IsCancellationRequested)
            {
                // Safe to stop here: the share was read in full, so every copy removed so far was removed for the
                // right reason and the rest are simply left for the next run.
                return (removed, false);
            }

            if (!ImageCachePaths.IsSupportedPicture(cachePath))
            {
                continue;
            }

            var relativePath = Path.GetRelativePath(source.CacheRoot, cachePath);
            if (ImageCachePaths.ShouldSkipFromSync(relativePath) || onShare.Contains(relativePath))
            {
                continue;
            }

            File.Delete(cachePath);
            removed++;
        }

        return (removed, true);
    }

    /// <summary>
    /// Whether a path, relative to a source root, belongs to a folder this mirror leaves alone.
    /// </summary>
    /// <param name="source">The source being walked.</param>
    /// <param name="relativePath">A path relative to that source's root.</param>
    /// <returns><see langword="true"/> for a folder the source's own store owns instead.</returns>
    private static bool IsExcluded(ImageCacheSource source, string relativePath)
    {
        if (source.ExcludedTopLevelFolders is null || source.ExcludedTopLevelFolders.Count == 0)
        {
            return false;
        }

        var separator = relativePath.IndexOfAny([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar]);
        var topLevel = separator < 0 ? relativePath : relativePath[..separator];

        return source.ExcludedTopLevelFolders.Contains(topLevel, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Removes the archived pictures under a source that are past the configured retention period.
    /// </summary>
    /// <param name="source">The source being walked.</param>
    /// <param name="cancellationToken">Cancellation token for the operation.</param>
    /// <returns>How many archived files were removed.</returns>
    /// <remarks>
    /// <para>
    /// Only files whose own name carries the day they were archived are considered, because that is the only date
    /// the writer records: the file itself is <em>copied</em> when it is replaced, so its last-written time is the
    /// replaced picture's, not the archiving's. A file this cannot date is left where it is, which is the safe
    /// direction: an archive kept too long costs disk, an archive removed too early costs a picture nobody can get
    /// back. A source with no period set keeps its archives for ever.
    /// </para>
    /// <para>
    /// <b>It runs at most once a day per machine.</b> Finding the archive folders walks the share a second time, and
    /// that walk costs the launch exactly what the first one does. The period is counted in whole days, so a sweep
    /// once a day removes every file the sweep would have removed on any launch in between: nothing can expire
    /// between two launches of the same day. The day the last sweep ran is kept beside the copies, so a machine that
    /// starts forty times a day walks the share once, and one that has not started since yesterday sweeps on its
    /// first launch.
    /// </para>
    /// </remarks>
    private static int RemoveExpiredArchives(ImageCacheSource source, CancellationToken cancellationToken)
    {
        if (source.ArchiveKeepDays <= 0)
        {
            return 0;
        }

        var today = DateTime.Today;
        if (!IsArchiveSweepDue(source.CacheRoot, today, out var sweptOn))
        {
            return 0;
        }

        // Whole days, because a whole day is all an archive's name carries: the period is inclusive, so a picture
        // archived on the day the period names is still inside it.
        var cutoff = today.AddDays(-source.ArchiveKeepDays);

        // The archive folders are found by name and read on their own, rather than by reading every file under the
        // root a second time: this runs on the splash screen's thread, and the walk of the picture tree is the cost
        // the local copy exists to keep off the screens.
        var removed = RemoveExpiredArchiveFiles(source, cutoff, cancellationToken);

        // Stamped only for a sweep that ran to the end: a cancelled one has not seen the whole share, and claiming
        // otherwise would leave the archives it never reached for another day.
        if (!cancellationToken.IsCancellationRequested)
        {
            WriteStamp(sweptOn, today.ToString(ArchiveSweepStampFormat, CultureInfo.InvariantCulture));
        }

        return removed;
    }

    /// <summary>Whether today's sweep has still to run, and where the day the last one ran is kept.</summary>
    private static bool IsArchiveSweepDue(string cacheRoot, DateTime today, out string sweptOn)
    {
        sweptOn = Path.Combine(cacheRoot, ArchiveSweepStampName);

        if (!File.Exists(sweptOn))
        {
            return true;
        }

        if (!DateTime.TryParseExact(
                ReadStampText(sweptOn),
                ArchiveSweepStampFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var lastSweep))
        {
            return true;
        }

        return lastSweep.Date < today;
    }

    /// <summary>Removes the archived pictures past the retention period, folder by folder.</summary>
    private static int RemoveExpiredArchiveFiles(
        ImageCacheSource source,
        DateTime cutoff,
        CancellationToken cancellationToken)
    {
        var removed = 0;

        foreach (var archiveFolder in Directory.EnumerateDirectories(
            source.SourceRoot,
            AppStoragePaths.ArchiveFolderName,
            SearchOption.AllDirectories))
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            removed += RemoveExpiredArchiveFilesInFolder(archiveFolder, cutoff, cancellationToken);
        }

        return removed;
    }

    /// <summary>Removes the archived pictures past the retention period from one archive folder.</summary>
    private static int RemoveExpiredArchiveFilesInFolder(
        string archiveFolder,
        DateTime cutoff,
        CancellationToken cancellationToken)
    {
        var removed = 0;

        foreach (var path in Directory.EnumerateFiles(archiveFolder, "*", SearchOption.AllDirectories))
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            if (!ImageCachePaths.IsSupportedPicture(path))
            {
                continue;
            }

            var archivedOn = ReadArchivedOn(path);
            if (archivedOn is null || archivedOn.Value.Date >= cutoff)
            {
                continue;
            }

            File.Delete(path);
            removed++;
        }

        return removed;
    }

    /// <summary>The file, beside the copies, that records the day the archive sweep last ran.</summary>
    private const string ArchiveSweepStampName = "archive-sweep.stamp";

    /// <summary>The stamp's own date format.</summary>
    private const string ArchiveSweepStampFormat = "yyyy-MM-dd";

    /// <summary>The stamp's text, or empty when it cannot be read.</summary>
    private static string ReadStampText(string path)
    {
        try
        {
            return File.ReadAllText(path).Trim();
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    /// <summary>
    /// Records the day a sweep ran. A stamp that cannot be written costs a second sweep, never a picture.
    /// </summary>
    private static void WriteStamp(string path, string text)
    {
        try
        {
            File.WriteAllText(path, text);
        }
        catch (Exception)
        {
            // Nothing to report: the next launch sweeps again, which is what would have happened anyway.
        }
    }

    /// <summary>
    /// The day a file was archived, read from its own name, or <see langword="null"/> when its name does not say.
    /// </summary>
    /// <param name="path">The archived file's path.</param>
    /// <returns>The day it was archived, or <see langword="null"/>.</returns>
    /// <remarks>
    /// The two names this understands are the two the application writes
    /// (<c>ImageStorageService.ArchiveExistingFile</c> and <c>ImageStorageService.DeleteStoredImageAsync</c>):
    /// <c>{name}-MM-dd-yyyy-NN{extension}</c> beside the picture it replaced, and
    /// <c>{name}_{yyyyMMdd_HHmmss}{extension}</c> for a picture that was deleted. The whole last part of the name
    /// has to be date-shaped, so a part number that happens to look like a date is not mistaken for one.
    /// </remarks>
    private static DateTime? ReadArchivedOn(string path)
    {
        var archiveFolder = Path.GetFileName(Path.GetDirectoryName(path));
        if (!string.Equals(archiveFolder, AppStoragePaths.ArchiveFolderName, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var stem = Path.GetFileNameWithoutExtension(path);

        // {name}-MM-dd-yyyy-NN — the day is split by the same separator as the name before it, and the sequence
        // number after it is what makes the shape unambiguous.
        var segments = stem.Split('-');
        if (segments.Length >= 4
            && int.TryParse(segments[^1], out var sequence)
            && sequence is >= 1 and <= 99
            && DateTime.TryParseExact(
                $"{segments[^4]}-{segments[^3]}-{segments[^2]}",
                "MM-dd-yyyy",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var archivedOn))
        {
            return archivedOn;
        }

        // {name}_{yyyyMMdd_HHmmss} — the day is the first eight characters after the last underscore.
        var underscore = stem.LastIndexOf('_');
        if (underscore >= 0
            && stem.Length - underscore - 1 >= 8
            && DateTime.TryParseExact(
                stem.Substring(underscore + 1, 8),
                "yyyyMMdd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var deletedOn))
        {
            return deletedOn;
        }

        return null;
    }

    /// <summary>
    /// Removes the folders the deletion pass emptied, deepest first, leaving the cache root itself and the
    /// application's own working folder alone.
    /// </summary>
    /// <param name="cacheRoot">The cache folder for one source.</param>
    private static void RemoveEmptyFolders(string cacheRoot)
    {
        if (!Directory.Exists(cacheRoot))
        {
            return;
        }

        foreach (var directory in Directory
            .EnumerateDirectories(cacheRoot, "*", SearchOption.AllDirectories)
            .OrderByDescending(path => path.Length))
        {
            var relativePath = Path.GetRelativePath(cacheRoot, directory);
            if (ImageCachePaths.ShouldSkipFromSync(relativePath))
            {
                continue;
            }

            if (string.Equals(directory, cacheRoot, StringComparison.OrdinalIgnoreCase)
                || Directory.EnumerateFileSystemEntries(directory).Any())
            {
                continue;
            }

            Directory.Delete(directory, recursive: false);
        }
    }
}
