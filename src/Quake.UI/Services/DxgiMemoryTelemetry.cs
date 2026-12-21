using System.Runtime.InteropServices;

namespace Quake.UI.Services;

public sealed record DxgiMemorySnapshot(
    double BudgetGb,
    double CurrentUsageGb,
    double AvailableForReservationGb,
    double CurrentReservationGb,
    string AdapterName);

public sealed class DxgiMemoryTelemetry : IDisposable
{
    private const uint NvidiaVendorId = 0x10DE;
    private const uint LocalSegmentGroup = 0;
    private const uint NonLocalSegmentGroup = 1;
    private IntPtr _factory;
    private IntPtr _adapter3;
    private string _adapterName = "DXGI adapter unavailable";
    private bool _disposed;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct AdapterDesc1
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Description;
        public uint VendorId;
        public uint DeviceId;
        public uint SubSysId;
        public uint Revision;
        public nuint DedicatedVideoMemory;
        public nuint DedicatedSystemMemory;
        public nuint SharedSystemMemory;
        public long AdapterLuid;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct QueryVideoMemoryInfo
    {
        public ulong Budget;
        public ulong CurrentUsage;
        public ulong AvailableForReservation;
        public ulong CurrentReservation;
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int EnumAdapters1Delegate(IntPtr self, uint index, out IntPtr adapter);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetDesc1Delegate(IntPtr self, out AdapterDesc1 desc);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int QueryVideoMemoryInfoDelegate(IntPtr self, uint nodeIndex, uint group, out QueryVideoMemoryInfo info);

    [DllImport("dxgi.dll", ExactSpelling = true)]
    private static extern int CreateDXGIFactory1(ref Guid riid, out IntPtr factory);

    public DxgiMemoryTelemetry()
    {
        try { Initialize(); }
        catch { ReleaseObjects(); }
    }

    private void Initialize()
    {
        var iid = new Guid("770AAE78-F26F-4DBA-A829-253C83D1B387"); // IDXGIFactory1
        Marshal.ThrowExceptionForHR(CreateDXGIFactory1(ref iid, out _factory));

        var factoryVtable = Marshal.ReadIntPtr(_factory);
        var enumPtr = Marshal.ReadIntPtr(factoryVtable, 12 * IntPtr.Size);
        var enumerate = Marshal.GetDelegateForFunctionPointer<EnumAdapters1Delegate>(enumPtr);

        for (uint index = 0; index < 32; index++)
        {
            IntPtr adapter = IntPtr.Zero;
            var hr = enumerate(_factory, index, out adapter);
            if (hr < 0 || adapter == IntPtr.Zero) break;
            try
            {
                var adapterVtable = Marshal.ReadIntPtr(adapter);
                var getDescPtr = Marshal.ReadIntPtr(adapterVtable, 9 * IntPtr.Size);
                var getDesc = Marshal.GetDelegateForFunctionPointer<GetDesc1Delegate>(getDescPtr);
                if (getDesc(adapter, out var desc) < 0 || desc.VendorId != NvidiaVendorId) continue;

                var iid3 = new Guid("645967A4-1392-4310-A798-8053CE3E93FD"); // IDXGIAdapter3
                if (Marshal.QueryInterface(adapter, ref iid3, out _adapter3) < 0) continue;
                _adapterName = desc.Description?.TrimEnd('\0') ?? "NVIDIA adapter";
                return;
            }
            finally
            {
                Marshal.Release(adapter);
            }
        }
    }

    public bool TryRead(out DxgiMemorySnapshot local, out DxgiMemorySnapshot nonLocal)
    {
        local = new DxgiMemorySnapshot(-1, -1, -1, -1, _adapterName);
        nonLocal = new DxgiMemorySnapshot(-1, -1, -1, -1, _adapterName);
        if (_adapter3 == IntPtr.Zero) return false;

        try
        {
            var vtable = Marshal.ReadIntPtr(_adapter3);
            var methodPtr = Marshal.ReadIntPtr(vtable, 13 * IntPtr.Size);
            var query = Marshal.GetDelegateForFunctionPointer<QueryVideoMemoryInfoDelegate>(methodPtr);
            if (query(_adapter3, 0, LocalSegmentGroup, out var l) < 0) return false;
            local = Convert(l);
            if (query(_adapter3, 0, NonLocalSegmentGroup, out var n) >= 0)
                nonLocal = Convert(n);
            return true;
        }
        catch { return false; }
    }

    private DxgiMemorySnapshot Convert(QueryVideoMemoryInfo info)
    {
        const double gb = 1073741824d;
        return new DxgiMemorySnapshot(
            info.Budget / gb,
            info.CurrentUsage / gb,
            info.AvailableForReservation / gb,
            info.CurrentReservation / gb,
            _adapterName);
    }

    private void ReleaseObjects()
    {
        if (_adapter3 != IntPtr.Zero) { Marshal.Release(_adapter3); _adapter3 = IntPtr.Zero; }
        if (_factory != IntPtr.Zero) { Marshal.Release(_factory); _factory = IntPtr.Zero; }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        ReleaseObjects();
    }
}
