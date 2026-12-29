using System.Text;

namespace QscDsps.Protocol.Ecp;

/// <summary>Splits a single ECP line into whitespace-separated tokens, honoring double-quoted segments.</summary>
internal static class EcpLineTokenizer
{
    /// <summary>
    /// Tokenizes an ECP line. A double-quoted segment (with <see cref="EcpTextCodec.Unescape"/>-style
    /// escapes) is returned as a single, unescaped token; unquoted runs are split on whitespace.
    /// </summary>
    /// <param name="line">The line to tokenize (no trailing <c>\r</c>/<c>\n</c>).</param>
    /// <returns>The extracted tokens, in order.</returns>
    public static List<string> Tokenize(string line)
    {
        var tokens = new List<string>();
        var i = 0;

        while (i < line.Length)
        {
            if (char.IsWhiteSpace(line[i]))
            {
                i++;
                continue;
            }

            if (line[i] == '"')
            {
                var sb = new StringBuilder();
                i++;
                while (i < line.Length && line[i] != '"')
                {
                    if (line[i] == '\\' && i + 1 < line.Length)
                    {
                        sb.Append(line[i]).Append(line[i + 1]);
                        i += 2;
                        continue;
                    }

                    sb.Append(line[i]);
                    i++;
                }

                i++; // consume closing quote
                tokens.Add(EcpTextCodec.Unescape(sb.ToString()));
                continue;
            }

            var start = i;
            while (i < line.Length && !char.IsWhiteSpace(line[i]))
            {
                i++;
            }

            tokens.Add(line[start..i]);
        }

        return tokens;
    }
}
