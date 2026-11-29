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
        Loc.SetLanguage(_settings.Language);

        _notificationTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        _notificationTimer.Tick += (_, _) => TickToasts();

        Appearance = new AppearanceViewModel(_settings, Save, Notify, ApplyLanguage, ImportSettings, () => IsOnboardingVisible = true);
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

        Logs.Add(LogLevel.Info, Loc.F("Klenba spuštěna. Uživatelský profil: {0}", UserProfilePath));
        Logs.Add(LogLevel.Info, Loc.T("Načteny vektorové ikony typů souborů a složek (FileIconResolver)."));

        IsOnboardingVisible = !_settings.OnboardingCompleted;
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
    [NotifyPropertyChangedFor(nameof(HasDrive), nameof(DriveUsedPercent), nameof(DriveStateText), nameof(DriveStateDetail),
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

    [ObservableProperty]
    public partial bool IsEjecting { get; set; }
    public int DriveCount => Drives.Count;

    [RelayCommand]
    private void SelectDrive(DriveItem? drive)
    {
        if (drive is not null && CanChangeDrive)
            SelectedDrive = drive;
    }
    public bool CanChangeDrive => !Backup.IsRunning;
    public double DriveUsedPercent => SelectedDrive?.UsedPercent ?? 0;
    public string DriveStateText => HasDrive ? Loc.T("Připojeno") : Loc.T("Odpojeno");
    public string DriveStateDetail => HasDrive ? (HasCustomTarget ? Loc.T("vlastní složka") : Loc.T("kořen disku")) : Loc.T("připojte disk");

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
    public string TargetFolderDisplay => TargetFolder is null ? Loc.T("Žádný cílový disk") : Path.Combine(TargetFolder, "Backup_RRRR-MM-DD_HH-mm-ss");
    public string TargetHint => HasCustomTarget
        ? Loc.T("Zálohy se ukládají do vlastní složky na disku.")
        : Loc.T("Zálohy se ukládají přímo do kořene disku. Můžete zvolit vlastní složku.");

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
        var picked = (await DialogService.PickFoldersAsync(Loc.T("Vyberte složku pro zálohy na cílovém disku"), start, allowMultiple: false)).FirstOrDefault();
        if (picked is null)
            return;

        var root = Path.GetPathRoot(picked) ?? string.Empty;
        var drive = Drives.FirstOrDefault(d => d.RootPath.Equals(root, StringComparison.OrdinalIgnoreCase));
        if (drive is null)
        {
            Notify(Loc.F("Složka {0} neleží na žádném z nabízených cílových disků (systémový disk se jako cíl nepoužívá).", picked), LogLevel.Warning);
            return;
        }

        var inSource = Backup.Sources.FirstOrDefault(s => s.IsDirectory &&
            (picked.Equals(s.Path, StringComparison.OrdinalIgnoreCase) ||
             picked.StartsWith(s.Path.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)));
        if (inSource is not null)
        {
            Notify(Loc.F("Cílová složka nesmí ležet uvnitř zálohovaného zdroje „{0}“.", inSource.Name), LogLevel.Warning);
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
        Notify(Loc.F("Zálohy se budou ukládat do {0}.", TargetFolder), LogLevel.Success);
    }

    [RelayCommand]
    private void ResetTargetFolder()
    {
        if (SelectedDrive is null || !_settings.TargetFolders.Remove(SelectedDrive.RootPath))
            return;
        Save();
        NotifyTargetChanged();
        Notify(Loc.F("Zálohy se budou ukládat do kořene disku {0}.", SelectedDrive.RootPath), LogLevel.Info);
    }

    /// <summary>Bezpecne odebrani disku (vybraneho nebo predaneho).</summary>
    [RelayCommand]
    private async Task EjectDrive(DriveItem? drive)
    {
        drive ??= SelectedDrive;
        if (drive is null)
            return;
        if (Backup.IsRunning || Restore.IsRunning)
        {
            Notify(Loc.T("Disk nelze odpojit během zálohy nebo obnovy."), LogLevel.Warning);
            return;
        }

        if (!drive.CanEject)
        {
            Notify(Loc.F("Disk {0} je interní a nejde bezpečně odebrat.", drive.Letter), LogLevel.Warning);
            return;
        }

        IsEjecting = true;
        _drivePoll.Stop();
        EjectResult result;
        try
        {
            result = await Task.Run(() => DriveEjector.Eject(drive.RootPath));
        }
        finally
        {
            IsEjecting = false;
            _drivePoll.Start();
        }

        if (!result.Success)
        {
            Notify(Loc.F("Disk {0} se nepodařilo odpojit: {1}", drive.Letter, result.Message), LogLevel.Error);
            Logs.Add(LogLevel.Warning, Loc.F("Disk {0} se nepodařilo odpojit: {1}", drive.Letter, result.Message));
            return;
        }

        // Windows odpoji disk asynchronne - overime, ze zmizel ze seznamu
        for (var i = 0; i < 10; i++)
        {
            await Task.Delay(400);
            var roots = await Task.Run(() => _driveService.GetTargetDrives().Select(d => d.RootPath).ToList());
            if (!roots.Contains(drive.RootPath, StringComparer.OrdinalIgnoreCase))
            {
                await LoadDrivesAsync(announce: false);
                Notify(Loc.F("Disk {0} {1} je bezpečně odpojený, můžete ho vytáhnout.", drive.Letter, drive.Label), LogLevel.Success);
                Logs.Add(LogLevel.Info, Loc.F("Disk {0} byl bezpečně odpojen.", drive.Letter));
                return;
            }
        }

        Notify(Loc.F("Disk {0} je stále připojený. Pravděpodobně ho používá jiný program, zavřete ho a zkuste to znovu.", drive.Letter), LogLevel.Warning);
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
            Notify(Loc.F("Disk se nepodařilo otevřít: {0}", ex.Message), LogLevel.Error);
        }
    }

    [RelayCommand]
    private async Task RefreshDrives()
    {
        await LoadDrivesAsync(announce: false);
        _ = Restore.RefreshSnapshots();
        Notify(Drives.Count == 0
            ? Loc.T("Nebyl nalezen žádný cílový disk. Připojte externí HDD a zkuste to znovu.")
            : Loc.F("Nalezeno disků: {0}.", Drives.Count), Drives.Count == 0 ? LogLevel.Warning : LogLevel.Info);
    }

    private async Task InitializeAsync()
    {
        await LoadDrivesAsync(announce: false);
        foreach (var d in Drives)
            Logs.Add(LogLevel.Info, Loc.F("Detekován disk {0} {1} ({2}, {3} volných).", d.RootPath, d.Label, d.TypeText, Format.Bytes(d.FreeBytes)));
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
                Notify(Loc.F("Připojen disk {0} {1} ({2} volných).", d.RootPath, d.Label, Format.Bytes(d.FreeBytes)), LogLevel.Success);
                Logs.Add(LogLevel.Info, Loc.F("Připojen disk {0} {1}.", d.RootPath, d.Label));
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
            Notify(Loc.T("Počkejte na dokončení obnovy."), LogLevel.Warning);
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
            if (t.Tick())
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

    // ---------- Jazyk ----------
    public bool IsCzech => Loc.Language == Loc.Czech;
    public bool IsEnglish => Loc.Language == Loc.English;

    public void ApplyLanguage(string language)
    {
        Loc.SetLanguage(language);
        _settings.Language = Loc.Language;
        Save();
        Backup.RefreshTexts();
        Restore.RefreshTexts();
        Explorer.RefreshTexts();
        foreach (var d in Drives)
            d.RefreshTexts();
        OnPropertyChanged(string.Empty);
    }

    [RelayCommand]
    private void SetLanguage(string? language) => ApplyLanguage(language ?? Loc.Czech);

    // ---------- Import nastaveni ----------
    private bool _suppressSave;

    private void ImportSettings(AppSettings imported)
    {
        _settingsService.Save(imported);
        _suppressSave = true;
        Notify(Loc.T("Nastavení nahráno. Aplikace se restartuje."), LogLevel.Success);
        DispatcherTimer.RunOnce(App.Restart, TimeSpan.FromMilliseconds(900));
    }

    // ---------- Onboarding (pruvodce prvnim spustenim) ----------
    public const int OnboardingSteps = 4;

    [ObservableProperty]
    public partial bool IsOnboardingVisible { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStep0), nameof(IsStep1), nameof(IsStep2), nameof(IsStep3), nameof(OnboardingStepText),
        nameof(OnboardingNextText), nameof(CanGoBack))]
    public partial int OnboardingStep { get; set; }

    public bool IsStep0 => OnboardingStep == 0;
    public bool IsStep1 => OnboardingStep == 1;
    public bool IsStep2 => OnboardingStep == 2;
    public bool IsStep3 => OnboardingStep == 3;
    public bool CanGoBack => OnboardingStep > 0;
    public string OnboardingStepText => Loc.F("Krok {0} z {1}", OnboardingStep + 1, OnboardingSteps);
    public string OnboardingNextText => OnboardingStep == OnboardingSteps - 1 ? Loc.T("Začít") : Loc.T("Další");
    public string OnboardingSourcesText => Loc.F("Zdrojových složek: {0}", Backup.Sources.Count);
    public string OnboardingFiltersText => Loc.F("Ignorovaných typů složek: {0}", Filters.FilterCount);

    partial void OnIsOnboardingVisibleChanged(bool value)
    {
        if (value)
            OnboardingStep = 0;
    }

    [RelayCommand]
    private void OnboardingNext()
    {
        if (OnboardingStep < OnboardingSteps - 1)
        {
            OnboardingStep++;
            OnPropertyChanged(nameof(OnboardingSourcesText));
            OnPropertyChanged(nameof(OnboardingFiltersText));
            return;
        }

        FinishOnboarding();
    }

    [RelayCommand]
    private void OnboardingBack()
    {
        if (OnboardingStep > 0)
            OnboardingStep--;
    }

    [RelayCommand]
    private void FinishOnboarding()
    {
        IsOnboardingVisible = false;
        _settings.OnboardingCompleted = true;
        Save();
    }

    // ---------- Zivotni cyklus ----------
    private void Save()
    {
        if (!_suppressSave)
            _settingsService.Save(_settings);
    }

    public void Shutdown()
    {
        _drivePoll.Stop();
        Backup.Cancel();
        Restore.Cancel();
        Save();
    }
}
