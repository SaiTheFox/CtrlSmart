using System.Buffers;
using System.Net;
using System.Net.WebSockets;
using System.Text;

namespace CtrlSmart.Agent.Service.Connection;

/// <summary>
/// The agent's WebSocket to the server: text frames only, one send at a time (a
/// <see cref="ClientWebSocket"/> allows a single outstanding send), and a size limit on
/// what it will buffer from the server.
/// </summary>
internal sealed class AgentSocket : IDisposable
{
    /// <summary>Largest inbound message accepted. Comfortably above the 64 KiB SDP limit.</summary>
    public const int MaxMessageBytes = 256 * 1024;

    private const int ReceiveChunkBytes = 16 * 1024;

    private readonly ClientWebSocket _socket = new();
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    /// <summary>True while the socket can send and receive.</summary>
    public bool IsOpen => _socket.State == WebSocketState.Open;

    /// <summary>Opens the connection. Returns false when the server answered 401.</summary>
    /// <exception cref="WebSocketException">Any other connection failure.</exception>
    public async Task<bool> ConnectAsync(Uri url, string authorization, CancellationToken cancellationToken)
    {
        _socket.Options.SetRequestHeader("Authorization", authorization);
        _socket.Options.CollectHttpResponseDetails = true;
        // The application heartbeat (ping/pong text frames) replaces protocol-level keep-alives.
        _socket.Options.KeepAliveInterval = TimeSpan.Zero;
        try
        {
            await _socket.ConnectAsync(url, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (WebSocketException) when (_socket.HttpStatusCode == HttpStatusCode.Unauthorized)
        {
            return false;
        }
    }

    /// <summary>Sends one text message.</summary>
    public async Task SendTextAsync(string text, CancellationToken cancellationToken)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _socket.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    /// <summary>Receives the next whole text message, or null once the server closes.</summary>
    /// <exception cref="InvalidDataException">A binary or oversized message arrived.</exception>
    public async Task<string?> ReceiveTextAsync(CancellationToken cancellationToken)
    {
        var buffer = new ArrayBufferWriter<byte>(ReceiveChunkBytes);
        while (true)
        {
            var result = await _socket.ReceiveAsync(buffer.GetMemory(ReceiveChunkBytes), cancellationToken).ConfigureAwait(false);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                return null;
            }

            if (result.MessageType != WebSocketMessageType.Text)
            {
                throw new InvalidDataException("The server sent a binary frame.");
            }

            buffer.Advance(result.Count);
            if (buffer.WrittenCount > MaxMessageBytes)
            {
                throw new InvalidDataException($"The server sent a message over {MaxMessageBytes} bytes.");
            }

            if (result.EndOfMessage)
            {
                return Encoding.UTF8.GetString(buffer.WrittenSpan);
            }
        }
    }

    /// <summary>Closes cleanly so the server marks the device offline at once.</summary>
    public async Task CloseAsync(string reason, CancellationToken cancellationToken)
    {
        if (_socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
        {
            await _socket.CloseAsync(WebSocketCloseStatus.NormalClosure, reason, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _socket.Dispose();
        _sendLock.Dispose();
    }
}
