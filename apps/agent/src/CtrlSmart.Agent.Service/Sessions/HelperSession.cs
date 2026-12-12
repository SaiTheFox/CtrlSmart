using System.Text.Json;
using CtrlSmart.Agent.Core.Ipc;
using CtrlSmart.Agent.Protocol;
using CtrlSmart.Agent.Protocol.Messages;
using CtrlSmart.Agent.Service.Connection;
using Microsoft.Extensions.Logging;

namespace CtrlSmart.Agent.Service.Sessions;

/// <summary>
/// One screen session on the agent side (brief §8.2): launch the helper, hand it the request,
/// wait for <c>ipc.ready</c>, report <c>session.accepted</c>, then relay signaling both ways
/// until either side ends it. Exactly one terminal message (<c>session.rejected</c> or
/// <c>session.end</c>) reaches the server, and only if the server did not end the session itself.
/// Disposing it ends the session and waits for the helper to be gone.
/// </summary>
internal sealed partial class HelperSession : IAsyncDisposable
{
    /// <summary>How long the helper has to report ready after connecting (brief §8.2: 10 s).</summary>
    internal static readonly TimeSpan ReadyTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Message types the helper may send once ready; everything else is dropped.</summary>
    private static readonly HashSet<string> HelperRelayedTypes =
        [MessageTypes.SignalOffer, MessageTypes.SignalIce, MessageTypes.SessionEnd];

    private readonly IHelperLauncher _launcher;
    private readonly IServerChannel _server;
    private readonly ILogger _logger;
    private readonly CancellationTokenSource _stop = new();
    private readonly Lock _stopGate = new();
    private bool _disposed;
    private IHelperConnection? _connection;
    private bool _accepted;
    private int _finished;
    private volatile bool _controlEnabled;

    private HelperSession(Guid sessionId, IHelperLauncher launcher, IServerChannel server, ILogger logger)
    {
        SessionId = sessionId;
        _launcher = launcher;
        _server = server;
        _logger = logger;
        Completion = Task.CompletedTask;
    }

    /// <summary>The session this helper serves.</summary>
    public Guid SessionId { get; }

    /// <summary>
    /// Whether the technician has control, as the last <c>session.control</c> said (ADR-0009).
    /// <c>session.command</c> is only run while it is on (ADR-0012).
    /// </summary>
    public bool ControlEnabled
    {
        get => _controlEnabled;
        set => _controlEnabled = value;
    }

    /// <summary>Completes when the session is over and the helper has exited.</summary>
    public Task Completion { get; private set; }

    /// <summary>Starts a session for <paramref name="request"/> in the background.</summary>
    public static HelperSession Start(Envelope request, IHelperLauncher launcher, IServerChannel server, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(request);
        var session = new HelperSession(request.SessionId!.Value, launcher, server, logger);
        session.Completion = session.RunAsync(Serialize(request));
        return session;
    }

    /// <summary>
    /// Passes a server message for this session (<c>signal.answer</c>, <c>signal.ice</c>,
    /// <c>session.control</c>, <c>session.command</c> <c>lock</c>) to the helper.
    /// </summary>
    public async Task ForwardToHelperAsync(Envelope message, CancellationToken cancellationToken)
    {
        var connection = Volatile.Read(ref _connection);
        if (connection is null || Volatile.Read(ref _finished) != 0)
        {
            return;
        }

        try
        {
            await connection.SendAsync(Serialize(message), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            // The pipe is gone; the receive side notices too and ends the session.
            LogHelperSendFailed(_logger, SessionId, exception.Message);
        }
    }

    /// <summary>
    /// Ends the session from the server side (<c>session.end</c>, lost connection, service stop):
    /// tells the helper why, then stops. Nothing more is sent to the server for this session.
    /// </summary>
    public async Task EndAsync(string reason, CancellationToken cancellationToken)
    {
        var connection = Volatile.Read(ref _connection);
        var wasRunning = Interlocked.Exchange(ref _finished, 1) == 0;
        if (wasRunning && connection is not null)
        {
            var end = MessageWriter.Write(
                MessageTypes.SessionEnd, new SessionEndPayload(reason), ProtocolJsonContext.Default.SessionEndPayload, SessionId);
            try
            {
                await connection.SendAsync(end, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is IOException or ObjectDisposedException)
            {
                LogHelperSendFailed(_logger, SessionId, exception.Message);
            }
        }

        // Closing the pipe is the helper's cue to exit even if it missed the message.
        RequestStop();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        RequestStop();
        await Completion.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        lock (_stopGate)
        {
            _disposed = true;
        }

        _stop.Dispose();
    }

    /// <summary>Cancels the run loop; safe to call at any time, including after disposal.</summary>
    private void RequestStop()
    {
        lock (_stopGate)
        {
            if (!_disposed)
            {
                _stop.Cancel();
            }
        }
    }

    private async Task RunAsync(string request)
    {
        try
        {
            var launch = await _launcher.LaunchAsync(SessionId, _stop.Token).ConfigureAwait(false);
            if (launch is HelperNotLaunched notLaunched)
            {
                await FinishAsync(notLaunched.RejectedReason, SessionEndReasons.Error).ConfigureAwait(false);
                return;
            }

            var connection = ((HelperLaunched)launch).Connection;
            Volatile.Write(ref _connection, connection);
            await using (connection.ConfigureAwait(false))
            {
                await connection.SendAsync(request, _stop.Token).ConfigureAwait(false);
                if (await WaitForReadyAsync(connection).ConfigureAwait(false) is { } display)
                {
                    await AcceptAsync(display).ConfigureAwait(false);
                    await RelayFromHelperAsync(connection).ConfigureAwait(false);
                }

                // The helper closed, failed to get ready, or the session was ended: if the server
                // has not been told yet, it was a failure.
                await FinishAsync(SessionRejectedReasons.HelperFailed, SessionEndReasons.Error).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
            // Ended through EndAsync; the server already knows.
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // This is the top of a background task: an exception escaping it would be lost and
            // leave the viewer waiting, so every failure ends the session with an answer.
            LogSessionFailed(_logger, exception, SessionId);
            await FinishAsync(SessionRejectedReasons.HelperFailed, SessionEndReasons.Error).ConfigureAwait(false);
        }
        finally
        {
            Volatile.Write(ref _connection, null);
            LogSessionOver(_logger, SessionId);
        }
    }

    private async Task<DisplaySize?> WaitForReadyAsync(IHelperConnection connection)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        timeout.CancelAfter(ReadyTimeout);
        try
        {
            // The first message must be ipc.ready; anything else means the helper could not start.
            var frame = await connection.ReceiveAsync(timeout.Token).ConfigureAwait(false);
            var parsed = frame is null ? null : MessageParser.Parse(frame);
            if (parsed?.Envelope is { } envelope && IpcMessages.ReadReady(envelope, SessionId) is { } display)
            {
                return display;
            }

            LogNotReady(_logger, SessionId, parsed?.Envelope?.Type ?? "nothing");
            return null;
        }
        catch (OperationCanceledException) when (!_stop.IsCancellationRequested)
        {
            LogReadyTimedOut(_logger, SessionId, ReadyTimeout.TotalSeconds);
            return null;
        }
    }

    private async Task AcceptAsync(DisplaySize display)
    {
        _accepted = true;
        var accepted = MessageWriter.Write(
            MessageTypes.SessionAccepted, new SessionAcceptedPayload(display), ProtocolJsonContext.Default.SessionAcceptedPayload, SessionId);
        await _server.TrySendAsync(accepted, _stop.Token).ConfigureAwait(false);
        LogAccepted(_logger, SessionId, display.Width, display.Height);
    }

    private async Task RelayFromHelperAsync(IHelperConnection connection)
    {
        while (await connection.ReceiveAsync(_stop.Token).ConfigureAwait(false) is { } frame)
        {
            var parsed = MessageParser.Parse(frame);
            if (parsed.Outcome != ParseOutcome.Ok
                || !HelperRelayedTypes.Contains(parsed.Envelope!.Type)
                || parsed.Envelope.SessionId != SessionId)
            {
                LogHelperMessageDropped(_logger, SessionId, parsed.Envelope?.Type ?? "invalid");
                continue;
            }

            if (parsed.Envelope.Type == MessageTypes.SessionEnd)
            {
                // The helper ended it (e.g. capture failed); its reason goes to the viewer as is.
                if (Interlocked.Exchange(ref _finished, 1) == 0)
                {
                    await _server.TrySendAsync(frame, _stop.Token).ConfigureAwait(false);
                }

                return;
            }

            await _server.TrySendAsync(frame, _stop.Token).ConfigureAwait(false);
        }
    }

    /// <summary>Sends the one terminal message, unless something already has.</summary>
    private async Task FinishAsync(string rejectedReason, string endReason)
    {
        if (Interlocked.Exchange(ref _finished, 1) != 0)
        {
            return;
        }

        var frame = _accepted
            ? MessageWriter.Write(MessageTypes.SessionEnd, new SessionEndPayload(endReason), ProtocolJsonContext.Default.SessionEndPayload, SessionId)
            : MessageWriter.Write(MessageTypes.SessionRejected, new SessionRejectedPayload(rejectedReason), ProtocolJsonContext.Default.SessionRejectedPayload, SessionId);
        LogFinished(_logger, SessionId, _accepted ? endReason : $"rejected:{rejectedReason}");
        await _server.TrySendAsync(frame, CancellationToken.None).ConfigureAwait(false);
    }

    private static string Serialize(Envelope envelope) =>
        JsonSerializer.Serialize(envelope, ProtocolJsonContext.Default.Envelope);

    [LoggerMessage(Level = LogLevel.Information, Message = "Session {SessionId}: accepted, sending {Width}x{Height}")]
    private static partial void LogAccepted(ILogger logger, Guid sessionId, int width, int height);

    [LoggerMessage(Level = LogLevel.Information, Message = "Session {SessionId}: finished ({Reason})")]
    private static partial void LogFinished(ILogger logger, Guid sessionId, string reason);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Session {SessionId}: helper stopped")]
    private static partial void LogSessionOver(ILogger logger, Guid sessionId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Session {SessionId}: the helper's first message was {MessageType}, not ipc.ready")]
    private static partial void LogNotReady(ILogger logger, Guid sessionId, string messageType);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Session {SessionId}: the helper was not ready within {Seconds} s")]
    private static partial void LogReadyTimedOut(ILogger logger, Guid sessionId, double seconds);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Session {SessionId}: dropped {MessageType} from the helper")]
    private static partial void LogHelperMessageDropped(ILogger logger, Guid sessionId, string messageType);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Session {SessionId}: sending to the helper failed: {Reason}")]
    private static partial void LogHelperSendFailed(ILogger logger, Guid sessionId, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Session {SessionId}: failed")]
    private static partial void LogSessionFailed(ILogger logger, Exception exception, Guid sessionId);
}
