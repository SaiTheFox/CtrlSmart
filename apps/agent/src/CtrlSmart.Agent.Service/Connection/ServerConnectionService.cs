using System.Net.WebSockets;
using CtrlSmart.Agent.Core.Configuration;
using CtrlSmart.Agent.Core.Credentials;
using CtrlSmart.Agent.Protocol;
using CtrlSmart.Agent.Protocol.Messages;
using CtrlSmart.Agent.Service.Identity;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CtrlSmart.Agent.Service.Connection;

/// <summary>
/// Keeps the agent connected (brief §3.1, §8.2): connect with the device credentials, say
/// hello, heartbeat, dispatch messages, and reconnect with backoff. A 401 stops it for good:
/// the device was revoked or its secret is wrong, and retrying cannot fix that.
/// </summary>
internal sealed partial class ServerConnectionService(
    AgentConfig config,
    ICredentialStore credentialStore,
    MessageDispatcher dispatcher,
    ServerChannel channel,
    ReconnectPolicy reconnectPolicy,
    TimeProvider timeProvider,
    ILogger<ServerConnectionService> logger) : BackgroundService
{
    /// <summary>How long the server has to answer <c>agent.hello</c>.</summary>
    internal static readonly TimeSpan HandshakeTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Heartbeats missed before the connection is treated as dead (as the server does).</summary>
    internal const int MissedHeartbeatsBeforeStale = 3;

    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(2);

    private enum ConnectionOutcome
    {
        Unauthorized,
        Failed,
        EndedAfterWelcome,
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var credentials = LoadCredentials();
        if (credentials is null)
        {
            return;
        }

        var consecutiveFailures = 0;
        while (!stoppingToken.IsCancellationRequested)
        {
            var outcome = await ConnectAndRunAsync(credentials, stoppingToken).ConfigureAwait(false);
            if (outcome == ConnectionOutcome.Unauthorized)
            {
                LogReEnrollmentRequired(logger);
                return;
            }

            consecutiveFailures = outcome == ConnectionOutcome.EndedAfterWelcome ? 0 : consecutiveFailures + 1;
            var delay = reconnectPolicy.NextDelay(consecutiveFailures);
            LogReconnecting(logger, delay.TotalSeconds, consecutiveFailures);
            try
            {
                await Task.Delay(delay, timeProvider, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private DeviceCredentials? LoadCredentials()
    {
        try
        {
            var credentials = credentialStore.Load();
            if (credentials is null)
            {
                LogNotEnrolled(logger);
            }

            return credentials;
        }
        catch (CredentialStoreException exception)
        {
            LogCredentialsUnusable(logger, exception.Message);
            return null;
        }
    }

    private async Task<ConnectionOutcome> ConnectAndRunAsync(DeviceCredentials credentials, CancellationToken stoppingToken)
    {
        using var socket = new AgentSocket();
        var welcomed = false;
        try
        {
            if (!await socket.ConnectAsync(AgentEndpoints.Connect(config.ServerUrl), credentials.AuthorizationHeaderValue, stoppingToken)
                    .ConfigureAwait(false))
            {
                return ConnectionOutcome.Unauthorized;
            }

            var heartbeatInterval = await HandshakeAsync(socket, stoppingToken).ConfigureAwait(false);
            if (heartbeatInterval is null)
            {
                return ConnectionOutcome.Failed;
            }

            welcomed = true;
            LogConnected(logger, credentials.DeviceId, heartbeatInterval.Value.TotalSeconds);
            channel.Attach(socket);
            try
            {
                await RunConnectedAsync(socket, heartbeatInterval.Value, stoppingToken).ConfigureAwait(false);
            }
            finally
            {
                channel.Detach();
            }

            return ConnectionOutcome.EndedAfterWelcome;
        }
        catch (Exception exception) when (exception is WebSocketException or InvalidDataException or OperationCanceledException)
        {
            if (stoppingToken.IsCancellationRequested)
            {
                await CloseQuietlyAsync(socket).ConfigureAwait(false);
                return ConnectionOutcome.Failed;
            }

            LogConnectionLost(logger, exception.Message);
            // A connection that got as far as the welcome proves the server and credentials work,
            // so the backoff starts over rather than growing.
            return welcomed ? ConnectionOutcome.EndedAfterWelcome : ConnectionOutcome.Failed;
        }
    }

    /// <summary>Sends <c>agent.hello</c> and waits for <c>server.welcome</c>; returns the heartbeat interval.</summary>
    private async Task<TimeSpan?> HandshakeAsync(AgentSocket socket, CancellationToken stoppingToken)
    {
        await socket.SendTextAsync(
            MessageWriter.Write(MessageTypes.AgentHello, DeviceIdentity.Read(), ProtocolJsonContext.Default.AgentHelloPayload),
            stoppingToken).ConfigureAwait(false);

        using var timeout = new CancellationTokenSource(HandshakeTimeout, timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, timeout.Token);
        var frame = await socket.ReceiveTextAsync(linked.Token).ConfigureAwait(false);
        var result = frame is null ? null : MessageParser.Parse(frame);
        if (result?.Payload is not ServerWelcomePayload welcome || welcome.HeartbeatIntervalSec <= 0)
        {
            LogBadHandshake(logger);
            return null;
        }

        return TimeSpan.FromSeconds(welcome.HeartbeatIntervalSec);
    }

    private async Task RunConnectedAsync(AgentSocket socket, TimeSpan heartbeatInterval, CancellationToken stoppingToken)
    {
        using var connectionScope = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var heartbeat = SendHeartbeatsAsync(socket, heartbeatInterval, connectionScope.Token);
        try
        {
            await ReceiveUntilClosedAsync(socket, heartbeatInterval * MissedHeartbeatsBeforeStale, connectionScope.Token)
                .ConfigureAwait(false);
        }
        finally
        {
            await connectionScope.CancelAsync().ConfigureAwait(false);
            await heartbeat.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            if (stoppingToken.IsCancellationRequested)
            {
                await CloseQuietlyAsync(socket).ConfigureAwait(false);
            }
        }
    }

    private async Task SendHeartbeatsAsync(AgentSocket socket, TimeSpan interval, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(interval, timeProvider);
        while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
        {
            await socket.SendTextAsync(Heartbeat.Ping, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Reads until the server closes. Any frame (including <c>pong</c>) resets the stale timer;
    /// if it fires, the connection is dead even though TCP has not noticed yet.
    /// </summary>
    private async Task ReceiveUntilClosedAsync(AgentSocket socket, TimeSpan staleAfter, CancellationToken cancellationToken)
    {
        using var staleTimer = new CancellationTokenSource(staleAfter, timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, staleTimer.Token);
        while (await socket.ReceiveTextAsync(linked.Token).ConfigureAwait(false) is { } frame)
        {
            staleTimer.CancelAfter(staleAfter);
            if (frame != Heartbeat.Pong)
            {
                await HandleFrameAsync(socket, frame, cancellationToken).ConfigureAwait(false);
            }
        }

        LogServerClosed(logger);
    }

    private async Task HandleFrameAsync(AgentSocket socket, string frame, CancellationToken cancellationToken)
    {
        var result = MessageParser.Parse(frame);
        switch (result.Outcome)
        {
            case ParseOutcome.Ok when result.Envelope is not null && result.Payload is not null:
                await dispatcher.DispatchAsync(new InboundMessage(result.Envelope, result.Payload), cancellationToken)
                    .ConfigureAwait(false);
                break;
            case ParseOutcome.UnknownType:
                LogUnknownType(logger, result.Envelope?.Type ?? "?");
                break;
            default:
                LogInvalidMessage(logger, result.RefId);
                await socket.SendTextAsync(
                    MessageWriter.Write(
                        MessageTypes.Error,
                        new ErrorPayload(ProtocolErrorCodes.InvalidMessage, "Message failed validation.", result.RefId),
                        ProtocolJsonContext.Default.ErrorPayload),
                    cancellationToken).ConfigureAwait(false);
                break;
        }
    }

    private async Task CloseQuietlyAsync(AgentSocket socket)
    {
        using var timeout = new CancellationTokenSource(CloseTimeout, timeProvider);
        try
        {
            await socket.CloseAsync("service stopping", timeout.Token).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is WebSocketException or OperationCanceledException)
        {
            // Best effort: if the close handshake fails, the server's staleness check takes over.
            LogCloseFailed(logger, exception.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Not enrolled: no credentials found. Run 'enroll' (the install script does this).")]
    private static partial void LogNotEnrolled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Device credentials are unusable: {Reason}")]
    private static partial void LogCredentialsUnusable(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "The server rejected the device credentials (401): re-enrollment required. Not retrying.")]
    private static partial void LogReEnrollmentRequired(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Connected as device {DeviceId}; heartbeat every {HeartbeatSeconds} s")]
    private static partial void LogConnected(ILogger logger, Guid deviceId, double heartbeatSeconds);

    [LoggerMessage(Level = LogLevel.Information, Message = "Reconnecting in {DelaySeconds:F1} s ({ConsecutiveFailures} consecutive failures)")]
    private static partial void LogReconnecting(ILogger logger, double delaySeconds, int consecutiveFailures);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Connection lost: {Reason}")]
    private static partial void LogConnectionLost(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The server did not answer agent.hello with a valid server.welcome")]
    private static partial void LogBadHandshake(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "The server closed the connection")]
    private static partial void LogServerClosed(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Unknown message type {MessageType}; ignored")]
    private static partial void LogUnknownType(ILogger logger, string messageType);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Invalid message from the server (refId {RefId}); replied with an error")]
    private static partial void LogInvalidMessage(ILogger logger, Guid? refId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Clean close failed: {Reason}")]
    private static partial void LogCloseFailed(ILogger logger, string reason);
}
