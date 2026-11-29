using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Zalohovac.Models;
using Zalohovac.Services;

namespace Zalohovac.ViewModels;

/// <summary>Hlavni okno: horni command lista (disk + CTA), plovouci pill navigace, notifikace.</summary>
public partial class MainWindowViewModel : ViewModelBase
{
    private readonly SettingsService _settingsService = new();
    private readonly DriveService _driveService = new();
    private readonly AppSettings _settings;
    private readonly DispatcherTimer _notificationTimer;
    private readonly DispatcherTimer _drivePoll;
    private bool _pollBusy;

    public MainWindowViewModel()
    {
        _settings = _settingsService.Load();

        _notificationTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        _notificationTimer.Tick += (_, _) => TickToasts();

        Appearance = new AppearanceViewModel(_settings, Save, Notify);
        Logs = new LogsViewModel();
        Filters = new FiltersViewModel(_settings, Save, Notify);
        Backup = new BackupViewModel(_settings, Save, Filters, Logs, Notify);
        var restoreService = new RestoreService(_driveService)
        {
            ExtraSearchFolders = () => _settings.TargetFolders.Values.ToList(),
        };
        Restore = new RestoreViewModel(restoreService, _settings, Save, Logs, Notify);
        Explorer = new DependencyExplorerViewModel(Filters, () => Backup.Sources
            .Where(s => s.IsDirectory && !s.IsMissing)
            .Select(s => (s.Name, s.Path))
            .ToList(), Notify);

        Backup.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(BackupViewModel.IsRunning))
                OnPropertyChanged(nameof(CanChangeDrive));
        };
        Backup.Completed += async _ => await Restore.RefreshSnapshots();
        Backup.BrowseRequested += item =>
            CurrentPage = new SourceBrowserViewModel(item, Filters, () => CurrentPage = Backup);

        CurrentPage = Backup;

        _drivePoll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _drivePoll.Tick += async (_, _) => await PollDrivesAsync();

        Logs.Add(LogLevel.Info, $"Klenba spuštěna. Uživatelský profil: {UserProfilePath}");
        Logs.Add(LogLevel.Info, "Načteny vektorové ikony typů souborů a složek (FileIconResolver).");

        _ = InitializeAsync();
    }

    public BackupViewModel Backup { get; }
    public RestoreViewModel Restore { get; }
    public FiltersViewModel Filters { get; }
    public LogsViewModel Logs { get; }
    public DependencyExplorerViewModel Explorer { get; }
    public AppearanceViewModel Appearance { get; }

    public string UserProfilePath { get; } = AppPaths.UserProfileDisplay;

    // ---------- Navigace ----------
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBackupPage), nameof(IsRestorePage), nameof(IsFiltersPage), nameof(IsLogsPage), nameof(IsExplorerPage), nameof(IsAppearancePage))]
    public partial ViewModelBase CurrentPage { get; set; }

    public bool IsBackupPage => CurrentPage == Backup || CurrentPage is SourceBrowserViewModel;
    public bool IsRestorePage => CurrentPage == Restore;
    public bool IsFiltersPage => CurrentPage == Filters;
    public bool IsLogsPage => CurrentPage == Logs;
    public bool IsExplorerPage => CurrentPage == Explorer;
    public bool IsAppearancePage => CurrentPage == Appearance;

    [RelayCommand]
    private void Navigate(string? page)
    {
        CurrentPage = page switch
        {
            "restore" => Restore,
            "filters" => Filters,
            "logs" => Logs,
            "explorer" => Explorer,
            "appearance" => Appearance,
            _ => Backup,
        };
    }

    // ---------- Disky ----------
    public ObservableCollection<DriveItem> Drives { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDrive), nameof(DriveCapacityText), nameof(DriveUsedPercent), nameof(DriveStateText), nameof(DriveStateDetail),
        nameof(TargetFolder), nameof(TargetFolderDisplay), nameof(HasCustomTarget), nameof(TargetHint))]
    [NotifyCanExecuteChangedFor(nameof(OpenDriveCommand))]
    public partial DriveItem? SelectedDrive { get; set; }

    partial void OnSelectedDriveChanged(DriveItem? value)
    {
        foreach (var d in Drives)
            d.IsSelected = ReferenceEquals(d, value);
        if (value is not null)
        {
            _settings.LastDriveRoot = value.RootPath;
            Save();
        }
    }

    public bool HasDrive => SelectedDrive is not null;
    public int DriveCount => Drives.Count;

    [RelayCommand]
    private void SelectDrive(DriveItem? drive)
    {
        if (drive is not null && CanChangeDrive)
            SelectedDrive = drive;
    }
    public bool CanChangeDrive => !Backup.IsRunning;
    public string DriveCapacityText => SelectedDrive?.CapacityText ?? "Žádný cílový disk";
    public double DriveUsedPercent => SelectedDrive?.UsedPercent ?? 0;
    public string DriveStateText => HasDrive ? "Připojeno" : "Odpojeno";
    public string DriveStateDetail => HasDrive ? (HasCustomTarget ? "vlastní složka" : "kořen disku") : "připojte disk";

    // ---------- Cilova slozka na disku ----------
    /// <summary>Slozka, do ktere vznikne Backup_*: vlastni slozka zvoleneho disku, jinak jeho koren.</summary>
    public string? TargetFolder
    {
        get
        {
            if (SelectedDrive is null)
                return null;
            return _settings.TargetFolders.TryGetValue(SelectedDrive.RootPath, out var folder) && !string.IsNullOrWhiteSpace(folder)
                ? folder
                : SelectedDrive.RootPath;
        }
    }

    public bool HasCustomTarget => SelectedDrive is not null && _settings.TargetFolders.ContainsKey(SelectedDrive.RootPath);
    public string TargetFolderDisplay => TargetFolder is null ? "Žádný cílový disk" : Path.Combine(TargetFolder, "Backup_RRRR-MM-DD_HH-mm-ss");
    public string TargetHint => HasCustomTarget
        ? "Zálohy se ukládají do vlastní složky na disku."
        : "Zálohy se ukládají přímo do kořene disku. Můžete zvolit vlastní složku.";

    private void NotifyTargetChanged()
    {
        OnPropertyChanged(nameof(TargetFolder));
        OnPropertyChanged(nameof(TargetFolderDisplay));
        OnPropertyChanged(nameof(HasCustomTarget));
        OnPropertyChanged(nameof(TargetHint));
        OnPropertyChanged(nameof(DriveStateDetail));
    }

    [RelayCommand]
    private async Task ChooseTargetFolder()
    {
        if (Backup.IsRunning)
            return;
        var start = TargetFolder ?? Drives.FirstOrDefault()?.RootPath;
        var picked = (await DialogService.PickFoldersAsync("Vyberte složku pro zálohy na cílovém disku", start, allowMultiple: false)).FirstOrDefault();
        if (picked is null)
            return;

        var root = Path.GetPathRoot(picked) ?? string.Empty;
        var drive = Drives.FirstOrDefault(d => d.RootPath.Equals(root, StringComparison.OrdinalIgnoreCase));
        if (drive is null)
        {
            Notify($"Složka {picked} neleží na žádném z nabízených cílových disků (systémový disk se jako cíl nepoužívá).", LogLevel.Warning);
            return;
        }

        var inSource = Backup.Sources.FirstOrDefault(s => s.IsDirectory &&
            (picked.Equals(s.Path, StringComparison.OrdinalIgnoreCase) ||
             picked.StartsWith(s.Path.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)));
        if (inSource is not null)
        {
            Notify($"Cílová složka nesmí ležet uvnitř zálohovaného zdroje „{inSource.Name}“.", LogLevel.Warning);
            return;
        }

        var normalized = picked.TrimEnd(Path.DirectorySeparatorChar);
        if (normalized.Length <= root.TrimEnd(Path.DirectorySeparatorChar).Length)
            _settings.TargetFolders.Remove(drive.RootPath);
        else
            _settings.TargetFolders[drive.RootPath] = normalized;
        Save();
        SelectedDrive = drive;
        NotifyTargetChanged();
        _ = Restore.RefreshSnapshots();
        Notify($"Zálohy se budou ukládat do {TargetFolder}.", LogLevel.Success);
    }

    [RelayCommand]
    private void ResetTargetFolder()
    {
        if (SelectedDrive is null || !_settings.TargetFolders.Remove(SelectedDrive.RootPath))
            return;
        Save();
        NotifyTargetChanged();
        Notify($"Zálohy se budou ukládat do kořene disku {SelectedDrive.RootPath}.", LogLevel.Info);
    }

    [RelayCommand(CanExecute = nameof(HasDrive))]
    private void OpenDrive()
    {
        if (SelectedDrive is null)
            return;
        try
        {
            var folder = TargetFolder is { } t && Directory.Exists(t) ? t : SelectedDrive.RootPath;
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{folder}\"")
            {
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            Notify($"Disk se nepodařilo otevřít: {ex.Message}", LogLevel.Error);
        }
    }

    [RelayCommand]
    private async Task RefreshDrives()
    {
        await LoadDrivesAsync(announce: false);
        _ = Restore.RefreshSnapshots();
        Notify(Drives.Count == 0
            ? "Nebyl nalezen žádný cílový disk. Připojte externí HDD a zkuste to znovu."
            : $"Nalezeno disků: {Drives.Count}.", Drives.Count == 0 ? LogLevel.Warning : LogLevel.Info);
    }

    private async Task InitializeAsync()
    {
        await LoadDrivesAsync(announce: false);
        foreach (var d in Drives)
            Logs.Add(LogLevel.Info, $"Detekován disk {d.RootPath} {d.Label} ({d.TypeText}, {Format.Bytes(d.FreeBytes)} volných).");
        await Restore.RefreshSnapshots();
        _drivePoll.Start();
    }

    private async Task LoadDrivesAsync(bool announce)
    {
        var drives = await Task.Run(_driveService.GetTargetDrives);
        var previous = Drives.Select(d => d.RootPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var keep = SelectedDrive?.RootPath ?? _settings.LastDriveRoot;

        Drives.Clear();
        foreach (var d in drives)
            Drives.Add(d);
        OnPropertyChanged(nameof(DriveCount));

        SelectedDrive = Drives.FirstOrDefault(d => d.RootPath.Equals(keep, StringComparison.OrdinalIgnoreCase))
                        ?? Drives.FirstOrDefault(d => d.Type == DriveType.Removable)
                        ?? Drives.FirstOrDefault();

        if (announce)
        {
            foreach (var d in drives.Where(d => !previous.Contains(d.RootPath)))
            {
                Notify($"Připojen disk {d.RootPath} {d.Label} ({Format.Bytes(d.FreeBytes)} volných).", LogLevel.Success);
                Logs.Add(LogLevel.Info, $"Připojen disk {d.RootPath} {d.Label}.");
            }
        }
    }

    private async Task PollDrivesAsync()
    {
        if (_pollBusy || Backup.IsRunning || Restore.IsRunning)
            return;
        _pollBusy = true;
        try
        {
            var roots = await Task.Run(() => _driveService.GetTargetDrives().Select(d => d.RootPath).ToList());
            var current = Drives.Select(d => d.RootPath).ToList();
            if (!roots.SequenceEqual(current, StringComparer.OrdinalIgnoreCase))
            {
                await LoadDrivesAsync(announce: true);
                await Restore.RefreshSnapshots();
            }
        }
        finally
        {
            _pollBusy = false;
        }
    }

    // ---------- Primarni CTA ----------
    [RelayCommand]
    private async Task ToggleBackup()
    {
        if (Restore.IsRunning)
        {
            Notify("Počkejte na dokončení obnovy.", LogLevel.Warning);
            return;
        }

        if (!Backup.IsRunning)
            CurrentPage = Backup;
        await Backup.StartOrStopAsync(SelectedDrive, TargetFolder);
        if (!Backup.IsRunning)
            await LoadDrivesAsync(announce: false); // aktualizace volneho mista
    }

    // ---------- Notifikace (toasty) ----------
    public ObservableCollection<ToastItem> Toasts { get; } = [];

    public void Notify(string text, LogLevel level)
    {
        // stejna zprava hned po sobe se neopakuje, jen se obnovi casovac
        var same = Toasts.FirstOrDefault(t => t.Message == text && t.Level == level);
        if (same is not null)
            Toasts.Remove(same);

        Toasts.Add(new ToastItem(text, level));
        while (Toasts.Count > 4)
            Toasts.RemoveAt(0);
        if (!_notificationTimer.IsEnabled)
            _notificationTimer.Start();
    }

    private void TickToasts()
    {
        foreach (var t in Toasts.ToList())
        {
            if (t.Tick(_notificationTimer.Interval))
                Toasts.Remove(t);
        }

        if (Toasts.Count == 0)
            _notificationTimer.Stop();
    }

    [RelayCommand]
    private void DismissToast(ToastItem? toast)
    {
        if (toast is not null)
            Toasts.Remove(toast);
    }

    // ---------- Zivotni cyklus ----------
    private void Save() => _settingsService.Save(_settings);

    public void Shutdown()
    {
        _drivePoll.Stop();
        Backup.Cancel();
        Restore.Cancel();
        Save();
    }
}
