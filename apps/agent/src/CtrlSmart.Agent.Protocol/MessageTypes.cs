namespace CtrlSmart.Agent.Protocol;

/// <summary>
/// Every message <c>type</c> string. Mirrors packages/protocol/src/message-types.ts.
/// </summary>
public static class MessageTypes
{
    /// <summary>An error reply. Payload: <see cref="Messages.ErrorPayload"/>.</summary>
    public const string Error = "error";
}
