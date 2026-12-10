using CtrlSmart.Agent.Core;
using Microsoft.Extensions.Logging;

namespace CtrlSmart.Agent.Service.Tests;

public sealed class AgentLifetimeServiceTests
{
    [Fact]
    public async Task StartAsync_LogsStartedWithVersion()
    {
        var logger = new RecordingLogger<AgentLifetimeService>();
        var service = new AgentLifetimeService(logger);

        await service.StartAsync(TestContext.Current.CancellationToken);

        var (level, message) = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Information, level);
        Assert.Contains("started", message, StringComparison.Ordinal);
        Assert.Contains(AgentVersion.Current, message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StopAsync_LogsStopping()
    {
        var logger = new RecordingLogger<AgentLifetimeService>();
        var service = new AgentLifetimeService(logger);

        await service.StopAsync(TestContext.Current.CancellationToken);

        Assert.Contains("stopping", Assert.Single(logger.Entries).Message, StringComparison.Ordinal);
    }
}
