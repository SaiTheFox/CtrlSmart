using CtrlSmart.Agent.Protocol;
using CtrlSmart.Agent.Protocol.Messages;
using CtrlSmart.Agent.Service.Connection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CtrlSmart.Agent.Service.Sessions;

/// <summary>
/// Owns the agent's one screen session at a time (brief §8.2): starts a
/// <see cref="HelperSession"/> for each <c>session.request</c>, routes that session's signaling
/// to it, and ends it when the server says so, the connection drops, or the service stops.
/// </summary>
internal sealed partial class SessionCoordinator(
    IHelperLauncher launcher,
    IServerChannel server,
    SessionCommandRunner commands,
    ILogger<SessionCoordinator> logger) : IMessageHandler, IHostedService
{
    private readonly Lock _gate = new();
    private HelperSession? _active;

    /// <inheritdoc />
    public IReadOnlyCollection<string> MessageTypes { get; } =
    [
        Protocol.MessageTypes.SessionRequest,
        Protocol.MessageTypes.SessionEnd,
        Protocol.MessageTypes.SessionControl,
        Protocol.MessageTypes.SessionCommand,
        Protocol.MessageTypes.SignalAnswer,
        Protocol.MessageTypes.SignalIce,
    ];

    /// <inheritdoc />
    public Task HandleAsync(InboundMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        var envelope = message.Envelope;
        if (envelope.Type == Protocol.MessageTypes.SessionRequest)
        {
            return StartAsync(envelope, cancellationToken);
        }

        var session = ActiveSession(envelope.SessionId);
        if (session is null)
        {
            LogNoSuchSession(logger, envelope.Type, envelope.SessionId);
            return Task.CompletedTask;
        }

        switch (message.Payload)
        {
            case SessionEndPayload end:
                return session.EndAsync(end.Reason, cancellationToken);
            case SessionCommandPayload command:
                return commands.RunAsync(session, envelope, command, cancellationToken);
            case SessionControlPayload control:
                session.ControlEnabled = control.Enabled;
                return session.ForwardToHelperAsync(envelope, cancellationToken);
            default:
                return session.ForwardToHelperAsync(envelope, cancellationToken);
        }
    }

    /// <inheritdoc />
    Task IHostedService.StartAsync(CancellationToken cancellationToken)
    {
        server.Disconnected += OnDisconnected;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    async Task IHostedService.StopAsync(CancellationToken cancellationToken)
    {
        server.Disconnected -= OnDisconnected;
        HelperSession? session;
        lock (_gate)
        {
            session = _active;
            _active = null;
        }

        if (session is not null)
        {
            await session.EndAsync(SessionEndReasons.AgentClosed, cancellationToken).ConfigureAwait(false);
            await session.DisposeAsync().AsTask().WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task StartAsync(Envelope request, CancellationToken cancellationToken)
    {
        HelperSession? started = null;
        HelperSession? finished = null;
        lock (_gate)
        {
            if (_active is null || _active.Completion.IsCompleted)
            {
                finished = _active;
                started = _active = HelperSession.Start(request, launcher, server, logger);
            }
        }

        if (finished is not null)
        {
            await finished.DisposeAsync().ConfigureAwait(false);
        }

        if (started is null)
        {
            // The server allows one session per device too, so this only happens if a previous
            // helper is still shutting down.
            LogBusy(logger, request.SessionId);
            var rejected = MessageWriter.Write(
                Protocol.MessageTypes.SessionRejected,
                new SessionRejectedPayload(SessionRejectedReasons.Busy),
                ProtocolJsonContext.Default.SessionRejectedPayload,
                request.SessionId);
            await server.TrySendAsync(rejected, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>The running session, if any, and (when given) only if it has that id.</summary>
    private HelperSession? ActiveSession(Guid? sessionId)
    {
        lock (_gate)
        {
            return _active is { Completion.IsCompleted: false } active && (sessionId is null || active.SessionId == sessionId)
                ? active
                : null;
        }
    }

    private void OnDisconnected(object? sender, EventArgs e)
    {
        // The server has already told the viewer (agent_closed); stop the helper. Event handlers
        // cannot be awaited, so the end runs on its own and the session tracks its completion.
        if (ActiveSession(sessionId: null) is { } session)
        {
            _ = session.EndAsync(SessionEndReasons.AgentClosed, CancellationToken.None);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Session {SessionId}: rejected as busy, a previous helper is still running")]
    private static partial void LogBusy(ILogger logger, Guid? sessionId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "{MessageType} for session {SessionId}, which is not active; ignored")]
    private static partial void LogNoSuchSession(ILogger logger, string messageType, Guid? sessionId);
}
