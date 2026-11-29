using Zalohovac.Models;

namespace Zalohovac.Services;

/// <summary>Detekce pripojenych cilovych disku (systemovy disk se jako cil nenabizi).</summary>
public sealed class DriveService
{
    public IReadOnlyList<DriveItem> GetTargetDrives()
    {
        var systemRoot = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows)) ?? "C:\\";
        var result = new List<DriveItem>();

        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                if (!d.IsReady)
                    continue;
                if (d.DriveType is not (DriveType.Removable or DriveType.Fixed or DriveType.Network))
                    continue;
                if (string.Equals(d.RootDirectory.FullName, systemRoot, StringComparison.OrdinalIgnoreCase))
                    continue;

                var label = string.IsNullOrWhiteSpace(d.VolumeLabel)
                    ? d.DriveType == DriveType.Removable ? Loc.T("Externí disk") : Loc.T("Datový disk")
                    : d.VolumeLabel;
                var external = d.DriveType == DriveType.Removable || DriveEjector.IsExternal(d.RootDirectory.FullName);
                if (string.IsNullOrWhiteSpace(d.VolumeLabel) && external)
                    label = Loc.T("Externí disk");
                result.Add(new DriveItem(d.RootDirectory.FullName, label, d.DriveType, d.TotalSize, d.AvailableFreeSpace, external));
            }
            catch (Exception)
            {
                // disk se behem cteni odpojil
            }
        }

        // externi disky nahoru
        return result
            .OrderBy(d => d.IsExternal ? 0 : d.Type == DriveType.Fixed ? 1 : 2)
            .ThenBy(d => d.RootPath, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Vsechny pripravene disky vcetne systemoveho (pro hledani zaloh).</summary>
    public IEnumerable<string> GetAllReadyRoots()
    {
        foreach (var d in DriveInfo.GetDrives())
        {
            string? root = null;
            try
            {
                if (d.IsReady && d.DriveType is DriveType.Removable or DriveType.Fixed or DriveType.Network)
                    root = d.RootDirectory.FullName;
            }
            catch (Exception)
            {
            }

            if (root is not null)
                yield return root;
        }
    }
}
