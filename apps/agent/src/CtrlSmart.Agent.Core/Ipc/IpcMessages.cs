using System.Text.Json;
using System.Text.Json.Serialization;
using CtrlSmart.Agent.Protocol;
using CtrlSmart.Agent.Protocol.Messages;

namespace CtrlSmart.Agent.Core.Ipc;

/// <summary>
/// Message types that exist only on the service ⇄ helper pipe (brief §8.4). Everything else on
/// the pipe is an ordinary protocol message relayed to or from the server.
/// </summary>
public static class IpcMessageTypes
{
    /// <summary>
    /// Helper → service: capture and the peer connection are set up; the offer follows.
    /// Payload: <see cref="IpcReadyPayload"/>.
    /// </summary>
    public const string Ready = "ipc.ready";
}

/// <summary>Payload of <c>ipc.ready</c>.</summary>
/// <param name="Display">Size of the video the helper will send, reported to the viewer in <c>session.accepted</c>.</param>
public sealed record IpcReadyPayload(DisplaySize Display);

/// <summary>Writes and reads the IPC-only messages in the normal protocol envelope.</summary>
public static class IpcMessages
{
    /// <summary>Builds an <c>ipc.ready</c> frame.</summary>
    public static string WriteReady(Guid sessionId, DisplaySize display) =>
        MessageWriter.Write(IpcMessageTypes.Ready, new IpcReadyPayload(display), IpcJsonContext.Default.IpcReadyPayload, sessionId);

    /// <summary>
    /// The display size from an <c>ipc.ready</c> envelope for <paramref name="sessionId"/>; null
    /// when the envelope is anything else or the size is not positive.
    /// </summary>
    public static DisplaySize? ReadReady(Envelope envelope, Guid sessionId)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        if (envelope.Type != IpcMessageTypes.Ready || envelope.SessionId != sessionId)
        {
            return null;
        }

        try
        {
            var display = envelope.Payload.Deserialize(IpcJsonContext.Default.IpcReadyPayload)?.Display;
            return display is { Width: > 0, Height: > 0 } ? display : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>Source-generated JSON contracts for the IPC-only messages.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(IpcReadyPayload))]
public sealed partial class IpcJsonContext : JsonSerializerContext;
