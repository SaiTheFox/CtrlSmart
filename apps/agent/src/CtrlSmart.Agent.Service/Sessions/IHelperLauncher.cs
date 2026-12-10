namespace CtrlSmart.Agent.Service.Sessions;

/// <summary>Starts the desktop helper for a session and connects to it (brief §8.2, §8.5).</summary>
internal interface IHelperLauncher
{
    /// <summary>Launches the helper and waits for it to connect to its pipe.</summary>
    Task<HelperLaunchResult> LaunchAsync(Guid sessionId, CancellationToken cancellationToken);
}

/// <summary>How a launch went.</summary>
internal abstract record HelperLaunchResult;

/// <summary>The helper is running and connected.</summary>
/// <param name="Connection">The pipe to it; disposing it stops the helper.</param>
internal sealed record HelperLaunched(IHelperConnection Connection) : HelperLaunchResult;

/// <summary>No helper: the session is rejected with <paramref name="RejectedReason"/>.</summary>
/// <param name="RejectedReason">A <c>session.rejected</c> reason, see <c>SessionRejectedReasons</c>.</param>
internal sealed record HelperNotLaunched(string RejectedReason) : HelperLaunchResult;

/// <summary>
/// The service's end of one helper's pipe. Disposing it closes the pipe, gives the helper a
/// moment to exit on its own, then kills it.
/// </summary>
internal interface IHelperConnection : IAsyncDisposable
{
    /// <summary>Sends one message to the helper.</summary>
    Task SendAsync(string frame, CancellationToken cancellationToken);

    /// <summary>The next message from the helper, or null once it has closed the pipe or exited.</summary>
    Task<string?> ReceiveAsync(CancellationToken cancellationToken);
}
