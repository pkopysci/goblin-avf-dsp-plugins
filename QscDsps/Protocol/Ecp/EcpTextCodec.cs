using System.Text;

namespace QscDsps.Protocol.Ecp;

/// <summary>Escapes, quotes, and unescapes ECP string parameters per ECP §1.3.</summary>
internal static class EcpTextCodec
{
    /// <summary>Escapes <c>\n</c>, <c>\r</c>, <c>"</c>, and <c>\</c> in a raw string value.</summary>
    /// <param name="value">The raw, unescaped string.</param>
    /// <returns>The escaped string, without surrounding quotes.</returns>
    public static string Escape(string value)
    {
        var sb = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            switch (c)
            {
                case '\\':
                    sb.Append("\\\\");
                    break;
                case '"':
                    sb.Append("\\\"");
                    break;
                case '\n':
                    sb.Append("\\n");
                    break;
                case '\r':
                    sb.Append("\\r");
                    break;
                default:
                    sb.Append(c);
                    break;
            }
        }

        return sb.ToString();
    }

    /// <summary>Escapes and wraps a raw string value in double quotes, ready to embed in an ECP command.</summary>
    /// <param name="value">The raw, unescaped string.</param>
    /// <returns>The quoted, escaped string (e.g. <c>"My\"Value"</c>).</returns>
    public static string Quote(string value) => $"\"{Escape(value)}\"";

    /// <summary>Reverses <see cref="Escape"/>, recovering the original string from its escaped form.</summary>
    /// <param name="escaped">The escaped string, without surrounding quotes.</param>
    /// <returns>The original, unescaped string.</returns>
    public static string Unescape(string escaped)
    {
        var sb = new StringBuilder(escaped.Length);
        for (var i = 0; i < escaped.Length; i++)
        {
            if (escaped[i] != '\\' || i == escaped.Length - 1)
            {
                sb.Append(escaped[i]);
                continue;
            }

            i++;
            sb.Append(escaped[i] switch
            {
                'n' => '\n',
                'r' => '\r',
                '"' => '"',
                '\\' => '\\',
                _ => escaped[i],
            });
        }

        return sb.ToString();
    }
}
