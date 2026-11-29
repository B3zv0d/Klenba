using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Zalohovac.Models;
using Zalohovac.Services;

namespace Zalohovac.ViewModels;

/// <summary>Zalozka Obnova: vyber zalohy, trojstavovy strom, premapovani profilu a politika kolizi.</summary>
public partial class RestoreViewModel : ViewModelBase
{
    private readonly RestoreService _service;
    private readonly AppSettings _settings;
    private readonly Action _save;
    private readonly LogsViewModel _logs;
    private readonly Action<string, LogLevel> _notify;
    private readonly List<BackupSnapshot> _manual = [];
    private CancellationTokenSource? _runCts;
    private bool _recalcQueued;

    public RestoreViewModel(RestoreService service, AppSettings settings, Action save, LogsViewModel logs, Action<string, LogLevel> notify)
    {
        _service = service;
        _settings = settings;
        _save = save;
        _logs = logs;
        _notify = notify;
        RemapProfile = settings.RemapProfile;
        Collision = settings.CollisionPolicy;
        TargetProfile = AppPaths.UserProfile;
    }

    public ObservableCollection<BackupSnapshot> Snapshots { get; } = [];
    public ObservableCollection<RestoreNode> RootNodes { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSnapshot), nameof(SourceProfile), nameof(EffectiveTarget), nameof(SnapshotInfo), nameof(IsTreeEmpty))]
    public partial BackupSnapshot? SelectedSnapshot { get; set; }

    public bool HasSnapshot => SelectedSnapshot is not null;
    public bool HasSnapshots => Snapshots.Count > 0;
    public bool IsTreeEmpty => RootNodes.Count == 0;

    public string SnapshotInfo
    {
        get
        {
            if (SelectedSnapshot is null)
                return Loc.T("Připojte disk se zálohou nebo načtěte složku Backup_* ručně.");
            var m = SelectedSnapshot.Manifest;
            return Loc.F("Vytvořeno {0:d. M. yyyy HH:mm} · PC {1} · {2} položek", m.CreatedAt, m.MachineName, m.Items.Count);
        }
    }

    [ObservableProperty] public partial string SelectedSizeText { get; set; } = Loc.T("Vybráno: 0 B");
    [ObservableProperty] public partial string SelectedBytesText { get; set; } = "0 B";
    [ObservableProperty] public partial string SelectedItemsText { get; set; } = "0 / 0";
    [ObservableProperty] public partial string FilesText { get; set; } = "—";
    [ObservableProperty] public partial string EtaText { get; set; } = "—";
    [ObservableProperty] public partial string StatusDetail { get; set; } = Loc.T("Vyberte ve stromu, co chcete vrátit do PC, a spusťte obnovu.");

    public bool HasCurrentFile => !string.IsNullOrEmpty(CurrentFile);

    [RelayCommand]
    private void SetCollision(string? mode) => Collision = mode switch
    {
        "all" => CollisionPolicy.OverwriteAll,
        "skip" => CollisionPolicy.SkipExisting,
        _ => CollisionPolicy.OverwriteIfNewer,
    };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EffectiveTarget))]
    public partial bool RemapProfile { get; set; }

    partial void OnRemapProfileChanged(bool value)
    {
        _settings.RemapProfile = value;
        _save();
    }

    public string SourceProfile => SelectedSnapshot?.Manifest.UserProfile is { Length: > 0 } p ? p : "—";
    public string TargetProfile { get; }
    public string EffectiveTarget => AppPaths.ToDisplay(RemapProfile || SelectedSnapshot is null ? TargetProfile : SourceProfile);

    // ---------- Kolize ----------
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CollisionNewer), nameof(CollisionAll), nameof(CollisionSkip), nameof(CollisionShort))]
    public partial CollisionPolicy Collision { get; set; }

    partial void OnCollisionChanged(CollisionPolicy value)
    {
        _settings.CollisionPolicy = value;
        _save();
    }

    public string CollisionShort => Collision switch
    {
        CollisionPolicy.OverwriteAll => Loc.T("přepsat vše"),
        CollisionPolicy.SkipExisting => Loc.T("přeskočit"),
        _ => Loc.T("jen novější"),
    };

    public bool CollisionNewer
    {
        get => Collision == CollisionPolicy.OverwriteIfNewer;
        set { if (value) Collision = CollisionPolicy.OverwriteIfNewer; }
    }

    public bool CollisionAll
    {
        get => Collision == CollisionPolicy.OverwriteAll;
        set { if (value) Collision = CollisionPolicy.OverwriteAll; }
    }

    public bool CollisionSkip
    {
        get => Collision == CollisionPolicy.SkipExisting;
        set { if (value) Collision = CollisionPolicy.SkipExisting; }
    }

    // ---------- Prubeh ----------
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle), nameof(PrimaryActionText))]
    public partial bool IsRunning { get; set; }

    public bool IsIdle => !IsRunning;
    public string PrimaryActionText => IsRunning ? Loc.T("Zastavit obnovu") : Loc.T("Obnovit vybrané položky do PC");

    [ObservableProperty] public partial string StatusLabel { get; set; } = Loc.T("Připraveno k obnově vybraných dat");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PercentText))]
    public partial double Percent { get; set; }

    public string PercentText => Format.Percent(Percent);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCurrentFile))]
    public partial string CurrentFile { get; set; } = string.Empty;
    [ObservableProperty] public partial string SpeedText { get; set; } = "—";

    // ---------- Prikazy ----------
    [RelayCommand]
    public async Task RefreshSnapshots()
    {
        var keep = SelectedSnapshot?.FolderPath;
        var found = await Task.Run(_service.FindBackups);
        Snapshots.Clear();
        // rucne nactene zalohy (mimo koren disku) v seznamu ponechame
        foreach (var s in _manual.Where(m => Directory.Exists(m.FolderPath) &&
                     !found.Any(f => f.FolderPath.Equals(m.FolderPath, StringComparison.OrdinalIgnoreCase))))
            Snapshots.Add(s);
        foreach (var s in found)
            Snapshots.Add(s);
        OnPropertyChanged(nameof(HasSnapshots));

        SelectedSnapshot = Snapshots.FirstOrDefault(s => s.FolderPath.Equals(keep, StringComparison.OrdinalIgnoreCase))
                           ?? Snapshots.FirstOrDefault();
    }

    [RelayCommand]
    private async Task LoadFromFolder()
    {
        var folders = await DialogService.PickFoldersAsync(Loc.T("Vyberte složku zálohy (Backup_...)"));
        var folder = folders.FirstOrDefault();
        if (folder is not null)
            OpenSnapshotFolder(folder);
    }

    /// <summary>Nacte zalohu z libovolne slozky (dialog nebo parametr --open=...).</summary>
    public void OpenSnapshotFolder(string folder)
    {
        var snap = _service.LoadFromFolder(folder);
        if (snap is null)
        {
            _notify(Loc.T("Ve vybrané složce nebyl nalezen soubor backup_manifest.json."), LogLevel.Warning);
            return;
        }

        var existing = Snapshots.FirstOrDefault(s => s.FolderPath.Equals(snap.FolderPath, StringComparison.OrdinalIgnoreCase));
        if (existing is null)
        {
            _manual.Add(snap);
            Snapshots.Insert(0, snap);
            existing = snap;
            OnPropertyChanged(nameof(HasSnapshots));
        }

        SelectedSnapshot = existing;
    }

    [RelayCommand]
    private void SelectAll()
    {
        foreach (var n in RootNodes)
            n.IsChecked = true;
    }

    [RelayCommand]
    private void SelectNone()
    {
        foreach (var n in RootNodes)
            n.IsChecked = false;
    }

    partial void OnSelectedSnapshotChanged(BackupSnapshot? value)
    {
        RootNodes.Clear();
        if (value is not null)
        {
            foreach (var n in _service.BuildTree(value, QueueRecalc))
                RootNodes.Add(n);
            if (RootNodes.Count > 0)
                RootNodes[0].IsExpanded = true;
        }

        OnPropertyChanged(nameof(IsTreeEmpty));
        RecalcSelected();
    }

    private void QueueRecalc()
    {
        if (_recalcQueued)
            return;
        _recalcQueued = true;
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            _recalcQueued = false;
            RecalcSelected();
        }, Avalonia.Threading.DispatcherPriority.Background);
    }

    private void RecalcSelected()
    {
        var bytes = RootNodes.Sum(n => n.SelectedBytes());
        SelectedSizeText = Loc.F("Vybráno: {0}", Format.Bytes(bytes));
        SelectedBytesText = Format.Bytes(bytes);
        SelectedItemsText = $"{RootNodes.Count(n => n.IsChecked != false)} / {RootNodes.Count}";
    }

    [RelayCommand]
    private async Task StartOrStop()
    {
        if (IsRunning)
        {
            _runCts?.Cancel();
            StatusLabel = Loc.T("Zastavuji…");
            return;
        }

        if (SelectedSnapshot is null)
        {
            _notify(Loc.T("Nejdřív vyberte zálohu, ze které se má obnovovat."), LogLevel.Warning);
            return;
        }

        var selections = RestoreService.CollectSelections(RootNodes);
        if (selections.Count == 0)
        {
            _notify(Loc.T("Ve stromu není vybrána žádná položka k obnově."), LogLevel.Warning);
            return;
        }

        IsRunning = true;
        Percent = 0;
        StatusLabel = Loc.T("Připravuji seznam souborů…");
        StatusDetail = Loc.F("Cíl: {0}", EffectiveTarget);
        FilesText = "—";
        EtaText = "—";
        CurrentFile = string.Empty;
        _runCts = new CancellationTokenSource();

        var request = new RestoreRequest(selections, Collision, RemapProfile, SelectedSnapshot.Manifest.UserProfile, TargetProfile);
        var progress = new Progress<BackupProgressReport>(r =>
        {
            if (!IsRunning)
                return;
            Percent = r.Percent;
            if (r.Phase == OperationPhase.Copying)
            {
                StatusLabel = Loc.T("Obnovuji soubory…");
                StatusDetail = Path.GetDirectoryName(r.CurrentFilePath) ?? string.Empty;
                FilesText = $"{Format.Count(r.FilesProcessed)} / {Format.Count(r.FilesTotal)}";
                CurrentFile = r.CurrentFilePath;
                SpeedText = $"{Format.Speed(r.BytesPerSecond)} MB/s";
                EtaText = r.BytesPerSecond > 0
                    ? Format.Duration(TimeSpan.FromSeconds((r.TotalBytes - r.ProcessedBytes) / r.BytesPerSecond))
                    : "—";
            }
        });
        var log = new Progress<LogEntry>(_logs.Add);

        _logs.Add(LogLevel.Info, Loc.F("Zahájena obnova ze zálohy {0} do {1}.", SelectedSnapshot.FolderPath, EffectiveTarget));
        var result = await _service.RunAsync(request, progress, log, _runCts.Token);
        await Task.Yield();

        IsRunning = false;
        _runCts.Dispose();
        _runCts = null;
        SpeedText = "—";
        EtaText = "—";
        FilesText = $"{Format.Count(result.FilesCopied)} obnoveno";
        StatusDetail = result.Message;

        if (result.Success)
        {
            Percent = 100;
            StatusLabel = Loc.T("Obnova dokončena");
            _notify(result.Message, result.SkippedFiles > 0 ? LogLevel.Warning : LogLevel.Success);
        }
        else
        {
            StatusLabel = result.Cancelled ? Loc.T("Obnova zastavena") : Loc.T("Obnova se nezdařila");
            _notify(result.Message, result.Cancelled ? LogLevel.Warning : LogLevel.Error);
        }
    }

    public void RefreshTexts()
    {
        if (!IsRunning)
        {
            StatusLabel = Loc.T("Připraveno k obnově vybraných dat");
            StatusDetail = Loc.T("Vyberte ve stromu, co chcete vrátit do PC, a spusťte obnovu.");
        }

        RecalcSelected();
        OnPropertyChanged(string.Empty);
    }

    public void Cancel() => _runCts?.Cancel();
}
