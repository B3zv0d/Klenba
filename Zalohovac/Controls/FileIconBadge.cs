using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Zalohovac.Models;

namespace Zalohovac.Controls;

/// <summary>
/// Barevna VS Code ikona souboru/slozky v jemne tonovanem zaoblenem ctverci.
/// </summary>
public class FileIconBadge : Control
{
    public static readonly StyledProperty<FileIconInfo?> InfoProperty =
        AvaloniaProperty.Register<FileIconBadge, FileIconInfo?>(nameof(Info));

    public static readonly StyledProperty<double> IconSizeProperty =
        AvaloniaProperty.Register<FileIconBadge, double>(nameof(IconSize), 16);

    public static readonly StyledProperty<double> BoxSizeProperty =
        AvaloniaProperty.Register<FileIconBadge, double>(nameof(BoxSize), 32);

    public static readonly StyledProperty<double> BoxRadiusProperty =
        AvaloniaProperty.Register<FileIconBadge, double>(nameof(BoxRadius), 10);

    public static readonly StyledProperty<bool> ShowBoxProperty =
        AvaloniaProperty.Register<FileIconBadge, bool>(nameof(ShowBox), true);

    public static readonly StyledProperty<double> StrokeThicknessProperty =
        AvaloniaProperty.Register<FileIconBadge, double>(nameof(StrokeThickness), 1.6);

    static FileIconBadge()
    {
        AffectsRender<FileIconBadge>(InfoProperty, IconSizeProperty, BoxRadiusProperty, ShowBoxProperty, StrokeThicknessProperty);
        AffectsMeasure<FileIconBadge>(IconSizeProperty, BoxSizeProperty, ShowBoxProperty);
    }

    public FileIconInfo? Info { get => GetValue(InfoProperty); set => SetValue(InfoProperty, value); }
    public double IconSize { get => GetValue(IconSizeProperty); set => SetValue(IconSizeProperty, value); }
    public double BoxSize { get => GetValue(BoxSizeProperty); set => SetValue(BoxSizeProperty, value); }
    public double BoxRadius { get => GetValue(BoxRadiusProperty); set => SetValue(BoxRadiusProperty, value); }
    public bool ShowBox { get => GetValue(ShowBoxProperty); set => SetValue(ShowBoxProperty, value); }
    public double StrokeThickness { get => GetValue(StrokeThicknessProperty); set => SetValue(StrokeThicknessProperty, value); }

    protected override Size MeasureOverride(Size availableSize)
    {
        var s = ShowBox ? BoxSize : IconSize;
        return new Size(s, s);
    }

    public override void Render(DrawingContext context)
    {
        var info = Info;
        if (info is null)
            return;

        var bounds = new Rect(Bounds.Size);
        if (ShowBox)
        {
            var box = bounds.Deflate(0.5);
            context.DrawRectangle(info.Tint, new Pen(info.Border, 1), new RoundedRect(box, BoxRadius));
        }

        var iconRect = new Rect(
            (bounds.Width - IconSize) / 2,
            (bounds.Height - IconSize) / 2,
            IconSize,
            IconSize);
        StrokeIcon.DrawIcon(context, info.Geometry, info.Brush, iconRect, StrokeThickness);
    }
}
