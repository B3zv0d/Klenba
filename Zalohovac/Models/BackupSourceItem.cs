using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Zalohovac.Services;
using Zalohovac.Themes;

namespace Zalohovac.Models;

public enum SourceStatus
{
    Pending,
    Scanning,
    Ready,
    Missing,
    Copying,
    Done,
    Warning,
    Error,
}

/// <summary>Zdrojova slozka nebo soubor v seznamu zalohovanych polozek.</summary>
public partial class BackupSourceItem : ObservableObject
{
    private FileIconInfo? _icon;

    public BackupSourceItem(string path, bool isDirectory, string? displayName = null, bool isSelected = true)
    {
        Path = path;
        IsDirectory = isDirectory;
        CustomName = displayName;
        Name = displayName ?? System.IO.Path.GetFileName(path.TrimEnd('\\', '/'));
        IsSelected = isSelected;
        RefreshExistence();
    }

    public string Path { get; }
    public string Name { get; }
    public string? CustomName { get; }
    public bool IsDirectory { get; }

    /// <summary>Kratka cesta pro zobrazeni (profil nahrazen ~).</summary>
    public string DisplayPath
    {
        get
        {
            var profile = Zalohovac.Services.AppPaths.UserProfile;
            return Path.StartsWith(profile, StringComparison.OrdinalIgnoreCase)
                ? "~" + Path[profile.Length..]
                : Path;
        }
    }

    public FileIconInfo Icon => _icon ??= FileIconResolver.Resolve(Path, IsDirectory, detectProject: true);

    public string Tag => Loc.T(Icon.Label);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMissing), nameof(StatusText), nameof(StatusBrush), nameof(StatusTint), nameof(StatusEdge), nameof(SizeText), nameof(CanSelect))]
    public partial SourceStatus Status { get; set; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SizeText))]
    public partial long SizeBytes { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SavedText), nameof(HasSaved))]
    public partial long SavedBytes { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SizeText))]
    public partial long FileCount { get; set; }

    [ObservableProperty]
    public partial bool IsActive { get; set; }

    /// <summary>Pocet rucne vyloucenych souboru/slozek uvnitr (z prohlizece zdroju).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasExclusions), nameof(ExclusionText))]
    public partial int ExclusionCount { get; set; }

    public bool HasExclusions => ExclusionCount > 0;
    public string ExclusionText => Loc.F("{0} vyloučeno", ExclusionCount);

    /// <summary>True, kdyz uz probehlo mereni velikosti (pouziva BackupService jako odhad usetrenych dat).</summary>
    public bool IsMeasured { get; set; }

    public bool IsMissing => Status == SourceStatus.Missing;
    public bool CanSelect => Status != SourceStatus.Missing;
    public bool HasSaved => SavedBytes > 0;

    public string SizeText => Status switch
    {
        SourceStatus.Missing => "—",
        SourceStatus.Pending or SourceStatus.Scanning when !IsMeasured => Loc.T("počítám…"),
        _ => Format.Bytes(SizeBytes),
    };

    public string SavedText => SavedBytes > 0 ? $"-{Format.Bytes(SavedBytes)} deps" : string.Empty;

    public string StatusText => Status switch
    {
        SourceStatus.Missing => Loc.T("Nenalezeno"),
        SourceStatus.Scanning => Loc.T("Analýza"),
        SourceStatus.Copying => Loc.T("Kopíruji"),
        SourceStatus.Done => Loc.T("Hotovo"),
        SourceStatus.Warning => Loc.T("Přeskočeno"),
        SourceStatus.Error => Loc.T("Chyba"),
        SourceStatus.Pending => Loc.T("Čeká"),
        _ => "OK",
    };

    public IBrush StatusBrush => Status switch
    {
        SourceStatus.Missing or SourceStatus.Error => Palette.DangerBrush,
        SourceStatus.Warning => Palette.WarningBrush,
        SourceStatus.Copying => Palette.AccentBrush,
        SourceStatus.Scanning or SourceStatus.Pending => Palette.MistBrush,
        _ => Palette.SuccessBrush,
    };

    public IBrush StatusEdge => Palette.Tint(((ISolidColorBrush)StatusBrush).Color, 0.35);

    public IBrush StatusTint => Status switch
    {
        SourceStatus.Missing or SourceStatus.Error => Palette.DangerTint,
        SourceStatus.Warning => Palette.WarningTint,
        SourceStatus.Copying => Palette.AccentTint,
        SourceStatus.Scanning or SourceStatus.Pending => Palette.MistTint,
        _ => Palette.SuccessTint,
    };

    public void RefreshTexts() => OnPropertyChanged(string.Empty);

    public bool Exists => IsDirectory ? Directory.Exists(Path) : File.Exists(Path);

    public void RefreshExistence()
    {
        if (!Exists)
        {
            Status = SourceStatus.Missing;
            IsSelected = false;
        }
        else if (Status == SourceStatus.Missing)
        {
            Status = SourceStatus.Pending;
        }
    }
}
