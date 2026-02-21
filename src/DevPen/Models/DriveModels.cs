namespace DevPen.Models;

public class UsbDriveInfo
{
    public string DriveLetter { get; set; } = "";
    public string Label { get; set; } = "";
    public string Manufacturer { get; set; } = "Unknown";
    public string Model { get; set; } = "Unknown";
    public string SerialNumber { get; set; } = "";
    public string FirmwareVersion { get; set; } = "";
    public string FileSystem { get; set; } = "";
    public string BusType { get; set; } = "USB";
    public long TotalSize { get; set; }
    public long FreeSpace { get; set; }
    public long UsedSpace => TotalSize - FreeSpace;
    public string HealthStatus { get; set; } = "";
    public string OperationalStatus { get; set; } = "";
    public int DiskNumber { get; set; }
    public string PartitionStyle { get; set; } = "";
    public int LogicalSectorSize { get; set; }
    public int PhysicalSectorSize { get; set; }
    public int AllocationUnitSize { get; set; }

    public string DisplayName => string.IsNullOrWhiteSpace(Label)
        ? $"{DriveLetter}: ({Manufacturer} {Model})"
        : $"{DriveLetter}: [{Label}] ({Manufacturer} {Model})";

    public string TotalSizeFormatted => FormatBytes(TotalSize);
    public string FreeSpaceFormatted => FormatBytes(FreeSpace);
    public string UsedSpaceFormatted => FormatBytes(UsedSpace);
    public double UsedPercentage => TotalSize > 0 ? (double)UsedSpace / TotalSize * 100.0 : 0;

    public static string FormatBytes(long bytes)
    {
        string[] sizes = ["B", "KB", "MB", "GB", "TB", "PB"];
        if (bytes <= 0) return "0 B";
        double len = bytes;
        int order = 0;
        while (len >= 1024 && order < sizes.Length - 1)
        {
            order++;
            len /= 1024;
        }
        return $"{len:0.##} {sizes[order]}";
    }

    public static string FormatSpeed(double mbPerSec)
    {
        if (mbPerSec >= 1024)
            return $"{mbPerSec / 1024:0.##} GB/s";
        if (mbPerSec >= 1)
            return $"{mbPerSec:0.##} MB/s";
        return $"{mbPerSec * 1024:0.##} KB/s";
    }
}

public class SpeedTestResult
{
    public double SequentialWriteMBs { get; set; }
    public double SequentialReadMBs { get; set; }
    public double Random4KWriteIOPS { get; set; }
    public double Random4KReadIOPS { get; set; }
    public double Random4KWriteMBs { get; set; }
    public double Random4KReadMBs { get; set; }
    public bool IntegrityPassed { get; set; }
    public DateTime TestDate { get; set; } = DateTime.Now;
    public long TestFileSizeBytes { get; set; }

    public string WriteSpeedFormatted => UsbDriveInfo.FormatSpeed(SequentialWriteMBs);
    public string ReadSpeedFormatted => UsbDriveInfo.FormatSpeed(SequentialReadMBs);
    public string WriteSpeedRating => SequentialWriteMBs switch
    {
        >= 100 => "Excellent",
        >= 40 => "Good",
        >= 15 => "Average",
        >= 5 => "Slow",
        _ => "Very Slow"
    };
    public string ReadSpeedRating => SequentialReadMBs switch
    {
        >= 200 => "Excellent",
        >= 80 => "Good",
        >= 30 => "Average",
        >= 10 => "Slow",
        _ => "Very Slow"
    };
}

public class CapacityTestResult
{
    public long ReportedCapacity { get; set; }
    public long VerifiedCapacity { get; set; }
    public bool IsFake { get; set; }
    public int BlocksTested { get; set; }
    public int BlocksPassed { get; set; }
    public int BlocksFailed { get; set; }
    public long BlockSizeBytes { get; set; }
    public DateTime TestDate { get; set; } = DateTime.Now;
    public List<CapacityBlockResult> BlockResults { get; set; } = [];

    public string ReportedFormatted => UsbDriveInfo.FormatBytes(ReportedCapacity);
    public string VerifiedFormatted => UsbDriveInfo.FormatBytes(VerifiedCapacity);
    public double VerifiedPercentage => ReportedCapacity > 0
        ? (double)VerifiedCapacity / ReportedCapacity * 100.0 : 0;
}

public class CapacityBlockResult
{
    public int BlockNumber { get; set; }
    public bool Passed { get; set; }
    public double WriteSpeedMBs { get; set; }
    public double ReadSpeedMBs { get; set; }
    public string Status => Passed ? "OK" : "CORRUPTED";
}

public enum RiskLevel
{
    Low,
    Medium,
    High,
    Critical
}

public class RiskAssessment
{
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public RiskLevel Level { get; set; }

    public string LevelText => Level switch
    {
        RiskLevel.Low => "LOW",
        RiskLevel.Medium => "MEDIUM",
        RiskLevel.High => "HIGH",
        RiskLevel.Critical => "CRITICAL",
        _ => "UNKNOWN"
    };
}

public class RepairResult
{
    public bool Success { get; set; }
    public string Output { get; set; } = "";
    public int ErrorsFound { get; set; }
    public int ErrorsFixed { get; set; }
    public DateTime Date { get; set; } = DateTime.Now;
}
