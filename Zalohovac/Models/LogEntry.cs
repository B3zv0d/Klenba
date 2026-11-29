using Avalonia.Media;
using Zalohovac.Services;
using Zalohovac.Themes;

namespace Zalohovac.Models;

public enum LogLevel
{
    Info,
    Success,
    Warning,
    Error,
}

/// <summary>Jeden zaznam v logu operaci (zaloha, obnova, preskocene/zamcene soubory).</summary>
public sealed class LogEntry
{
    public LogEntry(LogLevel level, string message, string? filePath = null, DateTime? time = null)
    {
        Level = level;
        Message = message;
        FilePath = filePath;
        Time = time ?? DateTime.Now;
    }

    public DateTime Time { get; }
    public LogLevel Level { get; }
    public string Message { get; }
    public string? FilePath { get; }

    public string TimeText => Time.ToString("HH:mm:ss");

    public bool HasFile => !string.IsNullOrEmpty(FilePath);

    public FileIconInfo? Icon => HasFile ? FileIconResolver.ResolveFile(FilePath) : null;

    public string LevelText => Level switch
    {
        LogLevel.Success => "OK",
        LogLevel.Warning => Loc.T("VAROVÁNÍ"),
        LogLevel.Error => Loc.T("CHYBA"),
        _ => "INFO",
    };

    public IBrush LevelBrush => Level switch
    {
        LogLevel.Success => Palette.SuccessBrush,
        LogLevel.Warning => Palette.WarningBrush,
        LogLevel.Error => Palette.DangerBrush,
        _ => Palette.MistBrush,
    };

    public IBrush LevelTint => Level switch
    {
        LogLevel.Success => Palette.SuccessTint,
        LogLevel.Warning => Palette.WarningTint,
        LogLevel.Error => Palette.DangerTint,
        _ => Palette.MistTint,
    };

    public override string ToString() =>
        $"[{Time:yyyy-MM-dd HH:mm:ss}] {LevelText,-8} {Message}{(HasFile ? " | " + FilePath : string.Empty)}";
}
