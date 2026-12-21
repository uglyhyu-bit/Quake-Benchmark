# Quake Benchmark

Windows x64 in-game performance analysis and diagnostics tool for measuring frame pacing and identifying system bottlenecks.

## Quake Benchmark 2.0 — development baseline

The project is being advanced toward the 2.0 feature set. The current repository includes:

- CPU total and per-logical-processor utilisation using Windows performance counters.
- System RAM usage using GlobalMemoryStatusEx.
- NVIDIA GPU utilisation, dedicated VRAM usage/total, GPU temperature and graphics clock through optional NVML dynamic loading.
- Windows GPU Engine and GPU Adapter Memory counters as a fallback when NVML is unavailable.
- Live WPF dashboard refreshing every second.
- Optional benchmark session recording at one sample per second and CSV export.
- PresentMon 2.6.1 frame capture for a selected game executable.
- Frame summary: average FPS, 1% Low, 0.1% Low, average and median frame time, P99 and worst frame time.
- Frame-time spike detection using a documented heuristic.
- DXGI local and non-local segment memory budget, current usage and available-for-reservation readings for the NVIDIA adapter.
- CPU/GPU/VRAM/RAM diagnostic heuristics with explicit uncertainty.
- Safe process discovery for process names containing VODKA, LARP or GTA, including executable path when Windows permits access.

## VODKA integration status

Process discovery is implemented, but it is not yet a full VODKA launcher integration. Quake does not assume undocumented command-line switches, does not inject into VODKA, and does not modify game files. A supported launch/configuration interface must be verified before adding launch control. The process scanner is a name-hint scan, so it may not identify every build or executable name.

## Limitations

- NVML is provided by the NVIDIA driver. If nvml.dll or an export is unavailable, the application falls back to Windows counters.
- Windows GPU performance counters vary by driver and Windows build. Missing readings are shown as unavailable, not fabricated.
- PresentMon capture requires selecting the game executable. Frame metrics are based on PresentMon's per-frame CSV; they are not inferred from GPU load.
- DXGI reports the budget provided by Windows for the selected NVIDIA adapter; it is not the card's physical VRAM capacity.
- The stutter threshold is a practical heuristic, not a universal definition and not a root-cause diagnosis.
- This is a monitoring and diagnostics tool, not a magical FPS booster. It cannot create extra VRAM or guarantee higher FPS.

## PresentMon capture

The app starts PresentMon for the selected game process and saves its raw frame CSV. The summary uses MsBetweenPresents when available (falling back to MsBetweenDisplayChange). Average FPS is calculated as 1000 divided by mean frame time. 1% Low and 0.1% Low are the average FPS of the slowest 1% and 0.1% of captured frame intervals respectively. The bundled PresentMon executable is from the official GameTechDev/PresentMon v2.6.1 release, licensed under MIT.

## Build

Open `QuakeLauncher.sln` in Visual Studio 2022 with the .NET 10 SDK and .NET desktop development workload, or run:

```powershell
dotnet build QuakeLauncher.sln -c Release
```

GitHub Actions publishes a self-contained Windows x64 Quake Benchmark artifact on pushes to `main`.
