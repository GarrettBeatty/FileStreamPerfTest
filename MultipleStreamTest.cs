using System;
using System.IO;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Diagnostics;

public class MultipleStreamTest
{
    public async Task<TestResult> RunTestAsync(string filePath, int partCount, int partSize)
    {
        // Create test data once
        byte[] testData = CreateTestData(partSize);
        
        var stopwatch = Stopwatch.StartNew();
        var tasks = new List<Task>();
        var partTimes = new List<double>();
        var lockObject = new object();

        // Launch concurrent tasks, each with its own FileStream
        for (int i = 0; i < partCount; i++)
        {
            int partNumber = i;
            tasks.Add(Task.Run(async () =>
            {
                var partStopwatch = Stopwatch.StartNew();
                
                // Each part opens its own FileStream to the same file
                using var fs = new FileStream(
                    filePath, 
                    FileMode.OpenOrCreate, 
                    FileAccess.Write, 
                    FileShare.ReadWrite,
                    bufferSize: 64 * 1024, // 64KB buffer
                    useAsync: true
                );

                // Calculate offset for this part
                long offset = partNumber * partSize;
                fs.Seek(offset, SeekOrigin.Begin);
                
                // Write the part data
                await fs.WriteAsync(testData, 0, partSize);
                await fs.FlushAsync();
                
                partStopwatch.Stop();
                
                lock (lockObject)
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
            FileHandlesPeak = partCount // Each part had its own handle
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

// Extension method for Average calculation
public static class EnumerableExtensions
{
    public static double Average(this IEnumerable<double> values)
    {
        double sum = 0;
        int count = 0;
        foreach (var value in values)
        {
            sum += value;
            count++;
        }
        return count > 0 ? sum / count : 0;
    }
}
