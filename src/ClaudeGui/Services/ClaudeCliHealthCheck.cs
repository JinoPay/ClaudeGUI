using System;
using System.Diagnostics;
using System.Threading.Tasks;

namespace ClaudeGui.Services;

public static class ClaudeCliHealthCheck
{
    public static async Task<(bool Available, string? Version, string? Error)> CheckAsync(string cliPath = "claude")
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = cliPath,
                Arguments = "--version",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = new Process { StartInfo = psi };
            process.Start();

            var output = await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();

            if (process.ExitCode == 0)
            {
                return (true, output.Trim(), null);
            }

            return (false, null, $"Exit code: {process.ExitCode}");
        }
        catch (Exception ex)
        {
            return (false, null, ex.Message);
        }
    }
}
