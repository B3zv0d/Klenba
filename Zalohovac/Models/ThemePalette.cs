using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Zalohovac.Models;

/// <summary>Vzorek barvy pro nahled palety.</summary>
public sealed record ColorSwatch(string Name, Color Color)
{
    public IBrush Brush => new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Color);
    public string Hex => $"#{Color.R:X2}{Color.G:X2}{Color.B:X2}";
    public string DisplayName => Zalohovac.Services.Loc.T(Name);
}

/// <summary>
/// Zakladni barvy tematu. Vsechny stetce UI se z nich odvozuji v <see cref="Services.ThemeService"/>.
/// Vychozi = lesni paleta; z vlastniho obrazku pozadi se paleta dopocita automaticky.
/// </summary>
public sealed record ThemePalette(
    string Name,
    Color Deep,
    Color Base,
    Color Mid,
    Color Mid2,
    Color Pine,
    Color Accent,
    Color AccentText,
    Color Mist,
    Color TextPrimary,
    Color TextSecondary,
    Color TextMuted)
{
    /// <summary>Vychozi lesni paleta: Dark Teal, Dark Slate Grey, Stormy Teal, Pine Blue, Light Blue.</summary>
    public static ThemePalette Forest { get; } = new(
        "Mlhavý les",
        Color.Parse("#081A1B"),
        Color.Parse("#113334"),
        Color.Parse("#20534F"),
        Color.Parse("#2C6565"),
        Color.Parse("#3E7977"),
        Color.Parse("#B9DAE0"),
        Color.Parse("#0B2224"),
        Color.Parse("#8DBFC5"),
        Color.Parse("#EEF6F7"),
        Color.Parse("#A9C7CB"),
        Color.Parse("#739A9E"));

    public IReadOnlyList<ColorSwatch> Swatches =>
    [
        new("Hloubka", Deep),
        new("Základ", Base),
        new("Povrch", Mid),
        new("Dlaždice", Mid2),
        new("Sekundární", Pine),
        new("Akcent", Accent),
        new("Text", TextPrimary),
    ];

    /// <summary>Spocita paletu z obrazku: dominantni odstin pro povrchy, nejzivejsi odstin pro akcent.</summary>
    public static ThemePalette FromImage(string path)
    {
        using var stream = File.OpenRead(path);
        using var bitmap = Bitmap.DecodeToWidth(stream, 120, BitmapInterpolationMode.MediumQuality);
        var w = bitmap.PixelSize.Width;
        var h = bitmap.PixelSize.Height;
        var stride = w * 4;
        var buffer = new byte[stride * h];
        var handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
        try
        {
            bitmap.CopyPixels(new PixelRect(0, 0, w, h), handle.AddrOfPinnedObject(), buffer.Length, stride);
        }
        finally
        {
            handle.Free();
        }

        var rgba = bitmap.Format is { } fmt && fmt == PixelFormat.Rgba8888;
        return FromPixels(buffer, rgba, Path.GetFileNameWithoutExtension(path));
    }

    internal static ThemePalette FromPixels(byte[] buffer, bool rgba, string name)
    {
        const int bins = 36;
        var hueWeight = new double[bins];
        var hueSat = new double[bins];
        var vivid = new double[bins];
        double lumSum = 0, chromaSum = 0;
        var count = 0;

        for (var i = 0; i + 3 < buffer.Length; i += 4)
        {
            double r, g, b;
            if (rgba) { r = buffer[i]; g = buffer[i + 1]; b = buffer[i + 2]; }
            else { b = buffer[i]; g = buffer[i + 1]; r = buffer[i + 2]; }
            if (buffer[i + 3] < 128)
                continue;

            var (hh, s, l) = ToHsl(r / 255, g / 255, b / 255);
            var chroma = s * (1 - Math.Abs(2 * l - 1));
            var bin = (int)(hh / 360 * bins) % bins;
            hueWeight[bin] += chroma;
            hueSat[bin] += s * chroma;
            // "zive" barvy: syte a ne prilis tmave/svetle
            if (s > 0.35 && l is > 0.25 and < 0.85)
                vivid[bin] += s * chroma;
            lumSum += l;
            chromaSum += chroma;
            count++;
        }

        if (count == 0)
            return Forest;

        // vyhlazeni histogramu (sousedni biny)
        double Smooth(double[] a, int i) => a[(i + bins - 1) % bins] * 0.5 + a[i] + a[(i + 1) % bins] * 0.5;

        var domBin = Enumerable.Range(0, bins).MaxBy(i => Smooth(hueWeight, i));
        var domHue = (domBin + 0.5) * 360.0 / bins;
        var avgChroma = chromaSum / count;
        var domSat = hueWeight[domBin] > 0 ? hueSat[domBin] / hueWeight[domBin] : 0;
        var baseSat = avgChroma < 0.03 ? 0.06 : Math.Clamp(domSat * 0.9, 0.12, 0.55);

        // akcent: nejzivejsi odstin vzdaleny od dominantniho, jinak dominantni
        var accBin = Enumerable.Range(0, bins).MaxBy(i => Smooth(vivid, i));
        var accHue = domHue;
        var hueDistance = Math.Abs(((accBin - domBin) % bins + bins + bins / 2) % bins - bins / 2) * 360.0 / bins;
        if (Smooth(vivid, accBin) > Smooth(hueWeight, domBin) * 0.12 && hueDistance >= 40)
            accHue = (accBin + 0.5) * 360.0 / bins;
        var accSat = avgChroma < 0.03 ? 0.18 : Math.Clamp(domSat + 0.15, 0.35, 0.7);

        return new ThemePalette(
            string.IsNullOrWhiteSpace(name) ? "Vlastní pozadí" : name,
            FromHsl(domHue, baseSat * 0.75, 0.065),
            FromHsl(domHue, baseSat * 0.85, 0.13),
            FromHsl(domHue, baseSat * 0.7, 0.21),
            FromHsl(domHue, baseSat * 0.65, 0.27),
            FromHsl(domHue, baseSat * 0.55, 0.36),
            FromHsl(accHue, accSat, 0.80),
            FromHsl(accHue, 0.5, 0.09),
            FromHsl(domHue, Math.Max(0.18, baseSat * 0.7), 0.66),
            FromHsl(domHue, Math.Min(0.3, baseSat), 0.95),
            FromHsl(domHue, Math.Min(0.25, baseSat * 0.8), 0.75),
            FromHsl(domHue, Math.Min(0.18, baseSat * 0.6), 0.53));
    }

    private static (double H, double S, double L) ToHsl(double r, double g, double b)
    {
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var l = (max + min) / 2;
        if (max - min < 1e-6)
            return (0, 0, l);
        var d = max - min;
        var s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
        double hh;
        if (max == r) hh = (g - b) / d + (g < b ? 6 : 0);
        else if (max == g) hh = (b - r) / d + 2;
        else hh = (r - g) / d + 4;
        return (hh * 60, s, l);
    }

    public static Color FromHsl(double h, double s, double l, byte a = 255)
    {
        h = ((h % 360) + 360) % 360 / 360;
        s = Math.Clamp(s, 0, 1);
        l = Math.Clamp(l, 0, 1);
        double r, g, b;
        if (s < 1e-6)
        {
            r = g = b = l;
        }
        else
        {
            var q = l < 0.5 ? l * (1 + s) : l + s - l * s;
            var p = 2 * l - q;
            r = Hue(p, q, h + 1.0 / 3);
            g = Hue(p, q, h);
            b = Hue(p, q, h - 1.0 / 3);
        }

        return Color.FromArgb(a, (byte)Math.Round(r * 255), (byte)Math.Round(g * 255), (byte)Math.Round(b * 255));

        static double Hue(double p, double q, double t)
        {
            if (t < 0) t += 1;
            if (t > 1) t -= 1;
            if (t < 1.0 / 6) return p + (q - p) * 6 * t;
            if (t < 1.0 / 2) return q;
            if (t < 2.0 / 3) return p + (q - p) * (2.0 / 3 - t) * 6;
            return p;
        }
    }
}
