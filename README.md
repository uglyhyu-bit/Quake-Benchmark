# Quake Launcher

Windows launcher and diagnostics toolkit focused on measurable performance and smoother gameplay.

## Benchmark v0.3

- CPU total and per-logical-processor utilisation using Windows performance counters.
- System RAM usage using GlobalMemoryStatusEx.
- NVIDIA GPU utilisation, dedicated VRAM usage/total, GPU temperature and graphics clock through optional NVML dynamic loading.
- Windows GPU Engine and GPU Adapter Memory counters as a fallback when NVML is unavailable.
- Live WPF dashboard refreshing every second.
- Optional benchmark session recording at one sample per second.
- CSV export with timestamp, CPU/per-core load, GPU load, VRAM, GPU temperature/clock and system RAM.

## Limitations

- NVML is provided by the NVIDIA driver. If nvml.dll or an export is unavailable, the application falls back to Windows counters.
- Windows GPU performance counters vary by driver and Windows build. Missing readings are shown as unavailable, not fabricated.
- PresentMon FPS/frame-time capture (including 1% lows), DXGI budget reporting, multi-adapter selection and VODKA launch integration are not implemented yet.
- This is a monitoring tool, not a magical FPS booster. It does not modify game files, drivers, power plans or process priorities.

## Build

Open `QuakeLauncher.sln` in Visual Studio 2022 with the .NET 10 SDK and .NET desktop development workload, or run:

```powershell
dotnet build QuakeLauncher.sln -c Release
```

GitHub Actions publishes a self-contained Windows x64 artifact on pushes to `main`.
