using CtrlSmart.Agent.Desktop.Video;

namespace CtrlSmart.Agent.Desktop.Tests.Video;

public sealed class BgraToNv12Tests
{
    [Theory]
    [InlineData(255, 255, 255, 235, 128, 128)]
    [InlineData(0, 0, 0, 16, 128, 128)]
    [InlineData(255, 0, 0, 82, 90, 240)]
    public void Convert_SolidColour_GivesBt601LimitedRange(byte r, byte g, byte b, byte y, byte u, byte v)
    {
        var nv12 = new byte[2 * 2 * 3 / 2];

        BgraToNv12.Convert(Solid(2, 2, r, g, b), 2 * 4, 2, 2, nv12, 2, 2);

        Assert.Equal([y, y, y, y, u, v], nv12);
    }

    [Fact]
    public void Convert_Downscale_SamplesTheSourceProportionally()
    {
        // 4x2 source: left half black, right half white; 2x2 output keeps one of each per row.
        var source = new byte[4 * 2 * 4];
        for (var row = 0; row < 2; row++)
        {
            new Span<byte>(source, (row * 16) + 8, 8).Fill(255);
        }

        var nv12 = new byte[2 * 2 * 3 / 2];
        BgraToNv12.Convert(source, 16, 4, 2, nv12, 2, 2);

        Assert.Equal([16, 235, 16, 235], nv12[..4]);
    }

    [Fact]
    public void Convert_StridePadding_IsSkipped()
    {
        const int Stride = 16;
        var source = new byte[Stride * 2];
        new Span<byte>(source, 8, 8).Fill(0x7F);
        new Span<byte>(source, Stride + 8, 8).Fill(0x7F);

        var nv12 = new byte[2 * 2 * 3 / 2];
        BgraToNv12.Convert(source, Stride, 2, 2, nv12, 2, 2);

        Assert.All(nv12[..4], luma => Assert.Equal(16, luma));
    }

    private static byte[] Solid(int width, int height, byte r, byte g, byte b)
    {
        var pixels = new byte[width * height * 4];
        for (var index = 0; index < pixels.Length; index += 4)
        {
            pixels[index] = b;
            pixels[index + 1] = g;
            pixels[index + 2] = r;
            pixels[index + 3] = 255;
        }

        return pixels;
    }
}
