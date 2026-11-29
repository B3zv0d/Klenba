using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Zalohovac.Services;

/// <summary>Vysledek pokusu o bezpecne odebrani disku.</summary>
public sealed record EjectResult(bool Success, string? Message);

/// <summary>
/// Bezpecne odebrani disku stejne jako "Bezpecne odebrat hardware":
/// svazek -> cislo disku -> PnP zarizeni disku -> rodicovske USB zarizeni -> CM_Request_Device_Eject.
/// Funguje i pro USB disky, ktere Windows hlasi jako pevne (DriveType.Fixed).
/// </summary>
public static class DriveEjector
{
    private const uint FileShareReadWrite = 0x3;
    private const uint OpenExisting = 3;
    private const uint IoctlStorageGetDeviceNumber = 0x2D1080;
    private const uint IoctlStorageQueryProperty = 0x2D1400;
    private const uint DigcfPresent = 0x2;
    private const uint DigcfDeviceInterface = 0x10;
    private static readonly Guid DiskInterface = new("53f56307-b6bf-11d0-94f2-00a0c91efb8b");

    private enum BusType : uint
    {
        Ieee1394 = 4,
        Usb = 7,
        Sd = 12,
        Mmc = 13,
    }

    /// <summary>Je disk pripojeny pres USB / SD / FireWire (tedy odpojitelny)?</summary>
    public static bool IsExternal(string root)
    {
        var bus = QueryBusType(root);
        return bus is BusType.Usb or BusType.Sd or BusType.Mmc or BusType.Ieee1394;
    }

    public static EjectResult Eject(string root)
    {
        if (!TryGetDeviceNumber(root, out var deviceNumber))
            return new EjectResult(false, Loc.T("Nepodařilo se zjistit zařízení disku."));

        var devInst = FindDiskDevInst(deviceNumber);
        if (devInst == 0)
            return new EjectResult(false, Loc.T("Disk nebyl nalezen mezi zařízeními Windows."));

        // rodic disku je USB/storage zarizeni, ktere jde odebrat
        if (CM_Get_Parent(out var parent, devInst, 0) != 0)
            parent = devInst;

        PnpVetoType veto = 0;
        var vetoName = new StringBuilder(260);
        for (var attempt = 0; attempt < 3; attempt++)
        {
            vetoName.Clear();
            var cr = CM_Request_Device_EjectW(parent, out veto, vetoName, vetoName.Capacity, 0);
            if (cr == 0 && veto == PnpVetoType.Ok)
                return new EjectResult(true, null);
            Thread.Sleep(600);
        }

        return new EjectResult(false, DescribeVeto(veto, vetoName.ToString()));
    }

    private static string DescribeVeto(PnpVetoType veto, string name) => veto switch
    {
        PnpVetoType.OutstandingOpen or PnpVetoType.PendingClose =>
            Loc.T("disk má otevřené soubory nebo okno Průzkumníka. Zavřete je a zkuste to znovu."),
        PnpVetoType.WindowsApp => Loc.F("disk používá aplikace {0}.", Path.GetFileName(name)),
        PnpVetoType.WindowsService => Loc.F("disk používá služba Windows {0}.", name),
        PnpVetoType.InsufficientRights => Loc.T("k odebrání chybí oprávnění."),
        PnpVetoType.NonDisableable or PnpVetoType.Device or PnpVetoType.Driver =>
            Loc.T("Windows tento disk nedovolí odebrat (může to být systémový nebo stránkovací disk)."),
        _ => Loc.T("Windows odebrání odmítlo. Disk je nejspíš používán."),
    };

    private static bool TryGetDeviceNumber(string root, out StorageDeviceNumber number)
    {
        number = default;
        using var handle = OpenVolume(root);
        if (handle.IsInvalid)
            return false;
        return DeviceIoControl(handle, IoctlStorageGetDeviceNumber, IntPtr.Zero, 0,
            out number, (uint)Marshal.SizeOf<StorageDeviceNumber>(), out _, IntPtr.Zero);
    }

    private static BusType? QueryBusType(string root)
    {
        try
        {
            using var handle = OpenVolume(root);
            if (handle.IsInvalid)
                return null;
            var query = new byte[12]; // PropertyId = 0 (StorageDeviceProperty), QueryType = 0
            var buffer = new byte[1024];
            if (!DeviceIoControl(handle, IoctlStorageQueryProperty, query, (uint)query.Length, buffer, (uint)buffer.Length, out var read, IntPtr.Zero) || read < 32)
                return null;
            return (BusType)BitConverter.ToUInt32(buffer, 28);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static SafeFileHandle OpenVolume(string root) =>
        CreateFile(@"\\.\" + root.TrimEnd('\\', ':') + ":", 0, FileShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);

    private static uint FindDiskDevInst(StorageDeviceNumber target)
    {
        var guid = DiskInterface;
        var set = SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero, DigcfPresent | DigcfDeviceInterface);
        if (set == IntPtr.Zero || set == new IntPtr(-1))
            return 0;
        try
        {
            for (uint i = 0; ; i++)
            {
                var iface = new SpDeviceInterfaceData { cbSize = (uint)Marshal.SizeOf<SpDeviceInterfaceData>() };
                if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, i, ref iface))
                    return 0;

                SetupDiGetDeviceInterfaceDetail(set, ref iface, IntPtr.Zero, 0, out var required, IntPtr.Zero);
                if (required == 0)
                    continue;
                var detail = Marshal.AllocHGlobal((int)required);
                try
                {
                    Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6); // cbSize SP_DEVICE_INTERFACE_DETAIL_DATA_W
                    var devInfo = new SpDevinfoData { cbSize = (uint)Marshal.SizeOf<SpDevinfoData>() };
                    if (!SetupDiGetDeviceInterfaceDetail(set, ref iface, detail, required, out _, ref devInfo))
                        continue;
                    var path = Marshal.PtrToStringUni(detail + 4);
                    if (path is null)
                        continue;

                    using var disk = CreateFile(path, 0, FileShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
                    if (disk.IsInvalid)
                        continue;
                    if (DeviceIoControl(disk, IoctlStorageGetDeviceNumber, IntPtr.Zero, 0, out StorageDeviceNumber n,
                            (uint)Marshal.SizeOf<StorageDeviceNumber>(), out _, IntPtr.Zero)
                        && n.DeviceType == target.DeviceType && n.DeviceNumber == target.DeviceNumber)
                        return devInfo.DevInst;
                }
                finally
                {
                    Marshal.FreeHGlobal(detail);
                }
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(set);
        }
    }

    // ---------- P/Invoke ----------
    [StructLayout(LayoutKind.Sequential)]
    private struct StorageDeviceNumber
    {
        public uint DeviceType;
        public uint DeviceNumber;
        public uint PartitionNumber;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SpDeviceInterfaceData
    {
        public uint cbSize;
        public Guid InterfaceClassGuid;
        public uint Flags;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SpDevinfoData
    {
        public uint cbSize;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    private enum PnpVetoType
    {
        Ok = 0,
        LegacyDevice = 1,
        PendingClose = 2,
        WindowsApp = 3,
        WindowsService = 4,
        OutstandingOpen = 5,
        Device = 6,
        Driver = 7,
        IllegalDeviceRequest = 8,
        InsufficientPower = 9,
        NonDisableable = 10,
        LegacyDriver = 11,
        InsufficientRights = 12,
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(SafeFileHandle device, uint code, IntPtr inBuffer, uint inSize,
        out StorageDeviceNumber outBuffer, uint outSize, out uint returned, IntPtr overlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] inBuffer, uint inSize,
        byte[] outBuffer, uint outSize, out uint returned, IntPtr overlapped);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, IntPtr enumerator, IntPtr parent, uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr devInfo, ref Guid guid, uint index, ref SpDeviceInterfaceData data);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref SpDeviceInterfaceData data, IntPtr detail,
        uint detailSize, out uint required, IntPtr devInfo);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref SpDeviceInterfaceData data, IntPtr detail,
        uint detailSize, out uint required, ref SpDevinfoData devInfo);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Get_Parent(out uint parent, uint devInst, uint flags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Request_Device_EjectW(uint devInst, out PnpVetoType vetoType, StringBuilder vetoName, int nameLength, uint flags);
}
