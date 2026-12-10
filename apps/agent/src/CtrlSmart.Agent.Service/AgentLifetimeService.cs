using CtrlSmart.Agent.Core;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CtrlSmart.Agent.Service;

/// <summary>Records the service starting and stopping, with the agent version.</summary>
internal sealed partial class AgentLifetimeService(ILogger<AgentLifetimeService> logger) : IHostedService
{
    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken)
    {
        LogStarted(logger, AgentVersion.Current, Environment.ProcessId);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken)
    {
        LogStopping(logger);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "CtrlSmart agent service started (version {AgentVersion}, pid {ProcessId})")]
    private static partial void LogStarted(ILogger logger, string agentVersion, int processId);

    [LoggerMessage(Level = LogLevel.Information, Message = "CtrlSmart agent service stopping")]
    private static partial void LogStopping(ILogger logger);
}
