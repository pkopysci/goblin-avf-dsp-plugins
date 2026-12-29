using QscDsps.Logging;
using QscDsps.Registries;

namespace QscDsps.Services;

/// <summary>Services <c>IDspLogicTriggerSupport</c>: registration, pulse, and AutoPoll claim (uncached — every delta fires).</summary>
internal sealed class LogicTriggerService(LogicTriggerRegistry triggers, IDeviceCommandSink sink, PluginLog log)
{
    /// <summary>Raised with the trigger id whenever a registered trigger tag reports a delta.</summary>
    public event Action<string>? TriggerStateChanged;

    /// <summary>Registers (or replaces) a trigger's tag name, logging a notice when replacing a prior registration.</summary>
    public void Add(string id, string tagName)
    {
        if (triggers.AddOrReplace(id, tagName))
        {
            log.Notice($"AddDspLogicTrigger: replaced prior tag for trigger id '{id}'");
        }
    }

    /// <summary>Pulses a registered trigger. Unknown ids log an error and are a silent no-op.</summary>
    public void Pulse(string id)
    {
        if (!triggers.TryGetTag(id, out var tag))
        {
            log.Error($"PulseDspLogicTrigger: unknown trigger id '{id}'");
            return;
        }

        sink.PulseTrigger(tag!);
    }

    /// <summary>
    /// Attempts to claim an AutoPoll delta as belonging to a registered trigger tag. The trigger
    /// value is never cached, so every delta raises <see cref="TriggerStateChanged"/>.
    /// </summary>
    /// <param name="tag">The named-control tag the delta arrived on.</param>
    /// <returns>true if the tag belonged to a registered trigger.</returns>
    public bool TryHandleTag(string tag)
    {
        if (!triggers.TryResolveTag(tag, out var id))
        {
            return false;
        }

        TriggerStateChanged?.Invoke(id!);
        return true;
    }
}
