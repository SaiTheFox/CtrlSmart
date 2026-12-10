namespace CtrlSmart.Agent.Desktop.Session;

/// <summary>Time limits for one helper session.</summary>
/// <param name="Request">From connecting to the pipe until <c>session.request</c> arrives.</param>
/// <param name="Connect">From the offer until the peer connection is up (ICE and DTLS).</param>
/// <param name="EndReportGrace">
/// After the peer connection closes, how long to wait for the server's own <c>session.end</c>
/// before reporting an error: a viewer that leaves closes both at about the same time, and the
/// server's reason (<c>viewer_closed</c>) is the accurate one for the audit log.
/// </param>
internal sealed record SessionTimeouts(TimeSpan Request, TimeSpan Connect, TimeSpan EndReportGrace)
{
    /// <summary>The production limits.</summary>
    public static SessionTimeouts Default { get; } =
        new(Request: TimeSpan.FromSeconds(10), Connect: TimeSpan.FromSeconds(30), EndReportGrace: TimeSpan.FromSeconds(2));
}
