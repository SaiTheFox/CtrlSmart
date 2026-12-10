using System.IO.Pipes;
using CtrlSmart.Agent.Core.Ipc;
using CtrlSmart.Agent.Windows.Processes;

namespace CtrlSmart.Agent.Service.Sessions;

/// <summary>A connected helper: its pipe and its process (brief §8.2, "never leave an orphan").</summary>
internal sealed class HelperConnection(NamedPipeServerStream pipe, LaunchedProcess process) : IHelperConnection
{
    /// <summary>How long the helper has to exit by itself after the pipe closes (brief §3.1: 10 s).</summary>
    internal static readonly TimeSpan ExitGracePeriod = TimeSpan.FromSeconds(10);

    private readonly PipeMessageChannel _channel = new(pipe);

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
            // A broken or garbled pipe means the helper is gone or misbehaving: either way, done.
            return null;
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await pipe.DisposeAsync().ConfigureAwait(false);
        using var grace = new CancellationTokenSource(ExitGracePeriod);
        try
        {
            await process.WaitForExitAsync(grace.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            process.Kill();
        }

        process.Dispose();
        _channel.Dispose();
    }
}
