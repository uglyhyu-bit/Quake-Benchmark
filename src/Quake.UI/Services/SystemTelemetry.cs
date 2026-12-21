using System.Diagnostics;

namespace Quake.UI.Services;

public sealed record TelemetrySnapshot(
    double CpuPercent,
    double[] CorePercent,
    double RamUsedGb,
    double RamTotalGb,
    double GpuPercent,
    double VramUsedGb,
    double VramTotalGb,
    double GpuTemperatureC,
    double GpuClockMHz,
    string GpuStatus,
    double DxgiLocalBudgetGb,
    double DxgiLocalUsageGb,
    double DxgiLocalAvailableForReservationGb,
    double DxgiNonLocalBudgetGb,
    double DxgiNonLocalUsageGb,
    string DxgiAdapterName,
    DateTime SampledAt);

public sealed class SystemTelemetry : IDisposable
{
    private readonly PerformanceCounter? _cpu;
    private readonly PerformanceCounter[] _cores;
    private readonly List<PerformanceCounter> _gpu3d = [];
    private readonly List<PerformanceCounter> _gpuMemory = [];
    private readonly NvmlTelemetry _nvml = new();
    private readonly DxgiMemoryTelemetry _dxgi = new();
    private bool _disposed;

    public SystemTelemetry()
    {
        try
        {
            _cpu = new PerformanceCounter("Processor", "% Processor Time", "_Total", true);
            _ = _cpu.NextValue();
            _cores = Enumerable.Range(0, Environment.ProcessorCount).Select(i =>
            {
                var counter = new PerformanceCounter("Processor", "% Processor Time", i.ToString(), true);
                _ = counter.NextValue();
                return counter;
            }).ToArray();
        }
        catch
        {
            _cores = [];
        }

        TryCreateGpuCounters();
    }

    public TelemetrySnapshot Read()
    {
        var memory = NativeMemory.GetStatus();
        var cpu = SafeRead(_cpu);
        var cores = _cores.Select(SafeRead).ToArray();

        double gpu, vramUsed, vramTotal, temperature, clock;
        string status;
        if (_nvml.TryRead(out gpu, out vramUsed, out vramTotal, out temperature, out clock))
        {
            status = "NVIDIA NVML";
        }
        else
        {
            gpu = ReadGpuLoad();
            (vramUsed, vramTotal, status) = ReadGpuMemory();
            temperature = clock = -1;
        }

        _dxgi.TryRead(out var localMemory, out var nonLocalMemory);

        return new TelemetrySnapshot(
            cpu < 0 ? -1 : Math.Clamp(cpu, 0, 100),
            cores.Select(x => x < 0 ? -1 : Math.Clamp(x, 0, 100)).ToArray(),
            (memory.TotalPhysical - memory.AvailablePhysical) / 1073741824d,
            memory.TotalPhysical / 1073741824d,
            gpu, vramUsed, vramTotal, temperature, clock, status,
            localMemory.BudgetGb, localMemory.CurrentUsageGb, localMemory.AvailableForReservationGb,
            nonLocalMemory.BudgetGb, nonLocalMemory.CurrentUsageGb,
            localMemory.AdapterName, DateTime.Now);
    }

    private void TryCreateGpuCounters()
    {
        try
        {
            var category = new PerformanceCounterCategory("GPU Engine");
            foreach (var instance in category.GetInstanceNames())
            {
                if (!instance.Contains("engtype_3D", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    var counter = new PerformanceCounter("GPU Engine", "Utilization Percentage", instance, true);
                    _ = counter.NextValue();
                    _gpu3d.Add(counter);
                }
                catch { }
            }
        }
        catch { }

        try
        {
            var category = new PerformanceCounterCategory("GPU Adapter Memory");
            foreach (var instance in category.GetInstanceNames())
            {
                try
                {
                    var counter = new PerformanceCounter("GPU Adapter Memory", "Dedicated Usage", instance, true);
                    _ = counter.NextValue();
                    _gpuMemory.Add(counter);
                }
                catch { }
            }
        }
        catch { }
    }

    private double ReadGpuLoad()
    {
        if (_gpu3d.Count == 0) return -1;
        try { return Math.Clamp(_gpu3d.Sum(SafeRead), 0, 100); }
        catch { return -1; }
    }

    private (double Used, double Total, string Status) ReadGpuMemory()
    {
        if (_gpuMemory.Count == 0)
            return (-1, -1, "NVIDIA NVML and Windows GPU memory counters unavailable");

        try
        {
            var bytes = _gpuMemory.Select(SafeRead).DefaultIfEmpty(-1).Max();
            return bytes < 0
                ? (-1, -1, "GPU memory counters unavailable")
                : (bytes / 1073741824d, -1, "Windows dedicated-memory counter; total unknown");
        }
        catch { return (-1, -1, "GPU memory counters unavailable"); }
    }

    private static double SafeRead(PerformanceCounter? counter)
    {
        try { return counter?.NextValue() ?? -1; }
        catch { return -1; }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _cpu?.Dispose();
        foreach (var counter in _cores) counter.Dispose();
        foreach (var counter in _gpu3d) counter.Dispose();
        foreach (var counter in _gpuMemory) counter.Dispose();
        _nvml.Dispose();
        _dxgi.Dispose();
    }
}

internal static class NativeMemory
{
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    internal struct MemoryStatus
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus buffer);

    internal static MemoryStatus GetStatus()
    {
        var status = new MemoryStatus { Length = (uint)System.Runtime.InteropServices.Marshal.SizeOf<MemoryStatus>() };
        if (!GlobalMemoryStatusEx(ref status))
            throw new System.ComponentModel.Win32Exception(System.Runtime.InteropServices.Marshal.GetLastWin32Error());
        return status;
    }
}
