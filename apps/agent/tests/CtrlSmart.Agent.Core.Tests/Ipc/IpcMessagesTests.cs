using System.Text.Json;
using CtrlSmart.Agent.Core.Ipc;
using CtrlSmart.Agent.Protocol;
using CtrlSmart.Agent.Protocol.Messages;

namespace CtrlSmart.Agent.Core.Tests.Ipc;

public sealed class IpcMessagesTests
{
    private static readonly Guid SessionId = Guid.NewGuid();

    [Fact]
    public void WriteReady_ThenReadReady_ReturnsTheDisplay()
    {
        var envelope = Envelope(IpcMessages.WriteReady(SessionId, new DisplaySize(1920, 1080)));

        Assert.Equal(new DisplaySize(1920, 1080), IpcMessages.ReadReady(envelope, SessionId));
    }

    [Fact]
    public void ReadReady_OtherSession_ReturnsNull()
    {
        var envelope = Envelope(IpcMessages.WriteReady(Guid.NewGuid(), new DisplaySize(1920, 1080)));

        Assert.Null(IpcMessages.ReadReady(envelope, SessionId));
    }

    [Theory]
    [InlineData(0, 1080)]
    [InlineData(1920, -1)]
    public void ReadReady_NonPositiveSize_ReturnsNull(int width, int height)
    {
        var envelope = Envelope(IpcMessages.WriteReady(SessionId, new DisplaySize(width, height)));

        Assert.Null(IpcMessages.ReadReady(envelope, SessionId));
    }

    [Fact]
    public void ReadReady_OtherType_ReturnsNull()
    {
        var frame = MessageWriter.Write(
            MessageTypes.SessionEnd, new SessionEndPayload(SessionEndReasons.Error), ProtocolJsonContext.Default.SessionEndPayload, SessionId);

        Assert.Null(IpcMessages.ReadReady(Envelope(frame), SessionId));
    }

    [Fact]
    public void ReadReady_PayloadMissingDisplay_ReturnsNull()
    {
        var envelope = new Envelope(
            ProtocolVersion.Current, IpcMessageTypes.Ready, Guid.NewGuid(), JsonDocument.Parse("{}").RootElement, SessionId);

        Assert.Null(IpcMessages.ReadReady(envelope, SessionId));
    }

    private static Envelope Envelope(string frame) =>
        JsonSerializer.Deserialize(frame, ProtocolJsonContext.Default.Envelope)!;
}
