using System.Diagnostics;
using System.Diagnostics.PerformanceCounter;

namespace Quake.UI.Services;

public sealed record TelemetrySnapshot(
    double CpuPercent,
    double[] CorePercent,
    double RamUsedGb,
    double RamTotalGb,
    double GpuPercent,
    double VramUsedGb,
    double VramTotalGb,
    string GpuStatus,
    DateTime SampledAt);

public sealed class SystemTelemetry : IDisposable
{
    private readonly PerformanceCounter? _cpu;
    private readonly PerformanceCounter[] _cores;
    private readonly List<PerformanceCounter> _gpu3d = [];
    private readonly List<PerformanceCounter> _gpuMemory = [];
    private bool _disposed;

    public SystemTelemetry()
    {
        try
        {
            _cpu = new PerformanceCounter("Processor", "% Processor Time", "_Total", true);
            _ = _cpu.NextValue();
            var count = Environment.ProcessorCount;
            _cores = Enumerable.Range(0, count).Select(i =>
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
        var gpu = ReadGpuLoad();
        var (vramUsed, vramTotal, status) = ReadGpuMemory();

        return new TelemetrySnapshot(
            Math.Clamp(cpu, 0, 100),
            cores.Select(x => Math.Clamp(x, 0, 100)).ToArray(),
            (memory.TotalPhysical - memory.AvailablePhysical) / 1073741824d,
            memory.TotalPhysical / 1073741824d,
            gpu,
            vramUsed,
            vramTotal,
            status,
            DateTime.Now);
    }

    private void TryCreateGpuCounters()
    {
        try
        {
            var category = new PerformanceCounterCategory("GPU Engine");
            foreach (var instance in category.GetInstanceNames())
            {
                if (!instance.Contains("engtype_3D", StringComparison.OrdinalIgnoreCase))
                    continue;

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
        try
        {
            // GPU Engine counters are per-engine. Sum 3D engine instances, capped at 100%.
            var total = _gpu3d.Sum(SafeRead);
            return Math.Clamp(total, 0, 100);
        }
        catch { return -1; }
    }

    private (double Used, double Total, string Status) ReadGpuMemory()
    {
        if (_gpuMemory.Count == 0)
            return (-1, -1, "GPU memory counters unavailable on this system");

        try
        {
            // Dedicated Usage instances are per adapter/process. Use the largest adapter instance
            // rather than summing process instances, which would double-count shared usage.
            var bytes = _gpuMemory.Select(SafeRead).DefaultIfEmpty(-1).Max();
            return bytes < 0
                ? (-1, -1, "GPU memory counters unavailable")
                : (bytes / 1073741824d, -1, "Dedicated usage reported by Windows");
        }
        catch
        {
            return (-1, -1, "GPU memory counters unavailable");
        }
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
