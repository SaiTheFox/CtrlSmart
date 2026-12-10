namespace CtrlSmart.Agent.Protocol.Messages;

/// <summary>Payload of <c>session.rejected</c>.</summary>
/// <param name="Reason">One of <see cref="SessionRejectedReasons"/>.</param>
public sealed record SessionRejectedPayload(string Reason);

/// <summary>Why a session could not start. Mirrors <c>SESSION_REJECTED_REASONS</c>.</summary>
public static class SessionRejectedReasons
{
    /// <summary>No one is signed in at the console.</summary>
    public const string NoInteractiveSession = "no_interactive_session";

    /// <summary>The desktop helper could not be started or did not get ready in time.</summary>
    public const string HelperFailed = "helper_failed";

    /// <summary>Another session is already active on this device.</summary>
    public const string Busy = "busy";

    /// <summary>The agent is not connected.</summary>
    public const string AgentOffline = "agent_offline";

    /// <summary>Local policy forbids remote viewing.</summary>
    public const string PolicyDenied = "policy_denied";
}
