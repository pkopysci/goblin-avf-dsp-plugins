using QscDsps.Logging;
using QscDsps.Registries;

namespace QscDsps.Services;

/// <summary>
/// Routes an inbound named-control delta (from QRC AutoPoll or the ECP AutoPoll bridge) to the
/// first service that claims its tag, in the fixed precedence order router → zone → trigger → audio.
/// A tag claimed by more than one registry (a Designer-side configuration error) resolves to the
/// highest-precedence claimant.
/// </summary>
internal sealed class ControlUpdateFanout(
    AudioRoutingService routing,
    AudioZoneService zones,
    LogicTriggerService triggers,
    AudioControlService audio,
    AudioChannelRegistry channels,
    PluginLog log)
{
    /// <summary>Dispatches a single named-control delta.</summary>
    /// <param name="tag">The named-control tag the delta arrived on.</param>
    /// <param name="numericValue">The device-native numeric value (used by router tags as the source index).</param>
    /// <param name="position">The normalized device position 0.0-1.0 (used by level tags).</param>
    /// <param name="boolValue">The boolean interpretation of the value (used by zone-enable and mute tags).</param>
    public void Dispatch(string tag, double numericValue, double position, bool boolValue)
    {
        log.Debug($"{nameof(ControlUpdateFanout)}.{nameof(Dispatch)}: tag='{tag}', numericValue={numericValue}, position={position}, boolValue={boolValue}");

        if (routing.TryHandleTag(tag, numericValue))
        {
            return;
        }

        if (zones.TryHandleTag(tag, boolValue))
        {
            return;
        }

        if (triggers.TryHandleTag(tag))
        {
            return;
        }

        if (channels.TryResolveTag(tag, out var resolution) && resolution!.Kind != ChannelTagKind.Router)
        {
            audio.ApplyUpdate(resolution.ChannelId, resolution.IsInput, resolution.Kind, position, boolValue);
            return;
        }

        log.Debug($"{nameof(ControlUpdateFanout)}.{nameof(Dispatch)}: tag='{tag}' did not resolve in any registry (router/zone/trigger/audio); delta dropped");
    }
}
