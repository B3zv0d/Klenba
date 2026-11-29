using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Zalohovac.Models;
using Zalohovac.Themes;

namespace Zalohovac.Services;

/// <summary>
/// Aplikuje <see cref="ThemePalette"/> za behu: prepise vsechny tematicke stetce v Application.Resources
/// (UI je odkazuje pres DynamicResource), vcetne prepisu Fluent prvku (vstupy, ComboBox, CheckBox, RadioButton...).
/// </summary>
public static class ThemeService
{
    public static ThemePalette Current { get; private set; } = ThemePalette.Forest;

    public static event Action? Changed;

    public static void Apply(ThemePalette p, double dim)
    {
        var app = Application.Current;
        if (app is null)
            return;
        Current = p;
        dim = Math.Clamp(dim, 0, 1);
        var r = app.Resources;

        void Set(string key, Color c) => r[key] = new ImmutableSolidColorBrush(c);
        void SetA(string key, Color c, double alpha) => r[key] = new ImmutableSolidColorBrush(WithAlpha(c, alpha));

        var surfaceMain = Mix(p.Base, p.Deep, 0.35);
        var input = Mix(p.Deep, p.Base, 0.15);

        // ---------- zaklad ----------
        Set("BgDeepBrush", p.Deep);
        Set("BgTealBrush", p.Base);
        Set("WindowBackgroundBrush", p.Deep);
        SetA("SurfaceGlassMainBrush", surfaceMain, 0.76);
        SetA("SurfaceGlassTileBrush", p.Mid, 0.55);
        SetA("SurfaceGlassHoverBrush", p.Mid2, 0.76);
        SetA("SurfaceInputBrush", input, 0.76);
        SetA("SurfacePillNavBrush", p.Base, 0.82);
        SetA("SurfaceFooterBrush", input, 0.5);
        SetA("SurfaceSolidBrush", Mix(p.Base, p.Deep, 0.2), 0.98);

        SetA("BorderGlassSubtleBrush", p.Accent, 0.14);
        SetA("BorderGlassHoverBrush", p.Accent, 0.30);
        SetA("BorderAccentGlowBrush", p.Accent, 0.50);
        SetA("DividerBrush", p.Accent, 0.08);

        Set("AccentBrush", p.Accent);
        Set("AccentHoverBrush", Mix(p.Accent, Colors.White, 0.35));
        Set("AccentPressedBrush", Mix(p.Accent, Colors.Black, 0.12));
        SetA("AccentTintBrush", p.Accent, 0.15);
        SetA("AccentSoftBrush", p.Accent, 0.30);
        SetA("AccentFaintBrush", p.Accent, 0.06);
        Set("AccentTextOnBrush", p.AccentText);
        Set("PineBlueBrush", p.Pine);
        Set("StormyTealBrush", p.Mid2);
        Set("DarkSlateGreyBrush", p.Mid);
        Set("AccentMistBrush", p.Mist);

        Set("TextPrimaryBrush", p.TextPrimary);
        Set("TextSecondaryBrush", p.TextSecondary);
        Set("TextMutedBrush", p.TextMuted);

        r["TitleBandBrush"] = new ImmutableLinearGradientBrush(
            [
                new ImmutableGradientStop(0, WithAlpha(p.Deep, 0.55)),
                new ImmutableGradientStop(1, Colors.Transparent),
            ],
            startPoint: new RelativePoint(0, 0, RelativeUnit.Relative),
            endPoint: new RelativePoint(0, 1, RelativeUnit.Relative));

        SetA("ScrollTrackBrush", p.Accent, 0.05);
        SetA("ScrollThumbBrush", p.Accent, 0.28);
        SetA("ScrollThumbHoverBrush", p.Accent, 0.5);

        r["ProgressGradientBrush"] = Gradient(Mix(p.Pine, p.Accent, 0.45), p.Accent);
        r["CapacityGradientBrush"] = Gradient(p.Accent, Palette.Success);

        // ---------- pozadi: prekryv + mlzna zare ----------
        r["OverlayGradientBrush"] = new ImmutableLinearGradientBrush(
            [
                new ImmutableGradientStop(0, WithAlpha(p.Deep, 0.05 + 0.35 * dim)),
                new ImmutableGradientStop(0.35, WithAlpha(p.Base, 0.12 + 0.55 * dim)),
                new ImmutableGradientStop(0.7, WithAlpha(Mix(p.Base, p.Deep, 0.4), 0.3 + 0.55 * dim)),
                new ImmutableGradientStop(1, WithAlpha(p.Deep, 0.55 + 0.4 * dim)),
            ],
            startPoint: new RelativePoint(0, 0, RelativeUnit.Relative),
            endPoint: new RelativePoint(0, 1, RelativeUnit.Relative));
        r["GlowGradientBrush"] = new ImmutableRadialGradientBrush(
            [
                new ImmutableGradientStop(0, WithAlpha(p.Accent, 0.2)),
                new ImmutableGradientStop(0.6, WithAlpha(p.Pine, 0.05)),
                new ImmutableGradientStop(1, Colors.Transparent),
            ],
            center: new RelativePoint(0.5, 0, RelativeUnit.Relative),
            gradientOrigin: new RelativePoint(0.5, 0, RelativeUnit.Relative),
            radiusX: new RelativeScalar(0.65, RelativeUnit.Relative),
            radiusY: new RelativeScalar(0.55, RelativeUnit.Relative));

        // ---------- Fluent: akcentni barvy systemu ----------
        r["SystemAccentColor"] = p.Accent;
        r["SystemAccentColorLight1"] = Mix(p.Accent, Colors.White, 0.2);
        r["SystemAccentColorLight2"] = Mix(p.Accent, Colors.White, 0.4);
        r["SystemAccentColorLight3"] = Mix(p.Accent, Colors.White, 0.6);
        r["SystemAccentColorDark1"] = Mix(p.Accent, p.Deep, 0.2);
        r["SystemAccentColorDark2"] = Mix(p.Accent, p.Deep, 0.4);
        r["SystemAccentColorDark3"] = Mix(p.Accent, p.Deep, 0.6);

        // ---------- Fluent: vstupy ----------
        SetA("TextControlBackground", input, 0.76);
        SetA("TextControlBackgroundPointerOver", Mix(input, p.Base, 0.4), 0.82);
        SetA("TextControlBackgroundFocused", input, 0.9);
        SetA("TextControlBorderBrush", p.Accent, 0.18);
        SetA("TextControlBorderBrushPointerOver", p.Accent, 0.3);
        Set("TextControlBorderBrushFocused", p.Accent);
        foreach (var k in new[] { "TextControlForeground", "TextControlForegroundPointerOver", "TextControlForegroundFocused" })
            Set(k, p.TextPrimary);
        foreach (var k in new[] { "TextControlPlaceholderForeground", "TextControlPlaceholderForegroundPointerOver", "TextControlPlaceholderForegroundFocused" })
            Set(k, p.TextMuted);
        SetA("TextControlSelectionHighlightColor", p.Accent, 0.5);

        // ---------- Fluent: ComboBox ----------
        SetA("ComboBoxBackground", input, 0.76);
        SetA("ComboBoxBackgroundPointerOver", Mix(input, p.Base, 0.5), 0.82);
        SetA("ComboBoxBackgroundPressed", Mix(input, p.Base, 0.5), 0.9);
        SetA("ComboBoxBackgroundFocused", input, 0.76);
        SetA("ComboBoxBackgroundDisabled", input, 0.4);
        SetA("ComboBoxBorderBrush", p.Accent, 0.18);
        SetA("ComboBoxBorderBrushPointerOver", p.Accent, 0.3);
        SetA("ComboBoxBorderBrushPressed", p.Accent, 0.5);
        Set("ComboBoxForeground", p.TextPrimary);
        SetA("ComboBoxDropDownBackground", Mix(p.Base, p.Deep, 0.3), 0.98);
        SetA("ComboBoxDropDownBorderBrush", p.Accent, 0.25);
        SetA("ComboBoxItemBackgroundPointerOver", p.Accent, 0.07);
        SetA("ComboBoxItemBackgroundPressed", p.Accent, 0.12);
        SetA("ComboBoxItemBackgroundSelected", p.Accent, 0.12);
        SetA("ComboBoxItemBackgroundSelectedPointerOver", p.Accent, 0.16);
        foreach (var k in new[] { "ComboBoxItemForeground", "ComboBoxItemForegroundPointerOver", "ComboBoxItemForegroundSelected", "ComboBoxItemForegroundSelectedPointerOver" })
            Set(k, p.TextPrimary);
        Set("ComboBoxDropDownGlyphForeground", p.TextSecondary);

        // ---------- Fluent: TreeView / ListBox / ToolTip ----------
        SetA("TreeViewItemBackgroundPointerOver", p.Accent, 0.07);
        SetA("TreeViewItemBackgroundSelected", p.Accent, 0.1);
        SetA("TreeViewItemBackgroundSelectedPointerOver", p.Accent, 0.14);
        SetA("TreeViewItemBackgroundPressed", p.Accent, 0.14);
        foreach (var k in new[] { "TreeViewItemForeground", "TreeViewItemForegroundPointerOver", "TreeViewItemForegroundSelected", "TreeViewItemForegroundSelectedPointerOver", "TreeViewItemForegroundPressed" })
            Set(k, p.TextPrimary);
        SetA("ListBoxItemBackgroundPointerOver", p.Accent, 0.06);
        SetA("ListBoxItemBackgroundSelected", p.Accent, 0.1);
        SetA("ListBoxItemBackgroundSelectedPointerOver", p.Accent, 0.13);
        SetA("ListBoxItemBackgroundPressed", p.Accent, 0.13);
        SetA("ToolTipBackground", Mix(p.Base, p.Deep, 0.3), 0.97);
        SetA("ToolTipBorderBrush", p.Accent, 0.3);
        Set("ToolTipForeground", p.TextPrimary);

        // ---------- Fluent: CheckBox (tmave tonovane misto bileho) ----------
        var boxFill = WithAlpha(input, 0.85);
        var boxStroke = WithAlpha(p.Accent, 0.35);
        var checkedFill = WithAlpha(p.Accent, 0.16);
        var checkedFillHover = WithAlpha(p.Accent, 0.24);
        foreach (var s in new[] { "", "PointerOver", "Pressed" })
        {
            r["CheckBoxCheckBackgroundFillUnchecked" + s] = new ImmutableSolidColorBrush(s == "" ? boxFill : WithAlpha(Mix(input, p.Base, 0.5), 0.9));
            r["CheckBoxCheckBackgroundStrokeUnchecked" + s] = new ImmutableSolidColorBrush(s == "" ? boxStroke : WithAlpha(p.Accent, 0.6));
            r["CheckBoxCheckBackgroundFillChecked" + s] = new ImmutableSolidColorBrush(s == "" ? checkedFill : checkedFillHover);
            r["CheckBoxCheckBackgroundStrokeChecked" + s] = new ImmutableSolidColorBrush(WithAlpha(p.Accent, s == "" ? 0.75 : 1));
            r["CheckBoxCheckGlyphForegroundChecked" + s] = new ImmutableSolidColorBrush(p.Accent);
            r["CheckBoxCheckBackgroundFillIndeterminate" + s] = new ImmutableSolidColorBrush(s == "" ? checkedFill : checkedFillHover);
            r["CheckBoxCheckBackgroundStrokeIndeterminate" + s] = new ImmutableSolidColorBrush(WithAlpha(p.Accent, s == "" ? 0.6 : 0.9));
            r["CheckBoxCheckGlyphForegroundIndeterminate" + s] = new ImmutableSolidColorBrush(p.Accent);
            r["CheckBoxForegroundUnchecked" + s] = new ImmutableSolidColorBrush(p.TextSecondary);
            r["CheckBoxForegroundChecked" + s] = new ImmutableSolidColorBrush(p.TextPrimary);
            r["CheckBoxForegroundIndeterminate" + s] = new ImmutableSolidColorBrush(p.TextPrimary);
        }

        // ---------- Fluent: RadioButton ----------
        foreach (var s in new[] { "", "PointerOver", "Pressed" })
        {
            r["RadioButtonOuterEllipseStroke" + s] = new ImmutableSolidColorBrush(s == "" ? boxStroke : WithAlpha(p.Accent, 0.6));
            r["RadioButtonOuterEllipseFill" + s] = new ImmutableSolidColorBrush(boxFill);
            r["RadioButtonOuterEllipseCheckedStroke" + s] = new ImmutableSolidColorBrush(p.Accent);
            r["RadioButtonOuterEllipseCheckedFill" + s] = new ImmutableSolidColorBrush(s == "" ? checkedFill : checkedFillHover);
            r["RadioButtonCheckGlyphFill" + s] = new ImmutableSolidColorBrush(p.Accent);
            r["RadioButtonCheckGlyphStroke" + s] = new ImmutableSolidColorBrush(p.Accent);
        }

        // ---------- Fluent: ToggleSwitch ----------
        foreach (var s in new[] { "", "PointerOver", "Pressed" })
        {
            r["ToggleSwitchFillOn" + s] = new ImmutableSolidColorBrush(s == "" ? checkedFill : checkedFillHover);
            r["ToggleSwitchStrokeOn" + s] = new ImmutableSolidColorBrush(p.Accent);
            r["ToggleSwitchKnobFillOn" + s] = new ImmutableSolidColorBrush(p.Accent);
            r["ToggleSwitchFillOff" + s] = new ImmutableSolidColorBrush(boxFill);
            r["ToggleSwitchStrokeOff" + s] = new ImmutableSolidColorBrush(s == "" ? boxStroke : WithAlpha(p.Accent, 0.6));
            r["ToggleSwitchKnobFillOff" + s] = new ImmutableSolidColorBrush(p.TextSecondary);
        }

        Palette.SetAccent(p.Accent, p.Mist);
        Changed?.Invoke();
    }

    public static Color WithAlpha(Color c, double alpha) =>
        Color.FromArgb((byte)Math.Round(Math.Clamp(alpha, 0, 1) * 255), c.R, c.G, c.B);

    public static Color Mix(Color a, Color b, double t) => Color.FromArgb(
        (byte)Math.Round(a.A + (b.A - a.A) * t),
        (byte)Math.Round(a.R + (b.R - a.R) * t),
        (byte)Math.Round(a.G + (b.G - a.G) * t),
        (byte)Math.Round(a.B + (b.B - a.B) * t));

    private static IBrush Gradient(Color from, Color to) => new ImmutableLinearGradientBrush(
        [new ImmutableGradientStop(0, from), new ImmutableGradientStop(1, to)],
        startPoint: new RelativePoint(0, 0, RelativeUnit.Relative),
        endPoint: new RelativePoint(1, 0, RelativeUnit.Relative));
}
