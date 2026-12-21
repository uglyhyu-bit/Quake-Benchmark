namespace Quake.UI.Services;

public sealed record DiagnosticReport(string Headline, string Details, string Severity);

public static class PerformanceDiagnostics
{
    public static DiagnosticReport Analyse(TelemetrySnapshot data)
    {
        var findings = new List<string>();
        var score = 0;
        var valid = 0;

        if (data.CorePercent.Length > 0)
        {
            var busiestCore = data.CorePercent.Where(x => x >= 0).DefaultIfEmpty(-1).Max();
            if (busiestCore >= 90)
            {
                findings.Add($"CPU thread pressure: one logical processor is at {busiestCore:0}% or higher. This can limit game-thread performance even when total CPU usage looks moderate.");
                score += 2;
            }
            else if (busiestCore >= 75)
            {
                findings.Add($"A CPU thread is heavily loaded ({busiestCore:0}%). Watch for sustained saturation during gameplay.");
                score++;
            }
            valid++;
        }

        if (data.GpuPercent >= 0)
        {
            if (data.GpuPercent >= 95)
            {
                findings.Add($"GPU is near full utilisation ({data.GpuPercent:0}%). The graphics workload is likely a major limit.");
                score += 2;
            }
            else if (data.GpuPercent >= 80)
            {
                findings.Add($"GPU utilisation is high ({data.GpuPercent:0}%). Lowering render resolution or GPU-heavy effects may help if this persists.");
                score++;
            }
            else if (data.GpuPercent <= 60 && data.CpuPercent >= 85)
            {
                findings.Add("GPU load is relatively low while total CPU load is high. Check CPU-side work and background processes.");
                score++;
            }
            valid++;
        }

        var budget = data.DxgiLocalBudgetGb;
        var usage = data.DxgiLocalUsageGb;
        if (budget > 0 && usage >= 0)
        {
            var ratio = usage / budget;
            if (ratio >= 0.95)
            {
                findings.Add($"DXGI local-memory usage is {ratio:P0} of the current Windows budget. Memory-budget pressure may cause stutter or resource eviction.");
                score += 2;
            }
            else if (ratio >= 0.85)
            {
                findings.Add($"DXGI local-memory usage is {ratio:P0} of the current budget. Keep an eye on streaming and frame-time spikes.");
                score++;
            }
            valid++;
        }
        else if (data.VramUsedGb >= 0 && data.VramTotalGb > 0)
        {
            var ratio = data.VramUsedGb / data.VramTotalGb;
            if (ratio >= 0.95)
            {
                findings.Add($"Dedicated VRAM usage is {ratio:P0} of reported capacity. This is a warning, not proof that VRAM is the only bottleneck.");
                score += 2;
            }
            else if (ratio >= 0.85)
            {
                findings.Add($"Dedicated VRAM usage is {ratio:P0} of reported capacity. Monitor it alongside frame times.");
                score++;
            }
            valid++;
        }

        if (data.RamTotalGb > 0)
        {
            var ratio = data.RamUsedGb / data.RamTotalGb;
            if (ratio >= 0.92)
            {
                findings.Add($"System RAM usage is {ratio:P0}. Close unnecessary applications and check whether paging coincides with stutters.");
                score += 2;
            }
            else if (ratio >= 0.85)
            {
                findings.Add($"System RAM usage is {ratio:P0}. Background applications may reduce available headroom.");
                score++;
            }
            valid++;
        }

        if (valid == 0)
            return new("Waiting for telemetry", "No reliable counters are available yet. Check that the NVIDIA driver and Windows performance counters are accessible.", "unknown");

        if (findings.Count == 0)
            return new("No obvious pressure detected", "Current readings are below the diagnostic warning thresholds. Capture PresentMon during a repeatable gameplay section to investigate frame-time spikes.", "good");

        var headline = score >= 4 ? "High resource pressure detected" : score >= 2 ? "Potential performance bottleneck" : "Monitor these resources";
        findings.Add("These are live heuristics, not a definitive diagnosis. Compare sustained readings with PresentMon frame times during the same gameplay section.");
        return new(headline, string.Join("\n\n", findings), score >= 4 ? "warning" : "info");
    }
}
