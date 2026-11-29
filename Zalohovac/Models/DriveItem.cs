using Zalohovac.Services;

namespace Zalohovac.Models;

/// <summary>Pripojeny cilovy disk (externi HDD/SSD, interni datovy disk).</summary>
public sealed partial class DriveItem : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    public DriveItem(string rootPath, string label, DriveType type, long totalBytes, long freeBytes)
    {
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

    public string TypeText => Type switch
    {
        DriveType.Removable => "Externí USB",
        DriveType.Network => "Síťový disk",
        DriveType.Fixed => "Lokální disk",
        _ => "Disk",
    };

    public string DisplayName => $"{RootPath} {Label} — {Format.Bytes(FreeBytes)} volných";

    public string Letter => RootPath.TrimEnd('\\');
    public bool IsRemovable => Type == DriveType.Removable;
    public string FreeText => $"{Format.Bytes(FreeBytes)} volných";
    public string TotalText => $"z {Format.Bytes(TotalBytes)}";
    public bool IsAlmostFull => UsedPercent >= 90;
    public string UsedOfTotalText => $"{Format.Bytes(UsedBytes)} z {Format.Bytes(TotalBytes)} · {UsedPercent:0} %";
    public string FreeShortText => Format.Bytes(FreeBytes);

    /// <summary>Disk je aktualne zvoleny jako cil zalohy (zvyrazneni v nabidce).</summary>
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    public partial bool IsSelected { get; set; }

    public string CapacityText =>
        $"{Format.Bytes(UsedBytes)} / {Format.Bytes(TotalBytes)} ({UsedPercent:0} %)";

    public override string ToString() => DisplayName;
}
