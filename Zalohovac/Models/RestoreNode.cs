using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using Zalohovac.Services;

namespace Zalohovac.Models;

/// <summary>
/// Uzel stromu selektivni obnovy. Trojstavovy checkbox (checked / unchecked / indeterminate),
/// lazy-loading podslozek i jednotlivych souboru ze slozky zalohy.
/// </summary>
public partial class RestoreNode : ObservableObject
{
    private static readonly SemaphoreSlim SizeGate = new(3);

    private readonly Action _onChanged;
    private bool? _isChecked;
    private bool _childrenLoaded;
    private FileIconInfo? _icon;

    private RestoreNode(Action onChanged)
    {
        _onChanged = onChanged;
        Name = Loc.T("Načítání…");
        BackupPath = OriginalPath = string.Empty;
        IsPlaceholder = true;
        _childrenLoaded = true;
    }

    public RestoreNode(
        string name,
        string backupPath,
        string originalPath,
        bool isDirectory,
        RestoreNode? parent,
        long sizeBytes,
        bool isChecked,
        Action onChanged,
        bool sizeKnown = true)
    {
        Name = name;
        BackupPath = backupPath;
        OriginalPath = originalPath;
        IsDirectory = isDirectory;
        Parent = parent;
        SizeBytes = sizeBytes;
        IsSizeKnown = sizeKnown;
        _isChecked = isChecked;
        _onChanged = onChanged;

        if (isDirectory)
        {
            Badge = FileIconResolver.DetectProjectKind(backupPath);
            if (HasAnyEntry(backupPath))
                Children.Add(new RestoreNode(onChanged));
            else
                _childrenLoaded = true;

            if (!sizeKnown)
                _ = ComputeSizeAsync();
        }
    }

    public string Name { get; }
    public string BackupPath { get; }
    public string OriginalPath { get; }
    public bool IsDirectory { get; }
    public bool IsPlaceholder { get; }
    public RestoreNode? Parent { get; }
    public string? Badge { get; }
    public bool HasBadge => !string.IsNullOrEmpty(Badge);
    public bool IsLoaded => _childrenLoaded;

    public ObservableCollection<RestoreNode> Children { get; } = [];

    public FileIconInfo? Icon => IsPlaceholder ? null
        : _icon ??= IsDirectory
            ? FileIconResolver.ResolveFolder(BackupPath, detectProject: true, displayName: Path.GetFileName(OriginalPath.TrimEnd('\\')))
            : FileIconResolver.ResolveFile(Name);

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
        if (value)
            EnsureChildrenLoaded();
    }

    /// <summary>
    /// Trojstavovy vyber. Klik na neurcity stav (null) vybere cely uzel.
    /// </summary>
    public bool? IsChecked
    {
        get => _isChecked;
        set
        {
            var target = value ?? true;
            if (_isChecked is null && value == false)
                target = true;
            SetChecked(target, updateChildren: true, updateParent: true);
            _onChanged();
        }
    }

    private void SetChecked(bool? value, bool updateChildren, bool updateParent)
    {
        if (_isChecked == value)
            return;

        _isChecked = value;

        if (updateChildren && value.HasValue)
        {
            foreach (var child in Children)
            {
                if (!child.IsPlaceholder)
                    child.SetChecked(value, true, false);
            }
        }

        if (updateParent)
            Parent?.ReevaluateFromChildren();

        OnPropertyChanged(nameof(IsChecked));
    }

    private void ReevaluateFromChildren()
    {
        bool? state = null;
        var first = true;
        foreach (var child in Children)
        {
            if (child.IsPlaceholder)
                continue;
            if (first)
            {
                state = child.IsChecked;
                first = false;
            }
            else if (state != child.IsChecked)
            {
                state = null;
                break;
            }
        }

        if (!first)
            SetChecked(state, updateChildren: false, updateParent: true);
    }

    public void EnsureChildrenLoaded()
    {
        if (_childrenLoaded || !IsDirectory)
            return;

        _childrenLoaded = true;
        var inherit = _isChecked ?? false;
        var newChildren = new List<RestoreNode>();

        try
        {
            var dir = new DirectoryInfo(BackupPath);
            var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };

            foreach (var d in dir.EnumerateDirectories("*", options).OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                newChildren.Add(new RestoreNode(d.Name, d.FullName, Path.Combine(OriginalPath, d.Name), true, this, 0, inherit, _onChanged, sizeKnown: false));
            }

            foreach (var f in dir.EnumerateFiles("*", options).OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                newChildren.Add(new RestoreNode(f.Name, f.FullName, Path.Combine(OriginalPath, f.Name), false, this, f.Length, inherit, _onChanged));
            }
        }
        catch (Exception)
        {
            // nepristupna slozka v zaloze - zobrazime prazdnou
        }

        Children.Clear();
        foreach (var c in newChildren)
            Children.Add(c);
    }

    private async Task ComputeSizeAsync()
    {
        await SizeGate.WaitAsync().ConfigureAwait(false);
        try
        {
            var size = await Task.Run(() => DirectorySize(BackupPath)).ConfigureAwait(false);
            Dispatcher.UIThread.Post(() =>
            {
                SizeBytes = size;
                IsSizeKnown = true;
                _onChanged();
            });
        }
        finally
        {
            SizeGate.Release();
        }
    }

    internal static long DirectorySize(string path)
    {
        long total = 0;
        try
        {
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
            };
            foreach (var f in new DirectoryInfo(path).EnumerateFiles("*", options))
                total += f.Length;
        }
        catch (Exception)
        {
            // ignorujeme nepristupne casti
        }

        return total;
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

    /// <summary>Velikost vybranych dat (pro "Vybrano: X GB").</summary>
    public long SelectedBytes()
    {
        if (IsPlaceholder || _isChecked == false)
            return 0;
        if (_isChecked == true || !_childrenLoaded)
            return SizeBytes;
        long sum = 0;
        foreach (var c in Children)
            sum += c.SelectedBytes();
        return sum;
    }
}
