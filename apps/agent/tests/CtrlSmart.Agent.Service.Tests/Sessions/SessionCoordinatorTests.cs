using CtrlSmart.Agent.Protocol;
using CtrlSmart.Agent.Protocol.Messages;
using CtrlSmart.Agent.Service.Sessions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace CtrlSmart.Agent.Service.Tests.Sessions;

public sealed class SessionCoordinatorTests : IAsyncLifetime
{
    private static readonly Guid SessionId = Guid.NewGuid();

    private readonly FakeServerChannel _server = new();
    private readonly FakeHelperConnection _helper = new();
    private readonly FakeHelperLauncher _launcher = new();
    private readonly FakeMachineCommands _machine = new();
    private readonly SessionCoordinator _coordinator;

    public SessionCoordinatorTests()
    {
        _launcher.Result = new HelperLaunched(_helper);
        _coordinator = new SessionCoordinator(
            _launcher,
            _server,
            new SessionCommandRunner(_machine, NullLogger<SessionCommandRunner>.Instance),
            NullLogger<SessionCoordinator>.Instance);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => new(((IHostedService)_coordinator).StartAsync(Token));

    public async ValueTask DisposeAsync() => await ((IHostedService)_coordinator).StopAsync(CancellationToken.None);

    [Fact]
    public async Task Request_HelperReady_ForwardsRequestAndReportsAccepted()
    {
        await RequestAsync();

        var request = await _helper.NextToHelperAsync();
        Assert.Equal(MessageTypes.SessionRequest, request.Envelope!.Type);
        Assert.Equal(SessionId, request.Envelope.SessionId);

        _helper.HelperSends(SessionFrames.Ready(SessionId));
        var accepted = await _server.NextAsync();
        Assert.Equal(MessageTypes.SessionAccepted, accepted.Envelope!.Type);
        Assert.Equal(new DisplaySize(1920, 1080), ((SessionAcceptedPayload)accepted.Payload!).Display);
    }

    [Fact]
    public async Task HelperSignaling_RelaysOnlyAllowedTypesForThisSession()
    {
        await StartLiveSessionAsync();

        _helper.HelperSends(SessionFrames.Offer(Guid.NewGuid()));
        _helper.HelperSends(SessionFrames.Request(SessionId));
        _helper.HelperSends("not json");
        _helper.HelperSends(SessionFrames.Offer(SessionId));

        var relayed = await _server.NextAsync();
        Assert.Equal(MessageTypes.SignalOffer, relayed.Envelope!.Type);
        Assert.Equal(SessionId, relayed.Envelope.SessionId);
        Assert.False(_server.HasPending);
    }

    [Fact]
    public async Task ServerAnswer_IsForwardedToTheHelper()
    {
        await StartLiveSessionAsync();

        await _coordinator.HandleAsync(SessionFrames.Inbound(SessionFrames.Answer(SessionId)), Token);

        Assert.Equal(MessageTypes.SignalAnswer, (await _helper.NextToHelperAsync()).Envelope!.Type);
    }

    [Fact]
    public async Task ServerControl_IsForwardedToTheHelper()
    {
        Assert.Contains(MessageTypes.SessionControl, _coordinator.MessageTypes);
        await StartLiveSessionAsync();

        await _coordinator.HandleAsync(SessionFrames.Inbound(SessionFrames.Control(SessionId, enabled: true)), Token);

        var forwarded = await _helper.NextToHelperAsync();
        Assert.Equal(new SessionControlPayload(Enabled: true), forwarded.Payload);
    }

    [Fact]
    public async Task Command_WithoutControl_IsIgnored()
    {
        Assert.Contains(MessageTypes.SessionCommand, _coordinator.MessageTypes);
        await StartLiveSessionAsync();

        await _coordinator.HandleAsync(SessionFrames.Inbound(SessionFrames.Command(SessionId, SessionCommands.Restart)), Token);
        await _coordinator.HandleAsync(SessionFrames.Inbound(SessionFrames.Command(SessionId, SessionCommands.Lock)), Token);
        await ControlAsync(enabled: true);
        await ControlAsync(enabled: false);
        await _coordinator.HandleAsync(SessionFrames.Inbound(SessionFrames.Command(SessionId, SessionCommands.ShutDown)), Token);

        Assert.Empty(_machine.Calls);
        Assert.False(_helper.HasPendingToHelper);
    }

    [Theory]
    [InlineData(SessionCommands.CtrlAltDel)]
    [InlineData(SessionCommands.SignOut)]
    [InlineData(SessionCommands.Restart)]
    [InlineData(SessionCommands.ShutDown)]
    public async Task MachineCommand_WithControl_RunsInTheService(string command)
    {
        await StartLiveSessionAsync();
        await ControlAsync(enabled: true);

        await _coordinator.HandleAsync(SessionFrames.Inbound(SessionFrames.Command(SessionId, command)), Token);

        Assert.Equal([command], _machine.Calls);
        Assert.False(_helper.HasPendingToHelper);
    }

    [Fact]
    public async Task Lock_WithControl_GoesToTheHelper()
    {
        await StartLiveSessionAsync();
        await ControlAsync(enabled: true);

        await _coordinator.HandleAsync(SessionFrames.Inbound(SessionFrames.Command(SessionId, SessionCommands.Lock)), Token);

        Assert.Equal(new SessionCommandPayload(SessionCommands.Lock), (await _helper.NextToHelperAsync()).Payload);
        Assert.Empty(_machine.Calls);
    }

    [Fact]
    public async Task MachineCommand_Refused_IsLoggedAndTheSessionGoesOn()
    {
        await StartLiveSessionAsync();
        await ControlAsync(enabled: true);
        _machine.Refuse = true;

        await _coordinator.HandleAsync(SessionFrames.Inbound(SessionFrames.Command(SessionId, SessionCommands.Restart)), Token);
        await _coordinator.HandleAsync(SessionFrames.Inbound(SessionFrames.Answer(SessionId)), Token);

        Assert.Equal(MessageTypes.SignalAnswer, (await _helper.NextToHelperAsync()).Envelope!.Type);
    }

    [Fact]
    public async Task SignalForAnotherSession_IsIgnored()
    {
        await StartLiveSessionAsync();

        await _coordinator.HandleAsync(SessionFrames.Inbound(SessionFrames.Answer(Guid.NewGuid())), Token);
        await _coordinator.HandleAsync(SessionFrames.Inbound(SessionFrames.Answer(SessionId)), Token);

        Assert.Equal(SessionId, (await _helper.NextToHelperAsync()).Envelope!.SessionId);
    }

    [Fact]
    public async Task HelperNotLaunched_RejectsWithItsReason()
    {
        _launcher.Result = new HelperNotLaunched(SessionRejectedReasons.NoInteractiveSession);

        await RequestAsync();

        var rejected = await _server.NextAsync();
        Assert.Equal(MessageTypes.SessionRejected, rejected.Envelope!.Type);
        Assert.Equal(SessionRejectedReasons.NoInteractiveSession, ((SessionRejectedPayload)rejected.Payload!).Reason);
    }

    [Fact]
    public async Task HelperExitsBeforeReady_RejectsAsHelperFailed()
    {
        await RequestAsync();
        await _helper.NextToHelperAsync();

        _helper.HelperCloses();

        var rejected = await _server.NextAsync();
        Assert.Equal(SessionRejectedReasons.HelperFailed, ((SessionRejectedPayload)rejected.Payload!).Reason);
        await _helper.Disposed.Task.WaitAsync(Wait.Timeout, Token);
    }

    [Fact]
    public async Task HelperFirstMessageNotReady_RejectsAsHelperFailed()
    {
        await RequestAsync();
        await _helper.NextToHelperAsync();

        _helper.HelperSends(SessionFrames.Offer(SessionId));

        Assert.Equal(MessageTypes.SessionRejected, (await _server.NextAsync()).Envelope!.Type);
    }

    [Fact]
    public async Task HelperExitsWhileLive_EndsWithError()
    {
        await StartLiveSessionAsync();

        _helper.HelperCloses();

        var end = await _server.NextAsync();
        Assert.Equal(MessageTypes.SessionEnd, end.Envelope!.Type);
        Assert.Equal(SessionEndReasons.Error, ((SessionEndPayload)end.Payload!).Reason);
    }

    [Fact]
    public async Task HelperEndsSession_ForwardsItsEndOnce()
    {
        await StartLiveSessionAsync();

        _helper.HelperSends(SessionFrames.End(SessionId, SessionEndReasons.Error));
        _helper.HelperCloses();

        Assert.Equal(MessageTypes.SessionEnd, (await _server.NextAsync()).Envelope!.Type);
        await _helper.Disposed.Task.WaitAsync(Wait.Timeout, Token);
        Assert.False(_server.HasPending);
    }

    [Fact]
    public async Task ServerEndsSession_TellsTheHelperAndSendsNothingBack()
    {
        await StartLiveSessionAsync();

        await _coordinator.HandleAsync(
            SessionFrames.Inbound(SessionFrames.End(SessionId, SessionEndReasons.ViewerClosed)), Token);

        var end = await _helper.NextToHelperAsync();
        Assert.Equal(SessionEndReasons.ViewerClosed, ((SessionEndPayload)end.Payload!).Reason);
        await _helper.Disposed.Task.WaitAsync(Wait.Timeout, Token);
        Assert.False(_server.HasPending);
    }

    [Fact]
    public async Task ServerEndsSessionDuringLaunch_CancelsTheLaunchSilently()
    {
        _launcher.Result = null;
        await RequestAsync();

        await _coordinator.HandleAsync(
            SessionFrames.Inbound(SessionFrames.End(SessionId, SessionEndReasons.ViewerClosed)), Token);
        await ((IHostedService)_coordinator).StopAsync(Token);

        Assert.False(_server.HasPending);
    }

    [Fact]
    public async Task SecondRequestWhileActive_IsRejectedAsBusy()
    {
        await StartLiveSessionAsync();
        var second = Guid.NewGuid();

        await _coordinator.HandleAsync(SessionFrames.Inbound(SessionFrames.Request(second)), Token);

        var rejected = await _server.NextAsync();
        Assert.Equal(second, rejected.Envelope!.SessionId);
        Assert.Equal(SessionRejectedReasons.Busy, ((SessionRejectedPayload)rejected.Payload!).Reason);
        Assert.Equal(1, _launcher.Launches);
    }

    [Fact]
    public async Task ConnectionLost_EndsTheHelperAsAgentClosed()
    {
        await StartLiveSessionAsync();

        _server.RaiseDisconnected();

        var end = await _helper.NextToHelperAsync();
        Assert.Equal(SessionEndReasons.AgentClosed, ((SessionEndPayload)end.Payload!).Reason);
        await _helper.Disposed.Task.WaitAsync(Wait.Timeout, Token);
    }

    /// <summary>Switches control and takes the forwarded copy off the helper's queue.</summary>
    private async Task ControlAsync(bool enabled)
    {
        await _coordinator.HandleAsync(SessionFrames.Inbound(SessionFrames.Control(SessionId, enabled)), Token);
        Assert.Equal(MessageTypes.SessionControl, (await _helper.NextToHelperAsync()).Envelope!.Type);
    }

    private Task RequestAsync() => _coordinator.HandleAsync(SessionFrames.Inbound(SessionFrames.Request(SessionId)), Token);

    /// <summary>Gets a session to the point where the helper is ready and the server knows it.</summary>
    private async Task StartLiveSessionAsync()
    {
        await RequestAsync();
        await _helper.NextToHelperAsync();
        _helper.HelperSends(SessionFrames.Ready(SessionId));
        Assert.Equal(MessageTypes.SessionAccepted, (await _server.NextAsync()).Envelope!.Type);
    }
}
