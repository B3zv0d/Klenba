using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Zalohovac.Themes;

/// <summary>
/// Design tokeny pro pouziti v C# (stavove stetce, ikony). Stavove barvy jsou pevne,
/// akcent a mlzna barva se meni s aktivnim tematem (<see cref="Services.ThemeService"/>).
/// </summary>
public static class Palette
{
    public static readonly Color Success = Color.Parse("#4CC38A");
    public static readonly Color Warning = Color.Parse("#F5B742");
    public static readonly Color Danger = Color.Parse("#F06464");

    public static IBrush AccentBrush { get; private set; } = Solid(Color.Parse("#B9DAE0"));
    public static IBrush AccentTint { get; private set; } = Tint(Color.Parse("#B9DAE0"), 0.15);
    public static IBrush MistBrush { get; private set; } = Solid(Color.Parse("#8DBFC5"));
    public static IBrush MistTint { get; private set; } = Tint(Color.Parse("#8DBFC5"), 0.12);

    public static readonly IBrush SuccessBrush = Solid(Success);
    public static readonly IBrush WarningBrush = Solid(Warning);
    public static readonly IBrush DangerBrush = Solid(Danger);
    public static readonly IBrush SuccessTint = Tint(Success, 0.15);
    public static readonly IBrush WarningTint = Tint(Warning, 0.15);
    public static readonly IBrush DangerTint = Tint(Danger, 0.15);

    internal static void SetAccent(Color accent, Color mist)
    {
        AccentBrush = Solid(accent);
        AccentTint = Tint(accent, 0.15);
        MistBrush = Solid(mist);
        MistTint = Tint(mist, 0.12);
    }

    public static IBrush Solid(Color c) => new ImmutableSolidColorBrush(c);

    public static IBrush Tint(Color c, double opacity) =>
        new ImmutableSolidColorBrush(Color.FromArgb((byte)Math.Round(255 * opacity), c.R, c.G, c.B));
}
