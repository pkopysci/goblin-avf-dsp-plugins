using QscDsps.Commands;
using QscDsps.Logging;
using QscDsps.Protocol.Ecp;

namespace QscDsps.Services;

/// <summary>Emits ECP command lines for writes issued by the audio/routing/zone/trigger services.</summary>
internal sealed class EcpCommandSink(ICommandQueue<string> queue, PluginLog log) : IDeviceCommandSink
{
    private readonly ICommandQueue<string> _queue = queue;

    /// <inheritdoc/>
    public void SetValue(string tag, int deviceValue) => Enqueue(EcpCommandFactory.SetValue(tag, deviceValue));

    /// <inheritdoc/>
    public void SetPosition(string tag, double position) => Enqueue(EcpCommandFactory.SetPosition(tag, position));

    /// <inheritdoc/>
    public void SetValue(string tag, bool value) => Enqueue(EcpCommandFactory.SetValue(tag, value));

    /// <inheritdoc/>
    public void RecallPreset(string bank, int index) => Enqueue(EcpCommandFactory.SnapshotLoad(bank, index));

    /// <inheritdoc/>
    public void PulseTrigger(string tag) => Enqueue(EcpCommandFactory.Trigger(tag));

    private void Enqueue(string commandText)
    {
        var accepted = _queue.TryEnqueue(commandText);
        log.Debug($"{nameof(EcpCommandSink)}.{nameof(Enqueue)}: '{commandText}' enqueued={accepted}");
    }
}
