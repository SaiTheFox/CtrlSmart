using System.Text.Json.Serialization;

namespace CtrlSmart.Agent.Core.Configuration;

/// <summary>The contents of <c>agent.json</c> (brief §8.7).</summary>
/// <param name="ServerUrl">
/// Base URL of the agent API, e.g. <c>https://agent.ctrlsmart.com</c>. The agent appends
/// <c>/agent/v1/…</c> to it.
/// </param>
/// <param name="LogLevel">Minimum log level; <c>Information</c> when absent.</param>
public sealed record AgentConfig(Uri ServerUrl, string? LogLevel = null);

/// <summary>Source-generated JSON contract for <see cref="AgentConfig"/>.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true,
    WriteIndented = true)]
[JsonSerializable(typeof(AgentConfig))]
public sealed partial class AgentConfigJsonContext : JsonSerializerContext;
