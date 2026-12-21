using System.Runtime.InteropServices;

namespace Quake.UI.Services;

/// <summary>
/// Optional NVIDIA telemetry via the driver's NVML DLL. All exports are resolved dynamically,
/// so the app still starts on PCs without an NVIDIA driver or NVML runtime.
/// </summary>
internal sealed class NvmlTelemetry : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Utilization
    {
        public uint Gpu;
        public uint Memory;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MemoryInfo
    {
        public ulong Total;
        public ulong Free;
        public ulong Used;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int InitDelegate();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int ShutdownDelegate();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int GetDeviceDelegate(uint index, out IntPtr device);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int GetUtilizationDelegate(IntPtr device, out Utilization utilization);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int GetTemperatureDelegate(IntPtr device, uint sensor, out uint temperature);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int GetClockDelegate(IntPtr device, uint clockType, out uint clockMHz);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int GetMemoryDelegate(IntPtr device, out MemoryInfo memory);

    private IntPtr _library;
    private IntPtr _device;
    private ShutdownDelegate? _shutdown;
    private GetUtilizationDelegate? _getUtilization;
    private GetTemperatureDelegate? _getTemperature;
    private GetClockDelegate? _getClock;
    private GetMemoryDelegate? _getMemory;
    private bool _initialized;

    public bool IsAvailable => _initialized && _device != IntPtr.Zero;

    public NvmlTelemetry()
    {
        try
        {
            if (!NativeLibrary.TryLoad("nvml.dll", out _library))
                return;

            var init = Load<InitDelegate>("nvmlInit_v2");
            _shutdown = Load<ShutdownDelegate>("nvmlShutdown");
            var getDevice = Load<GetDeviceDelegate>("nvmlDeviceGetHandleByIndex_v2");
            _getUtilization = Load<GetUtilizationDelegate>("nvmlDeviceGetUtilizationRates");
            _getTemperature = Load<GetTemperatureDelegate>("nvmlDeviceGetTemperature");
            _getClock = Load<GetClockDelegate>("nvmlDeviceGetClockInfo");
            _getMemory = Load<GetMemoryDelegate>("nvmlDeviceGetMemoryInfo");

            if (init() != 0)
                return;

            _initialized = true;
            if (getDevice(0, out _device) != 0)
                _device = IntPtr.Zero;
        }
        catch
        {
            // NVML is optional. Missing exports or unsupported drivers must not prevent startup.
            _device = IntPtr.Zero;
        }
    }

    private T Load<T>(string export) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(_library, export));

    public bool TryRead(out double gpuPercent, out double usedGb, out double totalGb,
        out double temperatureC, out double graphicsClockMHz)
    {
        gpuPercent = usedGb = totalGb = temperatureC = graphicsClockMHz = -1;
        if (!IsAvailable) return false;

        var success = false;
        try
        {
            if (_getUtilization is not null && _getUtilization(_device, out var utilization) == 0)
            {
                gpuPercent = Math.Clamp(utilization.Gpu, 0, 100);
                success = true;
            }

            if (_getMemory is not null && _getMemory(_device, out var memory) == 0)
            {
                usedGb = memory.Used / 1073741824d;
                totalGb = memory.Total / 1073741824d;
                success = true;
            }

            if (_getTemperature is not null && _getTemperature(_device, 0, out var temperature) == 0)
                temperatureC = temperature;

            // NVML_CLOCK_GRAPHICS = 0
            if (_getClock is not null && _getClock(_device, 0, out var clock) == 0)
                graphicsClockMHz = clock;
        }
        catch
        {
            return false;
        }

        return success;
    }

    public void Dispose()
    {
        if (_initialized)
        {
            try { _shutdown?.Invoke(); } catch { }
        }
        if (_library != IntPtr.Zero)
        {
            NativeLibrary.Free(_library);
            _library = IntPtr.Zero;
        }
        _initialized = false;
    }
}
