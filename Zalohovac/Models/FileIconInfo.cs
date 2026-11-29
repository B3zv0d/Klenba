using Avalonia.Media;

namespace Zalohovac.Models;

/// <summary>
/// Vysledek <see cref="Services.FileIconResolver"/>: vektorova geometrie + barva ikony.
/// </summary>
/// <param name="Key">Klic zdroje v Assets/FileIcons.axaml (napr. IconFileCSharp).</param>
/// <param name="Geometry">Tahova geometrie 24x24.</param>
/// <param name="Brush">Barva ikony.</param>
/// <param name="Tint">Tonovane pozadi ikony (cca 14 % kryti).</param>
/// <param name="Border">Jemny lem pozadi ikony.</param>
/// <param name="Label">Kratky stitek typu (C#, TSX, JSON, Next.js ...).</param>
public sealed record FileIconInfo(
    string Key,
    Geometry? Geometry,
    IBrush Brush,
    IBrush Tint,
    IBrush Border,
    string Label);
