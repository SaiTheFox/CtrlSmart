using System.Text.Json;
using CtrlSmart.Agent.Core.Logging;

namespace CtrlSmart.Agent.Core.Tests.Logging;

public sealed class AgentLoggingTests : IDisposable
{
    private readonly string _logDirectory = Path.Combine(Path.GetTempPath(), "ctrlsmart-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_logDirectory))
        {
            Directory.Delete(_logDirectory, recursive: true);
        }
    }

    [Fact]
    public void CreateLogger_WritesJsonLinesToPrefixedDailyFile()
    {
        using (var logger = AgentLogging.CreateLogger(_logDirectory, "service", writeToConsole: false))
        {
            logger.Information("Agent {State}", "started");
        }

        var file = Assert.Single(Directory.GetFiles(_logDirectory, "service-*.log"));
        using var entry = JsonDocument.Parse(File.ReadAllLines(file).Single());
        var root = entry.RootElement;
        Assert.Equal("Agent \"started\"", root.GetProperty("RenderedMessage").GetString());
        Assert.Equal("started", root.GetProperty("Properties").GetProperty("State").GetString());
        Assert.Equal("service", root.GetProperty("Properties").GetProperty("component").GetString());
    }
}
