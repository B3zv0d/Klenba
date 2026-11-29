using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Zalohovac.Services;

namespace Zalohovac.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        ThemeService.Changed += UpdateWindowIcon;
        Opened += (_, _) => UpdateWindowIcon();
        Closed += (_, _) => ThemeService.Changed -= UpdateWindowIcon;
    }

    /// <summary>Po vyberu disku nebo slozky zavre panel s disky.</summary>
    private void OnDriveChosen(object? sender, RoutedEventArgs e) => DriveButton.Flyout?.Hide();

    /// <summary>
    /// Ikona okna a hlavniho panelu se prebarvi podle aktivni palety (vychozi les i vlastni pozadi).
    /// </summary>
    private void UpdateWindowIcon()
    {
        if (Application.Current?.TryGetResource("LogoKlenba", null, out var res) != true || res is not Geometry logo)
            return;

        var p = ThemeService.Current;
        const int size = 64;
        var bitmap = new RenderTargetBitmap(new PixelSize(size, size), new Vector(96, 96));
        using (var ctx = bitmap.CreateDrawingContext())
        {
            var tile = new RoundedRect(new Rect(2, 2, size - 4, size - 4), 15);
            ctx.DrawRectangle(new SolidColorBrush(p.Base), new Pen(new SolidColorBrush(p.Pine), 1.5), tile);

            // logo (256x256 prostor, bbox 28..228 x 57..214) vycentrovane na 64 % dlazdice
            const double scale = size / 256.0 * 0.64;
            var transform = Matrix.CreateTranslation(-128, -135.5) * Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(size / 2.0, size / 2.0 - 0.5);
            using (ctx.PushTransform(transform))
                ctx.DrawGeometry(new SolidColorBrush(p.Accent), null, logo);
        }

        Icon = new WindowIcon(bitmap);
    }
}
