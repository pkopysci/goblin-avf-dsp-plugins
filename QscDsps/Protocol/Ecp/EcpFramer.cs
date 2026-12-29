using System.Text;
using QscDsps.Exceptions;

namespace QscDsps.Protocol.Ecp;

/// <summary>
/// Splits an inbound ECP byte stream on <c>\n</c> into complete lines (stripping an optional
/// trailing <c>\r</c> and ignoring empty lines), and encodes outbound command text by appending a
/// single <c>\n</c>. A line that never terminates before the configured maximum (default 64 KB)
/// raises <see cref="FrameTooLargeException"/>.
/// </summary>
internal sealed class EcpFramer(int maxFrameBytes = 64 * 1024)
{
    private readonly int _maxFrameBytes = maxFrameBytes;
    private readonly List<byte> _buffer = [];

    /// <summary>
    /// Processes a chunk of freshly received bytes, returning zero or more complete lines found
    /// within it. Trailing, unterminated bytes are retained internally for the next call.
    /// </summary>
    /// <param name="data">The bytes received from the transport.</param>
    /// <returns>The complete, non-empty lines found, in order, with any trailing <c>\r</c> stripped.</returns>
    /// <exception cref="FrameTooLargeException">A line exceeded the configured maximum size before terminating.</exception>
    public List<string> Process(byte[] data)
    {
        var lines = new List<string>();

        foreach (var b in data)
        {
            if (b == (byte)'\n')
            {
                if (_buffer.Count > 0 && _buffer[^1] == (byte)'\r')
                {
                    _buffer.RemoveAt(_buffer.Count - 1);
                }

                if (_buffer.Count > 0)
                {
                    lines.Add(Encoding.UTF8.GetString(_buffer.ToArray()));
                }

                _buffer.Clear();
                continue;
            }

            _buffer.Add(b);
            if (_buffer.Count > _maxFrameBytes)
            {
                _buffer.Clear();
                throw new FrameTooLargeException($"ECP line exceeded the maximum size of {_maxFrameBytes} bytes");
            }
        }

        return lines;
    }

    /// <summary>Encodes a command's text by appending a single LF terminator.</summary>
    /// <param name="commandText">The unterminated ECP command text.</param>
    /// <returns>The framed bytes ready to write to the transport.</returns>
    public static byte[] Encode(string commandText)
    {
        var textBytes = Encoding.UTF8.GetBytes(commandText);
        var framed = new byte[textBytes.Length + 1];
        Array.Copy(textBytes, framed, textBytes.Length);
        framed[^1] = (byte)'\n';
        return framed;
    }
}
