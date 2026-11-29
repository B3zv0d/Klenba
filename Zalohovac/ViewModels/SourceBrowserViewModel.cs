using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Zalohovac.Models;
using Zalohovac.Services;

namespace Zalohovac.ViewModels;

/// <summary>Rucne vyloucena polozka (pro seznam v pravem panelu).</summary>
public sealed record ExcludedEntry(string FullPath, string RelativePath, bool IsDirectory, FileIconInfo Icon);

/// <summary>
/// Prohlizec zdrojove slozky: strom souboru a slozek s checkboxy - co je odskrtnute, to se nezalohuje.
/// Slozky se ukladaji jako vyjimky cest (PathOverrides), soubory jako ExcludedFiles. Nic se nemaze.
/// </summary>
public partial class SourceBrowserViewModel : ViewModelBase
{
    private readonly Action _back;

    public SourceBrowserViewModel(BackupSourceItem source, FiltersViewModel filters, Action back)
    {
        Source = source;
        Filters = filters;
        _back = back;
        foreach (var n in SourceNode.LoadChildren(this, null, source.Path))
            Roots.Add(n);
        RefreshExcluded();
    }

    public BackupSourceItem Source { get; }
    internal FiltersViewModel Filters { get; }
    public string Title => Source.Name;
    public string RootPath => Source.Path;
    public string RootPathDisplay => AppPaths.ToDisplay(Source.Path);
    public FileIconInfo Icon => Source.Icon;

    public ObservableCollection<SourceNode> Roots { get; } = [];
    public ObservableCollection<ExcludedEntry> Excluded { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasExcluded), nameof(ExcludedSummary))]
    public partial int ExcludedCount { get; set; }

    public bool HasExcluded => ExcludedCount > 0;
    public string ExcludedSummary => ExcludedCount switch
    {
        0 => Loc.T("Zálohuje se celý obsah (kromě pravidel pro závislosti)."),
        1 => Loc.T("1 ručně vyloučená položka"),
        < 5 => Loc.F("{0} ručně vyloučené položky", ExcludedCount),
        _ => Loc.F("{0} ručně vyloučených položek", ExcludedCount),
    };

    [RelayCommand]
    private void Back() => _back();

    [RelayCommand]
    private void Include(ExcludedEntry? entry)
    {
        if (entry is null)
            return;
        if (entry.IsDirectory)
            Filters.SetOverride(entry.FullPath, null, notify: false);
        else
            Filters.SetFileExcluded(entry.FullPath, false);
        Commit();
    }

    [RelayCommand]
    private void IncludeAll()
    {
        Filters.ClearExclusionsUnder(RootPath);
        Commit();
    }

    internal void Commit()
    {
        Filters.CommitOverrides();
        foreach (var n in Roots)
            n.RefreshDeep();
        RefreshExcluded();
    }

    private void RefreshExcluded()
    {
        var prefix = RootPath.TrimEnd('\\') + "\\";
        Excluded.Clear();
        var dirs = Filters.SnapshotOverrides()
            .Where(kv => kv.Value && kv.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Select(kv => kv.Key);
        foreach (var d in dirs.OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase))
            Excluded.Add(new ExcludedEntry(d, Source.Name + "\\" + d[prefix.Length..], true, FileIconResolver.ResolveFolder(d, false)));
        foreach (var f in Filters.SnapshotExcludedFiles()
                     .Where(x => x.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                     .OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase))
            Excluded.Add(new ExcludedEntry(f, Source.Name + "\\" + f[prefix.Length..], false, FileIconResolver.ResolveFile(f)));
        ExcludedCount = Excluded.Count;
    }
}

/// <summary>Soubor nebo slozka ve stromu prohlizece zdroju.</summary>
public partial class SourceNode : ObservableObject
{
    private static readonly SemaphoreSlim SizeGate = new(3);
    private readonly SourceBrowserViewModel _owner;
    private bool _loaded;
    private FileIconInfo? _icon;

    private SourceNode(SourceBrowserViewModel owner)
    {
        _owner = owner;
        Name = Loc.T("Načítání…");
        FullPath = string.Empty;
        IsPlaceholder = true;
        _loaded = true;
    }

    private SourceNode(SourceBrowserViewModel owner, SourceNode? parent, string name, string fullPath, bool isDirectory, long size)
    {
        _owner = owner;
        Parent = parent;
        Name = name;
        FullPath = fullPath;
        IsDirectory = isDirectory;
        SizeBytes = size;
        IsSizeKnown = !isDirectory;
        IsProtected = IgnoreRules.IsProtected(name);

        if (isDirectory)
        {
            ProjectKind = FileIconResolver.DetectProjectKind(fullPath);
            if (HasAnyEntry(fullPath))
                Children.Add(new SourceNode(owner));
            else
                _loaded = true;
        }
    }

    public string Name { get; }
    public string FullPath { get; }
    public bool IsDirectory { get; }
    public bool IsPlaceholder { get; }
    public bool IsProtected { get; }
    public SourceNode? Parent { get; }
    public string? ProjectKind { get; }
    public bool HasProjectKind => !string.IsNullOrEmpty(ProjectKind);
    public ObservableCollection<SourceNode> Children { get; } = [];

    public FileIconInfo? Icon => IsPlaceholder ? null
        : _icon ??= IsDirectory ? FileIconResolver.ResolveFolder(FullPath, detectProject: true) : FileIconResolver.ResolveFile(Name);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SizeText))]
    public partial long SizeBytes { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SizeText))]
    public partial bool IsSizeKnown { get; set; }

    public string SizeText => IsPlaceholder ? string.Empty : IsSizeKnown ? Format.Bytes(SizeBytes) : "…";

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    partial void OnIsExpandedChanged(bool value)
    {
        if (value && !_loaded)
        {
            _loaded = true;
            Children.Clear();
            foreach (var c in LoadChildren(_owner, this, FullPath))
                Children.Add(c);
        }
    }

    /// <summary>Slozka spada pod pravidlo zavislosti (node_modules, bin...)?</summary>
    public bool IsDependency => IsDirectory && !IsProtected && _owner.Filters.IsRuleActive(Name);

    /// <summary>Nadrazena slozka se nezalohuje - polozku nejde vybrat samostatne.</summary>
    public bool IsBlocked => Parent is not null && (Parent.IsSkipped || Parent.IsBlocked);
    public bool CanToggle => !IsPlaceholder && !IsProtected && !IsBlocked;

    private bool IsSkipped => IsDirectory
        ? !IsProtected && (_owner.Filters.GetOverride(FullPath) ?? IsDependency)
        : _owner.Filters.IsFileExcluded(FullPath) && !IsProtected;

    public string? StateBadge =>
        IsPlaceholder ? null
        : IsProtected ? Loc.T("chráněno")
        : IsBlocked ? null
        : IsDependency && IsSkipped ? Loc.T("závislost")
        : IsDependency ? Loc.T("závislost · zálohovat")
        : IsSkipped ? Loc.T("vyloučeno")
        : null;

    public bool HasStateBadge => StateBadge is not null;

    /// <summary>true = zalohovat, false = nezalohovat, null = slozka s vyloucenym obsahem.</summary>
    public bool? IsChecked
    {
        get
        {
            if (IsPlaceholder)
                return false;
            if (IsBlocked || IsSkipped)
                return false;
            if (IsDirectory && _owner.Filters.HasExclusionsUnder(FullPath))
                return null;
            return true;
        }
        set
        {
            if (!CanToggle)
            {
                OnPropertyChanged(nameof(IsChecked));
                return;
            }

            var include = value ?? true;
            if (IsChecked is null && value == false)
                include = true;

            if (IsDirectory)
            {
                _owner.Filters.ClearExclusionsUnder(FullPath);
                // pravidlo zavislosti resi vychozi stav, vyjimka jen kdyz se lisi
                bool? overrideValue = include == !IsDependency ? null : !include;
                _owner.Filters.SetOverride(FullPath, overrideValue, notify: false);
            }
            else
            {
                _owner.Filters.SetFileExcluded(FullPath, !include);
            }

            _owner.Commit();
        }
    }

    public bool IsOff => IsChecked == false;

    public void RefreshDeep()
    {
        OnPropertyChanged(nameof(IsChecked));
        OnPropertyChanged(nameof(IsOff));
        OnPropertyChanged(nameof(IsBlocked));
        OnPropertyChanged(nameof(CanToggle));
        OnPropertyChanged(nameof(StateBadge));
        OnPropertyChanged(nameof(HasStateBadge));
        OnPropertyChanged(nameof(IsDependency));
        foreach (var c in Children)
            c.RefreshDeep();
    }

    internal static List<SourceNode> LoadChildren(SourceBrowserViewModel owner, SourceNode? parent, string path)
    {
        var list = new List<SourceNode>();
        try
        {
            var dir = new DirectoryInfo(path);
            var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
            foreach (var d in dir.EnumerateDirectories("*", options).OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                var node = new SourceNode(owner, parent, d.Name, d.FullName, true, 0);
                list.Add(node);
                _ = node.ComputeSizeAsync();
            }

            foreach (var f in dir.EnumerateFiles("*", options).OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase))
                list.Add(new SourceNode(owner, parent, f.Name, f.FullName, false, f.Length));
        }
        catch (Exception)
        {
            // nepristupna slozka
        }

        return list;
    }

    private async Task ComputeSizeAsync()
    {
        await SizeGate.WaitAsync().ConfigureAwait(false);
        try
        {
            var size = await Task.Run(() => RestoreNode.DirectorySize(FullPath)).ConfigureAwait(false);
            Dispatcher.UIThread.Post(() =>
            {
                SizeBytes = size;
                IsSizeKnown = true;
            });
        }
        finally
        {
            SizeGate.Release();
        }
    }

    private static bool HasAnyEntry(string path)
    {
        try
        {
            return Directory.EnumerateFileSystemEntries(path).Any();
        }
        catch (Exception)
        {
            return false;
        }
    }
}
