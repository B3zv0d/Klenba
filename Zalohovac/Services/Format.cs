using System.Globalization;

namespace Zalohovac.Services;

/// <summary>Formatovani velikosti, rychlosti a poctu (tecka jako desetinny oddelovac jako v navrhu).</summary>
public static class Format
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly NumberFormatInfo Grouped = new() { NumberGroupSeparator = " ", NumberDecimalDigits = 0 };

    private static readonly string[] Units = ["B", "KB", "MB", "GB", "TB"];

    public static string Bytes(long bytes)
    {
        var (value, unit) = Split(bytes);
        return $"{value} {unit}";
    }

    /// <summary>Rozdeli velikost na hodnotu a jednotku: (12.40, "GB").</summary>
    public static (string Value, string Unit) Split(long bytes)
    {
        double v = Math.Max(0, bytes);
        var i = 0;
        while (v >= 1024 && i < Units.Length - 1)
        {
            v /= 1024;
            i++;
        }

        var text = i == 0 ? v.ToString("0", Inv) : v.ToString(v >= 100 ? "0.0" : "0.00", Inv);
        return (text, Units[i]);
    }

    /// <summary>Velikost vzdy v GB (KPI dlazdice).</summary>
    public static string Gigabytes(long bytes) => (bytes / 1024d / 1024d / 1024d).ToString("0.00", Inv);

    public static string Speed(double bytesPerSecond)
    {
        var mb = bytesPerSecond / 1024d / 1024d;
        return mb >= 100 ? mb.ToString("0", Inv) : mb.ToString("0.0", Inv);
    }

    public static string Count(long n) => n.ToString("N0", Grouped);

    public static string Percent(double p) => $"{Math.Clamp(p, 0, 100).ToString("0", Inv)} %";

    public static string Duration(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours} h {t.Minutes} min"
        : t.TotalMinutes >= 1 ? $"{t.Minutes} min {t.Seconds} s"
        : $"{Math.Max(0, t.Seconds)} s";
}
