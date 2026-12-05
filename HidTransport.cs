using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

/// <summary>
/// Minimal Windows HID transport for the Aerox 3 Wireless configuration collection.
/// The public report methods accept payload bytes without the HID report-ID byte.
/// Protocol framing follows alloyctl's Aerox 3 Wireless HID notes and Rivalcfg's
/// supported product IDs (1038:1838 / 1038:1878).
/// </summary>
internal interface IAeroxTransport : IDisposable
{
    void WriteOutputReport(byte[] payload);
    bool TryReadInputReport(out byte[] payload, int timeoutMs);
}

public sealed class HidTransport : IDisposable, IAeroxTransport
{
    public const int VendorId = 0x1038;
    public const int WirelessProductId = 0x1838;
    public const int WirelessDragonLoreProductId = 0x1878;
    public const ushort ConfigurationUsagePage = 0xFFC0;
    public const int OutputPayloadLength = 64;

    internal static bool IsSupportedCollection(ushort vendorId, ushort productId, ushort usagePage, ushort usage, ushort inputLength, ushort outputLength)
    {
        return vendorId == VendorId && (productId == WirelessProductId || productId == WirelessDragonLoreProductId)
            && usagePage == ConfigurationUsagePage && usage == 0x0001
            && inputLength == 65 && outputLength == 65;
    }

    private IntPtr _handle;
    private readonly object _sync = new object();
    private readonly HidDeviceInfo _deviceInfo;
    private readonly int _inputReportLength;
    private readonly int _outputReportLength;
    private readonly int _featureReportLength;

    public HidDeviceInfo DeviceInfo { get { return _deviceInfo; } }

    private HidTransport(IntPtr handle, HidDeviceInfo info, HidpCaps caps)
    {
        _handle = handle;
        _deviceInfo = info;
        _inputReportLength = caps.InputReportByteLength;
        _outputReportLength = caps.OutputReportByteLength;
        _featureReportLength = caps.FeatureReportByteLength;
    }

    public static IList<HidDeviceInfo> FindDevices()
    {
        Guid hidGuid;
        HidD_GetHidGuid(out hidGuid);
        IntPtr list = SetupDiGetClassDevs(ref hidGuid, null, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
        if (list == INVALID_HANDLE_VALUE) throw new Win32Exception(Marshal.GetLastWin32Error());
        List<HidDeviceInfo> found = new List<HidDeviceInfo>();
        try
        {
            for (uint index = 0; ; index++)
            {
                SpDeviceInterfaceData iface = new SpDeviceInterfaceData();
                iface.cbSize = Marshal.SizeOf(typeof(SpDeviceInterfaceData));
                if (!SetupDiEnumDeviceInterfaces(list, IntPtr.Zero, ref hidGuid, index, ref iface))
                {
                    int error = Marshal.GetLastWin32Error();
                    if (error == ERROR_NO_MORE_ITEMS) break;
                    throw new Win32Exception(error);
                }
                uint required;
                SetupDiGetDeviceInterfaceDetail(list, ref iface, IntPtr.Zero, 0, out required, IntPtr.Zero);
                int detailError = Marshal.GetLastWin32Error();
                if (required == 0 || detailError != ERROR_INSUFFICIENT_BUFFER) continue;
                IntPtr detail = Marshal.AllocHGlobal((int)required);
                try
                {
                    // SP_DEVICE_INTERFACE_DETAIL_DATA_W.cbSize is 8 on 64-bit and 6 on 32-bit.
                    Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                    if (!SetupDiGetDeviceInterfaceDetail(list, ref iface, detail, required, out required, IntPtr.Zero)) continue;
                    string path = Marshal.PtrToStringUni(IntPtr.Add(detail, 4));
                    IntPtr h = CreateFile(path, 0, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
                    if (h == INVALID_HANDLE_VALUE) continue;
                    try
                    {
                        HidAttributes attrs = new HidAttributes();
                        attrs.Size = Marshal.SizeOf(typeof(HidAttributes));
                        if (!HidD_GetAttributes(h, ref attrs) || attrs.VendorId != VendorId ||
                            (attrs.ProductId != WirelessProductId && attrs.ProductId != WirelessDragonLoreProductId)) continue;
                        IntPtr preparsed;
                        if (!HidD_GetPreparsedData(h, out preparsed)) continue;
                        try
                        {
                            HidpCaps caps;
                            if (HidP_GetCaps(preparsed, out caps) != HIDP_STATUS_SUCCESS ||
                                !IsSupportedCollection(attrs.VendorId, attrs.ProductId, caps.UsagePage, caps.Usage, caps.InputReportByteLength, caps.OutputReportByteLength)) continue;
                            found.Add(new HidDeviceInfo(path, attrs.VendorId, attrs.ProductId, caps.UsagePage,
                                caps.Usage, caps.InputReportByteLength, caps.OutputReportByteLength, caps.FeatureReportByteLength));
                        }
                        finally { HidD_FreePreparsedData(preparsed); }
                    }
                    finally { CloseHandle(h); }
                }
                finally { Marshal.FreeHGlobal(detail); }
            }
        }
        finally { SetupDiDestroyDeviceInfoList(list); }
        return found;
    }

    public static HidTransport OpenFirst()
    {
        IList<HidDeviceInfo> devices = FindDevices();
        if (devices.Count == 0) throw new IOException("No supported Aerox 3 Wireless 2.4 GHz configuration HID collection was found.");
        return Open(devices[0]);
    }

    public static HidTransport Open(HidDeviceInfo device)
    {
        if (device == null) throw new ArgumentNullException("device");
        IntPtr handle = CreateFile(device.Path, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE,
            IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_OVERLAPPED, IntPtr.Zero);
        if (handle == INVALID_HANDLE_VALUE) throw new Win32Exception(Marshal.GetLastWin32Error());
        try
        {
            HidAttributes attrs = new HidAttributes();
            attrs.Size = Marshal.SizeOf(typeof(HidAttributes));
            if (!HidD_GetAttributes(handle, ref attrs)) throw new Win32Exception(Marshal.GetLastWin32Error());
            IntPtr pp;
            if (!HidD_GetPreparsedData(handle, out pp)) throw new Win32Exception(Marshal.GetLastWin32Error());
            HidpCaps caps;
            try
            {
                if (HidP_GetCaps(pp, out caps) != HIDP_STATUS_SUCCESS) throw new IOException("Could not read HID report capabilities.");
            }
            finally { HidD_FreePreparsedData(pp); }
            if (attrs.VendorId != device.VendorId || attrs.ProductId != device.ProductId ||
                !IsSupportedCollection(attrs.VendorId, attrs.ProductId, caps.UsagePage, caps.Usage, caps.InputReportByteLength, caps.OutputReportByteLength))
                throw new IOException("The HID collection no longer matches a supported Aerox 3 Wireless receiver.");
            return new HidTransport(handle, device, caps);
        }
        catch { CloseHandle(handle); throw; }
    }

    /// <summary>Writes one 64-byte Aerox protocol payload using HID SET_REPORT(Output).</summary>
    public void WriteOutputReport(byte[] payload)
    {
        ValidatePayload(payload, OutputPayloadLength, "payload");
        lock (_sync)
        {
            ThrowIfDisposed();
            if (_outputReportLength != OutputPayloadLength + 1)
                throw new IOException("Unexpected HID output report size: " + _outputReportLength + ".");
            byte[] report = WithReportId(payload);
            if (!HidD_SetOutputReport(_handle, report, (uint)report.Length))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    /// <summary>Writes a feature report payload, excluding the leading report-ID byte.</summary>
    public void WriteFeatureReport(byte[] payload)
    {
        if (payload == null) throw new ArgumentNullException("payload");
        if (payload.Length != _featureReportLength - 1) throw new ArgumentException("Feature payload must be " + (_featureReportLength - 1) + " bytes.", "payload");
        lock (_sync)
        {
            ThrowIfDisposed();
            byte[] report = WithReportId(payload);
            if (!HidD_SetFeature(_handle, report, (uint)report.Length)) throw new Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    /// <summary>Reads one feature report; returns its payload without the report-ID byte.</summary>
    public byte[] GetFeatureReport()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            if (_featureReportLength < 2) throw new IOException("The collection has no feature report.");
            byte[] report = new byte[_featureReportLength];
            if (!HidD_GetFeature(_handle, report, (uint)report.Length)) throw new Win32Exception(Marshal.GetLastWin32Error());
            return WithoutReportId(report);
        }
    }

    /// <summary>Reads an input report with a bounded wait; false means the timeout elapsed.</summary>
    public bool TryReadInputReport(out byte[] payload, int timeoutMs)
    {
        payload = null;
        if (timeoutMs < 0) throw new ArgumentOutOfRangeException("timeoutMs");
        lock (_sync)
        {
            ThrowIfDisposed();
            IntPtr evt = CreateEvent(IntPtr.Zero, true, false, null);
            if (evt == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
            IntPtr ovMem = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(NativeOverlapped)));
            IntPtr buffer = Marshal.AllocHGlobal(_inputReportLength);
            try
            {
                NativeOverlapped ov = new NativeOverlapped();
                ov.EventHandle = evt;
                Marshal.StructureToPtr(ov, ovMem, false);
                uint bytesRead;
                bool ok = ReadFile(_handle, buffer, (uint)_inputReportLength, out bytesRead, ovMem);
                if (!ok)
                {
                    int error = Marshal.GetLastWin32Error();
                    if (error != ERROR_IO_PENDING) throw new Win32Exception(error);
                    uint wait = WaitForSingleObject(evt, (uint)timeoutMs);
                    if (wait == WAIT_TIMEOUT)
                    {
                        CancelIoEx(_handle, ovMem);
                        WaitForSingleObject(evt, INFINITE);
                        return false;
                    }
                    if (wait != WAIT_OBJECT_0)
                    {
                        int waitError = Marshal.GetLastWin32Error();
                        CancelIoEx(_handle, ovMem);
                        WaitForSingleObject(evt, INFINITE);
                        throw new Win32Exception(waitError);
                    }
                    if (!GetOverlappedResult(_handle, ovMem, out bytesRead, false)) throw new Win32Exception(Marshal.GetLastWin32Error());
                }
                if (bytesRead == 0) return false;
                byte[] report = new byte[bytesRead];
                Marshal.Copy(buffer, report, 0, (int)bytesRead);
                payload = WithoutReportId(report);
                return true;
            }
            finally { Marshal.FreeHGlobal(buffer); Marshal.FreeHGlobal(ovMem); CloseHandle(evt); }
        }
    }

    private static byte[] WithReportId(byte[] payload)
    {
        byte[] report = new byte[payload.Length + 1];
        Buffer.BlockCopy(payload, 0, report, 1, payload.Length); // all supported collections use report ID 0
        return report;
    }

    private static byte[] WithoutReportId(byte[] report)
    {
        if (report == null || report.Length == 0) return new byte[0];
        if (report[0] != 0) throw new IOException("Unexpected nonzero HID report ID " + report[0] + ".");
        byte[] payload = new byte[report.Length - 1];
        Buffer.BlockCopy(report, 1, payload, 0, payload.Length);
        return payload;
    }

    private static void ValidatePayload(byte[] payload, int length, string name)
    {
        if (payload == null) throw new ArgumentNullException(name);
        if (payload.Length != length) throw new ArgumentException("Payload must be exactly " + length + " bytes.", name);
    }

    private void ThrowIfDisposed() { if (_handle == IntPtr.Zero || _handle == INVALID_HANDLE_VALUE) throw new ObjectDisposedException("HidTransport"); }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_handle != IntPtr.Zero && _handle != INVALID_HANDLE_VALUE)
            {
                CloseHandle(_handle);
                _handle = IntPtr.Zero;
            }
        }
        GC.SuppressFinalize(this);
    }

    ~HidTransport() { Dispose(); }

    public sealed class HidDeviceInfo
    {
        public readonly string Path;
        public readonly ushort VendorId, ProductId, UsagePage, Usage;
        public readonly ushort InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
        internal HidDeviceInfo(string path, ushort vid, ushort pid, ushort page, ushort usage, ushort input, ushort output, ushort feature)
        { Path = path; VendorId = vid; ProductId = pid; UsagePage = page; Usage = usage; InputReportByteLength = input; OutputReportByteLength = output; FeatureReportByteLength = feature; }
    }

    private const uint DIGCF_PRESENT = 0x2, DIGCF_DEVICEINTERFACE = 0x10;
    private const uint GENERIC_READ = 0x80000000, GENERIC_WRITE = 0x40000000;
    private const uint FILE_SHARE_READ = 1, FILE_SHARE_WRITE = 2, OPEN_EXISTING = 3, FILE_FLAG_OVERLAPPED = 0x40000000;
    private const int ERROR_NO_MORE_ITEMS = 259, ERROR_INSUFFICIENT_BUFFER = 122, ERROR_IO_PENDING = 997;
    private const uint WAIT_OBJECT_0 = 0, WAIT_TIMEOUT = 258, INFINITE = 0xFFFFFFFF;
    private static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);
    private const int HIDP_STATUS_SUCCESS = 0x00110000;

    [StructLayout(LayoutKind.Sequential)] private struct SpDeviceInterfaceData { public int cbSize; public Guid InterfaceClassGuid; public int Flags; public IntPtr Reserved; }
    [StructLayout(LayoutKind.Sequential)] private struct HidAttributes { public int Size; public ushort VendorId, ProductId, VersionNumber; }
    [StructLayout(LayoutKind.Sequential)] private struct HidpCaps
    {
        public ushort Usage, UsagePage; public ushort InputReportByteLength, OutputReportByteLength, FeatureReportByteLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
        public ushort NumberLinkCollectionNodes, NumberInputButtonCaps, NumberInputValueCaps, NumberInputDataIndices;
        public ushort NumberOutputButtonCaps, NumberOutputValueCaps, NumberOutputDataIndices;
        public ushort NumberFeatureButtonCaps, NumberFeatureValueCaps, NumberFeatureDataIndices;
    }
    [StructLayout(LayoutKind.Sequential)] private struct NativeOverlapped
    {
        public IntPtr Internal, InternalHigh; public uint Offset, OffsetHigh; public IntPtr EventHandle;
    }

    [DllImport("setupapi.dll", SetLastError = true)] private static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, string enumerator, IntPtr hwndParent, uint flags);
    [DllImport("setupapi.dll", SetLastError = true)] private static extern bool SetupDiEnumDeviceInterfaces(IntPtr deviceInfoSet, IntPtr deviceInfoData, ref Guid interfaceClassGuid, uint memberIndex, ref SpDeviceInterfaceData deviceInterfaceData);
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr deviceInfoSet, ref SpDeviceInterfaceData deviceInterfaceData, IntPtr detailData, uint detailDataSize, out uint requiredSize, IntPtr deviceInfoData);
    [DllImport("setupapi.dll")] private static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);
    [DllImport("hid.dll")] private static extern void HidD_GetHidGuid(out Guid hidGuid);
    [DllImport("hid.dll", SetLastError = true)] private static extern bool HidD_GetAttributes(IntPtr handle, ref HidAttributes attributes);
    [DllImport("hid.dll", SetLastError = true)] private static extern bool HidD_GetPreparsedData(IntPtr handle, out IntPtr preparsedData);
    [DllImport("hid.dll", SetLastError = true)] private static extern bool HidD_FreePreparsedData(IntPtr preparsedData);
    [DllImport("hid.dll", SetLastError = true)] private static extern bool HidD_SetOutputReport(IntPtr handle, byte[] report, uint length);
    [DllImport("hid.dll", SetLastError = true)] private static extern bool HidD_SetFeature(IntPtr handle, byte[] report, uint length);
    [DllImport("hid.dll", SetLastError = true)] private static extern bool HidD_GetFeature(IntPtr handle, byte[] report, uint length);
    [DllImport("hid.dll", SetLastError = true)] private static extern int HidP_GetCaps(IntPtr preparsedData, out HidpCaps capabilities);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr CreateFile(string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr CreateEvent(IntPtr eventAttributes, bool manualReset, bool initialState, string name);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool ReadFile(IntPtr file, IntPtr buffer, uint bytesToRead, out uint bytesRead, IntPtr overlapped);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetOverlappedResult(IntPtr file, IntPtr overlapped, out uint bytesTransferred, bool wait);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CancelIoEx(IntPtr handle, IntPtr overlapped);
}
