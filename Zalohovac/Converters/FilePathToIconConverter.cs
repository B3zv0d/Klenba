using System.Globalization;
using Avalonia.Data.Converters;
using Zalohovac.Models;
using Zalohovac.Services;

namespace Zalohovac.Converters;

/// <summary>
/// Prevadi cestu (string) na <see cref="FileIconInfo"/> pres <see cref="FileIconResolver"/>.
/// ConverterParameter:
///   "folder"   - vynuti ikonu slozky,
///   "geometry" - vrati jen geometrii,
///   "brush"    - vrati jen barvu ikony,
///   "label"    - vrati kratky stitek typu (TSX, JSON...).
/// </summary>
public sealed class FilePathToIconConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var mode = parameter as string;
        var info = value switch
        {
            FileIconInfo existing => existing,
            string path when string.IsNullOrWhiteSpace(path) => null,
            string path when mode == "folder" || path.EndsWith('\\') || path.EndsWith('/') =>
                FileIconResolver.ResolveFolder(path, detectProject: false),
            string path => FileIconResolver.ResolveFile(path),
            _ => null,
        };

        if (info is null)
            return mode == "label" ? string.Empty : null;

        return mode switch
        {
            "geometry" => info.Geometry,
            "brush" => info.Brush,
            "label" => info.Label,
            _ => info,
        };
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
