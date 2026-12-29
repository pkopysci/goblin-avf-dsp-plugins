using Newtonsoft.Json;

namespace QscDsps.Protocol.Qrc;

/// <summary>The <c>error</c> object of a JSON-RPC 2.0 response.</summary>
internal sealed class JsonRpcError
{
    /// <summary>Gets the numeric error code.</summary>
    [JsonProperty("code")]
    public int Code { get; init; }

    /// <summary>Gets the human-readable error message.</summary>
    [JsonProperty("message")]
    public string Message { get; init; } = string.Empty;
}
