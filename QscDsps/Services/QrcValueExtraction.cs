using Newtonsoft.Json.Linq;

namespace QscDsps.Services;

/// <summary>Extracts numeric and boolean values from a QRC <c>Changes</c> entry's <c>Value</c> token, which may arrive as a bool, int, float, or string.</summary>
internal static class QrcValueExtraction
{
    /// <summary>Extracts a boolean interpretation of a value token.</summary>
    /// <param name="token">The <c>Value</c> token from an AutoPoll delta.</param>
    public static bool ToBool(JToken? token) => token?.Type switch
    {
        JTokenType.Boolean => token.Value<bool>(),
        JTokenType.Integer => token.Value<long>() != 0,
        JTokenType.Float => token.Value<double>() != 0,
        JTokenType.String => bool.TryParse(token.Value<string>(), out var parsed) ? parsed : token.Value<string>() is not (null or "" or "0"),
        _ => false,
    };

    /// <summary>Extracts a numeric (double) interpretation of a value token.</summary>
    /// <param name="token">The <c>Value</c> token from an AutoPoll delta.</param>
    public static double ToDouble(JToken? token) => token?.Type switch
    {
        JTokenType.Float => token.Value<double>(),
        JTokenType.Integer => token.Value<long>(),
        JTokenType.Boolean => token.Value<bool>() ? 1 : 0,
        JTokenType.String => double.TryParse(token.Value<string>(), out var parsed) ? parsed : 0,
        _ => 0,
    };
}
