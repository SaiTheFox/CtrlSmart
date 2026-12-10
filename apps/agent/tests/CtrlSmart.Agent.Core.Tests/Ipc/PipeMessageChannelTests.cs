using System.Buffers.Binary;
using CtrlSmart.Agent.Core.Ipc;

namespace CtrlSmart.Agent.Core.Tests.Ipc;

public sealed class PipeMessageChannelTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SendThenReceive_RoundTripsEachMessage()
    {
        using var stream = new MemoryStream();
        using var writer = new PipeMessageChannel(stream);
        await writer.SendAsync("{\"a\":1}", Token);
        await writer.SendAsync("é ✓", Token);

        stream.Position = 0;
        using var reader = new PipeMessageChannel(stream);
        Assert.Equal("{\"a\":1}", await reader.ReceiveAsync(Token));
        Assert.Equal("é ✓", await reader.ReceiveAsync(Token));
        Assert.Null(await reader.ReceiveAsync(Token));
    }

    [Fact]
    public async Task ReceiveAsync_TruncatedHeader_Throws()
    {
        using var stream = new MemoryStream([1, 0]);
        using var channel = new PipeMessageChannel(stream);

        await Assert.ThrowsAsync<InvalidDataException>(() => channel.ReceiveAsync(Token));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(PipeMessageChannel.MaxFrameBytes + 1)]
    public async Task ReceiveAsync_LengthOutOfRange_Throws(int length)
    {
        var header = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(header, length);
        using var stream = new MemoryStream(header);
        using var channel = new PipeMessageChannel(stream);

        await Assert.ThrowsAsync<InvalidDataException>(() => channel.ReceiveAsync(Token));
    }

    [Fact]
    public async Task ReceiveAsync_TruncatedBody_Throws()
    {
        var frame = new byte[6];
        BinaryPrimitives.WriteInt32LittleEndian(frame, 10);
        using var stream = new MemoryStream(frame);
        using var channel = new PipeMessageChannel(stream);

        await Assert.ThrowsAsync<EndOfStreamException>(() => channel.ReceiveAsync(Token));
    }

    [Fact]
    public async Task SendAsync_MessageOverLimit_Throws()
    {
        using var stream = new MemoryStream();
        using var channel = new PipeMessageChannel(stream);

        await Assert.ThrowsAsync<ArgumentException>(
            () => channel.SendAsync(new string('x', PipeMessageChannel.MaxFrameBytes + 1), Token));
    }
}
