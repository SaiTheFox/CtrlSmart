using System.Threading.Channels;
using CtrlSmart.Agent.Desktop.Input;
using CtrlSmart.Agent.Desktop.Ipc;
using CtrlSmart.Agent.Desktop.Streaming;
using CtrlSmart.Agent.Desktop.Transport;
using CtrlSmart.Agent.Protocol;
using CtrlSmart.Agent.Protocol.Messages;
using CtrlSmart.Agent.Windows.Indicator;
using CtrlSmart.Agent.Windows.Input;

namespace CtrlSmart.Agent.Desktop.Tests.Session;

internal static class Wait
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
}

/// <summary>The service's side of the pipe, driven by the test.</summary>
internal sealed class FakeServicePipe : IServicePipe
{
    private readonly Channel<string> _toService = Channel.CreateUnbounded<string>();
    private readonly Channel<string> _toHelper = Channel.CreateUnbounded<string>();

    public Task SendAsync(string frame, CancellationToken cancellationToken)
    {
        _toService.Writer.TryWrite(frame);
        return Task.CompletedTask;
    }

    public async Task<string?> ReceiveAsync(CancellationToken cancellationToken) =>
        await _toHelper.Reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false)
            ? await _toHelper.Reader.ReadAsync(cancellationToken).ConfigureAwait(false)
            : null;

    public void ServiceSends(string frame) => _toHelper.Writer.TryWrite(frame);

    public void ServiceCloses() => _toHelper.Writer.TryComplete();

    public async Task<ParseResult> NextToServiceAsync() =>
        MessageParser.Parse(await _toService.Reader.ReadAsync().AsTask().WaitAsync(Wait.Timeout));

    public bool HasPending => _toService.Reader.TryPeek(out _);
}

internal sealed class FakeTransport : IMediaTransport
{
    private readonly TaskCompletionSource _connected = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public event Action<IcePayload>? LocalCandidate;

    public event Action<string>? InputReceived;

    public event Action? KeyframeRequested;

    public Task Connected => _connected.Task;

    public Task Closed => _closed.Task;

    public List<string> Answers { get; } = [];

    public Channel<IcePayload> RemoteCandidates { get; } = Channel.CreateUnbounded<IcePayload>();

    public bool Disposed { get; private set; }

    /// <summary>Raised during <see cref="CreateOfferAsync"/>, before the offer exists, as real stacks may.</summary>
    public IcePayload? CandidateDuringOffer { get; set; }

    public Task<string> CreateOfferAsync()
    {
        if (CandidateDuringOffer is { } candidate)
        {
            LocalCandidate?.Invoke(candidate);
        }

        return Task.FromResult("v=0 offer");
    }

    public bool SetAnswer(string sdp)
    {
        Answers.Add(sdp);
        return true;
    }

    public void AddRemoteCandidate(IcePayload candidate) => RemoteCandidates.Writer.TryWrite(candidate);

    public void SendFrame(TimeSpan timestamp, byte[] accessUnit)
    {
    }

    public void Dispose() => Disposed = true;

    public void Connect() => _connected.TrySetResult();

    public void FailToConnect() => _connected.TrySetException(new IOException("ICE failed"));

    public void Close() => _closed.TrySetResult();

    public void RaiseCandidate(IcePayload candidate) => LocalCandidate?.Invoke(candidate);

    public void RaiseKeyframeRequest() => KeyframeRequested?.Invoke();

    public void ReceiveInput(string frame) => InputReceived?.Invoke(frame);
}

internal sealed class FakeStreamer : IScreenStreamer
{
    public DisplaySize OutputSize { get; } = new(1920, 1080);

    public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>What <see cref="StartAsync"/> returns; the test completes or faults it.</summary>
    public TaskCompletionSource Streaming { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task StartAsync(IMediaTransport transport, CancellationToken cancellationToken)
    {
        Started.TrySetResult();
        cancellationToken.Register(() => Streaming.TrySetCanceled(cancellationToken));
        return Streaming.Task;
    }

    public void Dispose()
    {
    }
}

internal sealed class FakeIndicator : ISessionIndicator
{
    public string? Text { get; set; }

    public bool Hidden { get; private set; }

    public void SetMessage(string message) => Text = message;

    public void Dispose() => Hidden = true;
}

/// <summary>Records what would have been injected; can be told to fail like a secure desktop.</summary>
internal sealed class RecordingInjector : IInputInjector
{
    private readonly Lock _gate = new();
    private readonly List<string> _calls = [];

    public bool Refuse { get; set; }

    public IReadOnlyList<string> Calls
    {
        get
        {
            lock (_gate)
            {
                return [.. _calls];
            }
        }
    }

    public void MoveTo(double x, double y) => Record($"move {x} {y}");

    public void Button(PointerButton button, bool pressed) => Record($"{button} {(pressed ? "down" : "up")}");

    public void Wheel(int right, int down) => Record($"wheel {right} {down}");

    public void Key(KeyScanCode key, bool pressed) =>
        Record($"key {key.Code:X2}{(key.Extended ? "e" : string.Empty)} {(pressed ? "down" : "up")}");

    public void Text(string text) => Record($"text {text}");

    private void Record(string call)
    {
        if (Refuse)
        {
            throw new System.ComponentModel.Win32Exception(5, "Access is denied.");
        }

        lock (_gate)
        {
            _calls.Add(call);
        }
    }
}
