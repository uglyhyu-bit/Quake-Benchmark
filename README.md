# Quake Launcher

Windows launcher and diagnostics toolkit focused on measurable performance and smoother gameplay.

## Benchmark v0.5

- CPU total and per-logical-processor utilisation using Windows performance counters.
- System RAM usage using GlobalMemoryStatusEx.
- NVIDIA GPU utilisation, dedicated VRAM usage/total, GPU temperature and graphics clock through optional NVML dynamic loading.
- Windows GPU Engine and GPU Adapter Memory counters as a fallback when NVML is unavailable.
- Live WPF dashboard refreshing every second.
- Optional benchmark session recording at one sample per second.
- CSV export with timestamp, CPU/per-core load, GPU load, VRAM, GPU temperature/clock and system RAM.
- PresentMon 2.6.1 frame capture for a selected game executable.
- Per-capture summary: average FPS, 1% Low FPS, average frame time and 99th-percentile frame time.
- DXGI local and non-local segment memory budget, current usage and available-for-reservation readings for the NVIDIA adapter.
- DXGI memory budget and usage included in the live dashboard and benchmark CSV.
- The Windows build bundles the official PresentMon command-line executable.

## Limitations

- NVML is provided by the NVIDIA driver. If nvml.dll or an export is unavailable, the application falls back to Windows counters.
- Windows GPU performance counters vary by driver and Windows build. Missing readings are shown as unavailable, not fabricated.
- PresentMon capture requires selecting the game executable. Frame metrics are based on PresentMon's per-frame CSV; they are not inferred from GPU load.
- DXGI reports the budget provided by Windows for the selected NVIDIA adapter; it is not the card's physical VRAM capacity. Multi-adapter selection and VODKA launch integration are not implemented yet.
- This is a monitoring tool, not a magical FPS booster. It does not modify game files, drivers, power plans or process priorities.

## PresentMon capture

The app starts PresentMon for the selected game process and saves its raw frame CSV. The summary uses MsBetweenPresents when available (falling back to MsBetweenDisplayChange). Average FPS is calculated as 1000 divided by mean frame time; 1% Low is the average FPS of the slowest 1% of captured frame intervals. The bundled PresentMon executable is from the official GameTechDev/PresentMon v2.6.1 release, licensed under MIT.

## Build

Open `QuakeLauncher.sln` in Visual Studio 2022 with the .NET 10 SDK and .NET desktop development workload, or run:

```powershell
dotnet build QuakeLauncher.sln -c Release
```

GitHub Actions publishes a self-contained Windows x64 artifact on pushes to `main`.
