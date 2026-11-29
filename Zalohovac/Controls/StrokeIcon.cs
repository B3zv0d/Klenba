using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Zalohovac.Controls;

/// <summary>
/// Vektorova tahova ikona (24x24 viewbox) se zaoblenymi konci.
/// Barvu dedi z Foreground rodice (napr. tlacitka), takze reaguje na hover/aktivni stav.
/// StrokeThickness je ve vyslednych pixelech nezavisle na velikosti ikony.
/// </summary>
public class StrokeIcon : Control
{
    public static readonly StyledProperty<Geometry?> DataProperty =
        AvaloniaProperty.Register<StrokeIcon, Geometry?>(nameof(Data));

    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        TextElement.ForegroundProperty.AddOwner<StrokeIcon>();

    public static readonly StyledProperty<double> StrokeThicknessProperty =
        AvaloniaProperty.Register<StrokeIcon, double>(nameof(StrokeThickness), 1.6);

    static StrokeIcon()
    {
        AffectsRender<StrokeIcon>(DataProperty, ForegroundProperty, StrokeThicknessProperty);
    }

    public Geometry? Data
    {
        get => GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public double StrokeThickness
    {
        get => GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) => new(16, 16);

    public override void Render(DrawingContext context) =>
        DrawIcon(context, Data, Foreground, new Rect(Bounds.Size), StrokeThickness);

    internal static void DrawIcon(DrawingContext context, Geometry? geometry, IBrush? brush, Rect area, double strokePx)
    {
        if (geometry is null || brush is null || area.Width <= 0 || area.Height <= 0)
            return;

        var size = Math.Min(area.Width, area.Height);
        var scale = size / 24.0;
        var x = area.X + (area.Width - size) / 2;
        var y = area.Y + (area.Height - size) / 2;
        var pen = new Pen(brush, strokePx / scale, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);

        using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(x, y)))
        {
            context.DrawGeometry(null, pen, geometry);
        }
    }
}
