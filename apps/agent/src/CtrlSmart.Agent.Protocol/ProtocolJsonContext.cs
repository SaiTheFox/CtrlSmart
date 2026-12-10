using System.Text.Json.Serialization;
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
public sealed partial class ProtocolJsonContext : JsonSerializerContext;
