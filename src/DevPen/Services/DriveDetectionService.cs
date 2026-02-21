using System.IO;
using System.Management;
using DevPen.Models;

namespace DevPen.Services;

public class DriveDetectionService
{
    public List<UsbDriveInfo> DetectUsbDrives()
    {
        var drives = new List<UsbDriveInfo>();

        try
        {
            using var diskSearcher = new ManagementObjectSearcher(
                "SELECT * FROM Win32_DiskDrive WHERE InterfaceType='USB'");

            foreach (ManagementObject disk in diskSearcher.Get())
            {
                var info = new UsbDriveInfo
                {
                    DiskNumber = Convert.ToInt32(disk["Index"]),
                    Manufacturer = (disk["Manufacturer"]?.ToString() ?? "Unknown").Trim(),
                    Model = (disk["Model"]?.ToString()?.Replace("USB Device", "").Trim() ?? "Unknown"),
                    SerialNumber = disk["SerialNumber"]?.ToString()?.Trim() ?? "",
                    FirmwareVersion = disk["FirmwareRevision"]?.ToString()?.Trim() ?? "",
                    TotalSize = Convert.ToInt64(disk["Size"]),
                    LogicalSectorSize = Convert.ToInt32(disk["BytesPerSector"]),
                    BusType = "USB"
                };

                // Clean up model name
                if (info.Model.Contains(info.Manufacturer, StringComparison.OrdinalIgnoreCase))
                    info.Model = info.Model.Replace(info.Manufacturer, "").Trim();

                // Get partition -> logical disk mapping
                using var partSearcher = new ManagementObjectSearcher(
                    $"ASSOCIATORS OF {{Win32_DiskDrive.DeviceID='{disk["DeviceID"]}'}} WHERE AssocClass=Win32_DiskDriveToDiskPartition");

                foreach (ManagementObject partition in partSearcher.Get())
                {
                    using var logicalSearcher = new ManagementObjectSearcher(
                        $"ASSOCIATORS OF {{Win32_DiskPartition.DeviceID='{partition["DeviceID"]}'}} WHERE AssocClass=Win32_LogicalDiskToPartition");

                    foreach (ManagementObject logical in logicalSearcher.Get())
                    {
                        info.DriveLetter = logical["DeviceID"]?.ToString()?.Replace(":", "") ?? "";
                        info.FileSystem = logical["FileSystem"]?.ToString() ?? "";
                        info.Label = logical["VolumeName"]?.ToString() ?? "";
                        info.FreeSpace = Convert.ToInt64(logical["FreeSpace"]);
                    }
                }

                // Get volume health via WMI (MSFT_Volume)
                try
                {
                    if (!string.IsNullOrEmpty(info.DriveLetter))
                    {
                        var driveInfo = new DriveInfo(info.DriveLetter);
                        if (driveInfo.IsReady)
                        {
                            info.FreeSpace = driveInfo.AvailableFreeSpace;
                            info.TotalSize = Math.Max(info.TotalSize, driveInfo.TotalSize);
                            info.FileSystem = driveInfo.DriveFormat;
                            info.Label = driveInfo.VolumeLabel;
                        }
                    }
                }
                catch { /* ignore */ }

                // Get health status via PowerShell/WMI
                try
                {
                    using var volSearcher = new ManagementObjectSearcher(
                        new ManagementScope(@"\\.\root\Microsoft\Windows\Storage"),
                        new ObjectQuery($"SELECT * FROM MSFT_Volume WHERE DriveLetter='{info.DriveLetter}'"));

                    foreach (ManagementObject vol in volSearcher.Get())
                    {
                        info.HealthStatus = vol["HealthStatus"]?.ToString() switch
                        {
                            "0" => "Healthy",
                            "1" => "Warning",
                            "2" => "Unhealthy",
                            _ => vol["HealthStatus"]?.ToString() ?? "Unknown"
                        };
                        info.OperationalStatus = vol["OperationalStatus"]?.ToString() switch
                        {
                            "2" => "OK",
                            "1" => "Other",
                            "53261" => "Repair Needed",
                            _ => vol["OperationalStatus"]?.ToString() ?? "Unknown"
                        };
                        info.AllocationUnitSize = Convert.ToInt32(vol["AllocationUnitSize"] ?? 0);
                    }
                }
                catch
                {
                    info.HealthStatus = "Unknown";
                    info.OperationalStatus = "Unknown";
                }

                // Get disk partition style
                try
                {
                    using var diskInfoSearcher = new ManagementObjectSearcher(
                        new ManagementScope(@"\\.\root\Microsoft\Windows\Storage"),
                        new ObjectQuery($"SELECT PartitionStyle FROM MSFT_Disk WHERE Number={info.DiskNumber}"));

                    foreach (ManagementObject d in diskInfoSearcher.Get())
                    {
                        info.PartitionStyle = d["PartitionStyle"]?.ToString() switch
                        {
                            "1" => "MBR",
                            "2" => "GPT",
                            _ => "Unknown"
                        };
                    }
                }
                catch { info.PartitionStyle = "Unknown"; }

                if (!string.IsNullOrEmpty(info.DriveLetter))
                    drives.Add(info);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Drive detection error: {ex.Message}");
        }

        return drives;
    }

    public List<RiskAssessment> AnalyzeRisks(UsbDriveInfo drive)
    {
        var risks = new List<RiskAssessment>();

        // Check for generic/fake identifiers
        var suspiciousNames = new[] { "vendorco", "productcode", "generic", "usb disk", "mass storage" };
        var nameCombo = $"{drive.Manufacturer} {drive.Model}".ToLowerInvariant();

        if (suspiciousNames.Any(s => nameCombo.Contains(s)))
        {
            risks.Add(new RiskAssessment
            {
                Title = "Generic/Fake Identifiers",
                Description = $"Manufacturer '{drive.Manufacturer}' and Model '{drive.Model}' are generic placeholder names, not from a real manufacturer. This is common in counterfeit drives.",
                Level = RiskLevel.High
            });
        }

        // Check suspicious capacity
        if (drive.TotalSize > 512L * 1024 * 1024 * 1024) // > 512 GB
        {
            risks.Add(new RiskAssessment
            {
                Title = "Suspiciously Large Capacity",
                Description = $"Reported capacity of {drive.TotalSizeFormatted} is unusually large for a USB flash drive. Most legitimate flash drives are 256 GB or smaller. Run the Capacity Test to verify.",
                Level = RiskLevel.Critical
            });
        }
        else if (drive.TotalSize > 256L * 1024 * 1024 * 1024) // > 256 GB
        {
            risks.Add(new RiskAssessment
            {
                Title = "Large Capacity",
                Description = $"Capacity of {drive.TotalSizeFormatted} is high for a flash drive. Consider running the Capacity Test to verify.",
                Level = RiskLevel.Medium
            });
        }

        // Check health status
        if (drive.HealthStatus != "Healthy" && drive.HealthStatus != "0" && drive.HealthStatus != "Unknown")
        {
            risks.Add(new RiskAssessment
            {
                Title = "Unhealthy Drive",
                Description = $"Drive health is '{drive.HealthStatus}'. The filesystem may have errors. Run Repair to fix.",
                Level = RiskLevel.High
            });
        }

        // Check operational status
        if (drive.OperationalStatus.Contains("Repair", StringComparison.OrdinalIgnoreCase))
        {
            risks.Add(new RiskAssessment
            {
                Title = "Filesystem Needs Repair",
                Description = $"Operational status is '{drive.OperationalStatus}'. Use the Repair tool to run CHKDSK.",
                Level = RiskLevel.High
            });
        }

        // Check FAT32 with large drive
        if (drive.FileSystem == "FAT32" && drive.TotalSize > 32L * 1024 * 1024 * 1024)
        {
            risks.Add(new RiskAssessment
            {
                Title = "FAT32 on Large Drive",
                Description = "FAT32 has a 4 GB single file size limit and is less reliable for large drives. Consider formatting as exFAT or NTFS.",
                Level = RiskLevel.Medium
            });
        }

        // Check unusual sector sizes
        if (drive.LogicalSectorSize > 0 && drive.LogicalSectorSize != 512)
        {
            risks.Add(new RiskAssessment
            {
                Title = "Non-Standard Sector Size",
                Description = $"Logical sector size is {drive.LogicalSectorSize} bytes (standard is 512). This may indicate a non-standard or modified controller.",
                Level = RiskLevel.Medium
            });
        }

        if (risks.Count == 0)
        {
            risks.Add(new RiskAssessment
            {
                Title = "No Issues Detected",
                Description = "No immediate risk factors found. The drive appears normal based on metadata analysis. Run Speed and Capacity tests for deeper verification.",
                Level = RiskLevel.Low
            });
        }

        return risks;
    }
}
