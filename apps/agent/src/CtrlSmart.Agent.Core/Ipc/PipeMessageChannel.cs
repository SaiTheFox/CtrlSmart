using System.Buffers.Binary;
using System.Text;

namespace CtrlSmart.Agent.Core.Ipc;

/// <summary>
/// Whole messages over a byte stream (the service ⇄ helper named pipe, brief §8.4): each frame
/// is a 4-byte little-endian length followed by that many bytes of UTF-8 JSON. Sends are
/// serialized so concurrent writers cannot interleave frames.
/// </summary>
/// <param name="stream">The connected pipe. The channel does not own it.</param>
public sealed class PipeMessageChannel(Stream stream) : IDisposable
{
    /// <summary>Largest frame either side accepts; a peer sending more is broken or hostile.</summary>
    public const int MaxFrameBytes = 1024 * 1024;

    private const int HeaderBytes = sizeof(int);

    private readonly SemaphoreSlim _sendLock = new(1, 1);

    /// <summary>Writes one message.</summary>
    public async Task SendAsync(string message, CancellationToken cancellationToken)
    {
        var length = Encoding.UTF8.GetByteCount(message);
        if (length > MaxFrameBytes)
        {
            throw new ArgumentException($"Message of {length} bytes exceeds the {MaxFrameBytes}-byte frame limit.", nameof(message));
        }

        var frame = new byte[HeaderBytes + length];
        BinaryPrimitives.WriteInt32LittleEndian(frame, length);
        Encoding.UTF8.GetBytes(message, frame.AsSpan(HeaderBytes));
        await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await stream.WriteAsync(frame, cancellationToken).ConfigureAwait(false);
            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    /// <summary>Reads the next message, or null when the other side closed between frames.</summary>
    /// <exception cref="InvalidDataException">A truncated or oversized frame.</exception>
    public async Task<string?> ReceiveAsync(CancellationToken cancellationToken)
    {
        var header = new byte[HeaderBytes];
        var headerRead = await stream.ReadAtLeastAsync(header, HeaderBytes, throwOnEndOfStream: false, cancellationToken)
            .ConfigureAwait(false);
        if (headerRead == 0)
        {
            return null;
        }

        if (headerRead < HeaderBytes)
        {
            throw new InvalidDataException("The pipe closed in the middle of a frame header.");
        }

        var length = BinaryPrimitives.ReadInt32LittleEndian(header);
        if (length is < 0 or > MaxFrameBytes)
        {
            throw new InvalidDataException($"Frame length {length} is outside 0..{MaxFrameBytes}.");
        }

        var body = new byte[length];
        await stream.ReadExactlyAsync(body, cancellationToken).ConfigureAwait(false);
        return Encoding.UTF8.GetString(body);
    }

    /// <inheritdoc />
    public void Dispose() => _sendLock.Dispose();
}
