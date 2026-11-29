using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Zalohovac.Models;

namespace Zalohovac.Services;

/// <summary>Zdrojova polozka predana do zalohy (bez vazby na UI objekty).</summary>
/// <param name="Index">Poradi 1..N - prefix ve slozce zalohy (01_projekty).</param>
/// <param name="KnownSavedBytes">Usetrena velikost z predchoziho mereni, -1 = neznama.</param>
public sealed record BackupSourceSpec(int Index, string Name, string Path, bool IsDirectory, long KnownSavedBytes);

/// <param name="TargetFolder">Slozka na cilovem disku, ve ktere vznikne Backup_YYYY-MM-DD_HH-mm-ss (koren disku nebo vlastni slozka).</param>
public sealed record BackupRequest(
    string TargetFolder,
    IReadOnlyList<BackupSourceSpec> Sources,
    IReadOnlyCollection<string> IgnoredFolders,
    IReadOnlyDictionary<string, bool>? PathOverrides = null,
    IReadOnlyCollection<string>? ExcludedFiles = null);

/// <summary>
/// Zaloha vybranych polozek do &lt;Disk&gt;:\Backup_YYYY-MM-DD_HH-mm-ss\.
/// Zdrojovy disk se nikdy nemeni. Zamcene soubory se preskoci a zapisou do logu.
/// </summary>
public sealed class BackupService
{
    private sealed record FileJob(string Source, string Destination, long Size, int SpecIndex, string Relative);

    private sealed class SourceStats
    {
        public long Bytes;
        public int Files;
        public long Saved;
        public int Skipped;
    }

    public Task<OperationResult> RunAsync(
        BackupRequest request,
        IProgress<BackupProgressReport> progress,
        IProgress<LogEntry> log,
        CancellationToken ct) =>
        Task.Run(() => Run(request, progress, log, ct));

    /// <summary>Zmeri velikost polozky: (k prenosu, usetreno, pocet souboru).</summary>
    public static (long Included, long Saved, long Files) Measure(string path, bool isDirectory, IgnoreRules rules, CancellationToken ct)
    {
        if (!isDirectory)
        {
            try
            {
                var fi = new FileInfo(path);
                return fi.Exists ? (fi.Length, 0, 1) : (0, 0, 0);
            }
            catch (Exception)
            {
                return (0, 0, 0);
            }
        }

        long included = 0, saved = 0, files = 0;
        var stack = new Stack<DirectoryInfo>();
        stack.Push(new DirectoryInfo(path));
        var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = 0 };

        while (stack.Count > 0)
        {
            if (ct.IsCancellationRequested)
                break;
            var dir = stack.Pop();
            IEnumerable<FileSystemInfo> entries;
            try
            {
                entries = dir.EnumerateFileSystemInfos("*", options);
                foreach (var e in entries)
                {
                    if (e is DirectoryInfo d)
                    {
                        if ((d.Attributes & FileAttributes.ReparsePoint) != 0)
                            continue;
                        if (rules.IsIgnoredDirectory(d.Name, d.FullName))
                            saved += DirectorySize(d);
                        else
                            stack.Push(d);
                    }
                    else if (e is FileInfo f && !rules.IsExcludedFile(f.FullName))
                    {
                        included += f.Length;
                        files++;
                    }
                }
            }
            catch (Exception)
            {
                // nepristupna slozka
            }
        }

        return (included, saved, files);
    }

    private static long DirectorySize(DirectoryInfo dir)
    {
        long total = 0;
        try
        {
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
            };
            foreach (var f in dir.EnumerateFiles("*", options))
                total += f.Length;
        }
        catch (Exception)
        {
        }

        return total;
    }

    private OperationResult Run(
        BackupRequest request,
        IProgress<BackupProgressReport> progress,
        IProgress<LogEntry> log,
        CancellationToken ct)
    {
        var meter = new SpeedMeter();
        var rules = new IgnoreRules(request.IgnoredFolders, request.PathOverrides, request.ExcludedFiles);
        var logLines = new List<LogEntry>();
        void Log(LogLevel level, string message, string? file = null)
        {
            var entry = new LogEntry(level, message, file);
            lock (logLines)
                logLines.Add(entry);
            log.Report(entry);
        }

        var started = DateTime.Now;
        var folderName = $"Backup_{started:yyyy-MM-dd_HH-mm-ss}";
        var backupRoot = Path.Combine(request.TargetFolder, folderName);

        var manifest = new BackupManifest
        {
            CreatedAt = started,
            MachineName = Environment.MachineName,
            UserName = Environment.UserName,
            UserProfile = AppPaths.UserProfile,
            IgnoredFolders = [.. rules.Folders],
            AppVersion = typeof(BackupService).Assembly.GetName().Version?.ToString(3) ?? "1.0.0",
        };

        var stats = request.Sources.ToDictionary(s => s.Index, _ => new SourceStats());
        var jobs = new List<FileJob>();
        long totalBytes = 0, savedBytes = 0;
        long processedBytes = 0, copiedBytes = 0, finishedBytes = 0;
        int filesDone = 0, skipped = 0;

        try
        {
            Directory.CreateDirectory(backupRoot);
            Log(LogLevel.Info, Loc.F("Zahájena záloha do {0}", backupRoot));

            // ---------- 1. Analyza zdroju ----------
            var lastScanReport = Stopwatch.StartNew();
            foreach (var spec in request.Sources)
            {
                ct.ThrowIfCancellationRequested();
                var st = stats[spec.Index];
                var targetName = $"{spec.Index:00}_{System.IO.Path.GetFileName(spec.Path.TrimEnd('\\', '/'))}";

                if (spec.IsDirectory)
                {
                    if (!Directory.Exists(spec.Path))
                    {
                        Log(LogLevel.Warning, Loc.F("Složka nenalezena, přeskakuji: {0}", spec.Path));
                        continue;
                    }

                    var measureSaved = spec.KnownSavedBytes < 0;
                    var stack = new Stack<(DirectoryInfo Dir, string Dest, string Rel)>();
                    stack.Push((new DirectoryInfo(spec.Path), Path.Combine(backupRoot, targetName), string.Empty));
                    var options = new EnumerationOptions { IgnoreInaccessible = false, AttributesToSkip = 0 };

                    while (stack.Count > 0)
                    {
                        ct.ThrowIfCancellationRequested();
                        var (dir, dest, rel) = stack.Pop();
                        List<FileSystemInfo> entries;
                        try
                        {
                            entries = dir.EnumerateFileSystemInfos("*", options).ToList();
                        }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                        {
                            Log(LogLevel.Warning, Loc.F("Nepřístupná složka přeskočena: {0}", ex.Message), dir.FullName);
                            continue;
                        }

                        foreach (var e in entries)
                        {
                            if (e is DirectoryInfo d)
                            {
                                if ((d.Attributes & FileAttributes.ReparsePoint) != 0)
                                    continue; // junction / symlink - nenasledujeme (ochrana proti smyckam)

                                if (rules.IsIgnoredDirectory(d.Name, d.FullName))
                                {
                                    if (measureSaved)
                                        st.Saved += DirectorySize(d);
                                    continue;
                                }

                                stack.Push((d, Path.Combine(dest, d.Name), rel.Length == 0 ? d.Name : rel + "\\" + d.Name));
                            }
                            else if (e is FileInfo f)
                            {
                                if (rules.IsExcludedFile(f.FullName))
                                    continue;
                                jobs.Add(new FileJob(f.FullName, Path.Combine(dest, f.Name), f.Length, spec.Index,
                                    rel.Length == 0 ? f.Name : rel + "\\" + f.Name));
                                st.Bytes += f.Length;
                                st.Files++;
                                totalBytes += f.Length;
                            }
                        }

                        if (lastScanReport.ElapsedMilliseconds > 150)
                        {
                            lastScanReport.Restart();
                            progress.Report(new BackupProgressReport
                            {
                                Phase = OperationPhase.Scanning,
                                TotalBytes = totalBytes,
                                FilesTotal = jobs.Count,
                                SavedBytes = savedBytes + st.Saved,
                                CurrentSourceName = spec.Name,
                                CurrentFilePath = dir.FullName,
                                CurrentRelativePath = rel,
                            });
                        }
                    }

                    if (!measureSaved)
                        st.Saved = spec.KnownSavedBytes;
                    savedBytes += st.Saved;
                }
                else
                {
                    var fi = new FileInfo(spec.Path);
                    if (!fi.Exists)
                    {
                        Log(LogLevel.Warning, Loc.F("Soubor nenalezen, přeskakuji: {0}", spec.Path), spec.Path);
                        continue;
                    }

                    jobs.Add(new FileJob(fi.FullName, Path.Combine(backupRoot, targetName), fi.Length, spec.Index, fi.Name));
                    st.Bytes += fi.Length;
                    st.Files++;
                    totalBytes += fi.Length;
                }

                manifest.Items.Add(new ManifestItem
                {
                    Index = spec.Index,
                    Name = spec.Name,
                    OriginalPath = spec.Path,
                    BackupName = targetName,
                    IsDirectory = spec.IsDirectory,
                });
            }

            Log(LogLevel.Info,
                Loc.F("Analýza dokončena: {0} souborů, {1} k přenosu, ušetřeno {2} (dependencies).", Format.Count(jobs.Count), Format.Bytes(totalBytes), Format.Bytes(savedBytes)));

            // ---------- 2. Kontrola volneho mista ----------
            try
            {
                var free = new DriveInfo(request.TargetFolder).AvailableFreeSpace;
                if (free < totalBytes + 64L * 1024 * 1024)
                {
                    Log(LogLevel.Error, Loc.F("Na cílovém disku není dost místa ({0} volných, potřeba {1}).", Format.Bytes(free), Format.Bytes(totalBytes)));
                    TryDeleteEmpty(backupRoot);
                    return new OperationResult(false, false, null, 0, savedBytes, 0, 0, meter.Elapsed,
                        Loc.T("Na cílovém disku není dostatek volného místa."));
                }
            }
            catch (Exception)
            {
                // nelze zjistit - pokracujeme
            }

            // ---------- 3. Kopirovani ----------
            var copier = new FileCopier();
            var createdDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var lastReport = Stopwatch.StartNew();
            var activeSource = -1;

            void Report(FileJob job, bool force)
            {
                if (!force && lastReport.ElapsedMilliseconds < 90)
                    return;
                lastReport.Restart();
                progress.Report(new BackupProgressReport
                {
                    Phase = OperationPhase.Copying,
                    ProcessedBytes = processedBytes,
                    CopiedBytes = copiedBytes,
                    TotalBytes = totalBytes,
                    SavedBytes = savedBytes,
                    FilesProcessed = filesDone,
                    FilesTotal = jobs.Count,
                    SkippedFiles = skipped,
                    BytesPerSecond = meter.Update(copiedBytes),
                    CurrentFilePath = job.Source,
                    CurrentRelativePath = job.Relative,
                    CurrentSourceName = request.Sources.FirstOrDefault(s => s.Index == job.SpecIndex)?.Name ?? string.Empty,
                    ActiveSourceIndex = job.SpecIndex,
                });
            }

            foreach (var job in jobs)
            {
                ct.ThrowIfCancellationRequested();
                var force = job.SpecIndex != activeSource;
                activeSource = job.SpecIndex;
                Report(job, force);

                try
                {
                    var dir = Path.GetDirectoryName(job.Destination)!;
                    if (createdDirs.Add(dir))
                        Directory.CreateDirectory(dir);

                    copier.Copy(job.Source, job.Destination, ct, n =>
                    {
                        processedBytes += n;
                        copiedBytes += n;
                        Report(job, false);
                    });
                    filesDone++;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    skipped++;
                    stats[job.SpecIndex].Skipped++;
                    var reason = ex is UnauthorizedAccessException ? Loc.T("přístup odepřen") : Loc.T("soubor je zamčený nebo nečitelný");
                    Log(LogLevel.Warning, Loc.F("Přeskočen ({0}): {1}", reason, job.Relative), job.Source);
                }

                // i preskoceny soubor posouva ukazatel postupu o svou celou velikost
                finishedBytes += job.Size;
                processedBytes = Math.Min(totalBytes, finishedBytes);
            }

            return Finish(manifest, backupRoot, stats, totalBytes, copiedBytes, savedBytes, filesDone, skipped,
                cancelled: false, meter, progress, logLines, Log);
        }
        catch (OperationCanceledException)
        {
            Log(LogLevel.Warning, Loc.T("Záloha byla zastavena uživatelem. Dosud zkopírovaná data zůstávají na disku."));
            return Finish(manifest, backupRoot, stats, totalBytes, copiedBytes, savedBytes, filesDone, skipped,
                cancelled: true, meter, progress, logLines, Log);
        }
        catch (Exception ex)
        {
            Log(LogLevel.Error, Loc.F("Záloha selhala: {0}", ex.Message));
            manifest.Status = "Failed";
            TryWriteManifest(manifest, backupRoot, logLines);
            return new OperationResult(false, false, backupRoot, copiedBytes, savedBytes, filesDone, skipped, meter.Elapsed,
                Loc.F("Záloha selhala: {0}", ex.Message));
        }
    }

    private OperationResult Finish(
        BackupManifest manifest,
        string backupRoot,
        Dictionary<int, SourceStats> stats,
        long totalBytes,
        long copiedBytes,
        long savedBytes,
        int filesDone,
        int skipped,
        bool cancelled,
        SpeedMeter meter,
        IProgress<BackupProgressReport> progress,
        List<LogEntry> logLines,
        Action<LogLevel, string, string?> log)
    {
        foreach (var item in manifest.Items)
        {
            var st = stats[item.Index];
            item.SizeBytes = st.Bytes;
            item.FileCount = st.Files;
            item.SavedBytes = st.Saved;
            item.SkippedCount = st.Skipped;
        }

        manifest.CompletedAt = DateTime.Now;
        manifest.TotalBytes = copiedBytes;
        manifest.SavedBytes = savedBytes;
        manifest.FileCount = filesDone;
        manifest.SkippedCount = skipped;
        manifest.Status = cancelled ? "Cancelled" : skipped > 0 ? "CompletedWithWarnings" : "Completed";

        if (!cancelled)
        {
            log(skipped > 0 ? LogLevel.Warning : LogLevel.Success,
                Loc.F("Záloha dokončena za {0}: {1} souborů ({2}), přeskočeno {3}.", Format.Duration(meter.Elapsed), Format.Count(filesDone), Format.Bytes(copiedBytes), skipped),
                null);
        }

        TryWriteManifest(manifest, backupRoot, logLines);

        progress.Report(new BackupProgressReport
        {
            Phase = OperationPhase.Done,
            ProcessedBytes = cancelled ? copiedBytes : totalBytes,
            CopiedBytes = copiedBytes,
            TotalBytes = totalBytes,
            SavedBytes = savedBytes,
            FilesProcessed = filesDone,
            FilesTotal = filesDone + skipped,
            SkippedFiles = skipped,
        });

        var perSource = stats.ToDictionary(kv => kv.Key, kv => kv.Value.Skipped);
        var message = cancelled
            ? Loc.F("Záloha zastavena. Zkopírováno {0} do {1}.", Format.Bytes(copiedBytes), backupRoot)
            : Loc.F("Záloha dokončena: {0} v {1} souborech, ušetřeno {2}.", Format.Bytes(copiedBytes), Format.Count(filesDone), Format.Bytes(savedBytes));
        return new OperationResult(!cancelled, cancelled, backupRoot, copiedBytes, savedBytes, filesDone, skipped,
            meter.Elapsed, message, perSource);
    }

    private static void TryWriteManifest(BackupManifest manifest, string backupRoot, List<LogEntry> logLines)
    {
        try
        {
            Directory.CreateDirectory(backupRoot);
            File.WriteAllText(Path.Combine(backupRoot, BackupManifest.FileName),
                JsonSerializer.Serialize(manifest, SettingsService.JsonOptions), Encoding.UTF8);

            var sb = new StringBuilder();
            lock (logLines)
            {
                foreach (var l in logLines)
                    sb.AppendLine(l.ToString());
            }

            File.WriteAllText(Path.Combine(backupRoot, "backup_log.txt"), sb.ToString(), Encoding.UTF8);
        }
        catch (Exception)
        {
            // disk mohl byt odpojen
        }
    }

    private static void TryDeleteEmpty(string dir)
    {
        try
        {
            if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
                Directory.Delete(dir);
        }
        catch (Exception)
        {
        }
    }
}
