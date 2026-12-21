using System.Globalization;
using System.Text;

namespace Quake.UI.Services;

public sealed class BenchmarkRecorder
{
    private readonly List<TelemetrySnapshot> _samples = [];
    public bool IsRecording { get; private set; }
    public int SampleCount => _samples.Count;

    public void Start()
    {
        _samples.Clear();
        IsRecording = true;
    }

    public void Stop() => IsRecording = false;

    public void Add(TelemetrySnapshot snapshot)
    {
        if (IsRecording) _samples.Add(snapshot);
    }

    public string BuildCsv()
    {
        var sb = new StringBuilder();
        sb.AppendLine("Timestamp,CpuPercent,CorePercent,GpuPercent,VramUsedGb,VramTotalGb,GpuTemperatureC,GpuClockMHz,RamUsedGb,RamTotalGb,GpuStatus,DxgiLocalBudgetGb,DxgiLocalUsageGb,DxgiLocalAvailableForReservationGb,DxgiNonLocalBudgetGb,DxgiNonLocalUsageGb,DxgiAdapterName");
        foreach (var s in _samples)
        {
            var cores = string.Join("|", s.CorePercent.Select(v => v.ToString("0.0", CultureInfo.InvariantCulture)));
            var status = s.GpuStatus.Replace("\"", "\"\"");
            sb.Append(s.SampledAt.ToString("O", CultureInfo.InvariantCulture)).Append(',')
              .Append(F(s.CpuPercent)).Append(',').Append('\"').Append(cores).Append('\"').Append(',')
              .Append(F(s.GpuPercent)).Append(',').Append(F(s.VramUsedGb)).Append(',')
              .Append(F(s.VramTotalGb)).Append(',').Append(F(s.GpuTemperatureC)).Append(',')
              .Append(F(s.GpuClockMHz)).Append(',').Append(F(s.RamUsedGb)).Append(',')
              .Append(F(s.RamTotalGb)).Append(',').Append('"').Append(status).Append('"').Append(',')
              .Append(F(s.DxgiLocalBudgetGb)).Append(',').Append(F(s.DxgiLocalUsageGb)).Append(',').Append(F(s.DxgiLocalAvailableForReservationGb)).Append(',')
              .Append(F(s.DxgiNonLocalBudgetGb)).Append(',').Append(F(s.DxgiNonLocalUsageGb)).Append(',')
              .Append('"').Append(s.DxgiAdapterName.Replace("\"", "\"\"")).AppendLine("\"");
        }
        return sb.ToString();
    }

    private static string F(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
