using System.Collections.Concurrent;

namespace Zalohovac.Services;

/// <summary>Nalezena slozka se zavislostmi.</summary>
public sealed record DependencyHit(string Name, string FullPath, string SourceName, string SourceRoot, long SizeBytes, long FileCount)
{
    /// <summary>Cesta relativne ke zdroji, napr. projekty\eshop\node_modules.</summary>
    public string RelativePath => SourceName + FullPath[SourceRoot.TrimEnd('\\').Length..];

    /// <summary>Nazev projektu (rodicovska slozka).</summary>
    public string ProjectName => Path.GetFileName(Path.GetDirectoryName(FullPath) ?? string.Empty);
}

public sealed record ScanProgress(int DirectoriesVisited, int HitsFound, int Measured, string Current);

/// <summary>
/// Prohleda zdrojove slozky a najde vsechny slozky zavislosti podle nazvu (do nalezenych se nezanoruje),
/// pak paralelne zmeri jejich velikost. Nic nemeni.
/// </summary>
public static class DependencyScanner
{
    public static Task<List<DependencyHit>> ScanAsync(
        IReadOnlyList<(string Name, string Root)> sources,
        IReadOnlyCollection<string> names,
        IProgress<ScanProgress> progress,
        CancellationToken ct) => Task.Run(() => Scan(sources, names, progress, ct));

    private static List<DependencyHit> Scan(
        IReadOnlyList<(string Name, string Root)> sources,
        IReadOnlyCollection<string> names,
        IProgress<ScanProgress> progress,
        CancellationToken ct)
    {
        var set = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
        var found = new List<(string Name, string Path, string SourceName, string Root)>();
        var visited = 0;
        var lastReport = Environment.TickCount64;
        var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = 0 };

        foreach (var (sourceName, root) in sources)
        {
            if (!Directory.Exists(root))
                continue;
            var stack = new Stack<string>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                if (ct.IsCancellationRequested)
                    return [];
                var dir = stack.Pop();
                visited++;
                IEnumerable<DirectoryInfo> subdirs;
                try
                {
                    subdirs = new DirectoryInfo(dir).EnumerateDirectories("*", options).ToList();
                }
                catch (Exception)
                {
                    continue;
                }

                foreach (var d in subdirs)
                {
                    if ((d.Attributes & FileAttributes.ReparsePoint) != 0)
                        continue;
                    if (set.Contains(d.Name) && !IgnoreRules.IsProtected(d.Name))
                        found.Add((d.Name, d.FullName, sourceName, root));
                    else if (!d.Name.Equals(".git", StringComparison.OrdinalIgnoreCase))
                        stack.Push(d.FullName);
                }

                if (Environment.TickCount64 - lastReport > 120)
                {
                    lastReport = Environment.TickCount64;
                    progress.Report(new ScanProgress(visited, found.Count, 0, dir));
                }
            }
        }

        // pararelni mereni velikosti nalezenych slozek
        var results = new ConcurrentBag<DependencyHit>();
        var measured = 0;
        Parallel.ForEach(found, new ParallelOptions { MaxDegreeOfParallelism = 4 }, (f, state) =>
        {
            if (ct.IsCancellationRequested)
            {
                state.Stop();
                return;
            }

            long size = 0, files = 0;
            try
            {
                var o = new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    IgnoreInaccessible = true,
                    AttributesToSkip = FileAttributes.ReparsePoint,
                };
                foreach (var fi in new DirectoryInfo(f.Path).EnumerateFiles("*", o))
                {
                    size += fi.Length;
                    files++;
                }
            }
            catch (Exception)
            {
            }

            results.Add(new DependencyHit(f.Name, f.Path, f.SourceName, f.Root, size, files));
            var m = Interlocked.Increment(ref measured);
            if (m % 5 == 0)
                progress.Report(new ScanProgress(visited, found.Count, m, f.Path));
        });

        return ct.IsCancellationRequested ? [] : results.OrderByDescending(r => r.SizeBytes).ToList();
    }
}
