using Newtonsoft.Json;

namespace QscDsps.Protocol.Qrc;

/// <summary>An outbound JSON-RPC 2.0 request or notification (when <see cref="Id"/> is null) sent to a Q-SYS Core over QRC.</summary>
internal sealed class JsonRpcRequest
{
    /// <summary>Gets the JSON-RPC protocol version. Always the literal string "2.0".</summary>
    [JsonProperty("jsonrpc")]
    public string JsonRpc { get; init; } = "2.0";

    /// <summary>Gets the request's correlation id, or null for a fire-and-forget notification (e.g. <c>NoOp</c>).</summary>
    [JsonProperty("id", NullValueHandling = NullValueHandling.Ignore)]
    public long? Id { get; init; }

    /// <summary>Gets the QRC method name (e.g. <c>Control.Set</c>).</summary>
    [JsonProperty("method")]
    public required string Method { get; init; }

    /// <summary>Gets the method's parameters payload.</summary>
    [JsonProperty("params", NullValueHandling = NullValueHandling.Ignore)]
    public object? Params { get; init; }
}
