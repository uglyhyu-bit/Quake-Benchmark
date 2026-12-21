using System.Diagnostics;

namespace Quake.UI.Services;

public sealed record GameProcessInfo(int ProcessId, string ProcessName, string? ExecutablePath);

public static class GameProcessDiscovery
{
    private static readonly string[] KnownNameHints = ["vodka", "larp", "gta6", "gta"];

    public static IReadOnlyList<GameProcessInfo> FindCandidates()
    {
        var found = new List<GameProcessInfo>();
        foreach (var process in Process.GetProcesses())
        {
            try
            {
                var name = process.ProcessName;
                if (!KnownNameHints.Any(hint => name.Contains(hint, StringComparison.OrdinalIgnoreCase)))
                    continue;

                string? path = null;
                try { path = process.MainModule?.FileName; }
                catch (Exception) { /* Windows may deny access to another process. */ }

                found.Add(new GameProcessInfo(process.Id, name, path));
            }
            catch (Exception)
            {
                // Processes can exit while the process list is being inspected.
            }
            finally
            {
                process.Dispose();
            }
        }

        return found.OrderBy(p => p.ProcessName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.ProcessId).ToArray();
    }
}
