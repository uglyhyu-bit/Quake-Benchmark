# Quake Launcher

A Windows launcher and diagnostics toolkit focused on measurable performance improvements and smoother gameplay.

## Current milestone: Quake Benchmark v0.1

The first milestone establishes a safe baseline:
- CPU and per-core utilisation
- GPU telemetry and VRAM budget (where supported)
- System memory
- Frame-time and FPS capture integration (planned)

Quake Launcher does not promise artificial FPS gains or attempt to clear memory that active applications are using. Recommendations will be based on measurements.

## Technology
- C# / .NET 10
- WPF (Windows x64)
- GitHub Actions for automated builds

## Build
Open `QuakeLauncher.sln` in Visual Studio 2022 with the .NET 10 SDK and the .NET desktop development workload, or run:

```powershell
dotnet build QuakeLauncher.sln -c Release
```

## Project status
Early scaffold. Hardware telemetry and PresentMon integration are not implemented yet.
