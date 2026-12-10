using System.IO.Pipes;
using CtrlSmart.Agent.Core.Ipc;

namespace CtrlSmart.Agent.Desktop.Ipc;

/// <summary>Connects to the pipe the service created for this session and exchanges framed messages over it.</summary>
internal sealed class ServicePipe : IServicePipe, IAsyncDisposable
{
    /// <summary>How long the service's pipe has to accept us; it is created before the helper starts.</summary>
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);

    private readonly NamedPipeClientStream _stream;
    private readonly PipeMessageChannel _channel;

    private ServicePipe(NamedPipeClientStream stream)
    {
        _stream = stream;
        _channel = new PipeMessageChannel(stream);
    }

    /// <summary>Connects to <paramref name="pipeName"/>.</summary>
    /// <exception cref="TimeoutException">The pipe did not accept the connection in time.</exception>
    /// <exception cref="UnauthorizedAccessException">The pipe belongs to another account.</exception>
    public static async Task<ServicePipe> ConnectAsync(string pipeName, CancellationToken cancellationToken)
    {
        // CurrentUserOnly: the pipe must be owned by our own account (SYSTEM, or the developer in
        // dev mode), so a pipe planted by someone else is refused.
        var stream = new NamedPipeClientStream(
            ".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        try
        {
            await stream.ConnectAsync(ConnectTimeout, cancellationToken).ConfigureAwait(false);
            return new ServicePipe(stream);
        }
        catch
        {
            await stream.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc />
    public Task SendAsync(string frame, CancellationToken cancellationToken) => _channel.SendAsync(frame, cancellationToken);

    /// <inheritdoc />
    public async Task<string?> ReceiveAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await _channel.ReceiveAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or EndOfStreamException or InvalidDataException)
        {
            // A broken pipe means the service stopped or ended the session: either way, stop.
            return null;
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _channel.Dispose();
        await _stream.DisposeAsync().ConfigureAwait(false);
    }
}
