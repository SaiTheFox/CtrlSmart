namespace CtrlSmart.Agent.Protocol.Messages;

/// <summary>
/// Error codes defined so far. <see cref="ErrorPayload.Code"/> stays an open string on the
/// wire so an older agent can still read an error carrying a code added later.
/// </summary>
public static class ProtocolErrorCodes
{
    /// <summary>The message failed envelope or payload validation.</summary>
    public const string InvalidMessage = "invalid_message";
}
