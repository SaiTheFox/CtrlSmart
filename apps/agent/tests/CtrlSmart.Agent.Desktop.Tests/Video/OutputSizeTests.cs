using CtrlSmart.Agent.Desktop.Video;
using CtrlSmart.Agent.Protocol.Messages;

namespace CtrlSmart.Agent.Desktop.Tests.Video;

public sealed class OutputSizeTests
{
    [Theory]
    [InlineData(3840, 2160, 1920, 1080)]
    [InlineData(2560, 1440, 1920, 1080)]
    [InlineData(1920, 1080, 1920, 1080)]
    [InlineData(1366, 768, 1366, 768)]
    [InlineData(3440, 1440, 1920, 802)]
    [InlineData(1080, 1920, 606, 1080)]
    [InlineData(1281, 721, 1280, 720)]
    public void Fit_KeepsAspectNeverUpscalesAndIsEven(int width, int height, int expectedWidth, int expectedHeight)
    {
        Assert.Equal(new DisplaySize(expectedWidth, expectedHeight), OutputSize.Fit(width, height));
    }

    [Fact]
    public void Nv12Bytes_IsOneAndAHalfBytesPerPixel()
    {
        Assert.Equal(1920 * 1080 * 3 / 2, OutputSize.Nv12Bytes(new DisplaySize(1920, 1080)));
    }
}
