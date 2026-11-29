using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Zalohovac.Models;
using Zalohovac.Services;

namespace Zalohovac.ViewModels;

/// <summary>Zalozka Zaloha: zdrojove polozky + 2x2 Bento telemetrie + zivy monitor souboru.</summary>
public partial class BackupViewModel : ViewModelBase
{
    private readonly AppSettings _settings;
    private readonly Action _save;
    private readonly FiltersViewModel _filters;
    private readonly LogsViewModel _logs;
    private readonly Action<string, LogLevel> _notify;
    private readonly BackupService _backup = new();

    private CancellationTokenSource? _scanCts;
    private CancellationTokenSource? _runCts;
    private Dictionary<int, BackupSourceItem> _runItems = [];
    private int _activeIndex = -1;

    public BackupViewModel(AppSettings settings, Action save, FiltersViewModel filters, LogsViewModel logs, Action<string, LogLevel> notify)
    {
        _settings = settings;
        _save = save;
        _filters = filters;
        _logs = logs;
        _notify = notify;

        foreach (var s in settings.Sources)
            AddItem(new BackupSourceItem(s.Path, s.IsDirectory, s.DisplayName, s.IsSelected));

        _filters.FiltersChanged += () =>
        {
            RefreshExclusions();
            ScheduleScan(500);
        };
        RefreshExclusions();
        UpdateTotals();
        ResetTelemetry();
        ScheduleScan(250);
    }

    /// <summary>Vyvolano po dokonceni zalohy (obnova seznamu zaloh).</summary>
    public event Action<OperationResult>? Completed;

    /// <summary>Uzivatel chce prochazet obsah zdrojove slozky a vybrat, co zalohovat.</summary>
    public event Action<BackupSourceItem>? BrowseRequested;

    [RelayCommand]
    private void Browse(BackupSourceItem? item)
    {
        if (item is { IsDirectory: true, IsMissing: false } && !IsRunning)
            BrowseRequested?.Invoke(item);
    }

    public ObservableCollection<BackupSourceItem> Sources { get; } = [];
    public ObservableCollection<LogEntry> SkippedFiles { get; } = [];

    // ---------- Stav ----------
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle), nameof(PrimaryActionText))]
    public partial bool IsRunning { get; set; }

    public bool IsIdle => !IsRunning;
    public string PrimaryActionText => IsRunning ? Loc.T("Zastavit zálohu") : Loc.T("Spustit zálohu");

    [ObservableProperty]
    public partial bool IsScanningSizes { get; set; }

    [ObservableProperty] public partial string SelectedSummary { get; set; } = string.Empty;
    [ObservableProperty] public partial string EstimatedText { get; set; } = "—";
    [ObservableProperty] public partial string StatusTitle { get; set; } = Loc.T("Připraveno k záloze");
    [ObservableProperty] public partial string LiveStatusText { get; set; } = Loc.T("Klidový stav");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLiveRunning), nameof(IsLiveDone), nameof(IsLiveWarning))]
    public partial string LiveState { get; set; } = "idle";

    public bool IsLiveRunning => LiveState == "running";
    public bool IsLiveDone => LiveState == "done";
    public bool IsLiveWarning => LiveState == "warning";

    // ---------- Telemetrie ----------
    [ObservableProperty] public partial string CopiedText { get; set; } = "0.00";
    [ObservableProperty] public partial string SavedText { get; set; } = "0.00";
    [ObservableProperty] public partial string SavedPercentText { get; set; } = "+0 %";
    [ObservableProperty] public partial string SpeedText { get; set; } = "0";
    [ObservableProperty] public partial string FilesText { get; set; } = "0 / 0";

    [ObservableProperty]
    public partial double Percent { get; set; }


    // ---------- Zivy monitor souboru ----------
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCurrentFile))]
    public partial string CurrentFilePath { get; set; } = string.Empty;

    [ObservableProperty] public partial string CurrentFileName { get; set; } = "—";
    [ObservableProperty] public partial string CurrentFileDetail { get; set; } = Loc.T("Klikněte na Spustit zálohu v horní liště");
    [ObservableProperty] public partial string CurrentFolderTag { get; set; } = Loc.T("Čeká na spuštění");

    public bool HasCurrentFile => !string.IsNullOrEmpty(CurrentFilePath);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSkipped))]
    public partial int SkippedCount { get; set; }

    public bool HasSkipped => SkippedCount > 0;

    [ObservableProperty] public partial bool IsSkippedExpanded { get; set; }

    // ---------- Prikazy: vyber ----------
    [RelayCommand]
    private void SelectAll()
    {
        foreach (var s in Sources.Where(s => s.CanSelect))
            s.IsSelected = true;
    }

    [RelayCommand]
    private void SelectNone()
    {
        foreach (var s in Sources)
            s.IsSelected = false;
    }

    [RelayCommand]
    private void ToggleSkipped() => IsSkippedExpanded = !IsSkippedExpanded;

    [RelayCommand]
    private async Task AddFolder()
    {
        var paths = await DialogService.PickFoldersAsync(Loc.T("Vyberte složky k zálohování"));
        AddPaths(paths, isDirectory: true);
    }

    [RelayCommand]
    private async Task AddFile()
    {
        var paths = await DialogService.PickFilesAsync(Loc.T("Vyberte soubory k zálohování"));
        AddPaths(paths, isDirectory: false);
    }

    [RelayCommand]
    private void RemoveSource(BackupSourceItem? item)
    {
        if (item is null || IsRunning)
            return;
        item.PropertyChanged -= OnItemChanged;
        Sources.Remove(item);
        Persist();
        UpdateTotals();
        _notify(Loc.F("Položka „{0}“ byla odebrána ze seznamu (na disku se nic nemění).", item.Name), LogLevel.Info);
    }

    private void AddPaths(IReadOnlyList<string> paths, bool isDirectory)
    {
        var added = 0;
        foreach (var raw in paths)
        {
            var path = raw.TrimEnd('\\', '/');
            if (path.Length == 0 || Sources.Any(s => s.Path.Equals(path, StringComparison.OrdinalIgnoreCase)))
                continue;
            AddItem(new BackupSourceItem(path, isDirectory));
            added++;
        }

        if (added == 0)
            return;

        Persist();
        UpdateTotals();
        ScheduleScan(100);
        _notify(added == 1 ? Loc.T("Položka přidána do seznamu záloh.") : Loc.F("Přidáno {0} položek do seznamu záloh.", added), LogLevel.Success);
    }

    public void RefreshExclusions()
    {
        foreach (var s in Sources)
            s.ExclusionCount = s.IsDirectory ? _filters.ExclusionCountUnder(s.Path) : 0;
    }

    private void AddItem(BackupSourceItem item)
    {
        item.PropertyChanged += OnItemChanged;
        Sources.Add(item);
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BackupSourceItem.IsSelected))
        {
            UpdateTotals();
            Persist();
        }
    }

    private void Persist()
    {
        _settings.Sources = Sources
            .Select(s => new SourceEntry(s.Path, s.IsDirectory, s.CustomName, s.IsSelected))
            .ToList();
        _save();
    }

    private void UpdateTotals()
    {
        var selected = Sources.Where(s => s.IsSelected).ToList();
        SelectedSummary = Loc.F("{0} z {1}", selected.Count, Sources.Count);
        var size = selected.Sum(s => s.SizeBytes);
        var pending = selected.Any(s => !s.IsMeasured);
        EstimatedText = selected.Count == 0 ? "0 B"
            : pending && size == 0 ? Loc.T("počítám…")
            : Format.Bytes(size) + (pending ? " +" : string.Empty);
    }

    // ---------- Mereni velikosti ----------
    public void ScheduleScan(int delayMs)
    {
        if (IsRunning)
            return;
        _scanCts?.Cancel();
        var cts = new CancellationTokenSource();
        _scanCts = cts;
        _ = ScanAsync(delayMs, cts);
    }

    private async Task ScanAsync(int delayMs, CancellationTokenSource cts)
    {
        var ct = cts.Token;
        try
        {
            if (delayMs > 0)
                await Task.Delay(delayMs, ct);

            var rules = _filters.CreateRules();
            IsScanningSizes = true;
            using var gate = new SemaphoreSlim(3);

            async Task MeasureItem(BackupSourceItem item)
            {
                await gate.WaitAsync();
                try
                {
                    if (ct.IsCancellationRequested)
                        return;
                    item.Status = SourceStatus.Scanning;
                    var (included, saved, files) = await Task.Run(() => BackupService.Measure(item.Path, item.IsDirectory, rules, ct));
                    if (ct.IsCancellationRequested)
                    {
                        item.Status = item.IsMeasured ? SourceStatus.Ready : SourceStatus.Pending;
                        return;
                    }

                    item.IsMeasured = true;
                    item.SizeBytes = included;
                    item.SavedBytes = saved;
                    item.FileCount = files;
                    item.Status = SourceStatus.Ready;
                    UpdateTotals();
                }
                catch (OperationCanceledException)
                {
                    if (item.Status == SourceStatus.Scanning)
                        item.Status = item.IsMeasured ? SourceStatus.Ready : SourceStatus.Pending;
                    throw;
                }
                finally
                {
                    gate.Release();
                }
            }

            var items = Sources.ToList();
            foreach (var item in items)
                item.RefreshExistence();
            await Task.WhenAll(items.Where(i => !i.IsMissing).Select(MeasureItem));
        }
        catch (OperationCanceledException)
        {
            // nove mereni nebo start zalohy
        }
        finally
        {
            if (ReferenceEquals(_scanCts, cts))
                IsScanningSizes = false;
        }
    }

    // ---------- Zaloha ----------
    public async Task StartOrStopAsync(DriveItem? drive, string? targetFolder = null)
    {
        if (IsRunning)
        {
            _runCts?.Cancel();
            LiveStatusText = Loc.T("Zastavuji…");
            return;
        }

        if (drive is null)
        {
            _notify(Loc.T("Nejdřív připojte a vyberte cílový disk v horní liště."), LogLevel.Warning);
            return;
        }

        var selected = Sources
            .Select((s, i) => (Item: s, Index: i + 1))
            .Where(x => x.Item.IsSelected && x.Item.CanSelect)
            .ToList();
        if (selected.Count == 0)
        {
            _notify(Loc.T("Není vybrána žádná položka k zálohování."), LogLevel.Warning);
            return;
        }

        _scanCts?.Cancel();
        IsScanningSizes = false;

        _runItems = selected.ToDictionary(x => x.Index, x => x.Item);
        foreach (var s in Sources)
        {
            s.IsActive = false;
            if (s.IsSelected && s.CanSelect)
                s.Status = SourceStatus.Pending;
        }

        var specs = selected
            .Select(x => new BackupSourceSpec(x.Index, x.Item.Name, x.Item.Path, x.Item.IsDirectory, x.Item.IsMeasured ? x.Item.SavedBytes : -1))
            .ToList();

        ResetTelemetry();
        SkippedFiles.Clear();
        SkippedCount = 0;
        IsRunning = true;
        LiveState = "running";
        LiveStatusText = Loc.T("Analýza");
        StatusTitle = Loc.T("Analyzuji zdrojové složky…");
        CurrentFolderTag = Loc.T("Analýza");
        _activeIndex = -1;

        _runCts = new CancellationTokenSource();
        var progress = new Progress<BackupProgressReport>(OnProgress);
        var log = new Progress<LogEntry>(OnLog);

        OperationResult result;
        try
        {
            result = await _backup.RunAsync(new BackupRequest(targetFolder ?? drive.RootPath, specs, _filters.Filters.ToList(), _filters.SnapshotOverrides(), _filters.SnapshotExcludedFiles()), progress, log, _runCts.Token);
        }
        catch (Exception ex)
        {
            result = new OperationResult(false, false, null, 0, 0, 0, 0, TimeSpan.Zero, Loc.F("Záloha selhala: {0}", ex.Message));
        }

        // dobehnuti poslednich zprav z Progress<T> (jsou postovany do UI vlakna)
        await Task.Yield();
        FinishRun(result);
    }

    public void Cancel() => _runCts?.Cancel();

    private void FinishRun(OperationResult result)
    {
        IsRunning = false;
        _runCts?.Dispose();
        _runCts = null;

        foreach (var (index, item) in _runItems)
        {
            item.IsActive = false;
            var skipped = result.SkippedPerSource is not null && result.SkippedPerSource.TryGetValue(index, out var n) ? n : 0;
            if (result.Cancelled)
                item.Status = item.Status == SourceStatus.Copying || item.Status == SourceStatus.Done ? SourceStatus.Done : SourceStatus.Ready;
            else if (!result.Success)
                item.Status = SourceStatus.Ready;
            else
                item.Status = skipped > 0 ? SourceStatus.Warning : SourceStatus.Done;
        }

        if (result.Success)
        {
            Percent = 100;
            LiveState = result.SkippedFiles > 0 ? "warning" : "done";
            LiveStatusText = result.SkippedFiles > 0 ? Loc.T("Hotovo s varováním") : Loc.T("Dokončeno");
            StatusTitle = Loc.T("Záloha dokončena");
            CurrentFolderTag = Loc.T("Dokončeno");
            CurrentFileName = Path.GetFileName(result.FolderPath ?? string.Empty);
            CurrentFilePath = result.FolderPath is null ? string.Empty : result.FolderPath + "\\";
            CurrentFileDetail = $"{result.FolderPath}  ·  {Format.Duration(result.Duration)}";
            SpeedText = result.Duration.TotalSeconds > 0
                ? Format.Speed(result.CopiedBytes / result.Duration.TotalSeconds)
                : "0";
            _notify(result.Message, result.SkippedFiles > 0 ? LogLevel.Warning : LogLevel.Success);
        }
        else if (result.Cancelled)
        {
            LiveState = "warning";
            LiveStatusText = Loc.T("Zastaveno");
            StatusTitle = Loc.T("Záloha zastavena");
            CurrentFolderTag = Loc.T("Zastaveno");
            _notify(result.Message, LogLevel.Warning);
        }
        else
        {
            LiveState = "warning";
            LiveStatusText = Loc.T("Chyba");
            StatusTitle = Loc.T("Záloha se nezdařila");
            CurrentFolderTag = Loc.T("Chyba");
            _notify(result.Message, LogLevel.Error);
        }

        Completed?.Invoke(result);
    }

    private void OnProgress(BackupProgressReport r)
    {
        if (!IsRunning)
            return;

        if (r.Phase == OperationPhase.Scanning)
        {
            FilesText = $"0 / {Format.Count(r.FilesTotal)}";
            SavedText = Format.Gigabytes(r.SavedBytes);
            CurrentFolderTag = r.CurrentSourceName.Length > 0 ? r.CurrentSourceName : Loc.T("Analýza");
            CurrentFileName = string.IsNullOrEmpty(r.CurrentRelativePath) ? r.CurrentSourceName : r.CurrentRelativePath;
            CurrentFileDetail = Loc.F("Nalezeno {0} souborů · {1}", Format.Count(r.FilesTotal), Format.Bytes(r.TotalBytes));
            CurrentFilePath = r.CurrentFilePath + "\\";
            return;
        }

        if (r.Phase == OperationPhase.Copying)
        {
            if (StatusTitle != Loc.T("Probíhá záloha"))
            {
                StatusTitle = Loc.T("Probíhá záloha");
                LiveStatusText = Loc.T("Běží");
            }

            if (r.ActiveSourceIndex != _activeIndex)
            {
                if (_runItems.TryGetValue(_activeIndex, out var prev))
                {
                    prev.IsActive = false;
                    prev.Status = SourceStatus.Done;
                }

                _activeIndex = r.ActiveSourceIndex;
                if (_runItems.TryGetValue(_activeIndex, out var next))
                {
                    next.IsActive = true;
                    next.Status = SourceStatus.Copying;
                }
            }

            CurrentFolderTag = r.CurrentSourceName;
            CurrentFilePath = r.CurrentFilePath;
            CurrentFileName = Path.GetFileName(r.CurrentRelativePath);
            var dir = Path.GetDirectoryName(r.CurrentRelativePath);
            CurrentFileDetail = string.IsNullOrEmpty(dir) ? r.CurrentSourceName : $"{r.CurrentSourceName}\\{dir}";
        }

        Percent = r.Percent;
        CopiedText = Format.Gigabytes(r.CopiedBytes);
        SavedText = Format.Gigabytes(r.SavedBytes);
        var denom = r.SavedBytes + r.TotalBytes;
        SavedPercentText = denom > 0 ? $"+{r.SavedBytes * 100d / denom:0} %" : "+0 %";
        if (r.Phase == OperationPhase.Copying)
            SpeedText = Format.Speed(r.BytesPerSecond);
        FilesText = $"{Format.Count(r.FilesProcessed + r.SkippedFiles)} / {Format.Count(r.FilesTotal)}";
    }

    private void OnLog(LogEntry entry)
    {
        _logs.Add(entry);
        if (entry.Level == LogLevel.Warning && entry.HasFile)
        {
            SkippedFiles.Insert(0, entry);
            SkippedCount = SkippedFiles.Count;
        }
    }

    /// <summary>Po zmene jazyka obnovi texty (v klidovem stavu i stavove titulky).</summary>
    public void RefreshTexts()
    {
        foreach (var s in Sources)
            s.RefreshTexts();
        UpdateTotals();
        if (!IsRunning && LiveState == "idle")
        {
            StatusTitle = Loc.T("Připraveno k záloze");
            LiveStatusText = Loc.T("Klidový stav");
            ResetTelemetry();
        }

        OnPropertyChanged(nameof(PrimaryActionText));
    }

    private void ResetTelemetry()
    {
        Percent = 0;
        CopiedText = "0.00";
        var selected = Sources.Where(s => s.IsSelected).ToList();
        var saved = selected.Sum(s => s.SavedBytes);
        SavedText = Format.Gigabytes(saved);
        var total = selected.Sum(s => s.SizeBytes);
        SavedPercentText = saved + total > 0 ? $"+{saved * 100d / (saved + total):0} %" : "+0 %";
        SpeedText = "0";
        FilesText = $"0 / {Format.Count(selected.Sum(s => s.FileCount))}";
        CurrentFilePath = string.Empty;
        CurrentFileName = "—";
        CurrentFileDetail = Loc.T("Klikněte na Spustit zálohu v horní liště");
        CurrentFolderTag = Loc.T("Čeká na spuštění");
    }

    /// <summary>Po dokonceni mereni obnovi klidove KPI (usetreno, pocet souboru).</summary>
    partial void OnIsScanningSizesChanged(bool value)
    {
        if (!value && !IsRunning && LiveState == "idle")
            ResetTelemetry();
    }
}
