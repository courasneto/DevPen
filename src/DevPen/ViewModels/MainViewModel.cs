using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using DevPen.Infrastructure;
using DevPen.Models;
using DevPen.Services;

namespace DevPen.ViewModels;

public class MainViewModel : ObservableObject
{
    private readonly DriveDetectionService _driveService = new();
    private readonly SpeedTestService _speedService = new();
    private readonly CapacityTestService _capacityService = new();
    private readonly FormatRepairService _formatRepairService = new();
    private readonly ReportService _reportService = new();

    public MainViewModel()
    {
        // Commands
        RefreshDrivesCommand = new AsyncRelayCommand(RefreshDrivesAsync);
        RunSpeedTestCommand = new AsyncRelayCommand(RunSpeedTestAsync, () => SelectedDrive != null && !IsSpeedTestRunning);
        CancelSpeedTestCommand = new RelayCommand(() => _speedService.Cancel(), () => IsSpeedTestRunning);
        RunCapacityTestCommand = new AsyncRelayCommand(RunCapacityTestAsync, () => SelectedDrive != null && !IsCapacityTestRunning);
        CancelCapacityTestCommand = new RelayCommand(() => _capacityService.Cancel(), () => IsCapacityTestRunning);
        FormatDriveCommand = new AsyncRelayCommand(FormatDriveAsync, () => SelectedDrive != null && !IsFormatting);
        RepairDriveCommand = new AsyncRelayCommand(RepairDriveAsync, () => SelectedDrive != null && !IsRepairing);
        GenerateReportCommand = new RelayCommand(GenerateReport, () => SelectedDrive != null);
        SaveReportCommand = new RelayCommand(SaveReport, () => !string.IsNullOrEmpty(ReportText));
        ExportHtmlCommand = new RelayCommand(ExportHtmlReport, () => SelectedDrive != null);
        RunAsAdminCommand = new RelayCommand(() => FormatRepairService.RestartAsAdministrator());
        CopyReportCommand = new RelayCommand(CopyReport, () => !string.IsNullOrEmpty(ReportText));

        // Service events
        _speedService.ProgressChanged += (pct, msg) =>
        {
            SpeedTestProgress = pct;
            SpeedTestStatus = msg;
        };
        _speedService.StatusChanged += msg => SpeedTestStatus = msg;

        _capacityService.ProgressChanged += (pct, msg) =>
        {
            CapacityTestProgress = pct;
            CapacityTestStatus = msg;
        };
        _capacityService.StatusChanged += msg => CapacityTestStatus = msg;

        _formatRepairService.OutputReceived += line =>
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                ToolsOutput += line + Environment.NewLine;
            });
        };
        _formatRepairService.ProgressChanged += pct =>
        {
            RepairProgress = pct;
        };

        // Initialize
        IsAdmin = FormatRepairService.IsAdministrator();
        _ = RefreshDrivesAsync();
    }

    // ═══════════════════════════════════════════════════════════════
    // Navigation
    // ═══════════════════════════════════════════════════════════════

    private int _selectedTabIndex;
    public int SelectedTabIndex
    {
        get => _selectedTabIndex;
        set => SetProperty(ref _selectedTabIndex, value);
    }

    // ═══════════════════════════════════════════════════════════════
    // Drive Selection
    // ═══════════════════════════════════════════════════════════════

    public ObservableCollection<UsbDriveInfo> AvailableDrives { get; } = [];
    public ObservableCollection<RiskAssessment> Risks { get; } = [];

    private UsbDriveInfo? _selectedDrive;
    public UsbDriveInfo? SelectedDrive
    {
        get => _selectedDrive;
        set
        {
            if (SetProperty(ref _selectedDrive, value))
            {
                OnDriveSelected();
                OnPropertyChanged(nameof(HasSelectedDrive));
            }
        }
    }

    public bool HasSelectedDrive => SelectedDrive != null;

    private bool _isRefreshing;
    public bool IsRefreshing
    {
        get => _isRefreshing;
        set => SetProperty(ref _isRefreshing, value);
    }

    private bool _isAdmin;
    public bool IsAdmin
    {
        get => _isAdmin;
        set => SetProperty(ref _isAdmin, value);
    }

    // ═══════════════════════════════════════════════════════════════
    // Speed Test
    // ═══════════════════════════════════════════════════════════════

    private bool _isSpeedTestRunning;
    public bool IsSpeedTestRunning
    {
        get => _isSpeedTestRunning;
        set => SetProperty(ref _isSpeedTestRunning, value);
    }

    private double _speedTestProgress;
    public double SpeedTestProgress
    {
        get => _speedTestProgress;
        set => SetProperty(ref _speedTestProgress, value);
    }

    private string _speedTestStatus = "Ready";
    public string SpeedTestStatus
    {
        get => _speedTestStatus;
        set => SetProperty(ref _speedTestStatus, value);
    }

    private SpeedTestResult? _speedTestResult;
    public SpeedTestResult? SpeedTestResult
    {
        get => _speedTestResult;
        set
        {
            SetProperty(ref _speedTestResult, value);
            OnPropertyChanged(nameof(HasSpeedResult));
        }
    }

    public bool HasSpeedResult => SpeedTestResult != null;

    private long _speedTestSizeMB = 256;
    public long SpeedTestSizeMB
    {
        get => _speedTestSizeMB;
        set => SetProperty(ref _speedTestSizeMB, value);
    }

    // ═══════════════════════════════════════════════════════════════
    // Capacity Test
    // ═══════════════════════════════════════════════════════════════

    private bool _isCapacityTestRunning;
    public bool IsCapacityTestRunning
    {
        get => _isCapacityTestRunning;
        set => SetProperty(ref _isCapacityTestRunning, value);
    }

    private double _capacityTestProgress;
    public double CapacityTestProgress
    {
        get => _capacityTestProgress;
        set => SetProperty(ref _capacityTestProgress, value);
    }

    private string _capacityTestStatus = "Ready";
    public string CapacityTestStatus
    {
        get => _capacityTestStatus;
        set => SetProperty(ref _capacityTestStatus, value);
    }

    private CapacityTestResult? _capacityTestResult;
    public CapacityTestResult? CapacityTestResult
    {
        get => _capacityTestResult;
        set
        {
            SetProperty(ref _capacityTestResult, value);
            OnPropertyChanged(nameof(HasCapacityResult));
        }
    }

    public bool HasCapacityResult => CapacityTestResult != null;

    private long _capacityBlockSizeMB = 512;
    public long CapacityBlockSizeMB
    {
        get => _capacityBlockSizeMB;
        set => SetProperty(ref _capacityBlockSizeMB, value);
    }

    private int _capacityMaxBlocks = 40;
    public int CapacityMaxBlocks
    {
        get => _capacityMaxBlocks;
        set => SetProperty(ref _capacityMaxBlocks, value);
    }

    // ═══════════════════════════════════════════════════════════════
    // Format & Repair (Tools)
    // ═══════════════════════════════════════════════════════════════

    private bool _isFormatting;
    public bool IsFormatting
    {
        get => _isFormatting;
        set => SetProperty(ref _isFormatting, value);
    }

    private bool _isRepairing;
    public bool IsRepairing
    {
        get => _isRepairing;
        set => SetProperty(ref _isRepairing, value);
    }

    private string _toolsOutput = "";
    public string ToolsOutput
    {
        get => _toolsOutput;
        set => SetProperty(ref _toolsOutput, value);
    }

    private double _repairProgress;
    public double RepairProgress
    {
        get => _repairProgress;
        set => SetProperty(ref _repairProgress, value);
    }

    // Format options
    private string _selectedFileSystem = "exFAT";
    public string SelectedFileSystem
    {
        get => _selectedFileSystem;
        set => SetProperty(ref _selectedFileSystem, value);
    }

    public string[] AvailableFileSystems { get; } = ["exFAT", "NTFS", "FAT32"];

    private bool _quickFormat = true;
    public bool QuickFormat
    {
        get => _quickFormat;
        set => SetProperty(ref _quickFormat, value);
    }

    private string _volumeLabel = "";
    public string VolumeLabel
    {
        get => _volumeLabel;
        set => SetProperty(ref _volumeLabel, value);
    }

    // Repair options
    private bool _fixErrors = true;
    public bool FixErrors
    {
        get => _fixErrors;
        set => SetProperty(ref _fixErrors, value);
    }

    private bool _recoverBadSectors;
    public bool RecoverBadSectors
    {
        get => _recoverBadSectors;
        set => SetProperty(ref _recoverBadSectors, value);
    }

    private RepairResult? _repairResult;
    public RepairResult? RepairResult
    {
        get => _repairResult;
        set => SetProperty(ref _repairResult, value);
    }

    // ═══════════════════════════════════════════════════════════════
    // Report
    // ═══════════════════════════════════════════════════════════════

    private string _reportText = "";
    public string ReportText
    {
        get => _reportText;
        set => SetProperty(ref _reportText, value);
    }

    // ═══════════════════════════════════════════════════════════════
    // Commands
    // ═══════════════════════════════════════════════════════════════

    public ICommand RefreshDrivesCommand { get; }
    public ICommand RunSpeedTestCommand { get; }
    public ICommand CancelSpeedTestCommand { get; }
    public ICommand RunCapacityTestCommand { get; }
    public ICommand CancelCapacityTestCommand { get; }
    public ICommand FormatDriveCommand { get; }
    public ICommand RepairDriveCommand { get; }
    public ICommand GenerateReportCommand { get; }
    public ICommand SaveReportCommand { get; }
    public ICommand ExportHtmlCommand { get; }
    public ICommand RunAsAdminCommand { get; }
    public ICommand CopyReportCommand { get; }

    // ═══════════════════════════════════════════════════════════════
    // Command Implementations
    // ═══════════════════════════════════════════════════════════════

    private async Task RefreshDrivesAsync()
    {
        IsRefreshing = true;
        try
        {
            var drives = await Task.Run(() => _driveService.DetectUsbDrives());
            Application.Current.Dispatcher.Invoke(() =>
            {
                var previousSelection = SelectedDrive?.DriveLetter;
                AvailableDrives.Clear();
                foreach (var d in drives)
                    AvailableDrives.Add(d);

                if (previousSelection != null)
                    SelectedDrive = AvailableDrives.FirstOrDefault(d => d.DriveLetter == previousSelection);
                else if (AvailableDrives.Count > 0)
                    SelectedDrive = AvailableDrives[0];
            });
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    private void OnDriveSelected()
    {
        if (SelectedDrive == null) return;

        Risks.Clear();
        var risks = _driveService.AnalyzeRisks(SelectedDrive);
        foreach (var r in risks)
            Risks.Add(r);

        // Reset results
        SpeedTestResult = null;
        CapacityTestResult = null;
        RepairResult = null;
        ReportText = "";
        ToolsOutput = "";
        SpeedTestProgress = 0;
        CapacityTestProgress = 0;
        SpeedTestStatus = "Ready";
        CapacityTestStatus = "Ready";
    }

    private async Task RunSpeedTestAsync()
    {
        if (SelectedDrive == null) return;

        IsSpeedTestRunning = true;
        SpeedTestProgress = 0;
        SpeedTestResult = null;
        SpeedTestStatus = "Starting speed test...";

        try
        {
            SpeedTestResult = await _speedService.RunFullTestAsync(
                SelectedDrive.DriveLetter, SpeedTestSizeMB);
        }
        catch (OperationCanceledException)
        {
            SpeedTestStatus = "Speed test cancelled.";
        }
        catch (Exception ex)
        {
            SpeedTestStatus = $"Error: {ex.Message}";
        }
        finally
        {
            IsSpeedTestRunning = false;
        }
    }

    private async Task RunCapacityTestAsync()
    {
        if (SelectedDrive == null) return;

        IsCapacityTestRunning = true;
        CapacityTestProgress = 0;
        CapacityTestResult = null;
        CapacityTestStatus = "Starting capacity test...";

        try
        {
            CapacityTestResult = await _capacityService.RunTestAsync(
                SelectedDrive.DriveLetter, CapacityBlockSizeMB, CapacityMaxBlocks);
        }
        catch (OperationCanceledException)
        {
            CapacityTestStatus = "Capacity test cancelled.";
        }
        catch (Exception ex)
        {
            CapacityTestStatus = $"Error: {ex.Message}";
        }
        finally
        {
            IsCapacityTestRunning = false;
        }
    }

    private async Task FormatDriveAsync()
    {
        if (SelectedDrive == null) return;

        if (!IsAdmin)
        {
            ToolsOutput = "Administrator privileges required for format. Click 'Run as Admin' button.\n";
            return;
        }

        var result = MessageBox.Show(
            $"WARNING: This will ERASE ALL DATA on drive {SelectedDrive.DriveLetter}:\n\n" +
            $"Format: {SelectedFileSystem}\n" +
            $"Quick: {(QuickFormat ? "Yes" : "No (Full)")}\n" +
            $"Label: {VolumeLabel}\n\n" +
            "Are you sure?",
            "DevPen - Confirm Format",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (result != MessageBoxResult.Yes) return;

        IsFormatting = true;
        ToolsOutput = "";

        try
        {
            await _formatRepairService.FormatDriveAsync(
                SelectedDrive.DriveLetter, SelectedFileSystem, VolumeLabel, QuickFormat);
            await RefreshDrivesAsync();
        }
        catch (Exception ex)
        {
            ToolsOutput += $"\nFormat error: {ex.Message}\n";
        }
        finally
        {
            IsFormatting = false;
        }
    }

    private async Task RepairDriveAsync()
    {
        if (SelectedDrive == null) return;

        if (!IsAdmin)
        {
            ToolsOutput = "Administrator privileges required for repair. Click 'Run as Admin' button.\n";
            return;
        }

        IsRepairing = true;
        RepairProgress = 0;
        ToolsOutput = "";

        try
        {
            RepairResult = await _formatRepairService.RepairDriveAsync(
                SelectedDrive.DriveLetter, FixErrors, RecoverBadSectors);
            await RefreshDrivesAsync();
        }
        catch (Exception ex)
        {
            ToolsOutput += $"\nRepair error: {ex.Message}\n";
        }
        finally
        {
            IsRepairing = false;
        }
    }

    private void GenerateReport()
    {
        ReportText = _reportService.GenerateTextReport(
            SelectedDrive, SpeedTestResult, CapacityTestResult, RepairResult, Risks.ToList());
    }

    private void SaveReport()
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*",
            DefaultExt = ".txt",
            FileName = $"DevPen_Report_{DateTime.Now:yyyyMMdd_HHmmss}.txt"
        };

        if (dialog.ShowDialog() == true)
        {
            _reportService.SaveReport(ReportText, dialog.FileName);
            MessageBox.Show($"Report saved to:\n{dialog.FileName}", "DevPen", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void ExportHtmlReport()
    {
        var html = _reportService.GenerateHtmlReport(
            SelectedDrive, SpeedTestResult, CapacityTestResult, RepairResult, Risks.ToList());

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "HTML files (*.html)|*.html|All files (*.*)|*.*",
            DefaultExt = ".html",
            FileName = $"DevPen_Report_{DateTime.Now:yyyyMMdd_HHmmss}.html"
        };

        if (dialog.ShowDialog() == true)
        {
            File.WriteAllText(dialog.FileName, html);
            MessageBox.Show($"HTML report saved to:\n{dialog.FileName}", "DevPen", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void CopyReport()
    {
        if (!string.IsNullOrEmpty(ReportText))
        {
            Clipboard.SetText(ReportText);
        }
    }
}
