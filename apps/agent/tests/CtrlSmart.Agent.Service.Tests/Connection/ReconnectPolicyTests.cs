using CtrlSmart.Agent.Service.Connection;

namespace CtrlSmart.Agent.Service.Tests.Connection;

public sealed class ReconnectPolicyTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(4, 16)]
    [InlineData(8, 256)]
    [InlineData(9, 300)]
    [InlineData(1_000, 300)]
    public void NextDelay_StaysWithinTheExponentialCeiling(int failures, int ceilingSeconds)
    {
        var policy = new ReconnectPolicy(new Random(42));

        for (var sample = 0; sample < 200; sample++)
        {
            var delay = policy.NextDelay(failures);
            Assert.InRange(delay, TimeSpan.Zero, TimeSpan.FromSeconds(ceilingSeconds));
        }
    }

    [Fact]
    public void NextDelay_IsJittered()
    {
        var policy = new ReconnectPolicy(new Random(7));

        var delays = Enumerable.Range(0, 20).Select(_ => policy.NextDelay(5)).Distinct().Count();

        Assert.True(delays > 15, "Full jitter should give (almost) every attempt a different delay.");
    }

    [Fact]
    public void NextDelay_NegativeFailures_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ReconnectPolicy(new Random(1)).NextDelay(-1));
    }
}
