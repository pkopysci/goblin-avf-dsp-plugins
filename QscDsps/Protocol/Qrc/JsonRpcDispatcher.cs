using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using QscDsps.Exceptions;
using QscDsps.Logging;
using QscDsps.Transport;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace QscDsps.Protocol.Qrc;

/// <summary>
/// Frames outbound JSON-RPC requests onto a transport, parses inbound frames, and correlates
/// responses back to their originating request by id. <c>ChangeGroup.Poll</c> pushes are handled
/// separately: on real Core firmware they arrive as <c>id</c>-less notifications naming the change
/// group's string <c>Id</c> in <c>params</c> (not as a response correlated to the original
/// <c>ChangeGroup.AutoPoll</c> request's numeric id, despite what some QRC documentation implies).
/// </summary>
internal sealed partial class JsonRpcDispatcher
{
    private const string ChangeGroupPollMethod = "ChangeGroup.Poll";

    private readonly IConnectionTransport _transport;
    private readonly PluginLog _log;
    private readonly QrcFramer _framer = new();
    private readonly ConcurrentDictionary<long, TaskCompletionSource<JsonRpcResponse>> _pending = new();
    private readonly ConcurrentDictionary<string, Action<JToken>> _changeGroupSubscriptions = new();
    private long _nextId;

    /// <summary>Initializes a new instance of the <see cref="JsonRpcDispatcher"/> class.</summary>
    /// <param name="transport">The transport frames are written to and read from.</param>
    /// <param name="log">The log sink for this connection.</param>
    public JsonRpcDispatcher(IConnectionTransport transport, PluginLog log)
    {
        _transport = transport;
        _log = log;
        _transport.RxReceived += (_, e) => OnBytesReceived(e.Arg);
    }

    /// <summary>Raised when a complete, well-formed notification (no <c>id</c>) is received.</summary>
    public event Action<JsonRpcNotification>? NotificationReceived;

    /// <summary>Raised when the inbound stream produces a frame that exceeds the configured maximum size.</summary>
    public event Action<Exception>? FrameFault;

    /// <summary>Allocates the next monotonic request id.</summary>
    /// <returns>A new, unique request id.</returns>
    public long NextId() => Interlocked.Increment(ref _nextId);

    /// <summary>Subscribes a change group (by its string <c>Id</c>) to receive <c>ChangeGroup.Poll</c> pushes.</summary>
    /// <param name="groupId">The change group's string id (e.g. <c>"qsc-plugin-state"</c>).</param>
    /// <param name="onChanges">Invoked with the <c>Changes</c> array from each push naming this group.</param>
    public void RegisterChangeGroup(string groupId, Action<JToken> onChanges) => _changeGroupSubscriptions[groupId] = onChanges;

    /// <summary>Removes a previously registered change-group subscription.</summary>
    /// <param name="groupId">The change group's string id to remove.</param>
    public void UnregisterChangeGroup(string groupId) => _changeGroupSubscriptions.TryRemove(groupId, out _);

    /// <summary>Sends a request and asynchronously awaits its correlated response.</summary>
    /// <param name="request">The request to send. Must carry a non-null <see cref="JsonRpcRequest.Id"/>.</param>
    /// <returns>The correlated response.</returns>
    public Task<JsonRpcResponse> SendAsync(JsonRpcRequest request)
    {
        var tcs = new TaskCompletionSource<JsonRpcResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[request.Id!.Value] = tcs;
        WriteFrame(request);
        return tcs.Task;
    }

    /// <summary>Sends a request or notification without waiting for a response (e.g. <c>NoOp</c>, fire-and-forget writes).</summary>
    /// <param name="request">The request or notification to send.</param>
    public void Send(JsonRpcRequest request) => WriteFrame(request);

    private void WriteFrame(JsonRpcRequest request)
    {
        var json = JsonConvert.SerializeObject(request);
        _log.Debug($"{nameof(JsonRpcDispatcher)}.{nameof(WriteFrame)}: -> {RedactIfLogon(request.Method, json)}");
        _transport.Send(QrcFramer.Encode(json));
    }

    private static string RedactIfLogon(string method, string json) =>
        method == "Logon" ? PasswordFieldRegex().Replace(json, "\"Password\":\"***\"") : json;

    private void OnBytesReceived(byte[] data)
    {
        List<string> frames;
        try
        {
            frames = _framer.Process(data);
        }
        catch (FrameTooLargeException ex)
        {
            _log.Error(ex);
            FrameFault?.Invoke(ex);
            return;
        }

        foreach (var frame in frames)
        {
            try
            {
                HandleFrame(frame);
            }
            catch (Exception ex)
            {
                // A single malformed/unexpected frame must never take down the receive loop (and,
                // by extension, the TCP connection) — log it and keep processing subsequent frames.
                _log.Error(ex);
            }
        }
    }

    private void HandleFrame(string frame)
    {
        // _log.Debug($"{nameof(JsonRpcDispatcher)}.{nameof(HandleFrame)}: <- {frame}");

        JObject obj;
        try
        {
            obj = JObject.Parse(frame);
        }
        catch (JsonException ex)
        {
            _log.Warn($"failed to parse inbound QRC frame: {ex.Message}");
            return;
        }

        // Checked ahead of the id/no-id branch below: real Core firmware pushes ChangeGroup.Poll
        // deltas as id-less notifications, but the params shape (and the id-correlated shape some
        // QRC documentation describes) both carry the same {Id, Changes} payload, so route on
        // method name regardless of whether an "id" happens to be present.
        if (obj["method"]?.Value<string>() == ChangeGroupPollMethod)
        {
            HandleChangeGroupPoll(obj);
            return;
        }

        if (obj.TryGetValue("id", out var idToken) && idToken.Type != JTokenType.Null)
        {
            HandleResponse(obj.ToObject<JsonRpcResponse>()!);
            return;
        }

        if (obj.ContainsKey("method"))
        {
            NotificationReceived?.Invoke(obj.ToObject<JsonRpcNotification>()!);
            return;
        }

        _log.Warn($"unrecognized inbound QRC frame: {frame}");
    }

    private void HandleChangeGroupPoll(JObject obj)
    {
        var paramsObj = obj["params"] as JObject;
        var groupId = paramsObj?["Id"]?.Value<string>();
        var changes = paramsObj?["Changes"] as JArray ?? new JArray();

        if (string.IsNullOrEmpty(groupId) || !_changeGroupSubscriptions.TryGetValue(groupId, out var onChanges))
        {
            _log.Warn($"{nameof(JsonRpcDispatcher)}.{nameof(HandleChangeGroupPoll)}: no subscription for change group '{groupId}'; discarding");
            return;
        }

        if (changes.Count > 0)
        {
            _log.Debug($"{nameof(JsonRpcDispatcher)}.{nameof(HandleChangeGroupPoll)}: group '{groupId}', {changes.Count} change(s)");
        }

        onChanges(changes);
    }

    private void HandleResponse(JsonRpcResponse response)
    {
        if (_pending.TryRemove(response.Id, out var tcs))
        {
            tcs.TrySetResult(response);
            return;
        }

        _log.Debug($"{nameof(JsonRpcDispatcher)}.{nameof(HandleResponse)}: unknown response id {response.Id}; discarding");
    }

    [GeneratedRegex("\"Password\"\\s*:\\s*\"[^\"]*\"")]
    private static partial Regex PasswordFieldRegex();
}
