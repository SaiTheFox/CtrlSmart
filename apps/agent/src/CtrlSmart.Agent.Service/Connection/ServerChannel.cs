using System.Net.WebSockets;

namespace CtrlSmart.Agent.Service.Connection;

/// <summary>
/// Sends frames to the server on whatever connection is currently up. Components that
/// outlive a single connection (the session coordinator) send through this.
/// </summary>
internal interface IServerChannel
{
    /// <summary>Sends <paramref name="frame"/>. Returns false when no connection is up or it drops mid-send.</summary>
    Task<bool> TrySendAsync(string frame, CancellationToken cancellationToken);

    /// <summary>Raised after the connection drops, so per-connection work (sessions) can stop.</summary>
    event EventHandler? Disconnected;
}

/// <summary>The <see cref="IServerChannel"/> the connection service attaches each live socket to.</summary>
internal sealed class ServerChannel : IServerChannel
{
    private AgentSocket? _current;

    /// <inheritdoc />
    public event EventHandler? Disconnected;

    /// <inheritdoc />
    public async Task<bool> TrySendAsync(string frame, CancellationToken cancellationToken)
    {
        var socket = Volatile.Read(ref _current);
        if (socket is null || !socket.IsOpen)
        {
            return false;
        }

        try
        {
            await socket.SendTextAsync(frame, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception exception) when (exception is WebSocketException or ObjectDisposedException)
        {
            // The connection died under us; the receive loop reconnects, and callers treat this
            // like any other moment without a connection.
            return false;
        }
    }

    /// <summary>Makes <paramref name="socket"/> the current connection.</summary>
    public void Attach(AgentSocket socket) => Volatile.Write(ref _current, socket);

    /// <summary>Clears the current connection and raises <see cref="Disconnected"/>.</summary>
    public void Detach()
    {
        Volatile.Write(ref _current, null);
        Disconnected?.Invoke(this, EventArgs.Empty);
    }
}
