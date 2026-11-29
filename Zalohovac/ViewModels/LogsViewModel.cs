using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Zalohovac.Models;

namespace Zalohovac.ViewModels;

/// <summary>Detailni log operaci (nejnovejsi nahore).</summary>
public partial class LogsViewModel : ViewModelBase
{
    private const int MaxEntries = 3000;

    public ObservableCollection<LogEntry> Entries { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasWarnings), nameof(WarningBadge))]
    public partial int WarningCount { get; set; }

    [ObservableProperty]
    public partial int ErrorCount { get; set; }

    [ObservableProperty]
    public partial int InfoCount { get; set; }

    public bool HasWarnings => WarningCount > 0;
    public string WarningBadge => WarningCount > 99 ? "99+" : WarningCount.ToString();
    public bool IsEmpty => Entries.Count == 0;

    public void Add(LogEntry entry)
    {
        Entries.Insert(0, entry);
        if (Entries.Count > MaxEntries)
            Entries.RemoveAt(Entries.Count - 1);

        switch (entry.Level)
        {
            case LogLevel.Warning: WarningCount++; break;
            case LogLevel.Error: ErrorCount++; WarningCount++; break;
            default: InfoCount++; break;
        }

        OnPropertyChanged(nameof(IsEmpty));
    }

    public void Add(LogLevel level, string message, string? file = null) => Add(new LogEntry(level, message, file));

    [RelayCommand]
    private void Clear()
    {
        Entries.Clear();
        WarningCount = ErrorCount = InfoCount = 0;
        OnPropertyChanged(nameof(IsEmpty));
    }
}
