using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Zalohovac.Models;
using Zalohovac.Services;

namespace Zalohovac.ViewModels;

/// <summary>
/// Explorer tech dependencies: najde ve zdrojich slozky zavislosti podle technologii
/// a dovoli rozhodnout po technologii, po typu slozky i po kazde jednotlive slozce, co se zalohuje.
/// </summary>
public partial class DependencyExplorerViewModel : ViewModelBase
{
    private readonly FiltersViewModel _filters;
    private readonly Func<IReadOnlyList<(string Name, string Root)>> _sources;
    private readonly Action<string, LogLevel> _notify;
    private readonly List<DepGroupNode> _allGroups = [];
    private CancellationTokenSource? _scanCts;
    internal bool Updating;

    public DependencyExplorerViewModel(FiltersViewModel filters, Func<IReadOnlyList<(string Name, string Root)>> sources, Action<string, LogLevel> notify)
    {
        _filters = filters;
        _sources = sources;
        _notify = notify;
        BuildCatalog([]);
        _filters.FiltersChanged += () =>
        {
            if (!Updating)
                RefreshAll();
        };
    }

    internal FiltersViewModel Filters => _filters;

    public ObservableCollection<DepGroupNode> Groups { get; } = [];
    public ObservableCollection<DepHitNode> TopHits { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle), nameof(ScanButtonText))]
    public partial bool IsScanning { get; set; }

    public bool IsIdle => !IsScanning;
    public string ScanButtonText => IsScanning ? Loc.T("Zastavit") : HasScanned ? Loc.T("Prohledat znovu") : Loc.T("Prohledat zdroje");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ScanButtonText), nameof(ShowIntro))]
    public partial bool HasScanned { get; set; }

    public bool ShowIntro => !HasScanned && !IsScanning;

    [ObservableProperty] public partial string ScanStatus { get; set; } = Loc.T("Zatím neprohledáno – spusťte prohledání zdrojových složek.");

    [ObservableProperty]
    public partial bool ShowOnlyFound { get; set; } = true;

    partial void OnShowOnlyFoundChanged(bool value) => ApplyVisibility();

    [ObservableProperty] public partial string TotalText { get; set; } = "—";
    [ObservableProperty] public partial string SkippedText { get; set; } = "—";
    [ObservableProperty] public partial string IncludedText { get; set; } = "—";
    [ObservableProperty] public partial string CountText { get; set; } = "0";
    [ObservableProperty] public partial double SkippedPercent { get; set; }
    [ObservableProperty] public partial string SkippedPercentText { get; set; } = "0 %";

    [RelayCommand]
    private async Task Scan()
    {
        if (IsScanning)
        {
            _scanCts?.Cancel();
            return;
        }

        var sources = _sources();
        if (sources.Count == 0)
        {
            _notify(Loc.T("Nejsou k dispozici žádné existující zdrojové složky k prohledání."), LogLevel.Warning);
            return;
        }

        IsScanning = true;
        _scanCts = new CancellationTokenSource();
        var names = DependencyCatalog.AllNames.Concat(_filters.Filters).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var progress = new Progress<ScanProgress>(p =>
        {
            if (!IsScanning)
                return;
            ScanStatus = p.Measured == 0
                ? Loc.F("Procházím složky… {0} prohledáno, nalezeno {1}", Format.Count(p.DirectoriesVisited), Format.Count(p.HitsFound))
                : Loc.F("Měřím velikosti… {0} / {1}", Format.Count(p.Measured), Format.Count(p.HitsFound));
        });

        try
        {
            var token = _scanCts.Token;
            var hits = await DependencyScanner.ScanAsync(sources, names, progress, token);
            if (token.IsCancellationRequested)
            {
                ScanStatus = Loc.T("Prohledávání zastaveno.");
                return;
            }

            HasScanned = true;
            BuildCatalog(hits);
            ScanStatus = Loc.F("Nalezeno {0} složek závislostí v {1} zdrojích · {2:HH:mm}", Format.Count(hits.Count), sources.Count, DateTime.Now);
        }
        catch (OperationCanceledException)
        {
            ScanStatus = Loc.T("Prohledávání zastaveno.");
        }
        finally
        {
            IsScanning = false;
            _scanCts.Dispose();
            _scanCts = null;
        }
    }

    [RelayCommand]
    private void ResetOverrides()
    {
        Updating = true;
        foreach (var hit in _allGroups.SelectMany(g => g.Rules).SelectMany(r => r.Hits))
            _filters.SetOverride(hit.Hit.FullPath, null, notify: false);
        Updating = false;
        _filters.CommitOverrides();
        RefreshAll();
        _notify(Loc.T("Výjimky jednotlivých složek byly zrušeny – platí jen pravidla podle názvu."), LogLevel.Info);
    }

    private void BuildCatalog(IReadOnlyList<DependencyHit> hits)
    {
        _allGroups.Clear();
        var byName = hits.GroupBy(h => h.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var g in DependencyCatalog.Groups)
        {
            var group = new DepGroupNode(this, g.Name, FileIconResolver.ResolveFile(g.IconSample));
            foreach (var r in g.Rules)
            {
                known.Add(r.Name);
                group.Rules.Add(new DepRuleNode(this, group, r.Name, r.Description,
                    byName.TryGetValue(r.Name, out var list) ? list : []));
            }

            _allGroups.Add(group);
        }

        var custom = _filters.Filters.Where(f => !known.Contains(f)).ToList();
        if (custom.Count > 0)
        {
            var group = new DepGroupNode(this, Loc.T("Vlastní filtry"), FileIconResolver.ResolveFolder("custom", false));
            foreach (var name in custom)
                group.Rules.Add(new DepRuleNode(this, group, name, Loc.T("Vlastní pravidlo ze záložky Filtry"),
                    byName.TryGetValue(name, out var list) ? list : []));
            _allGroups.Add(group);
        }

        TopHits.Clear();
        foreach (var hit in _allGroups.SelectMany(g => g.Rules).SelectMany(r => r.Hits)
                     .OrderByDescending(h => h.Hit.SizeBytes).Take(8))
            TopHits.Add(hit);

        ApplyVisibility();
        RefreshAll();
    }

    private void ApplyVisibility()
    {
        var onlyFound = ShowOnlyFound && HasScanned;
        Groups.Clear();
        foreach (var g in _allGroups)
        {
            g.ApplyFilter(onlyFound);
            if (onlyFound && g.HitCount == 0)
                continue;
            Groups.Add(g);
        }
    }

    public void RefreshTexts()
    {
        if (!HasScanned && !IsScanning)
            ScanStatus = Loc.T("Zatím neprohledáno – spusťte prohledání zdrojových složek.");
        OnPropertyChanged(nameof(ScanButtonText));
        RefreshAll();
    }

    internal void RefreshAll()
    {
        foreach (var g in _allGroups)
            g.Refresh();

        var all = _allGroups.SelectMany(g => g.Rules).SelectMany(r => r.Hits).ToList();
        var total = all.Sum(h => h.Hit.SizeBytes);
        var skipped = all.Where(h => h.IsSkipped).Sum(h => h.Hit.SizeBytes);
        TotalText = Format.Bytes(total);
        SkippedText = Format.Bytes(skipped);
        IncludedText = Format.Bytes(total - skipped);
        CountText = Format.Count(all.Count);
        SkippedPercent = total > 0 ? skipped * 100d / total : 0;
        SkippedPercentText = Format.Percent(SkippedPercent);
    }
}

/// <summary>Skupina podle technologie (JavaScript, .NET, Flutter...).</summary>
public partial class DepGroupNode : ObservableObject
{
    private readonly DependencyExplorerViewModel _owner;

    private readonly string _name;

    public DepGroupNode(DependencyExplorerViewModel owner, string name, FileIconInfo icon)
    {
        _owner = owner;
        _name = name;
        Icon = icon;
    }

    public string Name => Loc.T(_name);
    public FileIconInfo Icon { get; }
    public ObservableCollection<DepRuleNode> Rules { get; } = [];

    /// <summary>Zobrazene typy slozek (volitelne jen ty s nalezenymi vyskyty).</summary>
    public ObservableCollection<DepRuleNode> VisibleRules { get; } = [];

    public void ApplyFilter(bool onlyFound)
    {
        VisibleRules.Clear();
        foreach (var r in Rules)
        {
            if (!onlyFound || r.HasHits)
                VisibleRules.Add(r);
        }
    }

    public int HitCount => Rules.Sum(r => r.Hits.Count);
    public long TotalBytes => Rules.Sum(r => r.TotalBytes);
    public string SummaryText => HitCount == 0 ? Loc.T("nenalezeno") : $"{Format.Count(HitCount)}× · {Format.Bytes(TotalBytes)}";

    [ObservableProperty] public partial bool IsExpanded { get; set; } = true;

    public bool? IsSkipped
    {
        get
        {
            var states = Rules.Select(r => r.IsSkipped).Distinct().ToList();
            return states.Count == 1 ? states[0] : null;
        }
        set
        {
            var target = value ?? true;
            if (IsSkipped is null && value == false)
                target = true;
            _owner.Updating = true;
            foreach (var r in Rules)
                r.Apply(target);
            _owner.Updating = false;
            _owner.Filters.CommitOverrides();
            _owner.RefreshAll();
        }
    }

    public void Refresh()
    {
        foreach (var r in Rules)
            r.Refresh();
        OnPropertyChanged(nameof(IsSkipped));
        OnPropertyChanged(nameof(SummaryText));
        OnPropertyChanged(nameof(Name));
    }
}

/// <summary>Typ slozky (node_modules, bin, .next...) se vsemi nalezenymi vyskyty.</summary>
public partial class DepRuleNode : ObservableObject
{
    private readonly DependencyExplorerViewModel _owner;

    private readonly string _description;

    public DepRuleNode(DependencyExplorerViewModel owner, DepGroupNode group, string name, string description, IReadOnlyList<DependencyHit> hits)
    {
        _owner = owner;
        Group = group;
        Name = name;
        _description = description;
        foreach (var h in hits.OrderByDescending(h => h.SizeBytes))
            Hits.Add(new DepHitNode(owner, this, h));
    }

    public DepGroupNode Group { get; }
    public string Name { get; }
    public string Description => Loc.T(_description);
    public ObservableCollection<DepHitNode> Hits { get; } = [];
    public FileIconInfo Icon => FileIconResolver.ResolveFolder(Name, false);

    public bool RuleActive => _owner.Filters.IsRuleActive(Name);
    public long TotalBytes => Hits.Sum(h => h.Hit.SizeBytes);
    public bool HasHits => Hits.Count > 0;
    public string SummaryText => Hits.Count == 0 ? Loc.T("nenalezeno") : $"{Format.Count(Hits.Count)}× · {Format.Bytes(TotalBytes)}";

    [ObservableProperty] public partial bool IsExpanded { get; set; }

    /// <summary>true = vsechny vyskyty se preskakuji, false = vsechny se zalohuji, null = mix (vyjimky).</summary>
    public bool? IsSkipped
    {
        get
        {
            if (Hits.Count == 0)
                return RuleActive;
            var skipped = Hits.Count(h => h.IsSkipped);
            return skipped == 0 ? false : skipped == Hits.Count ? true : null;
        }
        set
        {
            var target = value ?? true;
            if (IsSkipped is null && value == false)
                target = true;
            _owner.Updating = true;
            Apply(target);
            _owner.Updating = false;
            _owner.Filters.CommitOverrides();
            _owner.RefreshAll();
        }
    }

    /// <summary>Nastavi pravidlo podle nazvu a zrusi vyjimky jeho vyskytu.</summary>
    internal void Apply(bool skip)
    {
        _owner.Filters.SetRule(Name, skip);
        foreach (var h in Hits)
            _owner.Filters.SetOverride(h.Hit.FullPath, null, notify: false);
    }

    public void Refresh()
    {
        foreach (var h in Hits)
            h.Refresh();
        OnPropertyChanged(nameof(IsSkipped));
        OnPropertyChanged(nameof(RuleActive));
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(SummaryText));
    }
}

/// <summary>Konkretni nalezena slozka (napr. projekty\eshop\node_modules).</summary>
public partial class DepHitNode : ObservableObject
{
    private readonly DependencyExplorerViewModel _owner;

    public DepHitNode(DependencyExplorerViewModel owner, DepRuleNode rule, DependencyHit hit)
    {
        _owner = owner;
        Rule = rule;
        Hit = hit;
    }

    public DepRuleNode Rule { get; }
    public DependencyHit Hit { get; }
    public string RelativePath => Hit.RelativePath;
    public string ProjectName => Hit.ProjectName;
    public string SizeText => Format.Bytes(Hit.SizeBytes);
    public string FilesText => Loc.F("{0} souborů", Format.Count(Hit.FileCount));
    public FileIconInfo Icon => FileIconResolver.ResolveFolder(Path.GetDirectoryName(Hit.FullPath), detectProject: true);

    public bool IsException => _owner.Filters.GetOverride(Hit.FullPath) is not null;
    public string StateText => IsSkipped ? (IsException ? Loc.T("přeskočit · výjimka") : Loc.T("přeskočit")) : (IsException ? Loc.T("zálohovat · výjimka") : Loc.T("zálohovat"));

    /// <summary>Preskocit tuto slozku pri zaloze?</summary>
    public bool IsSkipped
    {
        get => _owner.Filters.GetOverride(Hit.FullPath) ?? Rule.RuleActive;
        set
        {
            if (value == IsSkipped)
                return;
            _owner.Updating = true;
            _owner.Filters.SetOverride(Hit.FullPath, value == Rule.RuleActive ? null : value, notify: false);
            _owner.Updating = false;
            _owner.Filters.CommitOverrides();
            _owner.RefreshAll();
        }
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(IsSkipped));
        OnPropertyChanged(nameof(IsException));
        OnPropertyChanged(nameof(StateText));
    }
}
