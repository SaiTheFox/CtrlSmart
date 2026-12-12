namespace CtrlSmart.Agent.Protocol;

/// <summary>
/// Every message <c>type</c> string. Mirrors packages/protocol/src/message-types.ts.
/// </summary>
public static class MessageTypes
{
    /// <summary>An error reply. Payload: <see cref="Messages.ErrorPayload"/>.</summary>
    public const string Error = "error";

    /// <summary>Agent → server on connect. Payload: <see cref="Messages.AgentHelloPayload"/>.</summary>
    public const string AgentHello = "agent.hello";

    /// <summary>Server → agent reply to hello. Payload: <see cref="Messages.ServerWelcomePayload"/>.</summary>
    public const string ServerWelcome = "server.welcome";

    /// <summary>Server → agent. Payload: <see cref="Messages.SessionRequestPayload"/>.</summary>
    public const string SessionRequest = "session.request";

    /// <summary>Agent → viewer. Payload: <see cref="Messages.SessionAcceptedPayload"/>.</summary>
    public const string SessionAccepted = "session.accepted";

    /// <summary>Agent or server → viewer. Payload: <see cref="Messages.SessionRejectedPayload"/>.</summary>
    public const string SessionRejected = "session.rejected";

    /// <summary>Any side → the others. Payload: <see cref="Messages.SessionEndPayload"/>.</summary>
    public const string SessionEnd = "session.end";

    /// <summary>Viewer → agent: control on or off. Payload: <see cref="Messages.SessionControlPayload"/>.</summary>
    public const string SessionControl = "session.control";

    /// <summary>Viewer → agent: run a command on the endpoint. Payload: <see cref="Messages.SessionCommandPayload"/>.</summary>
    public const string SessionCommand = "session.command";

    /// <summary>Agent → viewer. Payload: <see cref="Messages.SdpPayload"/>.</summary>
    public const string SignalOffer = "signal.offer";

    /// <summary>Viewer → agent. Payload: <see cref="Messages.SdpPayload"/>.</summary>
    public const string SignalAnswer = "signal.answer";

    /// <summary>Both directions. Payload: <see cref="Messages.IcePayload"/>.</summary>
    public const string SignalIce = "signal.ice";

    /// <summary>Viewer → agent over the data channel. Payload: <see cref="Messages.InputMovePayload"/>.</summary>
    public const string InputMove = "input.move";

    /// <summary>Viewer → agent over the data channel. Payload: <see cref="Messages.InputButtonPayload"/>.</summary>
    public const string InputButton = "input.button";

    /// <summary>Viewer → agent over the data channel. Payload: <see cref="Messages.InputWheelPayload"/>.</summary>
    public const string InputWheel = "input.wheel";

    /// <summary>Viewer → agent over the data channel. Payload: <see cref="Messages.InputKeyPayload"/>.</summary>
    public const string InputKey = "input.key";

    /// <summary>Viewer → agent over the data channel. Payload: <see cref="Messages.InputReleasePayload"/>.</summary>
    public const string InputRelease = "input.release";

    /// <summary>Viewer → agent over the data channel. Payload: <see cref="Messages.InputTextPayload"/>.</summary>
    public const string InputText = "input.text";
}

/// <summary>
/// Heartbeat text frames, outside the envelope so the server answers without waking the
/// device's Durable Object. Mirrors <c>HEARTBEAT_PING</c>/<c>HEARTBEAT_PONG</c>.
/// </summary>
public static class Heartbeat
{
    /// <summary>Sent by the agent.</summary>
    public const string Ping = "ping";

    /// <summary>Returned by the server.</summary>
    public const string Pong = "pong";
}
