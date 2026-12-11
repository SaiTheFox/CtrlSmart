using CtrlSmart.Agent.Protocol.Messages;

namespace CtrlSmart.Agent.Protocol.Tests;

/// <summary>The C# range rules must match the TypeScript schemas in packages/protocol (input.ts).</summary>
public sealed class InputPayloadTests
{
    private const string MessageId = "0b6f6a3e-6d1c-4a8f-9a63-0d6f2a1f9c11";

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(1, 1, true)]
    [InlineData(0.5, -0.01, false)]
    [InlineData(1.01, 0.5, false)]
    public void Move_IsValidOnlyOnTheScreen(double x, double y, bool expected) =>
        Assert.Equal(expected, new InputMovePayload(x, y).IsValid);

    [Theory]
    [InlineData("left", true)]
    [InlineData("forward", true)]
    [InlineData("Left", false)]
    [InlineData("x1", false)]
    public void Button_IsValidOnlyForNamedButtons(string button, bool expected) =>
        Assert.Equal(expected, new InputButtonPayload(button, Pressed: true).IsValid);

    [Theory]
    [InlineData(0, 1200, true)]
    [InlineData(-1200, 0, true)]
    [InlineData(0, 1201, false)]
    [InlineData(-1201, 0, false)]
    public void Wheel_IsValidWithinTheLimit(int dx, int dy, bool expected) =>
        Assert.Equal(expected, new InputWheelPayload(dx, dy).IsValid);

    [Theory]
    [InlineData("KeyA", true)]
    [InlineData("F12", true)]
    [InlineData("", false)]
    [InlineData("Key A", false)]
    [InlineData("Key-A", false)]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA", false)]
    public void Key_IsValidOnlyForCodeShapedNames(string code, bool expected) =>
        Assert.Equal(expected, new InputKeyPayload(code, Pressed: true).IsValid);

    [Fact]
    public void Parse_InputWithoutSessionId_IsAccepted()
    {
        // The data channel belongs to one session, so input messages carry no session id.
        var frame = $$$"""{"v":1,"type":"input.key","id":"{{{MessageId}}}","payload":{"code":"KeyA","pressed":false}}""";

        var result = MessageParser.Parse(frame);

        Assert.Equal(ParseOutcome.Ok, result.Outcome);
        Assert.Equal(new InputKeyPayload("KeyA", Pressed: false), result.Payload);
    }

    [Fact]
    public void Parse_WheelWithAFraction_IsInvalid()
    {
        var frame = $$$"""{"v":1,"type":"input.wheel","id":"{{{MessageId}}}","payload":{"dx":0.5,"dy":0}}""";

        Assert.Equal(ParseOutcome.Invalid, MessageParser.Parse(frame).Outcome);
    }
}
