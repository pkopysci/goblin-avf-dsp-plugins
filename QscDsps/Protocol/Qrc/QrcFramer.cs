using System.Text;
using QscDsps.Exceptions;

namespace QscDsps.Protocol.Qrc;

/// <summary>
/// Splits an inbound QRC byte stream on the ASCII NUL (0x00) delimiter into complete UTF-8 JSON-RPC
/// frames, and encodes outbound JSON text into the null-terminated wire format. The accumulation
/// buffer starts at 16 KiB and doubles up to a configurable maximum; a frame that never terminates
/// before the maximum is reached raises <see cref="FrameTooLargeException"/>.
/// </summary>
internal sealed class QrcFramer(int maxFrameBytes = 16 * 1024 * 1024)
{
    private const int InitialCapacity = 16 * 1024;

    private readonly int _maxFrameBytes = maxFrameBytes;
    private byte[] _buffer = new byte[InitialCapacity];
    private int _length;

    /// <summary>
    /// Processes a chunk of freshly received bytes, returning zero or more complete JSON frames
    /// (as UTF-8 decoded strings) found within it. Any trailing, unterminated bytes are retained
    /// internally for the next call.
    /// </summary>
    /// <param name="data">The bytes received from the transport.</param>
    /// <returns>The complete frames found in order.</returns>
    /// <exception cref="FrameTooLargeException">The accumulated frame exceeded the configured maximum size.</exception>
    public List<string> Process(byte[] data)
    {
        var frames = new List<string>();
        var start = 0;

        for (var i = 0; i < data.Length; i++)
        {
            if (data[i] != 0x00)
            {
                continue;
            }

            Append(data, start, i - start);
            frames.Add(Encoding.UTF8.GetString(_buffer, 0, _length));
            _length = 0;
            start = i + 1;
        }

        if (start < data.Length)
        {
            Append(data, start, data.Length - start);
        }

        return frames;
    }

    /// <summary>Encodes a JSON payload as a null-terminated UTF-8 QRC frame.</summary>
    /// <param name="json">The JSON text to encode.</param>
    /// <returns>The framed bytes ready to write to the transport.</returns>
    public static byte[] Encode(string json)
    {
        var jsonBytes = Encoding.UTF8.GetBytes(json);
        var framed = new byte[jsonBytes.Length + 1];
        Array.Copy(jsonBytes, framed, jsonBytes.Length);
        framed[^1] = 0x00;
        return framed;
    }

    private void Append(byte[] data, int offset, int count)
    {
        if (count == 0)
        {
            return;
        }

        EnsureCapacity(_length + count);
        Array.Copy(data, offset, _buffer, _length, count);
        _length += count;
    }

    private void EnsureCapacity(int needed)
    {
        if (needed > _maxFrameBytes)
        {
            throw new FrameTooLargeException($"QRC frame exceeded the maximum size of {_maxFrameBytes} bytes");
        }

        if (needed <= _buffer.Length)
        {
            return;
        }

        var newCapacity = _buffer.Length;
        while (newCapacity < needed)
        {
            newCapacity = Math.Min(newCapacity * 2, _maxFrameBytes);
        }

        Array.Resize(ref _buffer, newCapacity);
    }
}
