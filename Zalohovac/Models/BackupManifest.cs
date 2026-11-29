namespace Zalohovac.Models;

/// <summary>Obsah souboru backup_manifest.json v korenu slozky Backup_YYYY-MM-DD_HH-mm-ss.</summary>
public sealed class BackupManifest
{
    public const string FileName = "backup_manifest.json";

    public int FormatVersion { get; set; } = 1;
    public string AppName { get; set; } = "Klenba";
    public string AppVersion { get; set; } = "1.0.0";
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    /// <summary>Completed | CompletedWithWarnings | Cancelled | Failed | Running</summary>
    public string Status { get; set; } = "Running";

    public string MachineName { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string UserProfile { get; set; } = string.Empty;

    public long TotalBytes { get; set; }
    public long SavedBytes { get; set; }
    public int FileCount { get; set; }
    public int SkippedCount { get; set; }

    public List<string> IgnoredFolders { get; set; } = [];
    public List<ManifestItem> Items { get; set; } = [];
}
