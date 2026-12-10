using CtrlSmart.Agent.Desktop.Video;

namespace CtrlSmart.Agent.Desktop.Tests.Video;

public sealed class FramePacerTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1.0 / 30);

    [Fact]
    public void TimeUntilDue_BeforeFirstFrame_IsZero()
    {
        Assert.Equal(TimeSpan.Zero, new FramePacer(30).TimeUntilDue(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void TimeUntilDue_RightAfterAFrame_IsTheRestOfTheInterval()
    {
        var pacer = new FramePacer(30);
        pacer.MarkSent(TimeSpan.FromSeconds(1));

        Assert.Equal(Interval - TimeSpan.FromMilliseconds(10), pacer.TimeUntilDue(TimeSpan.FromSeconds(1) + TimeSpan.FromMilliseconds(10)));
    }

    [Fact]
    public void TimeUntilDue_AfterTheInterval_IsZero()
    {
        var pacer = new FramePacer(30);
        pacer.MarkSent(TimeSpan.FromSeconds(1));

        Assert.Equal(TimeSpan.Zero, pacer.TimeUntilDue(TimeSpan.FromSeconds(1) + Interval));
    }
}
