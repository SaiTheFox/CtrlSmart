using CtrlSmart.Agent.Desktop.Transport;
using CtrlSmart.Agent.Protocol.Messages;

namespace CtrlSmart.Agent.Desktop.Streaming;

/// <summary>Captures, encodes and sends the screen for one session.</summary>
internal interface IScreenStreamer : IDisposable
{
    /// <summary>The size of the video sent, reported in <c>session.accepted</c>.</summary>
    DisplaySize OutputSize { get; }

    /// <summary>Starts sending to <paramref name="transport"/>; the returned task completes when streaming stops.</summary>
    Task StartAsync(IMediaTransport transport, CancellationToken cancellationToken);
}
