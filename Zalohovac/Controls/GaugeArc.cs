using System.Globalization;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media;

namespace Zalohovac.Controls;

/// <summary>
/// Polokruhovy ukazatel postupu: rysky, prechodovy oblouk, svitici koncovy bod a plynule pocitane procento.
/// Hodnota (0-100) se animuje, takze cislo i oblouk "dobihaji" k cilove hodnote.
/// </summary>
public class GaugeArc : Control
{
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<GaugeArc, double>(nameof(Value));

    public static readonly StyledProperty<IBrush?> TrackBrushProperty =
        AvaloniaProperty.Register<GaugeArc, IBrush?>(nameof(TrackBrush));

    public static readonly StyledProperty<IBrush?> AccentBrushProperty =
        AvaloniaProperty.Register<GaugeArc, IBrush?>(nameof(AccentBrush));

    public static readonly StyledProperty<IBrush?> SecondaryBrushProperty =
        AvaloniaProperty.Register<GaugeArc, IBrush?>(nameof(SecondaryBrush));

    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        AvaloniaProperty.Register<GaugeArc, IBrush?>(nameof(Foreground));

    public static readonly StyledProperty<double> ThicknessProperty =
        AvaloniaProperty.Register<GaugeArc, double>(nameof(Thickness), 9);

    static GaugeArc()
    {
        AffectsRender<GaugeArc>(ValueProperty, TrackBrushProperty, AccentBrushProperty, SecondaryBrushProperty, ForegroundProperty, ThicknessProperty);
    }

    public GaugeArc()
    {
        Transitions =
        [
            new DoubleTransition { Property = ValueProperty, Duration = TimeSpan.FromMilliseconds(650), Easing = new CubicEaseOut() },
        ];
    }

    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public IBrush? TrackBrush { get => GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }
    public IBrush? AccentBrush { get => GetValue(AccentBrushProperty); set => SetValue(AccentBrushProperty, value); }
    public IBrush? SecondaryBrush { get => GetValue(SecondaryBrushProperty); set => SetValue(SecondaryBrushProperty, value); }
    public IBrush? Foreground { get => GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }
    public double Thickness { get => GetValue(ThicknessProperty); set => SetValue(ThicknessProperty, value); }

    protected override Size MeasureOverride(Size availableSize) => new(150, 86);

    public override void Render(DrawingContext ctx)
    {
        var w = Bounds.Width;
        var h = Bounds.Height;
        var t = Thickness;
        var radius = Math.Min(w / 2 - t, h - t - 2);
        if (radius <= 4)
            return;

        var center = new Point(w / 2, t + radius + 1);
        var value = Math.Clamp(Value, 0, 100);
        var accent = AccentBrush ?? Brushes.LightBlue;
        var accentColor = (accent as ISolidColorBrush)?.Color ?? Colors.LightBlue;
        var secondaryColor = (SecondaryBrush as ISolidColorBrush)?.Color ?? accentColor;

        // rysky po obvodu
        var tickPen = new Pen(TrackBrush ?? Brushes.Gray, 1.4, lineCap: PenLineCap.Round);
        const int ticks = 20;
        for (var i = 0; i <= ticks; i++)
        {
            var a = Math.PI + Math.PI * i / ticks;
            var outer = radius + t / 2 + 7;
            var inner = outer - (i % 5 == 0 ? 6 : 3.5);
            ctx.DrawLine(tickPen, Point(center, a, inner), Point(center, a, outer));
        }

        // podkladovy oblouk
        ctx.DrawGeometry(null, new Pen(TrackBrush ?? Brushes.Gray, t, lineCap: PenLineCap.Round), Arc(center, radius, 0, 180));

        if (value > 0.05)
        {
            var sweep = 180 * value / 100;
            var gradient = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(secondaryColor, 0),
                    new GradientStop(accentColor, 1),
                },
            };
            ctx.DrawGeometry(null, new Pen(gradient, t, lineCap: PenLineCap.Round), Arc(center, radius, 0, sweep));

            // svitici koncovy bod
            var end = Point(center, Math.PI + Math.PI * value / 100, radius);
            ctx.DrawEllipse(new SolidColorBrush(accentColor, 0.18), null, end, t * 1.35, t * 1.35);
            ctx.DrawEllipse(new SolidColorBrush(accentColor, 0.35), null, end, t * 0.95, t * 0.95);
            ctx.DrawEllipse(Brushes.White, null, end, t * 0.38, t * 0.38);
        }

        // procento (pocita se plynule diky animaci hodnoty)
        var number = new FormattedText(
            Math.Round(value).ToString("0", CultureInfo.InvariantCulture),
            CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Cascadia Code, Consolas"), FontStyle.Normal, FontWeight.SemiBold),
            radius * 0.62, Foreground ?? Brushes.White);
        var percent = new FormattedText(
            "%", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Cascadia Code, Consolas"), FontStyle.Normal, FontWeight.Medium),
            radius * 0.3, (IBrush?)SecondaryBrush ?? accent);
        var total = number.Width + 2 + percent.Width;
        var baseY = center.Y - number.Height * 0.78;
        ctx.DrawText(number, new Point(center.X - total / 2, baseY));
        ctx.DrawText(percent, new Point(center.X - total / 2 + number.Width + 2, baseY + number.Height - percent.Height - number.Height * 0.12));
    }

    private static Point Point(Point c, double angle, double r) => new(c.X + r * Math.Cos(angle), c.Y + r * Math.Sin(angle));

    /// <summary>Oblouk zleva (180 stupnu) po smeru hodinovych rucicek pres vrchol.</summary>
    private static Geometry Arc(Point c, double r, double fromDeg, double sweepDeg)
    {
        var a0 = Math.PI + fromDeg * Math.PI / 180;
        var a1 = Math.PI + (fromDeg + sweepDeg) * Math.PI / 180;
        var g = new StreamGeometry();
        using (var s = g.Open())
        {
            s.BeginFigure(Point(c, a0, r), false);
            s.ArcTo(Point(c, a1, r), new Size(r, r), 0, sweepDeg > 180, SweepDirection.Clockwise);
            s.EndFigure(false);
        }

        return g;
    }
}
