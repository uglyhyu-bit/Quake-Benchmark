using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Text;

namespace Quake.UI.Services;

public sealed record FrameCaptureSummary(
    int FrameCount,
    double AverageFps,
    double OnePercentLowFps,
    double PointOnePercentLowFps,
    double AverageFrameTimeMs,
    double P99FrameTimeMs,
    double MedianFrameTimeMs,
    double WorstFrameTimeMs,
    int StutterFrameCount,
    double StutterPercent,
    string StutterAssessment,
    string CsvPath);

public sealed class PresentMonCapture : IDisposable
{
    private Process? _process;
    private string? _csvPath;
    private string? _presentMonPath;
    private const string SessionName = "QuakeLauncherFrameCapture";
    public bool IsRunning => _process is { HasExited: false };

    public void Start(string presentMonPath, string targetExecutablePath, string outputCsvPath)
    {
        if (IsRunning) throw new InvalidOperationException("A PresentMon capture is already running.");
        if (!File.Exists(presentMonPath)) throw new FileNotFoundException("PresentMon executable was not found.", presentMonPath);
        if (!File.Exists(targetExecutablePath)) throw new FileNotFoundException("Target game executable was not found.", targetExecutablePath);

        var start = new ProcessStartInfo
        {
            FileName = presentMonPath,
            WorkingDirectory = Path.GetDirectoryName(presentMonPath) ?? AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };
        start.ArgumentList.Add("--session_name");
        start.ArgumentList.Add(SessionName);
        start.ArgumentList.Add("--process_name");
        start.ArgumentList.Add(Path.GetFileName(targetExecutablePath));
        start.ArgumentList.Add("--output_file");
        start.ArgumentList.Add(outputCsvPath);
        start.ArgumentList.Add("--no_console_stats");
        start.ArgumentList.Add("--date_time");

        _csvPath = outputCsvPath;
        _presentMonPath = presentMonPath;
        _process = Process.Start(start) ?? throw new InvalidOperationException("PresentMon could not be started.");
    }

    public async Task<FrameCaptureSummary> StopAsync()
    {
        var process = _process ?? throw new InvalidOperationException("No PresentMon capture is active.");
        if (!process.HasExited)
        {
            var stop = new ProcessStartInfo
            {
                FileName = _presentMonPath ?? throw new InvalidOperationException("PresentMon executable path is missing."),
                WorkingDirectory = Path.GetDirectoryName(_presentMonPath) ?? AppContext.BaseDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            stop.ArgumentList.Add("--session_name");
            stop.ArgumentList.Add(SessionName);
            stop.ArgumentList.Add("--terminate_existing_session");
            using var stopper = Process.Start(stop) ?? throw new InvalidOperationException("Could not request a graceful PresentMon stop.");
            await stopper.WaitForExitAsync();
            await process.WaitForExitAsync();
        }
        process.Dispose();
        _process = null;

        var path = _csvPath ?? throw new InvalidOperationException("Capture output path is missing.");
        if (!File.Exists(path)) throw new FileNotFoundException("PresentMon did not create its CSV output.", path);
        return AnalyzeCsv(path);
    }

    public static FrameCaptureSummary AnalyzeCsv(string path)
    {
        using var reader = new StreamReader(path, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var headerLine = reader.ReadLine() ?? throw new InvalidDataException("PresentMon CSV is empty.");
        var headers = ParseCsvLine(headerLine);
        var frameColumn = headers.FindIndex(h => h.Equals("MsBetweenPresents", StringComparison.OrdinalIgnoreCase));
        if (frameColumn < 0)
            frameColumn = headers.FindIndex(h => h.Equals("MsBetweenDisplayChange", StringComparison.OrdinalIgnoreCase));
        if (frameColumn < 0)
            throw new InvalidDataException("PresentMon CSV does not contain a supported frame-time column.");

        var frameTimes = new List<double>();
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            var fields = ParseCsvLine(line);
            if (frameColumn >= fields.Count) continue;
            if (double.TryParse(fields[frameColumn], NumberStyles.Float, CultureInfo.InvariantCulture, out var ms)
                && double.IsFinite(ms) && ms > 0 && ms < 1000)
                frameTimes.Add(ms);
        }

        if (frameTimes.Count == 0) throw new InvalidDataException("No valid frame-time samples were found in the capture.");
        var sorted = frameTimes.OrderBy(x => x).ToArray();
        var averageFrameTime = frameTimes.Average();
        var fps = 1000d / averageFrameTime;
        var slowestCount = Math.Max(1, (int)Math.Ceiling(frameTimes.Count * 0.01));
        var onePercentLow = frameTimes.OrderByDescending(ms => ms).Take(slowestCount).Select(ms => 1000d / ms).Average();
        var pointOneCount = Math.Max(1, (int)Math.Ceiling(frameTimes.Count * 0.001));
        var pointOnePercentLow = frameTimes.OrderByDescending(ms => ms).Take(pointOneCount).Select(ms => 1000d / ms).Average();
        var p99Index = Math.Clamp((int)Math.Ceiling(sorted.Length * 0.99) - 1, 0, sorted.Length - 1);
        var median = sorted.Length % 2 == 0
            ? (sorted[sorted.Length / 2 - 1] + sorted[sorted.Length / 2]) / 2d
            : sorted[sorted.Length / 2];
        // A stutter candidate is a frame interval above both 33.3 ms and twice
        // the capture's median. This is a practical heuristic, not a universal definition.
        var stutterThresholdMs = Math.Max(33.3, median * 2d);
        var stutterFrames = frameTimes.Count(ms => ms > stutterThresholdMs);
        var stutterPercent = stutterFrames * 100d / frameTimes.Count;
        var worst = sorted[^1];
        var assessment = stutterFrames == 0
            ? "No major frame-time spikes detected by the current threshold."
            : stutterPercent >= 5
                ? $"Frequent frame-time spikes: {stutterFrames:N0} frames ({stutterPercent:0.0}%) exceeded {stutterThresholdMs:0.0} ms."
                : $"Occasional frame-time spikes: {stutterFrames:N0} frames ({stutterPercent:0.0}%) exceeded {stutterThresholdMs:0.0} ms.";

        return new FrameCaptureSummary(frameTimes.Count, fps, onePercentLow, pointOnePercentLow, averageFrameTime,
            sorted[p99Index], median, worst, stutterFrames, stutterPercent, assessment, path);
    }

    private static List<string> ParseCsvLine(string line)
    {
        var fields = new List<string>();
        var value = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (ch == '"')
            {
                if (quoted && i + 1 < line.Length && line[i + 1] == '"')
                {
                    value.Append('"');
                    i++;
                }
                else quoted = !quoted;
            }
            else if (ch == ',' && !quoted)
            {
                fields.Add(value.ToString());
                value.Clear();
            }
            else value.Append(ch);
        }
        fields.Add(value.ToString());
        return fields;
    }

    public void Dispose()
    {
        if (_process is { HasExited: false })
        {
            try { _process.Kill(entireProcessTree: true); } catch { }
        }
        _process?.Dispose();
        _process = null;
    }
}
