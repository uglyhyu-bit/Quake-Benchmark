# Quake Launcher

A Windows launcher and diagnostics toolkit focused on measurable performance improvements and smoother gameplay.

## Current milestone: Quake Benchmark v0.1

Implemented in this milestone:
- CPU total utilisation and per-logical-processor readings through Windows performance counters
- System RAM usage through GlobalMemoryStatusEx
- GPU 3D-engine activity and dedicated-memory readings when Windows exposes the relevant performance counters
- Live WPF dashboard refreshing once per second

Known limitations:
- GPU engine counters can be absent or differ by driver; the dashboard shows a dash when unavailable.
- Dedicated GPU memory counter instances are driver-dependent and the current preview reports the largest exposed instance, not a guaranteed per-process figure.
- GPU temperature, clock speeds, exact DXGI budget, frame-time capture and 1% lows are not implemented yet.
- This is a telemetry preview, not an FPS optimiser. It does not modify game files, drivers, power plans or process priorities.

## Technology
- C# / .NET 10
- WPF (Windows x64)
- GitHub Actions

## Build
Open `QuakeLauncher.sln` in Visual Studio 2022 with the .NET 10 SDK and the .NET desktop development workload, or run:

```powershell
dotnet build QuakeLauncher.sln -c Release
```

## Next
Add NVIDIA NVML/DXGI adapter telemetry, then PresentMon-based FPS and frame-time capture, followed by verified VODKA launch integration.
