using CtrlSmart.Agent.Core.Ipc;
using CtrlSmart.Agent.Desktop.Session;
using CtrlSmart.Agent.Protocol;
using CtrlSmart.Agent.Protocol.Messages;
using CtrlSmart.Agent.Windows.Indicator;
using Microsoft.Extensions.Logging.Abstractions;

namespace CtrlSmart.Agent.Desktop.Tests.Session;

public sealed class ScreenSessionTests : IDisposable
{
    private static readonly Guid SessionId = Guid.NewGuid();
    private static readonly SessionTimeouts FastTimeouts =
        new(Request: TimeSpan.FromSeconds(5), Connect: TimeSpan.FromMilliseconds(200), EndReportGrace: TimeSpan.FromMilliseconds(100));

    private readonly FakeServicePipe _pipe = new();
    private readonly FakeTransport _transport = new();
    private readonly FakeStreamer _streamer = new();
    private readonly FakeIndicator _indicator = new();
    private readonly RecordingInjector _injector = new();
    private readonly ScreenSession _session;
    private int _locks;

    public ScreenSessionTests()
    {
        var parts = new SessionParts(
            ShowIndicator: (text, _) =>
            {
                _indicator.Text = text;
                return Task.FromResult<ISessionIndicator>(_indicator);
            },
            CreateStreamer: () => _streamer,
            CreateTransport: _ => _transport,
            Injector: _injector,
            LockSession: () => Interlocked.Increment(ref _locks));
        _session = new ScreenSession(SessionId, _pipe, parts, FastTimeouts, NullLogger.Instance);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _transport.Dispose();
        _streamer.Dispose();
        _indicator.Dispose();
    }

    [Fact]
    public async Task Request_ShowsIndicatorThenReportsReadyThenOffers()
    {
        var run = StartAsync();

        var ready = await _pipe.NextToServiceAsync();
        Assert.Equal(new DisplaySize(1920, 1080), IpcMessages.ReadReady(ready.Envelope!, SessionId));
        var offer = await _pipe.NextToServiceAsync();
        Assert.Equal(MessageTypes.SignalOffer, offer.Envelope!.Type);
        Assert.Equal("Tech (tech@example.com) is viewing this screen", _indicator.Text);

        _pipe.ServiceCloses();
        Assert.True(await run.WaitAsync(Wait.Timeout, Token));
    }

    [Fact]
    public async Task CandidateFoundDuringOffer_IsSentAfterTheOffer()
    {
        _transport.CandidateDuringOffer = new IcePayload("candidate:early", "0", 0);
        var run = StartAsync();
        await _pipe.NextToServiceAsync();

        Assert.Equal(MessageTypes.SignalOffer, (await _pipe.NextToServiceAsync()).Envelope!.Type);
        Assert.Equal("candidate:early", ((IcePayload)(await _pipe.NextToServiceAsync()).Payload!).Candidate);

        _pipe.ServiceCloses();
        await run.WaitAsync(Wait.Timeout, Token);
    }

    [Fact]
    public async Task ServiceSignaling_IsAppliedToTheTransport()
    {
        var run = await StartLiveAsync();

        _pipe.ServiceSends(Frame(MessageTypes.SignalAnswer, new SdpPayload("v=0 answer"), ProtocolJsonContext.Default.SdpPayload));
        _pipe.ServiceSends(Frame(MessageTypes.SignalIce, new IcePayload("candidate:remote", "0", 0), ProtocolJsonContext.Default.IcePayload));

        var candidate = await _transport.RemoteCandidates.Reader.ReadAsync(Token).AsTask().WaitAsync(Wait.Timeout, Token);
        Assert.Equal("candidate:remote", candidate.Candidate);
        Assert.Equal(["v=0 answer"], _transport.Answers);

        _pipe.ServiceCloses();
        await run.WaitAsync(Wait.Timeout, Token);
    }

    [Fact]
    public async Task ServiceEndsSession_StopsWithoutReplyingAndCleansUp()
    {
        var run = await StartLiveAsync();
        _transport.Connect();
        await _streamer.Started.Task.WaitAsync(Wait.Timeout, Token);

        _pipe.ServiceSends(Frame(MessageTypes.SessionEnd, new SessionEndPayload(SessionEndReasons.ViewerClosed), ProtocolJsonContext.Default.SessionEndPayload));

        Assert.True(await run.WaitAsync(Wait.Timeout, Token));
        Assert.False(_pipe.HasPending);
        Assert.True(_transport.Disposed);
        Assert.True(_indicator.Hidden);
    }

    [Fact]
    public async Task Control_GatesInputAndUpdatesTheIndicator()
    {
        var run = await StartLiveAsync();
        _transport.ReceiveInput(Input(MessageTypes.InputKey, """{"code":"KeyA","pressed":true}"""));

        _pipe.ServiceSends(Frame(MessageTypes.SessionControl, new SessionControlPayload(true), ProtocolJsonContext.Default.SessionControlPayload));
        await WaitUntilAsync(() => _indicator.Text == "Tech (tech@example.com) is controlling this screen");
        _transport.ReceiveInput(Input(MessageTypes.InputKey, """{"code":"KeyB","pressed":true}"""));
        _pipe.ServiceSends(Frame(MessageTypes.SessionControl, new SessionControlPayload(false), ProtocolJsonContext.Default.SessionControlPayload));
        await WaitUntilAsync(() => _indicator.Text == "Tech (tech@example.com) is viewing this screen");

        // KeyA arrived before control was on and was ignored; KeyB was released when control went off.
        Assert.Equal(["key 30 down", "key 30 up"], _injector.Calls);
        _pipe.ServiceCloses();
        await run.WaitAsync(Wait.Timeout, Token);
    }

    [Fact]
    public async Task LockCommand_LocksOnlyWhileControlling()
    {
        var run = await StartLiveAsync();
        _pipe.ServiceSends(Command(SessionCommands.Lock));
        _pipe.ServiceSends(Control(enabled: true));
        await WaitUntilAsync(() => _indicator.Text!.Contains("controlling", StringComparison.Ordinal));

        // Commands the service runs itself are never the helper's to act on.
        _pipe.ServiceSends(Command(SessionCommands.Restart));
        _pipe.ServiceSends(Command(SessionCommands.Lock));
        await WaitUntilAsync(() => Volatile.Read(ref _locks) > 0);

        Assert.Equal(1, Volatile.Read(ref _locks));
        _pipe.ServiceCloses();
        await run.WaitAsync(Wait.Timeout, Token);
    }

    [Fact]
    public async Task SessionEnds_ReleasesWhateverTheViewerHeld()
    {
        var run = await StartLiveAsync();
        _pipe.ServiceSends(Frame(MessageTypes.SessionControl, new SessionControlPayload(true), ProtocolJsonContext.Default.SessionControlPayload));
        await WaitUntilAsync(() => _indicator.Text!.Contains("controlling", StringComparison.Ordinal));
        _transport.ReceiveInput(Input(MessageTypes.InputButton, """{"button":"left","pressed":true}"""));

        _pipe.ServiceCloses();
        await run.WaitAsync(Wait.Timeout, Token);

        Assert.Equal(["Left down", "Left up"], _injector.Calls);
    }

    [Fact]
    public async Task ViewerNeverConnects_EndsWithTimeout()
    {
        var run = await StartLiveAsync();

        var end = await _pipe.NextToServiceAsync();

        Assert.Equal(SessionEndReasons.Timeout, ((SessionEndPayload)end.Payload!).Reason);
        await run.WaitAsync(Wait.Timeout, Token);
    }

    [Fact]
    public async Task ConnectionFails_EndsWithError()
    {
        var run = await StartLiveAsync();

        _transport.FailToConnect();

        Assert.Equal(SessionEndReasons.Error, ((SessionEndPayload)(await _pipe.NextToServiceAsync()).Payload!).Reason);
        await run.WaitAsync(Wait.Timeout, Token);
    }

    [Fact]
    public async Task StreamingFails_EndsWithError()
    {
        var run = await StartLiveAsync();
        _transport.Connect();
        await _streamer.Started.Task.WaitAsync(Wait.Timeout, Token);

        _streamer.Streaming.SetException(new InvalidOperationException("encoder broke"));

        Assert.Equal(SessionEndReasons.Error, ((SessionEndPayload)(await _pipe.NextToServiceAsync()).Payload!).Reason);
        await run.WaitAsync(Wait.Timeout, Token);
    }

    [Fact]
    public async Task PeerClosesAndServerEndsToo_LeavesTheReasonToTheServer()
    {
        var run = await StartLiveAsync();
        _transport.Connect();
        await _streamer.Started.Task.WaitAsync(Wait.Timeout, Token);

        _transport.Close();
        _pipe.ServiceSends(Frame(MessageTypes.SessionEnd, new SessionEndPayload(SessionEndReasons.ViewerClosed), ProtocolJsonContext.Default.SessionEndPayload));

        await run.WaitAsync(Wait.Timeout, Token);
        Assert.False(_pipe.HasPending);
    }

    [Fact]
    public async Task FirstMessageNotARequest_FailsWithoutStarting()
    {
        var run = _session.RunAsync(Token);

        _pipe.ServiceSends(Frame(MessageTypes.SignalAnswer, new SdpPayload("x"), ProtocolJsonContext.Default.SdpPayload));

        Assert.False(await run.WaitAsync(Wait.Timeout, Token));
        Assert.Null(_indicator.Text);
        Assert.False(_pipe.HasPending);
    }

    private Task<bool> StartAsync()
    {
        var run = _session.RunAsync(Token);
        _pipe.ServiceSends(MessageWriter.Write(
            MessageTypes.SessionRequest,
            new SessionRequestPayload(new Technician("tech@example.com", "Tech"), [new IceServer(["stun:example.com:3478"])]),
            ProtocolJsonContext.Default.SessionRequestPayload,
            SessionId));
        return run;
    }

    /// <summary>Gets past ready and the offer.</summary>
    private async Task<Task<bool>> StartLiveAsync()
    {
        var run = StartAsync();
        await _pipe.NextToServiceAsync();
        await _pipe.NextToServiceAsync();
        return run;
    }

    private static string Input(string type, string payloadJson) =>
        $$"""{"v":1,"type":"{{type}}","id":"{{Guid.NewGuid()}}","payload":{{payloadJson}}}""";

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + Wait.Timeout;
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "Timed out waiting for the condition.");
            await Task.Delay(10, Token);
        }
    }

    private static string Control(bool enabled) =>
        Frame(MessageTypes.SessionControl, new SessionControlPayload(enabled), ProtocolJsonContext.Default.SessionControlPayload);

    private static string Command(string command) =>
        Frame(MessageTypes.SessionCommand, new SessionCommandPayload(command), ProtocolJsonContext.Default.SessionCommandPayload);

    private static string Frame<TPayload>(
        string type, TPayload payload, System.Text.Json.Serialization.Metadata.JsonTypeInfo<TPayload> contract) =>
        MessageWriter.Write(type, payload, contract, SessionId);
}
