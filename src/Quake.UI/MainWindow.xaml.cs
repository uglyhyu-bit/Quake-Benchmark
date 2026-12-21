using System.Windows.Threading;
using Quake.UI.Services;

namespace Quake.UI;

public partial class MainWindow : System.Windows.Window
{
    private readonly SystemTelemetry _telemetry = new();
    private readonly BenchmarkRecorder _recorder = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };

    public MainWindow()
    {
        InitializeComponent();
        _timer.Tick += (_, _) => RefreshTelemetry();
        Loaded += (_, _) => { RefreshTelemetry(); _timer.Start(); };
        Closed += (_, _) => { _timer.Stop(); _telemetry.Dispose(); };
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
            CoreText.Text = data.CorePercent.Length == 0 ? "Per-core readings unavailable" :
                string.Join("   ", data.CorePercent.Select((value, index) => $"C{index}: {(value < 0 ? "—" : $"{value:0}%")}"));
            UpdatedText.Text = $"Updated {data.SampledAt:HH:mm:ss}";
        }
        catch (Exception ex)
        {
            UpdatedText.Text = "Telemetry error";
            CoreText.Text = ex.Message;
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
}
