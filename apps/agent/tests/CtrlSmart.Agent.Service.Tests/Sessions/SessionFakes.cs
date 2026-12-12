using System.Threading.Channels;
using CtrlSmart.Agent.Protocol;
using CtrlSmart.Agent.Protocol.Messages;
using CtrlSmart.Agent.Service.Connection;
using CtrlSmart.Agent.Service.Sessions;

namespace CtrlSmart.Agent.Service.Tests.Sessions;

/// <summary>How long a test waits for something that should happen almost at once.</summary>
internal static class Wait
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
}

/// <summary>Records what the agent sends to the server.</summary>
internal sealed class FakeServerChannel : IServerChannel
{
    private readonly Channel<string> _sent = Channel.CreateUnbounded<string>();

    public event EventHandler? Disconnected;

    public Task<bool> TrySendAsync(string frame, CancellationToken cancellationToken) =>
        Task.FromResult(_sent.Writer.TryWrite(frame));

    public void RaiseDisconnected() => Disconnected?.Invoke(this, EventArgs.Empty);

    /// <summary>The next frame sent to the server, parsed.</summary>
    public async Task<ParseResult> NextAsync() =>
        MessageParser.Parse(await _sent.Reader.ReadAsync().AsTask().WaitAsync(Wait.Timeout));

    public bool HasPending => _sent.Reader.TryPeek(out _);
}

/// <summary>A helper pipe whose other end the test drives.</summary>
internal sealed class FakeHelperConnection : IHelperConnection
{
    private readonly Channel<string> _toHelper = Channel.CreateUnbounded<string>();
    private readonly Channel<string> _fromHelper = Channel.CreateUnbounded<string>();

    public TaskCompletionSource Disposed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task SendAsync(string frame, CancellationToken cancellationToken)
    {
        _toHelper.Writer.TryWrite(frame);
        return Task.CompletedTask;
    }

    public async Task<string?> ReceiveAsync(CancellationToken cancellationToken) =>
        await _fromHelper.Reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false)
            ? await _fromHelper.Reader.ReadAsync(cancellationToken).ConfigureAwait(false)
            : null;

    public ValueTask DisposeAsync()
    {
        Disposed.TrySetResult();
        return ValueTask.CompletedTask;
    }

    /// <summary>The helper sends <paramref name="frame"/> to the service.</summary>
    public void HelperSends(string frame) => _fromHelper.Writer.TryWrite(frame);

    /// <summary>The helper closes its end of the pipe (exits).</summary>
    public void HelperCloses() => _fromHelper.Writer.TryComplete();

    /// <summary>Whether the service sent the helper something not yet taken by <see cref="NextToHelperAsync"/>.</summary>
    public bool HasPendingToHelper => _toHelper.Reader.TryPeek(out _);

    /// <summary>The next frame the service sent to the helper, parsed.</summary>
    public async Task<ParseResult> NextToHelperAsync() =>
        MessageParser.Parse(await _toHelper.Reader.ReadAsync().AsTask().WaitAsync(Wait.Timeout));
}

/// <summary>Records the machine commands that would have run; can be told to fail like Windows refusing.</summary>
internal sealed class FakeMachineCommands : IMachineCommands
{
    private readonly List<string> _calls = [];

    public bool Refuse { get; set; }

    public IReadOnlyList<string> Calls => _calls;

    public void SendCtrlAltDel() => Record(SessionCommands.CtrlAltDel);

    public bool SignOutConsoleUser()
    {
        Record(SessionCommands.SignOut);
        return true;
    }

    public void Restart() => Record(SessionCommands.Restart);

    public void ShutDown() => Record(SessionCommands.ShutDown);

    private void Record(string command)
    {
        if (Refuse)
        {
            throw new System.ComponentModel.Win32Exception(5, "Access is denied.");
        }

        _calls.Add(command);
    }
}

/// <summary>Hands out a prepared result, or waits until cancelled when there is none.</summary>
internal sealed class FakeHelperLauncher : IHelperLauncher
{
    public HelperLaunchResult? Result { get; set; }

    public int Launches { get; private set; }

    public async Task<HelperLaunchResult> LaunchAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        Launches++;
        if (Result is { } result)
        {
            return result;
        }

        await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
        throw new InvalidOperationException("unreachable");
    }
}
