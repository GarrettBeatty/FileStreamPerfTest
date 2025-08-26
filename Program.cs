using System;
using System.IO;
using System.Threading.Tasks;

class Program
{
    static async Task Main(string[] args)
    {
        Console.WriteLine("=== FileStream Performance Comparison Test ===");
        Console.WriteLine($"Operating System: {Environment.OSVersion}");
        Console.WriteLine($"Processor Count: {Environment.ProcessorCount}");
        Console.WriteLine();

        CleanupTestFiles();

        try
        {
            // Test configurations - All using 8MB parts (realistic AWS S3 multipart size)
            var testConfigs = new[]
            {
                new TestConfig { PartCount = 5, PartSizeMB = 8, Name = "Low Concurrency (5 parts x 8MB)" },
                new TestConfig { PartCount = 10, PartSizeMB = 8, Name = "Medium Concurrency (10 parts x 8MB)" },
                new TestConfig { PartCount = 25, PartSizeMB = 8, Name = "High Concurrency (25 parts x 8MB)" },
                new TestConfig { PartCount = 50, PartSizeMB = 8, Name = "Very High Concurrency (50 parts x 8MB)" },
                new TestConfig { PartCount = 100, PartSizeMB = 8, Name = "Extreme Concurrency (100 parts x 8MB)" }
            };

            Console.WriteLine("📊 Performance Comparison Results:");
            Console.WriteLine();
            Console.WriteLine($"{"Test Scenario",-40} {"Multiple Streams",-20} {"Shared Stream",-20} {"Winner",-15} {"Improvement",-15}");
            Console.WriteLine(new string('=', 110));

            foreach (var config in testConfigs)
            {
                Console.WriteLine($"\n🔍 Running: {config.Name}");
                
                // Test Multiple FileStreams approach
                var multipleResult = await TestMultipleStreams(config);
                await Task.Delay(1000); // Let system settle
                
                // Test Shared FileStream approach  
                var sharedResult = await TestSharedStream(config);
                await Task.Delay(1000); // Let system settle

                // Compare results
                PrintComparison(config.Name, multipleResult, sharedResult);
            }

            Console.WriteLine();
            Console.WriteLine("📋 Summary:");
            Console.WriteLine("- Multiple FileStreams: Each part opens its own FileStream handle");
            Console.WriteLine("- Shared FileStream: Single FileStream with lock-based synchronization");
            Console.WriteLine("- Winner determined by higher throughput (MB/s)");
            Console.WriteLine("- File handle limits typically start affecting performance around 50+ concurrent streams");

        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Test failed: {ex.Message}");
            Console.WriteLine(ex.StackTrace);
        }
        finally
        {
            CleanupTestFiles();
        }
    }

    static async Task<TestResult> TestMultipleStreams(TestConfig config)
    {
        string testFile = $"multiple_streams_{config.PartCount}parts.dat";
        var tester = new MultipleStreamTest();
        
        var result = await tester.RunTestAsync(testFile, config.PartCount, config.PartSizeMB * 1024 * 1024);
        
        Console.WriteLine($"  Multiple Streams: {result.ThroughputMBps:F1} MB/s, {result.TotalTimeMs:F0}ms total");
        return result;
    }

    static async Task<TestResult> TestSharedStream(TestConfig config)
    {
        string testFile = $"shared_stream_{config.PartCount}parts.dat";
        var tester = new SharedStreamTest();
        
        var result = await tester.RunTestAsync(testFile, config.PartCount, config.PartSizeMB * 1024 * 1024);
        
        Console.WriteLine($"  Shared Stream: {result.ThroughputMBps:F1} MB/s, {result.TotalTimeMs:F0}ms total");
        return result;
    }

    static void PrintComparison(string testName, TestResult multiple, TestResult shared)
    {
        bool sharedWins = shared.ThroughputMBps > multiple.ThroughputMBps;
        string winner = sharedWins ? "Shared" : "Multiple";
        
        double improvement = sharedWins 
            ? ((shared.ThroughputMBps / multiple.ThroughputMBps) - 1) * 100
            : ((multiple.ThroughputMBps / shared.ThroughputMBps) - 1) * 100;

        Console.WriteLine($"{testName,-40} {multiple.ThroughputMBps + " MB/s",-20} {shared.ThroughputMBps + " MB/s",-20} {winner,-15} {improvement:F1}%");
    }

    static void CleanupTestFiles()
    {
        var patterns = new[] { "multiple_streams_*.dat", "shared_stream_*.dat" };
        
        foreach (var pattern in patterns)
        {
            try
            {
                var files = Directory.GetFiles(".", pattern.Replace("*", "*"));
                foreach (var file in files)
                {
                    File.Delete(file);
                }
            }
            catch { /* Best effort cleanup */ }
        }
    }
}

public class TestConfig
{
    public int PartCount { get; set; }
    public int PartSizeMB { get; set; }
    public string Name { get; set; } = "";
}

public class TestResult
{
    public double ThroughputMBps { get; set; }
    public double TotalTimeMs { get; set; }
    public double AverageLatencyMs { get; set; }
    public long TotalBytesWritten { get; set; }
    public int FileHandlesPeak { get; set; }
}
