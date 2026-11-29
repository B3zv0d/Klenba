using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Zalohovac.Models;
using Zalohovac.Services;

namespace Zalohovac.ViewModels;

/// <summary>Polozka legendy rozpoznavanych typu souboru.</summary>
public sealed record IconLegendItem(string Title, string Extensions, FileIconInfo Icon);

/// <summary>Chraneny soubor s nahledem ikony.</summary>
public sealed record ProtectedItem(string Pattern, FileIconInfo Icon);

/// <summary>Sprava ignorovanych slozek (dependencies) a prehled chranenych souboru.</summary>
public partial class FiltersViewModel : ViewModelBase
{
    private readonly AppSettings _settings;
    private readonly Action _save;
    private readonly Action<string, LogLevel> _notify;

    public FiltersViewModel(AppSettings settings, Action save, Action<string, LogLevel> notify)
    {
        _settings = settings;
        _save = save;
        _notify = notify;
        foreach (var f in settings.IgnoredFolders)
            Filters.Add(f);
        Filters.CollectionChanged += (_, _) =>
        {
            _settings.IgnoredFolders = [.. Filters];
            OnPropertyChanged(nameof(FilterCount));
            _save();
            FiltersChanged?.Invoke();
        };
    }

    /// <summary>Vyvolano po kazde zmene seznamu filtru nebo vyjimek (prepocet odhadu velikosti).</summary>
    public event Action? FiltersChanged;

    public IgnoreRules CreateRules() => new(Filters.ToList(), _settings.PathOverrides, _settings.ExcludedFiles);

    public IReadOnlyDictionary<string, bool> SnapshotOverrides() =>
        new Dictionary<string, bool>(_settings.PathOverrides, StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<string> SnapshotExcludedFiles() =>
        new HashSet<string>(_settings.ExcludedFiles, StringComparer.OrdinalIgnoreCase);

    public bool IsFileExcluded(string path) => _settings.ExcludedFiles.Contains(path);

    public void SetFileExcluded(string path, bool excluded)
    {
        if (excluded)
            _settings.ExcludedFiles.Add(path);
        else
            _settings.ExcludedFiles.Remove(path);
    }

    /// <summary>Ma slozka uvnitr nejake rucne vyloucene soubory nebo preskocene podslozky?</summary>
    public bool HasExclusionsUnder(string directory)
    {
        var prefix = directory.TrimEnd('\\') + "\\";
        return _settings.ExcludedFiles.Any(f => f.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
               || _settings.PathOverrides.Any(kv => kv.Value && kv.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Zrusi vsechna rucni vylouceni pod slozkou (pravidla podle nazvu zustavaji).</summary>
    public void ClearExclusionsUnder(string directory)
    {
        var prefix = directory.TrimEnd('\\') + "\\";
        _settings.ExcludedFiles.RemoveWhere(f => f.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        foreach (var key in _settings.PathOverrides.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList())
            _settings.PathOverrides.Remove(key);
    }

    public int ExclusionCountUnder(string directory)
    {
        var prefix = directory.TrimEnd('\\') + "\\";
        return _settings.ExcludedFiles.Count(f => f.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
               + _settings.PathOverrides.Count(kv => kv.Value && kv.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }

    public bool IsRuleActive(string name) => Filters.Any(f => f.Equals(name, StringComparison.OrdinalIgnoreCase));

    public bool? GetOverride(string path) =>
        _settings.PathOverrides.TryGetValue(path, out var v) ? v : null;

    /// <summary>Nastavi vyjimku pro konkretni slozku (null = ridi se pravidlem podle nazvu).</summary>
    public void SetOverride(string path, bool? skip, bool notify = true)
    {
        if (skip is null)
            _settings.PathOverrides.Remove(path);
        else
            _settings.PathOverrides[path] = skip.Value;
        if (notify)
            CommitOverrides();
    }

    public void CommitOverrides()
    {
        _save();
        FiltersChanged?.Invoke();
    }

    /// <summary>Zapne/vypne pravidlo podle nazvu slozky (bez notifikace).</summary>
    public void SetRule(string name, bool active)
    {
        var existing = Filters.FirstOrDefault(f => f.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (active && existing is null && !IgnoreRules.IsProtected(name))
            Filters.Add(name);
        else if (!active && existing is not null)
            Filters.Remove(existing);
    }

    public ObservableCollection<string> Filters { get; } = [];

    public int FilterCount => Filters.Count;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddFilterCommand))]
    public partial string NewFilter { get; set; } = string.Empty;

    public IReadOnlyList<ProtectedItem> ProtectedItems { get; } =
    [
        new(".git", FileIconResolver.ResolveFolder(".git", false)),
        new(".env", FileIconResolver.ResolveFile(".env")),
        new(".env.*", FileIconResolver.ResolveFile(".env.local")),
        new("*.csproj", FileIconResolver.ResolveFile("App.csproj")),
        new("*.sln", FileIconResolver.ResolveFile("App.sln")),
        new("package.json", FileIconResolver.ResolveFile("package.json")),
        new("package-lock.json", FileIconResolver.ResolveFile("package-lock.json")),
        new("pubspec.yaml", FileIconResolver.ResolveFile("pubspec.yaml")),
        new("pubspec.lock", FileIconResolver.ResolveFile("pubspec.lock")),
        new("appsettings*.json", FileIconResolver.ResolveFile("appsettings.json")),
    ];

    public IReadOnlyList<IconLegendItem> Legend { get; } =
    [
        new("C#", ".cs", FileIconResolver.ResolveFile("a.cs")),
        new(".NET projekt", ".csproj .sln .axaml", FileIconResolver.ResolveFile("a.csproj")),
        new("React / TSX", ".tsx .jsx", FileIconResolver.ResolveFile("a.tsx")),
        new("TypeScript", ".ts", FileIconResolver.ResolveFile("a.ts")),
        new("JavaScript", ".js .mjs", FileIconResolver.ResolveFile("a.js")),
        new("HTML", ".html .htm", FileIconResolver.ResolveFile("a.html")),
        new("CSS", ".css .scss", FileIconResolver.ResolveFile("a.css")),
        new("Flutter / Dart", ".dart pubspec", FileIconResolver.ResolveFile("a.dart")),
        new("JSON", ".json .jsonl", FileIconResolver.ResolveFile("a.json")),
        new("Env", ".env .env.*", FileIconResolver.ResolveFile(".env")),
        new("Git", ".gitconfig .gitignore", FileIconResolver.ResolveFile(".gitconfig")),
        new(Loc.T("SSH klíče"), "id_ed25519 *.pub", FileIconResolver.ResolveFile("id_ed25519")),
        new(Loc.T("Databáze"), ".sql .db .sqlite", FileIconResolver.ResolveFile("a.sql")),
        new("Markdown / text", ".md .txt", FileIconResolver.ResolveFile("a.md")),
        new("PDF", ".pdf", FileIconResolver.ResolveFile("a.pdf")),
        new("Office", ".docx .xlsx .pptx", FileIconResolver.ResolveFile("a.docx")),
        new(Loc.T("Obrázky"), ".png .jpg .webp .svg", FileIconResolver.ResolveFile("a.png")),
        new("Audio", ".mp3 .wav .flac", FileIconResolver.ResolveFile("a.mp3")),
        new(Loc.T("Archivy"), ".zip .7z .rar", FileIconResolver.ResolveFile("a.zip")),
        new(Loc.T("Ostatní"), "*", FileIconResolver.ResolveFile("a.xyz")),
    ];

    private bool CanAddFilter() => !string.IsNullOrWhiteSpace(NewFilter);

    [RelayCommand(CanExecute = nameof(CanAddFilter))]
    private void AddFilter()
    {
        var name = NewFilter.Trim().Trim('\\', '/');
        if (name.Length == 0)
            return;

        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            _notify(Loc.F("Název „{0}“ obsahuje neplatné znaky.", name), LogLevel.Warning);
            return;
        }

        if (IgnoreRules.IsProtected(name))
        {
            _notify(Loc.F("„{0}“ je chráněná položka a nelze ji ignorovat.", name), LogLevel.Warning);
            return;
        }

        if (Filters.Any(f => f.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            _notify(Loc.F("Filtr „{0}“ už v seznamu je.", name), LogLevel.Info);
            return;
        }

        Filters.Add(name);
        NewFilter = string.Empty;
        _notify(Loc.F("Složky „{0}“ se budou při záloze přeskakovat.", name), LogLevel.Success);
    }

    [RelayCommand]
    private void RemoveFilter(string? name)
    {
        if (name is not null)
            Filters.Remove(name);
    }

    [RelayCommand]
    private void ResetDefaults()
    {
        Filters.Clear();
        foreach (var f in AppSettings.DefaultIgnoredFolders)
            Filters.Add(f);
        _notify(Loc.T("Obnoveny výchozí filtry dependencies."), LogLevel.Info);
    }
}
