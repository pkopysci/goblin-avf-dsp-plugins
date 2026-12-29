using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace QscDsps.Protocol.Qrc;

/// <summary>An inbound JSON-RPC 2.0 notification (no <c>id</c>), such as an unsolicited <c>EngineStatus</c> push.</summary>
internal sealed class JsonRpcNotification
{
    /// <summary>Gets the JSON-RPC protocol version.</summary>
    [JsonProperty("jsonrpc")]
    public string JsonRpc { get; init; } = "2.0";

    /// <summary>Gets the notification's method name.</summary>
    [JsonProperty("method")]
    public required string Method { get; init; }

    /// <summary>Gets the notification's parameters payload.</summary>
    [JsonProperty("params", NullValueHandling = NullValueHandling.Ignore)]
    public JToken? Params { get; init; }
}
