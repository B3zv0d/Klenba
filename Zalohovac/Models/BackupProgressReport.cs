namespace Zalohovac.Models;

public enum OperationPhase
{
    Scanning,
    Copying,
    Finishing,
    Done,
}

/// <summary>Zivy stav zalohy / obnovy posilany pres IProgress do UI vlakna.</summary>
public sealed record BackupProgressReport
{
    public OperationPhase Phase { get; init; }
    public long ProcessedBytes { get; init; }
    public long CopiedBytes { get; init; }
    public long TotalBytes { get; init; }
    public long SavedBytes { get; init; }
    public int FilesProcessed { get; init; }
    public int FilesTotal { get; init; }
    public int SkippedFiles { get; init; }
    public double BytesPerSecond { get; init; }
    public string CurrentFilePath { get; init; } = string.Empty;
    public string CurrentRelativePath { get; init; } = string.Empty;
    public string CurrentSourceName { get; init; } = string.Empty;

    /// <summary>Index aktivni zdrojove polozky (0-based v poradi pozadavku), -1 = zadna.</summary>
    public int ActiveSourceIndex { get; init; } = -1;

    public double Percent => TotalBytes > 0 ? Math.Clamp(ProcessedBytes * 100d / TotalBytes, 0, 100)
        : Phase == OperationPhase.Done ? 100 : 0;
}

/// <summary>Souhrn dokoncene operace.</summary>
public sealed record OperationResult(
    bool Success,
    bool Cancelled,
    string? FolderPath,
    long CopiedBytes,
    long SavedBytes,
    int FilesCopied,
    int SkippedFiles,
    TimeSpan Duration,
    string Message,
    IReadOnlyDictionary<int, int>? SkippedPerSource = null);
