using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using DevPen.Models;

namespace DevPen.Services;

public class CapacityTestService
{
    public event Action<double, string>? ProgressChanged;
    public event Action<string>? StatusChanged;

    private CancellationTokenSource? _cts;

    public void Cancel() => _cts?.Cancel();

    /// <summary>
    /// Tests real capacity by writing blocks with known data and verifying integrity.
    /// Detects fake capacity drives that report more storage than physically available.
    /// </summary>
    public async Task<CapacityTestResult> RunTestAsync(
        string driveLetter,
        long blockSizeMB = 512,
        int maxBlocksToTest = 40,
        CancellationToken externalToken = default)
    {
        _cts = CancellationTokenSource.CreateLinkedTokenSource(externalToken);
        var token = _cts.Token;

        var result = new CapacityTestResult
        {
            BlockSizeBytes = blockSizeMB * 1024 * 1024,
            TestDate = DateTime.Now
        };

        string testDir = Path.Combine($"{driveLetter}:\\", "__devpen_capacity_test__");

        try
        {
            // Get reported capacity
            var driveInfo = new DriveInfo(driveLetter);
            result.ReportedCapacity = driveInfo.TotalSize;

            if (Directory.Exists(testDir))
                Directory.Delete(testDir, true);
            Directory.CreateDirectory(testDir);

            long blockSizeBytes = blockSizeMB * 1024 * 1024;
            long availableSpace = driveInfo.AvailableFreeSpace;
            int maxPossibleBlocks = (int)(availableSpace / blockSizeBytes);
            int blocksToTest = Math.Min(maxBlocksToTest, maxPossibleBlocks);

            if (blocksToTest < 2)
            {
                StatusChanged?.Invoke("Not enough free space for capacity test. Need at least 1 GB free.");
                result.IsFake = false;
                result.VerifiedCapacity = result.ReportedCapacity;
                return result;
            }

            StatusChanged?.Invoke($"Phase 1: Writing {blocksToTest} blocks of {blockSizeMB} MB ({blocksToTest * blockSizeMB / 1024.0:0.#} GB total)...");

            // Store hashes for reference block (block 0)
            string refFile = Path.Combine(testDir, "blk_0.dat");
            byte[] refHash = await WriteBlockAsync(refFile, 0, blockSizeBytes, token);
            result.BlockResults.Add(new CapacityBlockResult { BlockNumber = 0, Passed = true });

            ProgressChanged?.Invoke(1.0 / blocksToTest * 50, $"Block 0 written (reference)");

            bool fakeDetected = false;
            int lastGoodBlock = 0;

            // Write remaining blocks and verify reference after each
            for (int i = 1; i < blocksToTest; i++)
            {
                token.ThrowIfCancellationRequested();

                string blockFile = Path.Combine(testDir, $"blk_{i}.dat");

                // Write block
                var sw = Stopwatch.StartNew();
                await WriteBlockAsync(blockFile, i, blockSizeBytes, token);
                sw.Stop();
                double writeSpeed = blockSizeBytes / sw.Elapsed.TotalSeconds / (1024 * 1024);

                double writePct = (double)(i + 1) / blocksToTest * 50;
                ProgressChanged?.Invoke(writePct, $"Block {i} written ({(i + 1) * blockSizeMB / 1024.0:0.#} GB) - {writeSpeed:0.#} MB/s");
                StatusChanged?.Invoke($"Writing block {i + 1}/{blocksToTest} ({writeSpeed:0.#} MB/s)...");

                // Verify reference block 0 after each write
                var sw2 = Stopwatch.StartNew();
                byte[] checkHash = await ReadBlockHashAsync(refFile, token);
                sw2.Stop();
                double readSpeed = blockSizeBytes / sw2.Elapsed.TotalSeconds / (1024 * 1024);

                bool integrity = refHash.SequenceEqual(checkHash);

                result.BlockResults.Add(new CapacityBlockResult
                {
                    BlockNumber = i,
                    Passed = integrity,
                    WriteSpeedMBs = writeSpeed,
                    ReadSpeedMBs = readSpeed
                });

                if (!integrity)
                {
                    fakeDetected = true;
                    StatusChanged?.Invoke($"CORRUPTION DETECTED after writing block {i}! Reference block was overwritten.");
                    ProgressChanged?.Invoke(writePct, $"CORRUPTION at block {i}!");
                    break;
                }

                lastGoodBlock = i;
            }

            // Phase 2: Verify ALL written blocks
            if (!fakeDetected)
            {
                StatusChanged?.Invoke("Phase 2: Verifying all blocks...");

                for (int i = 0; i <= lastGoodBlock; i++)
                {
                    token.ThrowIfCancellationRequested();

                    string blockFile = Path.Combine(testDir, $"blk_{i}.dat");
                    byte[] expectedHash = ComputeExpectedHash(i, blockSizeBytes);
                    byte[] actualHash = await ReadBlockHashAsync(blockFile, token);

                    bool ok = expectedHash.SequenceEqual(actualHash);
                    if (!ok)
                    {
                        fakeDetected = true;
                        result.BlockResults[i] = new CapacityBlockResult
                        {
                            BlockNumber = i,
                            Passed = false
                        };
                        StatusChanged?.Invoke($"Block {i} FAILED verification!");
                    }

                    double verifyPct = 50 + (double)(i + 1) / (lastGoodBlock + 1) * 50;
                    ProgressChanged?.Invoke(verifyPct, $"Verifying block {i + 1}/{lastGoodBlock + 1}: {(ok ? "OK" : "FAILED")}");
                }
            }

            result.BlocksTested = result.BlockResults.Count;
            result.BlocksPassed = result.BlockResults.Count(b => b.Passed);
            result.BlocksFailed = result.BlockResults.Count(b => !b.Passed);
            result.IsFake = fakeDetected;

            if (fakeDetected)
            {
                int firstFailure = result.BlockResults.FindIndex(b => !b.Passed);
                result.VerifiedCapacity = firstFailure * blockSizeBytes;
                StatusChanged?.Invoke($"FAKE CAPACITY DETECTED! Real capacity estimated: ~{UsbDriveInfo.FormatBytes(result.VerifiedCapacity)}");
            }
            else
            {
                result.VerifiedCapacity = (lastGoodBlock + 1) * blockSizeBytes;
                long verified = result.VerifiedCapacity;
                StatusChanged?.Invoke($"Capacity verified up to {UsbDriveInfo.FormatBytes(verified)}. No corruption detected.");
            }

            ProgressChanged?.Invoke(100, "Capacity test complete");
        }
        finally
        {
            try
            {
                if (Directory.Exists(testDir))
                    Directory.Delete(testDir, true);
            }
            catch { /* best effort cleanup */ }
        }

        return result;
    }

    private async Task<byte[]> WriteBlockAsync(string filePath, int blockIndex, long blockSize, CancellationToken token)
    {
        return await Task.Run(() =>
        {
            int bufferSize = 4 * 1024 * 1024; // 4MB write buffer
            var buffer = new byte[bufferSize];
            var rng = new Random(blockIndex * 77777 + 12345);

            using var sha = SHA256.Create();
            using var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize, FileOptions.WriteThrough);

            long written = 0;
            while (written < blockSize)
            {
                token.ThrowIfCancellationRequested();
                int toWrite = (int)Math.Min(bufferSize, blockSize - written);
                rng.NextBytes(buffer.AsSpan(0, toWrite));
                fs.Write(buffer, 0, toWrite);
                sha.TransformBlock(buffer, 0, toWrite, null, 0);
                written += toWrite;
            }
            fs.Flush(true);

            sha.TransformFinalBlock([], 0, 0);
            return sha.Hash!;
        }, token);
    }

    private async Task<byte[]> ReadBlockHashAsync(string filePath, CancellationToken token)
    {
        return await Task.Run(() =>
        {
            using var sha = SHA256.Create();
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 4 * 1024 * 1024);

            var buffer = new byte[4 * 1024 * 1024];
            int bytesRead;
            while ((bytesRead = fs.Read(buffer, 0, buffer.Length)) > 0)
            {
                token.ThrowIfCancellationRequested();
                sha.TransformBlock(buffer, 0, bytesRead, null, 0);
            }

            sha.TransformFinalBlock([], 0, 0);
            return sha.Hash!;
        }, token);
    }

    private byte[] ComputeExpectedHash(int blockIndex, long blockSize)
    {
        int bufferSize = 4 * 1024 * 1024;
        var buffer = new byte[bufferSize];
        var rng = new Random(blockIndex * 77777 + 12345);

        using var sha = SHA256.Create();
        long processed = 0;
        while (processed < blockSize)
        {
            int toProcess = (int)Math.Min(bufferSize, blockSize - processed);
            rng.NextBytes(buffer.AsSpan(0, toProcess));
            sha.TransformBlock(buffer, 0, toProcess, null, 0);
            processed += toProcess;
        }
        sha.TransformFinalBlock([], 0, 0);
        return sha.Hash!;
    }
}
