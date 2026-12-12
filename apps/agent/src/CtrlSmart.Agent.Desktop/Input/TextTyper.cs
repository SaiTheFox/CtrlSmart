using CtrlSmart.Agent.Protocol.Messages;

namespace CtrlSmart.Agent.Desktop.Input;

/// <summary>
/// Types <c>input.text</c> a few characters at a time with a short pause between, so the
/// application receiving it keeps up (ADR-0012). Typing runs in the background, in the order the
/// text arrived; <see cref="Cancel"/> drops whatever is still waiting.
/// </summary>
/// <param name="typeChunk">Types one chunk; false stops typing and drops the rest (control is off, or Windows refused).</param>
/// <param name="pause">Pause after each chunk.</param>
internal sealed class TextTyper(Func<string, bool> typeChunk, TimeSpan pause)
{
    /// <summary>Characters per <c>SendInput</c> call.</summary>
    public const int ChunkLength = 32;

    /// <summary>
    /// Most text that may wait to be typed, in UTF-16 code units. More is refused, so a viewer
    /// cannot queue unbounded work.
    /// </summary>
    public const int MaxPendingLength = 4 * InputTextPayload.MaxLength;

    /// <summary>About 2,000 characters a second: fast, and slow enough for remote consoles and VMs.</summary>
    public static readonly TimeSpan DefaultPause = TimeSpan.FromMilliseconds(15);

    private readonly Lock _gate = new();
    private readonly Queue<string> _chunks = new();
    private int _pendingLength;
    private bool _typing;
    private Task _worker = Task.CompletedTask;

    /// <summary>Completes once nothing is left to type.</summary>
    public Task Idle
    {
        get
        {
            lock (_gate)
            {
                return _worker;
            }
        }
    }

    /// <summary>Queues <paramref name="text"/> to be typed. False when too much is already waiting.</summary>
    public bool Enqueue(string text)
    {
        // One line break character, so "\r\n" cannot become two Enters, even across chunks.
        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        lock (_gate)
        {
            if (_pendingLength + normalized.Length > MaxPendingLength)
            {
                return false;
            }

            foreach (var chunk in Split(normalized))
            {
                _chunks.Enqueue(chunk);
            }

            _pendingLength += normalized.Length;
            if (!_typing)
            {
                _typing = true;
                _worker = Task.Run(TypeAllAsync);
            }
        }

        return true;
    }

    /// <summary>Drops everything still waiting. A chunk being typed right now finishes.</summary>
    public void Cancel()
    {
        lock (_gate)
        {
            _chunks.Clear();
            _pendingLength = 0;
        }
    }

    private async Task TypeAllAsync()
    {
        while (NextChunk() is { } chunk)
        {
            if (!typeChunk(chunk))
            {
                Cancel();
                continue;
            }

            await Task.Delay(pause).ConfigureAwait(false);
        }
    }

    /// <summary>The next chunk, or null after marking typing as finished.</summary>
    private string? NextChunk()
    {
        lock (_gate)
        {
            if (_chunks.TryDequeue(out var chunk))
            {
                _pendingLength -= chunk.Length;
                return chunk;
            }

            _typing = false;
            return null;
        }
    }

    /// <summary>Cuts text into chunks without separating the two halves of a surrogate pair.</summary>
    private static IEnumerable<string> Split(string text)
    {
        for (var start = 0; start < text.Length;)
        {
            var length = Math.Min(ChunkLength, text.Length - start);
            if (length > 1 && start + length < text.Length && char.IsHighSurrogate(text[start + length - 1]))
            {
                length--;
            }

            yield return text.Substring(start, length);
            start += length;
        }
    }
}
