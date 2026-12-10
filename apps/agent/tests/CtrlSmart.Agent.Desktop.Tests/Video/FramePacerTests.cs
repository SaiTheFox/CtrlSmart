using CtrlSmart.Agent.Desktop.Video;

namespace CtrlSmart.Agent.Desktop.Tests.Video;

public sealed class FramePacerTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1.0 / 30);
    private static readonly TimeSpan First = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Late = TimeSpan.FromMilliseconds(10);

    [Fact]
    public void TimeUntilDue_BeforeFirstFrame_IsZero()
    {
        Assert.Equal(TimeSpan.Zero, new FramePacer(30).TimeUntilDue(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void TimeUntilDue_RightAfterAFrame_IsTheRestOfTheInterval()
    {
        var pacer = new FramePacer(30);
        pacer.MarkSent(First);

        Assert.Equal(Interval - Late, pacer.TimeUntilDue(First + Late));
    }

    [Fact]
    public void TimeUntilDue_AfterTheInterval_IsZero()
    {
        var pacer = new FramePacer(30);
        pacer.MarkSent(First);

        Assert.Equal(TimeSpan.Zero, pacer.TimeUntilDue(First + Interval));
    }

    [Fact]
    public void MarkSent_SlightlyLate_KeepsToTheSchedule()
    {
        var pacer = new FramePacer(30);
        pacer.MarkSent(First);
        pacer.MarkSent(First + Interval + Late);

        Assert.Equal(Interval - Late, pacer.TimeUntilDue(First + Interval + Late));
    }

    [Fact]
    public void MarkSent_AfterAPause_RestartsTheSchedule()
    {
        var pacer = new FramePacer(30);
        pacer.MarkSent(First);
        var afterPause = First + TimeSpan.FromSeconds(5);
        pacer.MarkSent(afterPause);

        Assert.Equal(Interval, pacer.TimeUntilDue(afterPause));
    }
}
