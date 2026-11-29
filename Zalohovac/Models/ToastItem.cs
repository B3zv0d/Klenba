using CommunityToolkit.Mvvm.ComponentModel;

using Zalohovac.Services;

namespace Zalohovac.Models;

/// <summary>Plovouci notifikace (toast) vpravo dole. Po uplynuti casu sama zmizi.</summary>
public partial class ToastItem : ObservableObject
{
    public ToastItem(string message, LogLevel level)
    {
        Message = message;
        Level = level;
        Duration = level switch
        {
            LogLevel.Error => TimeSpan.FromSeconds(10),
            LogLevel.Warning => TimeSpan.FromSeconds(8),
            _ => TimeSpan.FromSeconds(5),
        };
        Created = DateTime.UtcNow;
    }

    public string Message { get; }
    public LogLevel Level { get; }
    public TimeSpan Duration { get; }
    public DateTime Created { get; }

    public string Title => Level switch
    {
        LogLevel.Success => Loc.T("Hotovo"),
        LogLevel.Warning => Loc.T("Upozornění"),
        LogLevel.Error => Loc.T("Chyba"),
        _ => Loc.T("Informace"),
    };

    public bool IsSuccess => Level == LogLevel.Success;
    public bool IsWarning => Level == LogLevel.Warning;
    public bool IsError => Level == LogLevel.Error;
    public bool IsInfo => Level == LogLevel.Info;

    /// <summary>Zbyvajici cas 1..0 (sirka casovace).</summary>
    [ObservableProperty]
    public partial double Remaining { get; set; } = 1;

    public bool Tick()
    {
        var left = 1 - (DateTime.UtcNow - Created).TotalMilliseconds / Duration.TotalMilliseconds;
        Remaining = Math.Clamp(left, 0, 1);
        return left <= 0;
    }
}
