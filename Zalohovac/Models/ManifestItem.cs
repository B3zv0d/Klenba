namespace Zalohovac.Models;

/// <summary>Jedna zalohovana zdrojova polozka v manifestu.</summary>
public sealed class ManifestItem
{
    /// <summary>Poradi 1..N (prefix slozky v zaloze, napr. 01_projekty).</summary>
    public int Index { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Puvodni absolutni cesta v PC (napr. C:\Users\demo\Desktop\projekty).</summary>
    public string OriginalPath { get; set; } = string.Empty;

    /// <summary>Nazev polozky v koreni zalohy (napr. 01_projekty nebo 10_.claude.json).</summary>
    public string BackupName { get; set; } = string.Empty;

    public bool IsDirectory { get; set; }
    public long SizeBytes { get; set; }
    public int FileCount { get; set; }
    public long SavedBytes { get; set; }
    public int SkippedCount { get; set; }
}
