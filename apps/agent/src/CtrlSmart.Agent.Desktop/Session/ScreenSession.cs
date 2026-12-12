using System.Threading.Channels;
using CtrlSmart.Agent.Core.Ipc;
using CtrlSmart.Agent.Desktop.Input;
using CtrlSmart.Agent.Desktop.Ipc;
using CtrlSmart.Agent.Desktop.Streaming;
using CtrlSmart.Agent.Desktop.Transport;
using CtrlSmart.Agent.Protocol;
using CtrlSmart.Agent.Protocol.Messages;
using CtrlSmart.Agent.Windows.Indicator;
using Microsoft.Extensions.Logging;

namespace CtrlSmart.Agent.Desktop.Session;

/// <summary>Builds the per-session parts; separate so tests can replace the native ones.</summary>
/// <param name="ShowIndicator">Shows the "being viewed" notice with the given text; disposing hides it.</param>
/// <param name="CreateStreamer">Opens the display and the encoder.</param>
/// <param name="CreateTransport">Creates the peer connection with the given ICE servers.</param>
/// <param name="Injector">Puts the viewer's input on the desktop once control is on.</param>
/// <param name="LockSession">Locks this session (<c>session.command</c> <c>lock</c>).</param>
internal sealed record SessionParts(
    Func<string, CancellationToken, Task<ISessionIndicator>> ShowIndicator,
    Func<IScreenStreamer> CreateStreamer,
    Func<IReadOnlyList<IceServer>, IMediaTransport> CreateTransport,
    IInputInjector Injector,
    Action LockSession);

/// <summary>
/// The helper's whole job for one session (brief §8.3): read <c>session.request</c>, show the
/// indicator, open the screen, report <c>ipc.ready</c>, offer, and stream once connected, until
/// the service ends the session or something fails. The viewer's input is applied while the
/// service says control is on (ADR-0009). Before <c>ipc.ready</c> a failure just exits
/// (the service reports <c>helper_failed</c>); after it, the helper reports <c>session.end</c>.
/// </summary>
internal sealed partial class ScreenSession(
    Guid sessionId,
    IServicePipe pipe,
    SessionParts parts,
    SessionTimeouts timeouts,
    ILogger logger)
{
    /// <summary>Runs the session. False when it could not start.</summary>
    public async Task<bool> RunAsync(CancellationToken cancellationToken)
    {
        if (await ReceiveRequestAsync(cancellationToken).ConfigureAwait(false) is not { } request)
        {
            return false;
        }

        using var indicator = await parts.ShowIndicator(
            SessionControl.IndicatorText(request.Technician, controlling: false), cancellationToken).ConfigureAwait(false);
        using var streamer = parts.CreateStreamer();

        // Declared before the transport so it is disposed after it: no input can arrive once it
        // has released whatever the viewer was holding.
        using var input = new RemoteInput(parts.Injector, logger);
        using var transport = parts.CreateTransport(request.IceServers);
        transport.InputReceived += input.Apply;
        await pipe.SendAsync(IpcMessages.WriteReady(sessionId, streamer.OutputSize), cancellationToken).ConfigureAwait(false);
        LogReady(logger, sessionId, streamer.OutputSize.Width, streamer.OutputSize.Height);

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        await RunConnectedAsync(streamer, transport, new SessionControl(input, indicator, request.Technician, parts.LockSession, logger), stop).ConfigureAwait(false);
        return true;
    }

    private async Task RunConnectedAsync(
        IScreenStreamer streamer, IMediaTransport transport, SessionControl control, CancellationTokenSource stop)
    {
        var candidates = Channel.CreateUnbounded<IcePayload>();
        transport.LocalCandidate += candidate => candidates.Writer.TryWrite(candidate);
        var offer = await transport.CreateOfferAsync().ConfigureAwait(false);
        await SendAsync(MessageTypes.SignalOffer, new SdpPayload(offer), ProtocolJsonContext.Default.SdpPayload, stop.Token)
            .ConfigureAwait(false);

        // Candidates found while the offer was being written wait in the channel, so the viewer
        // always gets the offer first.
        var sendCandidates = SendCandidatesAsync(candidates.Reader, stop.Token);
        var inbound = ReceiveSignalingAsync(transport, control, stop.Token);
        var media = StreamWhenConnectedAsync(streamer, transport, stop.Token);

        if (await Task.WhenAny(inbound, media).ConfigureAwait(false) == media
            && await media.ConfigureAwait(false) is { } reason
            && await Task.WhenAny(inbound, Task.Delay(timeouts.EndReportGrace, stop.Token)).ConfigureAwait(false) != inbound)
        {
            LogEnding(logger, sessionId, reason);
            await SendAsync(MessageTypes.SessionEnd, new SessionEndPayload(reason), ProtocolJsonContext.Default.SessionEndPayload, stop.Token)
                .ConfigureAwait(false);
        }

        await stop.CancelAsync().ConfigureAwait(false);
        await Task.WhenAll(sendCandidates, inbound, media).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    private async Task<SessionRequestPayload?> ReceiveRequestAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(timeouts.Request);
        try
        {
            var frame = await pipe.ReceiveAsync(timeout.Token).ConfigureAwait(false);
            var parsed = frame is null ? null : MessageParser.Parse(frame);
            if (parsed is { Outcome: ParseOutcome.Ok, Payload: SessionRequestPayload request } && parsed.Envelope!.SessionId == sessionId)
            {
                return request;
            }

            LogNoRequest(logger, sessionId, parsed?.Envelope?.Type ?? "nothing");
            return null;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogNoRequest(logger, sessionId, "nothing in time");
            return null;
        }
    }

    /// <summary>Applies the service's messages until it ends the session or goes away. Returns no reason: the other side already knows.</summary>
    private async Task<string?> ReceiveSignalingAsync(IMediaTransport transport, SessionControl control, CancellationToken cancellationToken)
    {
        while (await pipe.ReceiveAsync(cancellationToken).ConfigureAwait(false) is { } frame)
        {
            var parsed = MessageParser.Parse(frame);
            if (parsed.Outcome != ParseOutcome.Ok || parsed.Envelope!.SessionId != sessionId)
            {
                LogDropped(logger, sessionId, parsed.Envelope?.Type ?? "invalid");
                continue;
            }

            switch (parsed.Payload)
            {
                case SdpPayload answer when parsed.Envelope.Type == MessageTypes.SignalAnswer:
                    transport.SetAnswer(answer.Sdp);
                    break;
                case IcePayload candidate:
                    transport.AddRemoteCandidate(candidate);
                    break;
                case SessionControlPayload switched:
                    control.Apply(switched.Enabled);
                    break;
                case SessionCommandPayload { IsValid: true } command:
                    control.Run(command);
                    break;
                case SessionEndPayload end:
                    LogEndedByServer(logger, sessionId, end.Reason);
                    return null;
                default:
                    LogDropped(logger, sessionId, parsed.Envelope.Type);
                    break;
            }
        }

        return null;
    }

    /// <summary>Waits for the peer, then streams. Returns the reason to report when it stops on its own.</summary>
    private async Task<string?> StreamWhenConnectedAsync(IScreenStreamer streamer, IMediaTransport transport, CancellationToken cancellationToken)
    {
        try
        {
            await transport.Connected.WaitAsync(timeouts.Connect, cancellationToken).ConfigureAwait(false);
            var streaming = streamer.StartAsync(transport, cancellationToken);
            if (await Task.WhenAny(streaming, transport.Closed).ConfigureAwait(false) == streaming)
            {
                await streaming.ConfigureAwait(false);
                return null;
            }

            return SessionEndReasons.Error;
        }
        catch (TimeoutException)
        {
            LogConnectTimedOut(logger, sessionId, timeouts.Connect.TotalSeconds);
            return SessionEndReasons.Timeout;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogStreamFailed(logger, exception, sessionId);
            return SessionEndReasons.Error;
        }
    }

    private async Task SendCandidatesAsync(ChannelReader<IcePayload> candidates, CancellationToken cancellationToken)
    {
        await foreach (var candidate in candidates.ReadAllAsync(cancellationToken).ConfigureAwait(false))
        {
            await SendAsync(MessageTypes.SignalIce, candidate, ProtocolJsonContext.Default.IcePayload, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private Task SendAsync<TPayload>(
        string type, TPayload payload, System.Text.Json.Serialization.Metadata.JsonTypeInfo<TPayload> contract, CancellationToken cancellationToken) =>
        pipe.SendAsync(MessageWriter.Write(type, payload, contract, sessionId), cancellationToken);

    [LoggerMessage(Level = LogLevel.Information, Message = "Session {SessionId}: ready, sending {Width}x{Height}")]
    private static partial void LogReady(ILogger logger, Guid sessionId, int width, int height);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Session {SessionId}: expected session.request, got {Received}")]
    private static partial void LogNoRequest(ILogger logger, Guid sessionId, string received);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Session {SessionId}: dropped {MessageType} from the service")]
    private static partial void LogDropped(ILogger logger, Guid sessionId, string messageType);

    [LoggerMessage(Level = LogLevel.Information, Message = "Session {SessionId}: ended by the server ({Reason})")]
    private static partial void LogEndedByServer(ILogger logger, Guid sessionId, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "Session {SessionId}: ending ({Reason})")]
    private static partial void LogEnding(ILogger logger, Guid sessionId, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Session {SessionId}: the viewer did not connect within {Seconds} s")]
    private static partial void LogConnectTimedOut(ILogger logger, Guid sessionId, double seconds);

    [LoggerMessage(Level = LogLevel.Error, Message = "Session {SessionId}: streaming failed")]
    private static partial void LogStreamFailed(ILogger logger, Exception exception, Guid sessionId);
}
