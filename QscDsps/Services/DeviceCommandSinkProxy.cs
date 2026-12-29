using QscDsps.Logging;

namespace QscDsps.Services;

/// <summary>
/// Mutable <see cref="IDeviceCommandSink"/> indirection: the audio/routing/zone/trigger services are
/// constructed once (so registries can be populated before <c>Connect()</c>), but the underlying
/// QRC/ECP/single/redundant sink is only known once <c>Connect()</c> decides the wiring. Calls made
/// before <see cref="Inner"/> is armed are refused and logged, matching the disconnected-queue contract.
/// </summary>
internal sealed class DeviceCommandSinkProxy(PluginLog log) : IDeviceCommandSink
{
    /// <summary>Gets or sets the live sink to forward calls to, or null while disconnected.</summary>
    public IDeviceCommandSink? Inner { get; set; }

    /// <inheritdoc/>
    public void SetValue(string tag, int deviceValue) => Forward(sink => sink.SetValue(tag, deviceValue));

    /// <inheritdoc/>
    public void SetPosition(string tag, double position) => Forward(sink => sink.SetPosition(tag, position));

    /// <inheritdoc/>
    public void SetValue(string tag, bool value) => Forward(sink => sink.SetValue(tag, value));

    /// <inheritdoc/>
    public void RecallPreset(string bank, int index) => Forward(sink => sink.RecallPreset(bank, index));

    /// <inheritdoc/>
    public void PulseTrigger(string tag) => Forward(sink => sink.PulseTrigger(tag));

    private void Forward(Action<IDeviceCommandSink> action)
    {
        var inner = Inner;
        if (inner == null)
        {
            log.Error("command attempted while disconnected");
            return;
        }

        action(inner);
    }
}
