using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace QscDsps.Protocol.Qrc;

/// <summary>An inbound JSON-RPC 2.0 response (result or error) correlated to a prior request by <see cref="Id"/>.</summary>
internal sealed class JsonRpcResponse
{
    /// <summary>Gets the JSON-RPC protocol version.</summary>
    [JsonProperty("jsonrpc")]
    public string JsonRpc { get; init; } = "2.0";

    /// <summary>Gets the id echoed back from the originating request.</summary>
    [JsonProperty("id")]
    public long Id { get; init; }

    /// <summary>Gets the success result payload, or null when <see cref="Error"/> is populated.</summary>
    [JsonProperty("result", NullValueHandling = NullValueHandling.Ignore)]
    public JToken? Result { get; init; }

    /// <summary>Gets the error payload, or null on success.</summary>
    [JsonProperty("error", NullValueHandling = NullValueHandling.Ignore)]
    public JsonRpcError? Error { get; init; }
}
