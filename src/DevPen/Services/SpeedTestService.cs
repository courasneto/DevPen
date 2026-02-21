using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using DevPen.Models;

namespace DevPen.Services;

public class SpeedTestService
{
    public event Action<double, string>? ProgressChanged;
    public event Action<string>? StatusChanged;

    private CancellationTokenSource? _cts;

    public void Cancel() => _cts?.Cancel();

    public async Task<SpeedTestResult> RunFullTestAsync(string driveLetter, long fileSizeMB = 256, CancellationToken externalToken = default)
    {
        _cts = CancellationTokenSource.CreateLinkedTokenSource(externalToken);
        var token = _cts.Token;

        var result = new SpeedTestResult
        {
            TestFileSizeBytes = fileSizeMB * 1024 * 1024,
            TestDate = DateTime.Now
        };

        string testDir = Path.Combine($"{driveLetter}:\\", "__devpen_speed_test__");
        string seqFile = Path.Combine(testDir, "seq_test.dat");
        string rndFile = Path.Combine(testDir, "rnd_test.dat");

        try
        {
            if (Directory.Exists(testDir))
                Directory.Delete(testDir, true);
            Directory.CreateDirectory(testDir);

            // --- Sequential Write Test ---
            StatusChanged?.Invoke("Sequential Write Test...");
            result.SequentialWriteMBs = await RunSequentialWriteAsync(seqFile, fileSizeMB, token);

            // --- Sequential Read Test ---
            StatusChanged?.Invoke("Sequential Read Test...");
            result.SequentialReadMBs = await RunSequentialReadAsync(seqFile, fileSizeMB, token);

            // --- Integrity Check ---
            StatusChanged?.Invoke("Verifying data integrity...");
            result.IntegrityPassed = await VerifyIntegrityAsync(seqFile, fileSizeMB, token);

            // --- Random 4K Write Test ---
            StatusChanged?.Invoke("Random 4K Write Test...");
            (result.Random4KWriteMBs, result.Random4KWriteIOPS) = await RunRandom4KWriteAsync(rndFile, token);

            // --- Random 4K Read Test ---
            StatusChanged?.Invoke("Random 4K Read Test...");
            (result.Random4KReadMBs, result.Random4KReadIOPS) = await RunRandom4KReadAsync(rndFile, token);

            StatusChanged?.Invoke("Speed test completed.");
            ProgressChanged?.Invoke(100, "Complete");
        }
        finally
        {
            // Cleanup
            try
            {
                if (Directory.Exists(testDir))
                    Directory.Delete(testDir, true);
            }
            catch { /* best effort */ }
        }

        return result;
    }

    private async Task<double> RunSequentialWriteAsync(string filePath, long sizeMB, CancellationToken token)
    {
        return await Task.Run(() =>
        {
            long totalBytes = sizeMB * 1024 * 1024;
            int bufferSize = 1024 * 1024; // 1 MB buffer
            var buffer = new byte[bufferSize];
            var rng = new Random(42);
            rng.NextBytes(buffer);

            var sw = Stopwatch.StartNew();
            using (var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize, FileOptions.WriteThrough))
            {
                long written = 0;
                while (written < totalBytes)
                {
                    token.ThrowIfCancellationRequested();
                    int toWrite = (int)Math.Min(bufferSize, totalBytes - written);
                    fs.Write(buffer, 0, toWrite);
                    written += toWrite;
                    double pct = (double)written / totalBytes * 25; // 0-25%
                    ProgressChanged?.Invoke(pct, $"Writing: {UsbDriveInfo.FormatBytes(written)} / {UsbDriveInfo.FormatBytes(totalBytes)}");
                }
                fs.Flush(true);
            }
            sw.Stop();

            return (double)totalBytes / sw.Elapsed.TotalSeconds / (1024 * 1024);
        }, token);
    }

    private async Task<double> RunSequentialReadAsync(string filePath, long sizeMB, CancellationToken token)
    {
        return await Task.Run(() =>
        {
            long totalBytes = sizeMB * 1024 * 1024;
            int bufferSize = 1024 * 1024; // 1 MB buffer
            var buffer = new byte[bufferSize];

            // Flush OS cache
            GC.Collect();
            GC.WaitForPendingFinalizers();

            var sw = Stopwatch.StartNew();
            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.None, bufferSize, FileOptions.SequentialScan | (FileOptions)0x20000000 /* NoBuffering */))
            {
                long read = 0;
                int bytesRead;
                while ((bytesRead = fs.Read(buffer, 0, bufferSize)) > 0)
                {
                    token.ThrowIfCancellationRequested();
                    read += bytesRead;
                    double pct = 25 + (double)read / totalBytes * 25; // 25-50%
                    ProgressChanged?.Invoke(pct, $"Reading: {UsbDriveInfo.FormatBytes(read)} / {UsbDriveInfo.FormatBytes(totalBytes)}");
                }
            }
            sw.Stop();

            return (double)totalBytes / sw.Elapsed.TotalSeconds / (1024 * 1024);
        }, token);
    }

    private async Task<bool> VerifyIntegrityAsync(string filePath, long sizeMB, CancellationToken token)
    {
        return await Task.Run(() =>
        {
            ProgressChanged?.Invoke(50, "Verifying integrity...");

            // Rewrite file with known data
            long totalBytes = sizeMB * 1024 * 1024;
            int bufferSize = 1024 * 1024;
            var writeBuffer = new byte[bufferSize];

            using var sha = SHA256.Create();

            // Write with known pattern
            using (var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize, FileOptions.WriteThrough))
            {
                var rng = new Random(12345);
                long written = 0;
                while (written < totalBytes)
                {
                    token.ThrowIfCancellationRequested();
                    int toWrite = (int)Math.Min(bufferSize, totalBytes - written);
                    rng.NextBytes(writeBuffer.AsSpan(0, toWrite));
                    fs.Write(writeBuffer, 0, toWrite);
                    sha.TransformBlock(writeBuffer, 0, toWrite, null, 0);
                    written += toWrite;
                }
                fs.Flush(true);
            }
            sha.TransformFinalBlock([], 0, 0);
            byte[] writeHash = sha.Hash!;

            ProgressChanged?.Invoke(55, "Reading back for verification...");

            // Read back and hash
            using var sha2 = SHA256.Create();
            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.None, bufferSize, FileOptions.SequentialScan))
            {
                var readBuffer = new byte[bufferSize];
                int bytesRead;
                long totalRead = 0;
                while ((bytesRead = fs.Read(readBuffer, 0, bufferSize)) > 0)
                {
                    token.ThrowIfCancellationRequested();
                    sha2.TransformBlock(readBuffer, 0, bytesRead, null, 0);
                    totalRead += bytesRead;
                    double pct = 55 + (double)totalRead / totalBytes * 10; // 55-65%
                    ProgressChanged?.Invoke(pct, "Verifying...");
                }
            }
            sha2.TransformFinalBlock([], 0, 0);
            byte[] readHash = sha2.Hash!;

            return writeHash.SequenceEqual(readHash);
        }, token);
    }

    private async Task<(double mbps, double iops)> RunRandom4KWriteAsync(string filePath, CancellationToken token)
    {
        return await Task.Run(() =>
        {
            int blockSize = 4096;
            int iterations = 1000;
            long fileSize = 64L * 1024 * 1024; // 64 MB test file
            var buffer = new byte[blockSize];
            var rng = new Random(777);

            // Pre-create file
            using (var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write))
            {
                fs.SetLength(fileSize);
            }

            var sw = Stopwatch.StartNew();
            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Write, FileShare.None, blockSize, FileOptions.WriteThrough))
            {
                for (int i = 0; i < iterations; i++)
                {
                    token.ThrowIfCancellationRequested();
                    rng.NextBytes(buffer);
                    long offset = (long)(rng.NextDouble() * (fileSize - blockSize));
                    offset = offset / blockSize * blockSize; // align to 4K
                    fs.Seek(offset, SeekOrigin.Begin);
                    fs.Write(buffer, 0, blockSize);
                    if (i % 100 == 0)
                        ProgressChanged?.Invoke(65 + (double)i / iterations * 15, $"Random 4K Write: {i}/{iterations}");
                }
                fs.Flush(true);
            }
            sw.Stop();

            double totalMB = (double)iterations * blockSize / (1024 * 1024);
            double mbps = totalMB / sw.Elapsed.TotalSeconds;
            double iops = iterations / sw.Elapsed.TotalSeconds;

            return (mbps, iops);
        }, token);
    }

    private async Task<(double mbps, double iops)> RunRandom4KReadAsync(string filePath, CancellationToken token)
    {
        return await Task.Run(() =>
        {
            int blockSize = 4096;
            int iterations = 1000;
            long fileSize = new FileInfo(filePath).Length;
            var buffer = new byte[blockSize];
            var rng = new Random(888);

            var sw = Stopwatch.StartNew();
            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.None, blockSize, FileOptions.RandomAccess))
            {
                for (int i = 0; i < iterations; i++)
                {
                    token.ThrowIfCancellationRequested();
                    long offset = (long)(rng.NextDouble() * (fileSize - blockSize));
                    offset = offset / blockSize * blockSize;
                    fs.Seek(offset, SeekOrigin.Begin);
                    fs.Read(buffer, 0, blockSize);
                    if (i % 100 == 0)
                        ProgressChanged?.Invoke(80 + (double)i / iterations * 15, $"Random 4K Read: {i}/{iterations}");
                }
            }
            sw.Stop();

            double totalMB = (double)iterations * blockSize / (1024 * 1024);
            double mbps = totalMB / sw.Elapsed.TotalSeconds;
            double iops = iterations / sw.Elapsed.TotalSeconds;

            return (mbps, iops);
        }, token);
    }
}
