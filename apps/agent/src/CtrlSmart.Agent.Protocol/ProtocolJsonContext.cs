using System.Text.Json.Serialization;
using CtrlSmart.Agent.Protocol.Api;
using CtrlSmart.Agent.Protocol.Messages;

namespace CtrlSmart.Agent.Protocol;

/// <summary>
/// Source-generated JSON contracts for every protocol type. camelCase names, nulls
/// omitted, and missing or null non-nullable fields rejected at deserialization.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(Envelope))]
[JsonSerializable(typeof(ErrorPayload))]
[JsonSerializable(typeof(AgentHelloPayload))]
[JsonSerializable(typeof(ServerWelcomePayload))]
[JsonSerializable(typeof(SessionRequestPayload))]
[JsonSerializable(typeof(SessionAcceptedPayload))]
[JsonSerializable(typeof(SessionRejectedPayload))]
[JsonSerializable(typeof(SessionEndPayload))]
[JsonSerializable(typeof(SdpPayload))]
[JsonSerializable(typeof(IcePayload))]
[JsonSerializable(typeof(SessionControlPayload))]
[JsonSerializable(typeof(SessionCommandPayload))]
[JsonSerializable(typeof(InputMovePayload))]
[JsonSerializable(typeof(InputButtonPayload))]
[JsonSerializable(typeof(InputWheelPayload))]
[JsonSerializable(typeof(InputKeyPayload))]
[JsonSerializable(typeof(InputReleasePayload))]
[JsonSerializable(typeof(InputTextPayload))]
[JsonSerializable(typeof(EnrollRequest))]
[JsonSerializable(typeof(EnrollResponse))]
public sealed partial class ProtocolJsonContext : JsonSerializerContext;
