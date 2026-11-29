using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Zalohovac.Models;
using Zalohovac.Services;

namespace Zalohovac.ViewModels;

/// <summary>Vzhled: vlastni pozadi s automatickou paletou, ztmaveni, navrat k vychozimu lesnimu motivu.</summary>
public partial class AppearanceViewModel : ViewModelBase
{
    private static readonly string[] ImageExtensions = [".jpg", ".jpeg", ".png", ".webp", ".bmp"];
    private readonly AppSettings _settings;
    private readonly Action _save;
    private readonly Action<string, LogLevel> _notify;
    private bool _loading = true;

    public AppearanceViewModel(AppSettings settings, Action save, Action<string, LogLevel> notify)
    {
        _settings = settings;
        _save = save;
        _notify = notify;
        Dim = settings.BackgroundDim;

        if (!string.IsNullOrEmpty(settings.CustomBackgroundPath) && File.Exists(settings.CustomBackgroundPath)
            && TryLoad(settings.CustomBackgroundPath, out var bmp, out var palette))
        {
            Apply(bmp, palette, isCustom: true);
        }
        else
        {
            ApplyDefault();
        }

        _loading = false;
    }

    public static string BackgroundsDirectory => Path.Combine(SettingsService.SettingsDirectory, "backgrounds");

    [ObservableProperty] public partial Bitmap? BackgroundImage { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ThemeLabel))]
    public partial bool IsCustom { get; set; }

    [ObservableProperty] public partial string PaletteName { get; set; } = ThemePalette.Forest.Name;

    public string ThemeLabel => IsCustom ? "Vlastní pozadí · paleta vypočtená z obrázku" : "Výchozí motiv · Mlhavý les";

    public ObservableCollection<ColorSwatch> Swatches { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DimText))]
    public partial double Dim { get; set; }

    public string DimText => $"{Dim * 100:0} %";

    partial void OnDimChanged(double value)
    {
        if (_loading)
            return;
        ThemeService.Apply(ThemeService.Current, value);
        _settings.BackgroundDim = value;
        _save();
    }

    [RelayCommand]
    private async Task UploadBackground()
    {
        var files = await DialogService.PickFilesAsync("Vyberte obrázek pozadí (JPG, PNG, WEBP)");
        var file = files.FirstOrDefault();
        if (file is not null)
            SetCustomBackground(file);
    }

    public void SetCustomBackground(string file)
    {
        var ext = Path.GetExtension(file).ToLowerInvariant();
        if (!ImageExtensions.Contains(ext))
        {
            _notify("Podporované formáty pozadí: JPG, PNG, WEBP, BMP.", LogLevel.Warning);
            return;
        }

        try
        {
            Directory.CreateDirectory(BackgroundsDirectory);
            var target = Path.Combine(BackgroundsDirectory, $"background_{DateTime.Now:yyyyMMdd_HHmmss}{ext}");
            File.Copy(file, target, overwrite: true);

            if (!TryLoad(target, out var bmp, out var palette))
            {
                File.Delete(target);
                _notify("Obrázek se nepodařilo načíst.", LogLevel.Error);
                return;
            }

            var old = _settings.CustomBackgroundPath;
            Apply(bmp, palette with { Name = Path.GetFileNameWithoutExtension(file) }, isCustom: true);
            _settings.CustomBackgroundPath = target;
            _save();
            TryDelete(old);
            _notify("Pozadí nastaveno a barevné schéma přepočítáno podle obrázku.", LogLevel.Success);
        }
        catch (Exception ex)
        {
            _notify($"Pozadí se nepodařilo nastavit: {ex.Message}", LogLevel.Error);
        }
    }

    [RelayCommand]
    private void ResetToDefault()
    {
        var old = _settings.CustomBackgroundPath;
        _settings.CustomBackgroundPath = null;
        Dim = 0.5;
        ApplyDefault();
        _save();
        TryDelete(old);
        _notify("Obnoven výchozí lesní motiv.", LogLevel.Info);
    }

    private void ApplyDefault()
    {
        using var stream = AssetLoader.Open(new Uri("avares://Klenba/Assets/forest.jpg"));
        Apply(new Bitmap(stream), ThemePalette.Forest, isCustom: false);
    }

    private void Apply(Bitmap bitmap, ThemePalette palette, bool isCustom)
    {
        var previous = BackgroundImage;
        BackgroundImage = bitmap;
        previous?.Dispose();
        IsCustom = isCustom;
        PaletteName = palette.Name;
        ThemeService.Apply(palette, Dim);
        Swatches.Clear();
        foreach (var s in palette.Swatches)
            Swatches.Add(s);
    }

    private static bool TryLoad(string path, out Bitmap bitmap, out ThemePalette palette)
    {
        try
        {
            bitmap = new Bitmap(path);
            if (bitmap.PixelSize.Width > 2560)
            {
                bitmap.Dispose();
                using var stream = File.OpenRead(path);
                bitmap = Bitmap.DecodeToWidth(stream, 2560, BitmapInterpolationMode.HighQuality);
            }
            palette = ThemePalette.FromImage(path);
            return true;
        }
        catch (Exception)
        {
            bitmap = null!;
            palette = ThemePalette.Forest;
            return false;
        }
    }

    private static void TryDelete(string? path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path) &&
                path.StartsWith(BackgroundsDirectory, StringComparison.OrdinalIgnoreCase))
                File.Delete(path);
        }
        catch (Exception)
        {
        }
    }
}
