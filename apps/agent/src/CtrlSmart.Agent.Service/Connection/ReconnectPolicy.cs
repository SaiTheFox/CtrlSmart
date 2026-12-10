namespace CtrlSmart.Agent.Service.Connection;

/// <summary>
/// Exponential backoff with full jitter, 1 s growing to a 5 min cap (brief §8.2). Full jitter
/// spreads reconnects out, so a Worker redeploy does not bring every agent back at once.
/// </summary>
/// <param name="random">Source of jitter; tests pass a seeded instance.</param>
internal sealed class ReconnectPolicy(Random random)
{
    /// <summary>Upper bound of the first delay.</summary>
    public static readonly TimeSpan BaseDelay = TimeSpan.FromSeconds(1);

    /// <summary>No delay is ever longer than this.</summary>
    public static readonly TimeSpan MaxDelay = TimeSpan.FromMinutes(5);

    /// <summary>Doublings after which the cap is reached anyway; bounds the exponent.</summary>
    private const int MaxExponent = 16;

    /// <summary>The wait before the next attempt, after <paramref name="consecutiveFailures"/> failures in a row.</summary>
    public TimeSpan NextDelay(int consecutiveFailures)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(consecutiveFailures);
        var ceilingMs = Math.Min(
            MaxDelay.TotalMilliseconds,
            BaseDelay.TotalMilliseconds * Math.Pow(2, Math.Min(consecutiveFailures, MaxExponent)));
        return TimeSpan.FromMilliseconds(random.NextDouble() * ceilingMs);
    }
}
