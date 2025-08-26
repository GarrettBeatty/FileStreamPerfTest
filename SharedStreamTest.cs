using System;
using System.IO;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Diagnostics;

public class SharedStreamTest
{
    public async Task<TestResult> RunTestAsync(string filePath, int partCount, int partSize)
    {
        // Create test data once
        byte[] testData = CreateTestData(partSize);
        
        var stopwatch = Stopwatch.StartNew();
        var tasks = new List<Task>();
        var partTimes = new List<double>();
        var partTimesLock = new object();
        
        // Single shared FileStream with synchronization
        using var sharedFs = new FileStream(
            filePath, 
            FileMode.Create, 
            FileAccess.Write, 
            FileShare.Read,
            bufferSize: 64 * 1024, // 64KB buffer
            useAsync: true
        );
        
        var streamLock = new object();

        // Launch concurrent tasks, all using the shared FileStream
        for (int i = 0; i < partCount; i++)
        {
            int partNumber = i;
            tasks.Add(Task.Run(async () =>
            {
                var partStopwatch = Stopwatch.StartNew();
                
                // Calculate offset for this part
                long offset = partNumber * partSize;
                
                // Synchronize access to the shared FileStream
                lock (streamLock)
                {
                    sharedFs.Seek(offset, SeekOrigin.Begin);
                    // Note: WriteAsync is inherently not thread-safe even with lock
                    // In real implementation, this would need full synchronous write
                    // or more sophisticated async coordination
                    sharedFs.Write(testData, 0, partSize);
                    sharedFs.Flush();
                }
                
                partStopwatch.Stop();
                
                lock (partTimesLock)
                {
                    partTimes.Add(partStopwatch.Elapsed.TotalMilliseconds);
                }
            }));
        }

        // Wait for all parts to complete
        await Task.WhenAll(tasks);
        stopwatch.Stop();

        // Calculate metrics
        long totalBytes = (long)partCount * partSize;
        double totalTimeMs = stopwatch.Elapsed.TotalMilliseconds;
        double throughputMBps = (totalBytes / (1024.0 * 1024.0)) / (totalTimeMs / 1000.0);
        double averageLatencyMs = partTimes.Count > 0 ? partTimes.Average() : 0;

        return new TestResult
        {
            ThroughputMBps = throughputMBps,
            TotalTimeMs = totalTimeMs,
            AverageLatencyMs = averageLatencyMs,
            TotalBytesWritten = totalBytes,
            FileHandlesPeak = 1 // Only one shared handle
        };
    }

    private byte[] CreateTestData(int size)
    {
        byte[] data = new byte[size];
        // Fill with pattern that's compressible but not all zeros
        for (int i = 0; i < size; i++)
        {
            data[i] = (byte)(i % 256);
        }
        return data;
    }
}
