using System.Text.Json;
using CtrlSmart.Agent.Protocol;
using CtrlSmart.Agent.Protocol.Messages;
using CtrlSmart.Agent.Service.Connection;

namespace CtrlSmart.Agent.Service.Tests.Connection;

public sealed class MessageDispatcherTests
{
    [Fact]
    public async Task DispatchAsync_RoutesToTheHandlerForTheType()
    {
        var handler = new CountingHandler(MessageTypes.Error);
        var dispatcher = new MessageDispatcher([handler], new RecordingLogger<MessageDispatcher>());

        await dispatcher.DispatchAsync(Message(MessageTypes.Error), TestContext.Current.CancellationToken);

        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task DispatchAsync_TypeWithoutHandler_IsLoggedAndDropped()
    {
        var logger = new RecordingLogger<MessageDispatcher>();
        var dispatcher = new MessageDispatcher([], logger);

        await dispatcher.DispatchAsync(Message(MessageTypes.SessionEnd), TestContext.Current.CancellationToken);

        Assert.Contains(logger.Entries, entry => entry.Message.Contains(MessageTypes.SessionEnd, StringComparison.Ordinal));
    }

    [Fact]
    public void Constructor_TwoHandlersForOneType_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => new MessageDispatcher(
            [new CountingHandler(MessageTypes.Error), new CountingHandler(MessageTypes.Error)],
            new RecordingLogger<MessageDispatcher>()));
    }

    private static InboundMessage Message(string type) =>
        new(
            new Envelope(ProtocolVersion.Current, type, Guid.NewGuid(), JsonDocument.Parse("{}").RootElement),
            new ErrorPayload("x", "y"));

    private sealed class CountingHandler(string type) : IMessageHandler
    {
        public int Calls { get; private set; }

        public IReadOnlyCollection<string> MessageTypes { get; } = [type];

        public Task HandleAsync(InboundMessage message, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.CompletedTask;
        }
    }
}
