using CtrlSmart.Agent.Protocol.Messages;

namespace CtrlSmart.Agent.Protocol.Tests;

public sealed class MessageParserTests
{
    private const string SessionId = "5f1c3a7e-9b2d-4c8e-b6a4-1d3f5e7a9c0b";
    private const string MessageId = "0b6f6a3e-6d1c-4a8f-9a63-0d6f2a1f9c11";

    [Fact]
    public void Parse_ValidMessage_ReturnsTypedPayload()
    {
        var frame = $$$"""{"v":1,"type":"signal.offer","id":"{{{MessageId}}}","sessionId":"{{{SessionId}}}","payload":{"sdp":"v=0"}}""";

        var result = MessageParser.Parse(frame);

        Assert.Equal(ParseOutcome.Ok, result.Outcome);
        Assert.Equal(new SdpPayload("v=0"), result.Payload);
        Assert.Equal(Guid.Parse(SessionId), result.Envelope?.SessionId);
    }

    [Fact]
    public void Parse_UnknownType_IsReportedNotRejected()
    {
        var frame = $$$"""{"v":1,"type":"future.thing","id":"{{{MessageId}}}","payload":{}}""";

        Assert.Equal(ParseOutcome.UnknownType, MessageParser.Parse(frame).Outcome);
    }

    [Theory]
    [InlineData($$$"""{"v":1,"type":"signal.offer","id":"{{{MessageId}}}","payload":{"sdp":"v=0"}}""")]
    [InlineData($$$"""{"v":2,"type":"error","id":"{{{MessageId}}}","payload":{"code":"x","message":"y"}}""")]
    [InlineData($$$"""{"v":1,"type":"error","id":"{{{MessageId}}}","payload":{"code":"x"}}""")]
    [InlineData($$$"""{"v":1,"type":"error","id":"{{{MessageId}}}","payload":"text"}""")]
    public void Parse_InvalidMessageWithReadableId_ReturnsInvalidWithRefId(string frame)
    {
        var result = MessageParser.Parse(frame);

        Assert.Equal(ParseOutcome.Invalid, result.Outcome);
        Assert.Equal(Guid.Parse(MessageId), result.RefId);
    }

    [Theory]
    [InlineData("ping")]
    [InlineData("{")]
    [InlineData("[]")]
    public void Parse_NotAnEnvelope_ReturnsInvalidWithoutRefId(string frame)
    {
        var result = MessageParser.Parse(frame);

        Assert.Equal(ParseOutcome.Invalid, result.Outcome);
        Assert.Null(result.RefId);
    }

    [Fact]
    public void Write_ThenParse_RoundTrips()
    {
        var sessionId = Guid.Parse(SessionId);
        var frame = MessageWriter.Write(
            MessageTypes.SignalIce,
            new IcePayload(null, null, null),
            ProtocolJsonContext.Default.IcePayload,
            sessionId);

        var result = MessageParser.Parse(frame);

        Assert.Equal(ParseOutcome.Ok, result.Outcome);
        Assert.Equal(new IcePayload(null, null, null), result.Payload);
        Assert.Contains("\"candidate\":null", frame, StringComparison.Ordinal);
    }

    [Fact]
    public void Write_SessionMessageWithoutSessionId_Throws()
    {
        Assert.Throws<ArgumentException>(() => MessageWriter.Write(
            MessageTypes.SignalOffer,
            new SdpPayload("v=0"),
            ProtocolJsonContext.Default.SdpPayload));
    }
}
