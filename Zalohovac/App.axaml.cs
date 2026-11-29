using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Zalohovac.Services;
using Zalohovac.ViewModels;
using Zalohovac.Views;

namespace Zalohovac;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <summary>Spusti novou instanci aplikace a ukonci tuto (napr. po importu nastaveni).</summary>
    public static void Restart()
    {
        var exe = Environment.ProcessPath;
        if (exe is not null)
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false });
        if (Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.Shutdown();
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var vm = new MainWindowViewModel();
            var page = desktop.Args?.FirstOrDefault(a => a.StartsWith("--page=", StringComparison.OrdinalIgnoreCase));
            if (page is not null)
                vm.NavigateCommand.Execute(page["--page=".Length..]);

            // Klenba.exe --browse=projekty otevre prohlizec dane zdrojove slozky
            var browse = desktop.Args?.FirstOrDefault(a => a.StartsWith("--browse=", StringComparison.OrdinalIgnoreCase));
            if (browse is not null)
            {
                var name = browse["--browse=".Length..].Trim('"');
                var item = vm.Backup.Sources.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                if (item is not null)
                    vm.Backup.BrowseCommand.Execute(item);
            }

            // Klenba.exe --scan otevre explorer zavislosti a rovnou prohleda zdroje
            if (desktop.Args?.Any(a => a.Equals("--scan", StringComparison.OrdinalIgnoreCase)) == true)
            {
                vm.NavigateCommand.Execute("explorer");
                vm.Explorer.ScanCommand.Execute(null);
            }

            // Klenba.exe --background="C:\obrazek.jpg" nastavi vlastni pozadi (paleta se dopocita)
            var bg = desktop.Args?.FirstOrDefault(a => a.StartsWith("--background=", StringComparison.OrdinalIgnoreCase));
            if (bg is not null)
                vm.Appearance.SetCustomBackground(bg["--background=".Length..].Trim('"'));

            // Klenba.exe --open="E:\Backup_2026-11-29_14-05-00" otevre zalohu v zalozce Obnova
            var open = desktop.Args?.FirstOrDefault(a => a.StartsWith("--open=", StringComparison.OrdinalIgnoreCase));
            if (open is not null)
            {
                vm.NavigateCommand.Execute("restore");
                vm.Restore.OpenSnapshotFolder(open["--open=".Length..].Trim('"'));
            }
            var window = new MainWindow { DataContext = vm };
            DialogService.Owner = window;
            window.Closing += (_, _) => vm.Shutdown();
            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
