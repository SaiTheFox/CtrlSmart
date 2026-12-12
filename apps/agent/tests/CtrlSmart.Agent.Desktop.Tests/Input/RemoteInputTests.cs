using CtrlSmart.Agent.Desktop.Input;
using CtrlSmart.Agent.Desktop.Tests.Session;
using Microsoft.Extensions.Logging.Abstractions;

namespace CtrlSmart.Agent.Desktop.Tests.Input;

public sealed class RemoteInputTests : IDisposable
{
    private readonly RecordingInjector _injector = new();
    private readonly RemoteInput _input;

    public RemoteInputTests()
    {
        _input = new RemoteInput(_injector, NullLogger.Instance, typingPause: TimeSpan.Zero);
        _input.SetEnabled(true);
    }

    public void Dispose() => _input.Dispose();

    [Fact]
    public void ControlOff_IgnoresInput()
    {
        _input.SetEnabled(false);

        _input.Apply(Message("input.move", """{"x":0.5,"y":0.5}"""));

        Assert.Empty(_injector.Calls);
    }

    [Fact]
    public async Task Text_IsTypedInChunksWithOneEnterPerLineBreak()
    {
        var line = new string('a', TextTyper.ChunkLength);

        // The JSON escapes \r\n, so the text holds a real CR LF.
        _input.Apply(Message("input.text", $$"""{"text":"{{line}}b\r\nc"}"""));
        await _input.TypingIdle.WaitAsync(Wait.Timeout, TestContext.Current.CancellationToken);

        Assert.Equal([$"text {line}", "text b\nc"], _injector.Calls);
    }

    [Fact]
    public async Task Text_WhileControlIsOff_IsNotTyped()
    {
        _input.SetEnabled(false);

        _input.Apply(Message("input.text", """{"text":"secret"}"""));
        await _input.TypingIdle.WaitAsync(Wait.Timeout, TestContext.Current.CancellationToken);

        Assert.Empty(_injector.Calls);
    }

    [Fact]
    public void ValidMessages_AreInjected()
    {
        _input.Apply(Message("input.move", """{"x":0.25,"y":1}"""));
        _input.Apply(Message("input.button", """{"button":"right","pressed":true}"""));
        _input.Apply(Message("input.button", """{"button":"right","pressed":false}"""));
        _input.Apply(Message("input.wheel", """{"dx":0,"dy":-240}"""));
        _input.Apply(Message("input.key", """{"code":"ArrowUp","pressed":true}"""));
        _input.Apply(Message("input.key", """{"code":"ArrowUp","pressed":false}"""));

        Assert.Equal(
            ["move 0.25 1", "Right down", "Right up", "wheel 0 -240", "key 48e down", "key 48e up"],
            _injector.Calls);
    }

    [Theory]
    [InlineData("input.move", """{"x":1.5,"y":0.5}""")]
    [InlineData("input.button", """{"button":"x1","pressed":true}""")]
    [InlineData("input.wheel", """{"dx":0,"dy":5000}""")]
    [InlineData("input.key", """{"code":"Key-A","pressed":true}""")]
    [InlineData("input.key", """{"code":"NoSuchKey","pressed":true}""")]
    [InlineData("session.end", """{"reason":"error"}""")]
    [InlineData("future.input", """{}""")]
    [InlineData("input.text", """{"text":""}""")]
    public void InvalidOrUnknownMessages_AreIgnored(string type, string payload)
    {
        _input.Apply(Message(type, payload));
        _input.Apply("not json");

        Assert.Empty(_injector.Calls);
    }

    [Fact]
    public void Release_LetsGoOfEverythingHeld()
    {
        _input.Apply(Message("input.key", """{"code":"ShiftLeft","pressed":true}"""));
        _input.Apply(Message("input.button", """{"button":"left","pressed":true}"""));

        _input.Apply(Message("input.release", "{}"));
        _input.Apply(Message("input.release", "{}"));

        Assert.Equal(["key 2A down", "Left down", "key 2A up", "Left up"], _injector.Calls);
    }

    [Fact]
    public void ControlOff_ReleasesEverythingHeld()
    {
        _input.Apply(Message("input.key", """{"code":"ControlRight","pressed":true}"""));

        _input.SetEnabled(false);

        Assert.Equal(["key 1De down", "key 1De up"], _injector.Calls);
    }

    [Fact]
    public void Dispose_ReleasesEverythingHeldAndIgnoresLaterInput()
    {
        _input.Apply(Message("input.button", """{"button":"middle","pressed":true}"""));

        _input.Dispose();
        _input.Apply(Message("input.move", """{"x":0,"y":0}"""));

        Assert.Equal(["Middle down", "Middle up"], _injector.Calls);
    }

    [Fact]
    public void RefusedInput_IsNotCountedAsHeld()
    {
        _injector.Refuse = true;
        _input.Apply(Message("input.key", """{"code":"KeyA","pressed":true}"""));
        _injector.Refuse = false;

        _input.Apply(Message("input.release", "{}"));

        Assert.Empty(_injector.Calls);
    }

    private static string Message(string type, string payloadJson) =>
        $$"""{"v":1,"type":"{{type}}","id":"{{Guid.NewGuid()}}","payload":{{payloadJson}}}""";
}
