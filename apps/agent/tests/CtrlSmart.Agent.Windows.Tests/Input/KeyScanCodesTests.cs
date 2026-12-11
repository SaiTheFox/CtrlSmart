using CtrlSmart.Agent.Windows.Input;

namespace CtrlSmart.Agent.Windows.Tests.Input;

public sealed class KeyScanCodesTests
{
    [Theory]
    [InlineData("KeyQ", 0x10, false)]
    [InlineData("KeyA", 0x1E, false)]
    [InlineData("KeyM", 0x32, false)]
    [InlineData("Digit1", 0x02, false)]
    [InlineData("Digit0", 0x0B, false)]
    [InlineData("F10", 0x44, false)]
    [InlineData("F11", 0x57, false)]
    [InlineData("F13", 0x64, false)]
    [InlineData("Enter", 0x1C, false)]
    [InlineData("NumpadEnter", 0x1C, true)]
    [InlineData("ControlLeft", 0x1D, false)]
    [InlineData("ControlRight", 0x1D, true)]
    [InlineData("ArrowLeft", 0x4B, true)]
    [InlineData("Numpad4", 0x4B, false)]
    [InlineData("MetaLeft", 0x5B, true)]
    public void KnownCodes_MapToTheirScanCode(string code, int scanCode, bool extended)
    {
        Assert.True(KeyScanCodes.TryGet(code, out var key));
        Assert.Equal(new KeyScanCode((ushort)scanCode, extended), key);
    }

    [Theory]
    [InlineData("keya")]
    [InlineData("Fn")]
    [InlineData("")]
    public void UnknownCodes_AreNotFound(string code) => Assert.False(KeyScanCodes.TryGet(code, out _));
}
