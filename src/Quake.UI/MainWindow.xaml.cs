using System.Windows.Threading;
using Quake.UI.Services;

namespace Quake.UI;

public partial class MainWindow : System.Windows.Window
{
    private readonly SystemTelemetry _telemetry = new();
    private readonly BenchmarkRecorder _recorder = new();
    private readonly PresentMonCapture _presentMon = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };

    public MainWindow()
    {
        InitializeComponent();
        _timer.Tick += (_, _) => RefreshTelemetry();
        Loaded += (_, _) => { RefreshTelemetry(); _timer.Start(); };
        Closed += (_, _) => { _timer.Stop(); _telemetry.Dispose(); _presentMon.Dispose(); };
    }

    private void RefreshTelemetry()
    {
        try
        {
            var data = _telemetry.Read();
            _recorder.Add(data);
            BenchmarkStatusText.Text = _recorder.IsRecording
                ? $"Recording · {_recorder.SampleCount} samples"
                : $"Not recording · {_recorder.SampleCount} samples";
            ExportButton.IsEnabled = _recorder.SampleCount > 0;
            CpuText.Text = data.CpuPercent < 0 ? "—" : $"{data.CpuPercent:0}%";
            CpuDetail.Text = data.CorePercent.Length == 0 ? "Per-core counters unavailable" : $"{data.CorePercent.Length} logical processors";
            GpuText.Text = data.GpuPercent < 0 ? "—" : $"{data.GpuPercent:0}%";
            GpuDetail.Text = data.GpuPercent < 0 ? "GPU utilisation unavailable" : "GPU utilisation";
            VramText.Text = data.VramUsedGb < 0 ? "—" : data.VramTotalGb > 0
                ? $"{data.VramUsedGb:0.00} / {data.VramTotalGb:0.00} GB"
                : $"{data.VramUsedGb:0.00} GB";
            VramDetail.Text = data.GpuStatus;
            RamText.Text = $"{data.RamUsedGb:0.0} GB";
            RamDetail.Text = $"of {data.RamTotalGb:0.0} GB in use";
            GpuExtraText.Text = $"Temperature: {(data.GpuTemperatureC < 0 ? "unavailable" : $"{data.GpuTemperatureC:0} °C")}    Graphics clock: {(data.GpuClockMHz < 0 ? "unavailable" : $"{data.GpuClockMHz:0} MHz")}";
            GpuSourceText.Text = data.GpuStatus;
            DxgiMemoryText.Text = data.DxgiLocalBudgetGb < 0
                ? "DXGI local VRAM budget: unavailable"
                : $"DXGI local VRAM budget: {data.DxgiLocalUsageGb:0.00} / {data.DxgiLocalBudgetGb:0.00} GB used · available for reservation {data.DxgiLocalAvailableForReservationGb:0.00} GB\n{data.DxgiAdapterName}";
            CoreText.Text = data.CorePercent.Length == 0 ? "Per-core readings unavailable" :
                string.Join("   ", data.CorePercent.Select((value, index) => $"C{index}: {(value < 0 ? "—" : $"{value:0}%")}"));
            var diagnosis = PerformanceDiagnostics.Analyse(data);
            DiagnosticsHeadlineText.Text = diagnosis.Headline;
            DiagnosticsDetailsText.Text = diagnosis.Details;
            DiagnosticsHeadlineText.Foreground = diagnosis.Severity switch
            {
                "warning" => new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 174, 112)),
                "good" => new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(139, 218, 173)),
                _ => new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(197, 193, 255))
            };
            UpdatedText.Text = $"Updated {data.SampledAt:HH:mm:ss}";
        }
        catch (Exception ex)
        {
            UpdatedText.Text = "Telemetry error";
            CoreText.Text = ex.Message;
        }
    }

    private void ScanGameProcesses_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        try
        {
            var candidates = GameProcessDiscovery.FindCandidates();
            if (candidates.Count == 0)
            {
                GameProcessStatusText.Text = "No matching process found. Start VODKA / the game, then scan again.";
                GameProcessListText.Text = "Checked process-name hints: VODKA, LARP and GTA.";
                return;
            }

            GameProcessStatusText.Text = $"Found {candidates.Count} matching process(es).";
            GameProcessListText.Text = string.Join("\n\n", candidates.Select(p =>
                $"{p.ProcessName} · PID {p.ProcessId}\n{p.ExecutablePath ?? "Executable path unavailable (Windows access restriction)."}"));
        }
        catch (Exception ex)
        {
            GameProcessStatusText.Text = $"Process scan failed: {ex.Message}";
        }
    }

    private void RecordButton_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (_recorder.IsRecording)
        {
            _recorder.Stop();
            RecordButton.Content = "Start recording";
        }
        else
        {
            _recorder.Start();
            RecordButton.Content = "Stop recording";
        }

        BenchmarkStatusText.Text = _recorder.IsRecording ? "Recording · waiting for samples" : "Recording stopped";
        ExportButton.IsEnabled = _recorder.SampleCount > 0;
    }

    private void ExportButton_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (_recorder.SampleCount == 0) return;

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export Quake benchmark",
            FileName = $"Quake-Benchmark-{DateTime.Now:yyyyMMdd-HHmmss}.csv",
            Filter = "CSV file (*.csv)|*.csv",
            DefaultExt = ".csv"
        };

        if (dialog.ShowDialog(this) != true) return;
        try
        {
            System.IO.File.WriteAllText(dialog.FileName, _recorder.BuildCsv(), new System.Text.UTF8Encoding(true));
            BenchmarkStatusText.Text = $"Exported {_recorder.SampleCount} samples";
        }
        catch (Exception ex)
        {
            BenchmarkStatusText.Text = $"Export failed: {ex.Message}";
        }
    }

    private void BrowsePresentMon_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "PresentMon executable (*.exe)|*.exe|All files (*.*)|*.*", Title = "Select PresentMon executable" };
        if (dialog.ShowDialog(this) == true) PresentMonPathText.Text = dialog.FileName;
    }

    private void BrowseGame_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Game executable (*.exe)|*.exe|All files (*.*)|*.*", Title = "Select game executable" };
        if (dialog.ShowDialog(this) == true) GamePathText.Text = dialog.FileName;
    }

    private async void FrameCaptureButton_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (!_presentMon.IsRunning)
        {
            var presentMonPath = PresentMonPathText.Text.Trim();
            if (!System.IO.Path.IsPathRooted(presentMonPath))
                presentMonPath = System.IO.Path.Combine(AppContext.BaseDirectory, presentMonPath);
            var gamePath = GamePathText.Text.Trim();
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Save PresentMon frame capture",
                FileName = $"Quake-Frames-{DateTime.Now:yyyyMMdd-HHmmss}.csv",
                Filter = "CSV file (*.csv)|*.csv",
                DefaultExt = ".csv"
            };
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                _presentMon.Start(presentMonPath, gamePath, dialog.FileName);
                FrameCaptureButton.Content = "Stop frame capture";
                FrameCaptureStatusText.Text = "Capturing frame presentations… Keep the game running while testing.";
                FrameSummaryText.Text = "FPS — · 1% Low — · Frame Time —";
            }
            catch (Exception ex)
            {
                FrameCaptureStatusText.Text = $"Capture could not start: {ex.Message}";
            }
            return;
        }

        FrameCaptureButton.IsEnabled = false;
        FrameCaptureStatusText.Text = "Stopping PresentMon and analysing frames…";
        try
        {
            var result = await _presentMon.StopAsync();
            FrameSummaryText.Text = $"Average FPS {result.AverageFps:0.0} · 1% Low {result.OnePercentLowFps:0.0} · 0.1% Low {result.PointOnePercentLowFps:0.0}\nAverage {result.AverageFrameTimeMs:0.00} ms · Median {result.MedianFrameTimeMs:0.00} ms\nP99 {result.P99FrameTimeMs:0.00} ms · Worst {result.WorstFrameTimeMs:0.00} ms\nStutter candidates: {result.StutterFrameCount:N0} ({result.StutterPercent:0.0}%)";
            FrameAnalysisText.Text = result.StutterAssessment;
            FrameCaptureStatusText.Text = $"Captured {result.FrameCount:N0} frames. CSV: {result.CsvPath}";
        }
        catch (Exception ex)
        {
            FrameCaptureStatusText.Text = $"Capture analysis failed: {ex.Message}";
        }
        finally
        {
            FrameCaptureButton.Content = "Start frame capture";
            FrameCaptureButton.IsEnabled = true;
        }
    }
}
