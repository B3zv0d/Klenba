using System.Diagnostics;
using System.Text.Json;
using Zalohovac.Models;

namespace Zalohovac.Services;

/// <summary>Nalezena zaloha (slozka Backup_* s backup_manifest.json).</summary>
public sealed record BackupSnapshot(string FolderPath, BackupManifest Manifest)
{
    public string DisplayName =>
        Loc.F("{0}  ·  {1}  ·  {2} souborů{3}", AppPaths.ToDisplay(FolderPath), Format.Bytes(Manifest.TotalBytes), Format.Count(Manifest.FileCount), StatusSuffix);

    private string StatusSuffix => Manifest.Status switch
    {
        "Cancelled" => Loc.T("  ·  nedokončená"),
        "Failed" => Loc.T("  ·  chybná"),
        _ => string.Empty,
    };

    public override string ToString() => DisplayName;
}

/// <summary>Vybrany koren obnovy: cela slozka/soubor ze zalohy a jeho puvodni cesta.</summary>
public sealed record RestoreSelection(string BackupPath, string OriginalPath, bool IsDirectory);

public sealed record RestoreRequest(
    IReadOnlyList<RestoreSelection> Selections,
    CollisionPolicy Collision,
    bool RemapProfile,
    string SourceProfile,
    string TargetProfile);

/// <summary>Vyhledani zaloh a selektivni obnova s premapovanim uzivatelskeho profilu.</summary>
public sealed class RestoreService
{
    private readonly DriveService _drives;

    public RestoreService(DriveService drives) => _drives = drives;

    /// <summary>Slozky navic (vlastni cilove slozky zaloh), ktere se prohledavaji spolu s koreny disku.</summary>
    public Func<IEnumerable<string>>? ExtraSearchFolders { get; set; }

    public IReadOnlyList<BackupSnapshot> FindBackups()
    {
        var list = new List<BackupSnapshot>();
        var folders = _drives.GetAllReadyRoots().Concat(ExtraSearchFolders?.Invoke() ?? [])
            .Distinct(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in folders)
        {
            try
            {
                if (!Directory.Exists(root))
                    continue;
                foreach (var dir in Directory.EnumerateDirectories(root, "Backup_*"))
                {
                    if (!seen.Add(dir))
                        continue;
                    var snap = LoadFromFolder(dir);
                    if (snap is not null)
                        list.Add(snap);
                }
            }
            catch (Exception)
            {
                // nepristupny disk
            }
        }

        return list.OrderByDescending(s => s.Manifest.CreatedAt).ToList();
    }

    public BackupSnapshot? LoadFromFolder(string folder)
    {
        try
        {
            var path = Path.Combine(folder, BackupManifest.FileName);
            if (!File.Exists(path))
                return null;
            var manifest = JsonSerializer.Deserialize<BackupManifest>(File.ReadAllText(path), SettingsService.JsonOptions);
            return manifest is null ? null : new BackupSnapshot(folder, manifest);
        }
        catch (Exception)
        {
            return null;
        }
    }

    public List<RestoreNode> BuildTree(BackupSnapshot snapshot, Action onChanged)
    {
        var nodes = new List<RestoreNode>();
        foreach (var item in snapshot.Manifest.Items.OrderBy(i => i.Index))
        {
            var backupPath = Path.Combine(snapshot.FolderPath, item.BackupName);
            if (item.IsDirectory ? !Directory.Exists(backupPath) : !File.Exists(backupPath))
                continue;

            var name = item.IsDirectory ? item.Name : Path.GetFileName(item.OriginalPath);
            nodes.Add(new RestoreNode(name, backupPath, item.OriginalPath, item.IsDirectory, null, item.SizeBytes, true, onChanged));
        }

        return nodes;
    }

    /// <summary>Prevede strom na seznam plne vybranych korenu (neurcite uzly se rozlozi na deti).</summary>
    public static List<RestoreSelection> CollectSelections(IEnumerable<RestoreNode> roots)
    {
        var result = new List<RestoreSelection>();
        void Walk(RestoreNode node)
        {
            if (node.IsPlaceholder || node.IsChecked == false)
                return;
            if (node.IsChecked == true || !node.IsLoaded)
            {
                result.Add(new RestoreSelection(node.BackupPath, node.OriginalPath, node.IsDirectory));
                return;
            }

            foreach (var c in node.Children)
                Walk(c);
        }

        foreach (var r in roots)
            Walk(r);
        return result;
    }

    public static string MapTarget(string originalPath, bool remap, string sourceProfile, string targetProfile)
    {
        if (!remap || string.IsNullOrEmpty(sourceProfile))
            return originalPath;
        var src = sourceProfile.TrimEnd('\\');
        if (originalPath.Equals(src, StringComparison.OrdinalIgnoreCase))
            return targetProfile;
        if (originalPath.StartsWith(src + "\\", StringComparison.OrdinalIgnoreCase))
            return targetProfile.TrimEnd('\\') + originalPath[src.Length..];
        return originalPath;
    }

    public Task<OperationResult> RunAsync(
        RestoreRequest request,
        IProgress<BackupProgressReport> progress,
        IProgress<LogEntry> log,
        CancellationToken ct) =>
        Task.Run(() => Run(request, progress, log, ct));

    private static OperationResult Run(
        RestoreRequest request,
        IProgress<BackupProgressReport> progress,
        IProgress<LogEntry> log,
        CancellationToken ct)
    {
        var meter = new SpeedMeter();
        var jobs = new List<(string Src, string Dst, long Size)>();
        long total = 0, processed = 0, copied = 0;
        int done = 0, skipped = 0, kept = 0;

        try
        {
            progress.Report(new BackupProgressReport { Phase = OperationPhase.Scanning });

            foreach (var sel in request.Selections)
            {
                ct.ThrowIfCancellationRequested();
                var target = MapTarget(sel.OriginalPath, request.RemapProfile, request.SourceProfile, request.TargetProfile);
                if (!sel.IsDirectory)
                {
                    var fi = new FileInfo(sel.BackupPath);
                    if (fi.Exists)
                    {
                        jobs.Add((fi.FullName, target, fi.Length));
                        total += fi.Length;
                    }

                    continue;
                }

                var options = new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    IgnoreInaccessible = true,
                    AttributesToSkip = FileAttributes.ReparsePoint,
                };
                var baseDir = sel.BackupPath.TrimEnd('\\');
                foreach (var f in new DirectoryInfo(baseDir).EnumerateFiles("*", options))
                {
                    var rel = f.FullName[(baseDir.Length + 1)..];
                    jobs.Add((f.FullName, Path.Combine(target, rel), f.Length));
                    total += f.Length;
                }
            }

            log.Report(new LogEntry(LogLevel.Info, Loc.F("Obnova: {0} souborů ({1}), politika kolizí: {2}.", Format.Count(jobs.Count), Format.Bytes(total), Describe(request.Collision))));

            var copier = new FileCopier();
            var sw = Stopwatch.StartNew();
            long finished = 0;

            foreach (var job in jobs)
            {
                ct.ThrowIfCancellationRequested();

                if (sw.ElapsedMilliseconds > 90)
                {
                    sw.Restart();
                    Report(job.Dst);
                }

                try
                {
                    if (File.Exists(job.Dst))
                    {
                        var keep = request.Collision switch
                        {
                            CollisionPolicy.SkipExisting => true,
                            CollisionPolicy.OverwriteIfNewer =>
                                File.GetLastWriteTimeUtc(job.Src) <= File.GetLastWriteTimeUtc(job.Dst),
                            _ => false,
                        };
                        if (keep)
                        {
                            kept++;
                            finished += job.Size;
                            processed = finished;
                            continue;
                        }
                    }

                    Directory.CreateDirectory(Path.GetDirectoryName(job.Dst)!);
                    copier.Copy(job.Src, job.Dst, ct, n =>
                    {
                        processed += n;
                        copied += n;
                        if (sw.ElapsedMilliseconds > 90)
                        {
                            sw.Restart();
                            Report(job.Dst);
                        }
                    });
                    done++;
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    skipped++;
                    log.Report(new LogEntry(LogLevel.Warning, Loc.F("Nelze obnovit (soubor je zamčený nebo chybí oprávnění): {0}", ex.Message), job.Dst));
                }

                finished += job.Size;
                processed = finished;
            }

            progress.Report(new BackupProgressReport
            {
                Phase = OperationPhase.Done,
                ProcessedBytes = total,
                CopiedBytes = copied,
                TotalBytes = total,
                FilesProcessed = done,
                FilesTotal = jobs.Count,
                SkippedFiles = skipped,
            });

            var msg = Loc.F("Obnova dokončena za {0}: obnoveno {1} souborů ({2}), ponecháno {3}, přeskočeno {4}.", Format.Duration(meter.Elapsed), Format.Count(done), Format.Bytes(copied), Format.Count(kept), skipped);
            log.Report(new LogEntry(skipped > 0 ? LogLevel.Warning : LogLevel.Success, msg));
            return new OperationResult(true, false, null, copied, 0, done, skipped, meter.Elapsed, msg);
        }
        catch (OperationCanceledException)
        {
            var msg = Loc.F("Obnova zastavena. Obnoveno {0} souborů ({1}).", Format.Count(done), Format.Bytes(copied));
            log.Report(new LogEntry(LogLevel.Warning, msg));
            return new OperationResult(false, true, null, copied, 0, done, skipped, meter.Elapsed, msg);
        }
        catch (Exception ex)
        {
            var msg = Loc.F("Obnova selhala: {0}", ex.Message);
            log.Report(new LogEntry(LogLevel.Error, msg));
            return new OperationResult(false, false, null, copied, 0, done, skipped, meter.Elapsed, msg);
        }

        void Report(string current) => progress.Report(new BackupProgressReport
        {
            Phase = OperationPhase.Copying,
            ProcessedBytes = processed,
            CopiedBytes = copied,
            TotalBytes = total,
            FilesProcessed = done,
            FilesTotal = jobs.Count,
            SkippedFiles = skipped,
            BytesPerSecond = meter.Update(copied),
            CurrentFilePath = current,
            CurrentRelativePath = current,
        });
    }

    private static string Describe(CollisionPolicy p) => p switch
    {
        CollisionPolicy.OverwriteAll => Loc.T("vždy přepsat"),
        CollisionPolicy.SkipExisting => Loc.T("přeskočit existující"),
        _ => Loc.T("přepsat jen novější"),
    };
}
