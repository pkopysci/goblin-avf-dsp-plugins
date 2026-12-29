using QscDsps.Commands;
using QscDsps.Logging;
using QscDsps.Protocol.Qrc;

namespace QscDsps.Services;

/// <summary>Emits QRC JSON-RPC requests for writes issued by the audio/routing/zone/trigger services.</summary>
internal sealed class QrcCommandSink(ICommandQueue<JsonRpcRequest> queue, Func<long> nextId, PluginLog log) : IDeviceCommandSink
{
    private readonly ICommandQueue<JsonRpcRequest> _queue = queue;
    private readonly Func<long> _nextId = nextId;

    /// <inheritdoc/>
    public void SetValue(string tag, int deviceValue) => Enqueue(QrcRequestFactory.ControlSet(_nextId(), tag, deviceValue), tag);

    /// <inheritdoc/>
    public void SetPosition(string tag, double position) => Enqueue(QrcRequestFactory.ControlSetPosition(_nextId(), tag, position), tag);

    /// <inheritdoc/>
    public void SetValue(string tag, bool value) => Enqueue(QrcRequestFactory.ControlSet(_nextId(), tag, value), tag);

    /// <inheritdoc/>
    public void RecallPreset(string bank, int index) => Enqueue(QrcRequestFactory.SnapshotLoad(_nextId(), bank, index), bank);

    /// <inheritdoc/>
    public void PulseTrigger(string tag) => Enqueue(QrcRequestFactory.ControlSet(_nextId(), tag, true), tag);

    private void Enqueue(JsonRpcRequest request, string tag)
    {
        var accepted = _queue.TryEnqueue(request);
        log.Debug($"{nameof(QrcCommandSink)}.{nameof(Enqueue)}: {request.Method} id={request.Id} tag='{tag}' enqueued={accepted}");
    }
}
