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

        // Panel s disky se otevre primo pod hornim pruhem disku a ma stejnou sirku.
        if (DriveButton.Flyout is Flyout driveFlyout)
        {
            driveFlyout.HorizontalOffset = -4;
            driveFlyout.VerticalOffset = 10;
            driveFlyout.Opening += (_, _) =>
            {
                var offset = DriveButton.TranslatePoint(default, DrivePill) ?? new Point(4, 4);
                driveFlyout.HorizontalOffset = -offset.X;
                driveFlyout.VerticalOffset = DrivePill.Bounds.Height - offset.Y - DriveButton.Bounds.Height + 6;
                if (driveFlyout.Content is Control content)
                    content.Width = Math.Max(440, DrivePill.Bounds.Width - 18);
            };
        }

        ThemeService.Changed += UpdateWindowIcon;
        Opened += (_, _) => UpdateWindowIcon();
        Closed += (_, _) => ThemeService.Changed -= UpdateWindowIcon;
    }

    /// <summary>
    /// Vyber disku v panelu. Akce se provede primo zde: zavreni panelu odpoji tlacitko od vizualniho stromu
    /// a prikaz navazany bindingem by se uz neprovedl.
    /// </summary>
    private void OnDriveCardClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: Models.DriveItem drive } && DataContext is ViewModels.MainWindowViewModel vm)
            vm.SelectDriveCommand.Execute(drive);
        DriveButton.Flyout?.Hide();
    }

    private void OnChangeTargetClick(object? sender, RoutedEventArgs e)
    {
        DriveButton.Flyout?.Hide();
        if (DataContext is ViewModels.MainWindowViewModel vm)
            vm.ChooseTargetFolderCommand.Execute(null);
    }

    /// <summary>
    /// Ikona okna a hlavniho panelu se prebarvi podle aktivni palety (vychozi les i vlastni pozadi).
    /// </summary>
    private void UpdateWindowIcon()
    {
        if (Application.Current?.TryGetResource("LogoKlenba", null, out var res) != true || res is not Geometry logo)
            return;

        var p = ThemeService.Current;
        const int size = 128;
        var bitmap = new RenderTargetBitmap(new PixelSize(size, size), new Vector(96, 96));
        using (var ctx = bitmap.CreateDrawingContext())
        {
            // dlazdice s diagonalnim prechodem palety (stejne jako Assets/app.ico)
            var tileBrush = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(p.Pine, 0),
                    new GradientStop(ThemeService.Mix(p.Base, p.Pine, 0.35), 0.55),
                    new GradientStop(p.Deep, 1),
                },
            };
            var tile = new RoundedRect(new Rect(3, 3, size - 6, size - 6), 29);
            ctx.DrawRectangle(tileBrush, new Pen(new SolidColorBrush(p.Accent, 0.35), 1.5), tile);

            var markBrush = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Colors.White, 0), new GradientStop(p.Accent, 1) },
            };

            // logo (256x256 prostor, bbox 28..228 x 57..214) vycentrovane na 74 % dlazdice
            const double scale = size / 256.0 * 0.74;
            var transform = Matrix.CreateTranslation(-128, -135.5) * Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(size / 2.0, size / 2.0 + 2);
            using (ctx.PushTransform(transform))
                ctx.DrawGeometry(markBrush, null, logo);
        }

        Icon = new WindowIcon(bitmap);
    }
}
