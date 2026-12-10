namespace CtrlSmart.Agent.Protocol.Messages;

/// <summary>Payload of <c>session.end</c>.</summary>
/// <param name="Reason">One of <see cref="SessionEndReasons"/>.</param>
public sealed record SessionEndPayload(string Reason);

/// <summary>Why a session ended. Mirrors <c>SESSION_END_REASONS</c>.</summary>
public static class SessionEndReasons
{
    /// <summary>The technician closed the viewer.</summary>
    public const string ViewerClosed = "viewer_closed";

    /// <summary>The agent side ended the session (helper exited, service stopping).</summary>
    public const string AgentClosed = "agent_closed";

    /// <summary>A step did not complete in time.</summary>
    public const string Timeout = "timeout";

    /// <summary>Something failed.</summary>
    public const string Error = "error";

    /// <summary>Access was withdrawn.</summary>
    public const string Revoked = "revoked";
}
