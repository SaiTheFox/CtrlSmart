using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization.Metadata;

namespace CtrlSmart.Agent.Protocol;

/// <summary>
/// Maps each known message type to the JSON contract of its payload. A type missing
/// here is unknown to this agent and is logged and ignored (docs/protocol.md).
/// </summary>
public static class MessageCatalog
{
    private static readonly FrozenDictionary<string, JsonTypeInfo> PayloadContracts =
        new Dictionary<string, JsonTypeInfo>
        {
            [MessageTypes.Error] = ProtocolJsonContext.Default.ErrorPayload,
            [MessageTypes.AgentHello] = ProtocolJsonContext.Default.AgentHelloPayload,
            [MessageTypes.ServerWelcome] = ProtocolJsonContext.Default.ServerWelcomePayload,
            [MessageTypes.SessionRequest] = ProtocolJsonContext.Default.SessionRequestPayload,
            [MessageTypes.SessionAccepted] = ProtocolJsonContext.Default.SessionAcceptedPayload,
            [MessageTypes.SessionRejected] = ProtocolJsonContext.Default.SessionRejectedPayload,
            [MessageTypes.SessionEnd] = ProtocolJsonContext.Default.SessionEndPayload,
            [MessageTypes.SessionControl] = ProtocolJsonContext.Default.SessionControlPayload,
            [MessageTypes.SessionCommand] = ProtocolJsonContext.Default.SessionCommandPayload,
            [MessageTypes.SignalOffer] = ProtocolJsonContext.Default.SdpPayload,
            [MessageTypes.SignalAnswer] = ProtocolJsonContext.Default.SdpPayload,
            [MessageTypes.SignalIce] = ProtocolJsonContext.Default.IcePayload,
            [MessageTypes.InputMove] = ProtocolJsonContext.Default.InputMovePayload,
            [MessageTypes.InputButton] = ProtocolJsonContext.Default.InputButtonPayload,
            [MessageTypes.InputWheel] = ProtocolJsonContext.Default.InputWheelPayload,
            [MessageTypes.InputKey] = ProtocolJsonContext.Default.InputKeyPayload,
            [MessageTypes.InputRelease] = ProtocolJsonContext.Default.InputReleasePayload,
            [MessageTypes.InputText] = ProtocolJsonContext.Default.InputTextPayload,
        }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Every message type this agent understands.</summary>
    public static IEnumerable<string> KnownTypes => PayloadContracts.Keys;

    /// <summary>Gets the payload contract for <paramref name="type"/>, if the type is known.</summary>
    public static bool TryGetPayloadContract(
        string type,
        [NotNullWhen(true)] out JsonTypeInfo? payloadContract) =>
        PayloadContracts.TryGetValue(type, out payloadContract);
}
