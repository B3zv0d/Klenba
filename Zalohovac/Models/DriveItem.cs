using Zalohovac.Services;

namespace Zalohovac.Models;

/// <summary>Pripojeny cilovy disk (externi HDD/SSD, interni datovy disk).</summary>
public sealed partial class DriveItem : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    public DriveItem(string rootPath, string label, DriveType type, long totalBytes, long freeBytes, bool isExternal = false)
    {
        IsExternal = isExternal || type == DriveType.Removable;
        RootPath = rootPath;
        Label = label;
        Type = type;
        TotalBytes = totalBytes;
        FreeBytes = freeBytes;
    }

    public string RootPath { get; }
    public string Label { get; }
    public DriveType Type { get; }
    public long TotalBytes { get; }
    public long FreeBytes { get; }

    public long UsedBytes => Math.Max(0, TotalBytes - FreeBytes);
    public double UsedPercent => TotalBytes > 0 ? UsedBytes * 100d / TotalBytes : 0;

    /// <summary>Disk pripojeny pres USB/SD/FireWire - jde bezpecne odebrat (i kdyz ho Windows hlasi jako pevny).</summary>
    public bool IsExternal { get; }
    public bool CanEject => IsExternal;

    public string TypeText => IsExternal ? Loc.T("Externí USB") : Type switch
    {
        DriveType.Removable => Loc.T("Externí USB"),
        DriveType.Network => Loc.T("Síťový disk"),
        DriveType.Fixed => Loc.T("Lokální disk"),
        _ => Loc.T("Disk"),
    };

    public string DisplayName => Loc.F("{0} {1} — {2} volných", RootPath, Label, Format.Bytes(FreeBytes));

    public string Letter => RootPath.TrimEnd('\\');
    public bool IsRemovable => IsExternal;
    public string FreeText => Loc.F("{0} volných", Format.Bytes(FreeBytes));
    public string TotalText => Loc.F("z {0}", Format.Bytes(TotalBytes));
    public bool IsAlmostFull => UsedPercent >= 90;
    public string UsedOfTotalText => Loc.F("{0} z {1} · {2:0} %", Format.Bytes(UsedBytes), Format.Bytes(TotalBytes), UsedPercent);
    public string FreeShortText => Format.Bytes(FreeBytes);

    /// <summary>Disk je aktualne zvoleny jako cil zalohy (zvyrazneni v nabidce).</summary>
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    public partial bool IsSelected { get; set; }

    public void RefreshTexts() => OnPropertyChanged(string.Empty);

    public override string ToString() => DisplayName;
}
