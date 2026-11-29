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

    private readonly Action<string> _setLanguage;
    private readonly Action<AppSettings> _import;
    private readonly Action _startOnboarding;

    public AppearanceViewModel(
        AppSettings settings,
        Action save,
        Action<string, LogLevel> notify,
        Action<string> setLanguage,
        Action<AppSettings> import,
        Action startOnboarding)
    {
        _setLanguage = setLanguage;
        _import = import;
        _startOnboarding = startOnboarding;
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

    public string ThemeLabel => IsCustom ? Loc.T("Vlastní pozadí · paleta vypočtená z obrázku") : Loc.T("Výchozí motiv · Mlhavý les");

    public ObservableCollection<ColorSwatch> Swatches { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DimText))]
    public partial double Dim { get; set; }

    public string DimText => $"{Dim * 100:0} %";

    // ---------- Jazyk ----------
    public bool IsCzech => Loc.Language == Loc.Czech;
    public bool IsEnglish => Loc.Language == Loc.English;

    [RelayCommand]
    private void SetLanguage(string? language)
    {
        _setLanguage(language ?? Loc.Czech);
        OnPropertyChanged(nameof(IsCzech));
        OnPropertyChanged(nameof(IsEnglish));
        ThemeLabelChanged();
    }

    private void ThemeLabelChanged()
    {
        OnPropertyChanged(nameof(ThemeLabel));
        if (!IsCustom)
            PaletteName = Loc.T(ThemePalette.Forest.Name);
        foreach (var s in Swatches.ToList())
        {
            var i = Swatches.IndexOf(s);
            Swatches[i] = s with { };
        }
    }

    [RelayCommand]
    private void RestartApp() => App.Restart();

    // ---------- Export / import nastaveni ----------
    [RelayCommand]
    private async Task ExportSettings()
    {
        var path = await DialogService.SaveFileAsync(Loc.T("Uložit nastavení Klenby"), $"klenba-nastaveni-{DateTime.Now:yyyy-MM-dd}.json");
        if (path is null)
            return;
        try
        {
            SettingsService.WriteTo(_settings, path);
            _notify(Loc.F("Nastavení uloženo do {0}.", path), LogLevel.Success);
        }
        catch (Exception ex)
        {
            _notify(Loc.F("Nastavení se nepodařilo uložit: {0}", ex.Message), LogLevel.Error);
        }
    }

    [RelayCommand]
    private async Task ImportSettings()
    {
        var file = (await DialogService.PickFilesAsync(Loc.T("Vyberte soubor s nastavením Klenby"))).FirstOrDefault();
        if (file is null)
            return;
        var imported = SettingsService.TryRead(file);
        if (imported is null)
        {
            _notify(Loc.T("Soubor neobsahuje platné nastavení Klenby."), LogLevel.Error);
            return;
        }

        _import(imported);
    }

    [RelayCommand]
    private void StartOnboarding() => _startOnboarding();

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
        var files = await DialogService.PickFilesAsync(Loc.T("Vyberte obrázek pozadí (JPG, PNG, WEBP)"));
        var file = files.FirstOrDefault();
        if (file is not null)
            SetCustomBackground(file);
    }

    public void SetCustomBackground(string file)
    {
        var ext = Path.GetExtension(file).ToLowerInvariant();
        if (!ImageExtensions.Contains(ext))
        {
            _notify(Loc.T("Podporované formáty pozadí: JPG, PNG, WEBP, BMP."), LogLevel.Warning);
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
                _notify(Loc.T("Obrázek se nepodařilo načíst."), LogLevel.Error);
                return;
            }

            var old = _settings.CustomBackgroundPath;
            Apply(bmp, palette with { Name = Path.GetFileNameWithoutExtension(file) }, isCustom: true);
            _settings.CustomBackgroundPath = target;
            _save();
            TryDelete(old);
            _notify(Loc.T("Pozadí nastaveno a barevné schéma přepočítáno podle obrázku."), LogLevel.Success);
        }
        catch (Exception ex)
        {
            _notify(Loc.F("Pozadí se nepodařilo nastavit: {0}", ex.Message), LogLevel.Error);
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
        _notify(Loc.T("Obnoven výchozí lesní motiv."), LogLevel.Info);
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
        PaletteName = Loc.T(palette.Name);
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
