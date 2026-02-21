using System.IO;
using System.Text;
using DevPen.Models;

namespace DevPen.Services;

public class ReportService
{
    public string GenerateTextReport(
        UsbDriveInfo? drive,
        SpeedTestResult? speedResult,
        CapacityTestResult? capacityResult,
        RepairResult? repairResult,
        List<RiskAssessment>? risks)
    {
        var sb = new StringBuilder();

        sb.AppendLine("╔══════════════════════════════════════════════════════════╗");
        sb.AppendLine("║            DevPen - USB Drive Analysis Report           ║");
        sb.AppendLine("╚══════════════════════════════════════════════════════════╝");
        sb.AppendLine($"  Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"  DevPen Version: 1.0.0");
        sb.AppendLine();

        if (drive != null)
        {
            sb.AppendLine("┌─────────────────────────────────────────────────────────┐");
            sb.AppendLine("│  DRIVE INFORMATION                                      │");
            sb.AppendLine("├─────────────────────────────────────────────────────────┤");
            sb.AppendLine($"  Drive Letter:      {drive.DriveLetter}:");
            sb.AppendLine($"  Volume Label:      {(string.IsNullOrEmpty(drive.Label) ? "(none)" : drive.Label)}");
            sb.AppendLine($"  Manufacturer:      {drive.Manufacturer}");
            sb.AppendLine($"  Model:             {drive.Model}");
            sb.AppendLine($"  Serial Number:     {drive.SerialNumber}");
            sb.AppendLine($"  Firmware:          {drive.FirmwareVersion}");
            sb.AppendLine($"  File System:       {drive.FileSystem}");
            sb.AppendLine($"  Partition Style:   {drive.PartitionStyle}");
            sb.AppendLine($"  Sector Size:       {drive.LogicalSectorSize} bytes");
            sb.AppendLine($"  Total Capacity:    {drive.TotalSizeFormatted}");
            sb.AppendLine($"  Free Space:        {drive.FreeSpaceFormatted}");
            sb.AppendLine($"  Used Space:        {drive.UsedSpaceFormatted} ({drive.UsedPercentage:0.1}%)");
            sb.AppendLine($"  Health Status:     {drive.HealthStatus}");
            sb.AppendLine($"  Operational:       {drive.OperationalStatus}");
            sb.AppendLine("└─────────────────────────────────────────────────────────┘");
            sb.AppendLine();
        }

        if (speedResult != null)
        {
            sb.AppendLine("┌─────────────────────────────────────────────────────────┐");
            sb.AppendLine("│  SPEED TEST RESULTS                                     │");
            sb.AppendLine("├─────────────────────────────────────────────────────────┤");
            sb.AppendLine($"  Test Date:         {speedResult.TestDate:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"  Test Size:         {UsbDriveInfo.FormatBytes(speedResult.TestFileSizeBytes)}");
            sb.AppendLine();
            sb.AppendLine($"  Sequential Write:  {speedResult.SequentialWriteMBs:0.##} MB/s  [{speedResult.WriteSpeedRating}]");
            sb.AppendLine($"  Sequential Read:   {speedResult.SequentialReadMBs:0.##} MB/s  [{speedResult.ReadSpeedRating}]");
            sb.AppendLine($"  Random 4K Write:   {speedResult.Random4KWriteMBs:0.##} MB/s ({speedResult.Random4KWriteIOPS:0} IOPS)");
            sb.AppendLine($"  Random 4K Read:    {speedResult.Random4KReadMBs:0.##} MB/s ({speedResult.Random4KReadIOPS:0} IOPS)");
            sb.AppendLine($"  Data Integrity:    {(speedResult.IntegrityPassed ? "PASSED ✓" : "FAILED ✗")}");
            sb.AppendLine("└─────────────────────────────────────────────────────────┘");
            sb.AppendLine();
        }

        if (capacityResult != null)
        {
            sb.AppendLine("┌─────────────────────────────────────────────────────────┐");
            sb.AppendLine("│  CAPACITY VERIFICATION                                  │");
            sb.AppendLine("├─────────────────────────────────────────────────────────┤");
            sb.AppendLine($"  Test Date:         {capacityResult.TestDate:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"  Block Size:        {UsbDriveInfo.FormatBytes(capacityResult.BlockSizeBytes)}");
            sb.AppendLine($"  Blocks Tested:     {capacityResult.BlocksTested}");
            sb.AppendLine($"  Blocks Passed:     {capacityResult.BlocksPassed}");
            sb.AppendLine($"  Blocks Failed:     {capacityResult.BlocksFailed}");
            sb.AppendLine();
            sb.AppendLine($"  Reported Capacity: {capacityResult.ReportedFormatted}");
            sb.AppendLine($"  Verified Capacity: {capacityResult.VerifiedFormatted}");
            sb.AppendLine($"  Fake Capacity:     {(capacityResult.IsFake ? "YES - FAKE DETECTED!" : "Not detected")}");

            if (capacityResult.BlockResults.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("  Block Details:");
                foreach (var block in capacityResult.BlockResults)
                {
                    sb.AppendLine($"    Block {block.BlockNumber:D3}: {block.Status,-10} Write: {block.WriteSpeedMBs:0.#} MB/s  Read: {block.ReadSpeedMBs:0.#} MB/s");
                }
            }
            sb.AppendLine("└─────────────────────────────────────────────────────────┘");
            sb.AppendLine();
        }

        if (repairResult != null)
        {
            sb.AppendLine("┌─────────────────────────────────────────────────────────┐");
            sb.AppendLine("│  REPAIR RESULT                                          │");
            sb.AppendLine("├─────────────────────────────────────────────────────────┤");
            sb.AppendLine($"  Date:              {repairResult.Date:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"  Status:            {(repairResult.Success ? "Success" : "Failed")}");
            sb.AppendLine($"  Errors Found:      {repairResult.ErrorsFound}");
            sb.AppendLine($"  Errors Fixed:      {repairResult.ErrorsFixed}");
            sb.AppendLine("└─────────────────────────────────────────────────────────┘");
            sb.AppendLine();
        }

        if (risks != null && risks.Count > 0)
        {
            sb.AppendLine("┌─────────────────────────────────────────────────────────┐");
            sb.AppendLine("│  RISK ASSESSMENT                                        │");
            sb.AppendLine("├─────────────────────────────────────────────────────────┤");
            foreach (var risk in risks)
            {
                sb.AppendLine($"  [{risk.LevelText,-8}] {risk.Title}");
                sb.AppendLine($"             {risk.Description}");
                sb.AppendLine();
            }
            sb.AppendLine("└─────────────────────────────────────────────────────────┘");
            sb.AppendLine();
        }

        // Overall verdict
        sb.AppendLine("┌─────────────────────────────────────────────────────────┐");
        sb.AppendLine("│  OVERALL VERDICT                                        │");
        sb.AppendLine("├─────────────────────────────────────────────────────────┤");

        bool isSafe = true;
        var verdictLines = new List<string>();

        if (capacityResult?.IsFake == true)
        {
            isSafe = false;
            verdictLines.Add("  ✗ FAKE CAPACITY DETECTED - Do NOT use for important data!");
        }
        if (speedResult?.IntegrityPassed == false)
        {
            isSafe = false;
            verdictLines.Add("  ✗ DATA INTEGRITY FAILED - Drive cannot store data reliably!");
        }
        if (risks?.Any(r => r.Level >= RiskLevel.High) == true)
        {
            isSafe = false;
            verdictLines.Add("  ⚠ HIGH RISK FACTORS present");
        }
        if (speedResult?.SequentialWriteMBs < 5)
        {
            verdictLines.Add("  ⚠ Very slow write speed - poor quality flash memory");
        }

        if (isSafe && verdictLines.Count == 0)
        {
            verdictLines.Add("  ✓ Drive appears to be functioning normally");
            verdictLines.Add("  ✓ Safe for general storage use");
        }
        else if (isSafe)
        {
            verdictLines.Add("  ⚠ Some concerns noted - use with caution");
        }
        else
        {
            verdictLines.Add("  ✗ NOT RECOMMENDED for storing important data");
        }

        foreach (var line in verdictLines)
            sb.AppendLine(line);

        sb.AppendLine("└─────────────────────────────────────────────────────────┘");
        sb.AppendLine();
        sb.AppendLine("  Report generated by DevPen - USB Drive Analyzer v1.0.0");
        sb.AppendLine("  https://devpen.app");

        return sb.ToString();
    }

    public void SaveReport(string report, string filePath)
    {
        File.WriteAllText(filePath, report, Encoding.UTF8);
    }

    public string GenerateHtmlReport(
        UsbDriveInfo? drive,
        SpeedTestResult? speedResult,
        CapacityTestResult? capacityResult,
        RepairResult? repairResult,
        List<RiskAssessment>? risks)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html><html lang='en'><head><meta charset='utf-8'/>");
        sb.AppendLine("<title>DevPen - USB Drive Report</title>");
        sb.AppendLine("<style>");
        sb.AppendLine("body{font-family:'Segoe UI',sans-serif;background:#0d1117;color:#c9d1d9;max-width:800px;margin:0 auto;padding:20px}");
        sb.AppendLine("h1{color:#58a6ff;border-bottom:2px solid #30363d;padding-bottom:10px}");
        sb.AppendLine("h2{color:#58a6ff;margin-top:30px}");
        sb.AppendLine(".card{background:#161b22;border:1px solid #30363d;border-radius:8px;padding:20px;margin:15px 0}");
        sb.AppendLine("table{width:100%;border-collapse:collapse}");
        sb.AppendLine("td{padding:8px 12px;border-bottom:1px solid #21262d}");
        sb.AppendLine("td:first-child{color:#8b949e;width:40%}");
        sb.AppendLine(".ok{color:#3fb950} .warn{color:#d29922} .fail{color:#f85149} .crit{color:#f85149;font-weight:bold}");
        sb.AppendLine(".badge{display:inline-block;padding:2px 8px;border-radius:4px;font-size:12px;font-weight:600}");
        sb.AppendLine(".badge-low{background:#0d419d;color:#58a6ff} .badge-med{background:#4d2d00;color:#d29922}");
        sb.AppendLine(".badge-high{background:#490202;color:#f85149} .badge-crit{background:#6e0101;color:#ff7b72}");
        sb.AppendLine("</style></head><body>");
        sb.AppendLine("<h1>DevPen - USB Drive Analysis Report</h1>");
        sb.AppendLine($"<p>Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss} | DevPen v1.0.0</p>");

        if (drive != null)
        {
            sb.AppendLine("<div class='card'><h2>Drive Information</h2><table>");
            AddRow(sb, "Drive", $"{drive.DriveLetter}:");
            AddRow(sb, "Label", string.IsNullOrEmpty(drive.Label) ? "(none)" : drive.Label);
            AddRow(sb, "Manufacturer", drive.Manufacturer);
            AddRow(sb, "Model", drive.Model);
            AddRow(sb, "Serial", drive.SerialNumber);
            AddRow(sb, "File System", drive.FileSystem);
            AddRow(sb, "Total Size", drive.TotalSizeFormatted);
            AddRow(sb, "Free Space", drive.FreeSpaceFormatted);
            AddRow(sb, "Health", drive.HealthStatus);
            sb.AppendLine("</table></div>");
        }

        if (speedResult != null)
        {
            sb.AppendLine("<div class='card'><h2>Speed Test</h2><table>");
            AddRow(sb, "Sequential Write", $"{speedResult.SequentialWriteMBs:0.##} MB/s <span class='{SpeedClass(speedResult.SequentialWriteMBs, true)}'>[{speedResult.WriteSpeedRating}]</span>");
            AddRow(sb, "Sequential Read", $"{speedResult.SequentialReadMBs:0.##} MB/s <span class='{SpeedClass(speedResult.SequentialReadMBs, false)}'>[{speedResult.ReadSpeedRating}]</span>");
            AddRow(sb, "Random 4K Write", $"{speedResult.Random4KWriteMBs:0.##} MB/s ({speedResult.Random4KWriteIOPS:0} IOPS)");
            AddRow(sb, "Random 4K Read", $"{speedResult.Random4KReadMBs:0.##} MB/s ({speedResult.Random4KReadIOPS:0} IOPS)");
            AddRow(sb, "Integrity", speedResult.IntegrityPassed ? "<span class='ok'>PASSED</span>" : "<span class='fail'>FAILED</span>");
            sb.AppendLine("</table></div>");
        }

        if (capacityResult != null)
        {
            sb.AppendLine("<div class='card'><h2>Capacity Verification</h2><table>");
            AddRow(sb, "Reported", capacityResult.ReportedFormatted);
            AddRow(sb, "Verified", capacityResult.VerifiedFormatted);
            AddRow(sb, "Fake Detected", capacityResult.IsFake ? "<span class='fail'>YES - FAKE!</span>" : "<span class='ok'>No</span>");
            AddRow(sb, "Blocks Tested", $"{capacityResult.BlocksTested}");
            AddRow(sb, "Blocks Failed", capacityResult.BlocksFailed > 0 ? $"<span class='fail'>{capacityResult.BlocksFailed}</span>" : "0");
            sb.AppendLine("</table></div>");
        }

        if (risks?.Count > 0)
        {
            sb.AppendLine("<div class='card'><h2>Risk Assessment</h2>");
            foreach (var r in risks)
            {
                string badge = r.Level switch
                {
                    RiskLevel.Low => "badge-low",
                    RiskLevel.Medium => "badge-med",
                    RiskLevel.High => "badge-high",
                    _ => "badge-crit"
                };
                sb.AppendLine($"<p><span class='badge {badge}'>{r.LevelText}</span> <strong>{r.Title}</strong><br/>{r.Description}</p>");
            }
            sb.AppendLine("</div>");
        }

        sb.AppendLine("<p style='color:#8b949e;margin-top:30px'>Report by DevPen - USB Drive Analyzer v1.0.0</p>");
        sb.AppendLine("</body></html>");
        return sb.ToString();
    }

    private static void AddRow(StringBuilder sb, string label, string value)
    {
        sb.AppendLine($"<tr><td>{label}</td><td>{value}</td></tr>");
    }

    private static string SpeedClass(double mbps, bool isWrite)
    {
        if (isWrite)
            return mbps >= 40 ? "ok" : mbps >= 15 ? "warn" : "fail";
        return mbps >= 80 ? "ok" : mbps >= 30 ? "warn" : "fail";
    }
}
