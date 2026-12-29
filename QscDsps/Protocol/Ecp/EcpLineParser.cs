using System.Globalization;

namespace QscDsps.Protocol.Ecp;

/// <summary>Interprets tokenized ECP inbound lines into typed payloads for the connection manager to act on.</summary>
internal static class EcpLineParser
{
    /// <summary>The literal banner sent by an ECP Core requiring authentication.</summary>
    public const string LoginRequired = "login_required";

    /// <summary>The literal line confirming a successful login.</summary>
    public const string LoginSuccess = "login_success";

    /// <summary>The literal line reporting a failed login (the Core then closes the socket).</summary>
    public const string LoginFailed = "login_failed";

    /// <summary>Attempts to parse a line as an ECP <c>sr</c> status response.</summary>
    /// <param name="line">The raw inbound line.</param>
    /// <param name="status">The parsed status, when successful.</param>
    /// <returns>true if the line was a well-formed <c>sr</c> response.</returns>
    public static bool TryParseStatus(string line, out EcpStatusResponse? status)
    {
        status = null;
        var tokens = EcpLineTokenizer.Tokenize(line);
        if (tokens.Count != 5 || tokens[0] != "sr")
        {
            return false;
        }

        if (!int.TryParse(tokens[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var isPrimary) ||
            !int.TryParse(tokens[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out var isActive))
        {
            return false;
        }

        status = new EcpStatusResponse(tokens[1], tokens[2], isPrimary != 0, isActive != 0);
        return true;
    }

    /// <summary>Attempts to parse a line as an ECP <c>cv</c> scalar control value.</summary>
    /// <param name="line">The raw inbound line.</param>
    /// <param name="value">The parsed control value, when successful.</param>
    /// <returns>true if the line was a well-formed <c>cv</c> line.</returns>
    public static bool TryParseControlValue(string line, out EcpControlValue? value)
    {
        value = null;
        var tokens = EcpLineTokenizer.Tokenize(line);
        if (tokens.Count != 5 || tokens[0] != "cv")
        {
            return false;
        }

        if (!double.TryParse(tokens[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var rawValue) ||
            !double.TryParse(tokens[4], NumberStyles.Float, CultureInfo.InvariantCulture, out var position))
        {
            return false;
        }

        value = new EcpControlValue(tokens[1], tokens[2], rawValue, position);
        return true;
    }
}
