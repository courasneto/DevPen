using System.Diagnostics;
using System.IO;
using System.Management;
using DevPen.Models;

namespace DevPen.Services;

public class FormatRepairService
{
    public event Action<string>? OutputReceived;
    public event Action<double>? ProgressChanged;

    /// <summary>
    /// Format a USB drive. Requires Administrator privileges.
    /// </summary>
    public async Task<bool> FormatDriveAsync(
        string driveLetter,
        string fileSystem = "exFAT",
        string label = "DEVPEN",
        bool quickFormat = true,
        CancellationToken token = default)
    {
        return await Task.Run(() =>
        {
            try
            {
                OutputReceived?.Invoke($"Starting {(quickFormat ? "quick" : "full")} format of {driveLetter}: as {fileSystem}...");
                OutputReceived?.Invoke($"Volume label: {label}");
                OutputReceived?.Invoke("---");

                // Use format.com command
                string args = $"{driveLetter}: /FS:{fileSystem} /V:{label} /Y";
                if (quickFormat) args += " /Q";

                var psi = new ProcessStartInfo
                {
                    FileName = "format.com",
                    Arguments = args,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    RedirectStandardInput = true,
                    CreateNoWindow = true,
                    Verb = "runas"
                };

                using var process = new Process { StartInfo = psi };
                process.OutputDataReceived += (s, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                        OutputReceived?.Invoke(e.Data);
                };
                process.ErrorDataReceived += (s, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                        OutputReceived?.Invoke($"ERROR: {e.Data}");
                };

                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                // Send Enter to confirm format
                Thread.Sleep(1000);
                process.StandardInput.WriteLine();

                process.WaitForExit();

                bool success = process.ExitCode == 0;
                OutputReceived?.Invoke("---");
                OutputReceived?.Invoke(success ? "Format completed successfully." : $"Format failed (exit code: {process.ExitCode}).");
                return success;
            }
            catch (Exception ex)
            {
                OutputReceived?.Invoke($"Format error: {ex.Message}");
                return false;
            }
        }, token);
    }

    /// <summary>
    /// Run CHKDSK to repair filesystem. Requires Administrator privileges.
    /// </summary>
    public async Task<RepairResult> RepairDriveAsync(
        string driveLetter,
        bool fixErrors = true,
        bool recoverBadSectors = false,
        CancellationToken token = default)
    {
        return await Task.Run(() =>
        {
            var result = new RepairResult { Date = DateTime.Now };

            try
            {
                string args = $"{driveLetter}:";
                if (fixErrors) args += " /F";
                if (recoverBadSectors) args += " /R";

                OutputReceived?.Invoke($"Running CHKDSK {args}...");
                OutputReceived?.Invoke("---");

                var psi = new ProcessStartInfo
                {
                    FileName = "chkdsk.exe",
                    Arguments = args,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    RedirectStandardInput = true,
                    CreateNoWindow = true
                };

                using var process = new Process { StartInfo = psi };
                var output = new System.Text.StringBuilder();

                process.OutputDataReceived += (s, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                    {
                        output.AppendLine(e.Data);
                        OutputReceived?.Invoke(e.Data);

                        // Parse progress
                        if (e.Data.Contains("percent", StringComparison.OrdinalIgnoreCase) ||
                            e.Data.Contains("por cento", StringComparison.OrdinalIgnoreCase))
                        {
                            var match = System.Text.RegularExpressions.Regex.Match(e.Data, @"(\d+)");
                            if (match.Success && int.TryParse(match.Value, out int pct))
                                ProgressChanged?.Invoke(pct);
                        }
                    }
                };
                process.ErrorDataReceived += (s, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                    {
                        output.AppendLine(e.Data);
                        OutputReceived?.Invoke($"ERROR: {e.Data}");
                    }
                };

                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                // Auto-respond to prompts
                Thread.Sleep(500);
                process.StandardInput.WriteLine("S"); // Yes in Portuguese
                Thread.Sleep(200);
                process.StandardInput.WriteLine("S");
                Thread.Sleep(200);
                process.StandardInput.WriteLine("Y"); // Yes in English

                process.WaitForExit();

                result.Output = output.ToString();
                result.Success = process.ExitCode <= 1; // 0 = no errors, 1 = errors fixed

                // Parse error counts
                var errorMatch = System.Text.RegularExpressions.Regex.Match(result.Output, @"(\d+)\s+(errors?|erros?)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (errorMatch.Success)
                    result.ErrorsFound = int.Parse(errorMatch.Groups[1].Value);

                OutputReceived?.Invoke("---");
                OutputReceived?.Invoke(result.Success ? "Repair completed." : "Repair completed with issues.");
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Output = ex.Message;
                OutputReceived?.Invoke($"Repair error: {ex.Message}");
            }

            return result;
        }, token);
    }

    /// <summary>
    /// Check if running as administrator
    /// </summary>
    public static bool IsAdministrator()
    {
        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        var principal = new System.Security.Principal.WindowsPrincipal(identity);
        return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
    }

    /// <summary>
    /// Restart application as administrator
    /// </summary>
    public static void RestartAsAdministrator()
    {
        var exePath = Environment.ProcessPath;
        if (exePath == null) return;

        var psi = new ProcessStartInfo
        {
            FileName = exePath,
            UseShellExecute = true,
            Verb = "runas"
        };

        try
        {
            Process.Start(psi);
            Environment.Exit(0);
        }
        catch { /* User cancelled UAC */ }
    }
}
