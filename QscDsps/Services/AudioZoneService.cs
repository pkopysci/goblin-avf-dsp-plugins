using QscDsps.Logging;
using QscDsps.Registries;

namespace QscDsps.Services;

/// <summary>
/// Services <c>IAudioZoneEnabler</c>: registration, set/toggle/query against the optimistic cache,
/// and AutoPoll claim. An optimistic update is remembered as awaiting confirmation so the device's
/// echo of our own command still raises <see cref="ZoneEnableChanged"/> once, instead of being
/// suppressed as "unchanged".
/// </summary>
internal sealed class AudioZoneService(AudioZoneRegistry zones, IDeviceCommandSink sink, PluginLog log)
{
    private readonly object _lock = new();
    private readonly HashSet<(string ChannelId, string ZoneId)> _awaitingConfirmation = [];

    /// <summary>Raised with (channelId, zoneId) when a cached zone-enable state changes, or when the device confirms a commanded change.</summary>
    public event Action<string, string>? ZoneEnableChanged;

    /// <summary>Registers a zone-enable control tag. A duplicate (channelId, zoneId) pair is dropped and logged.</summary>
    public void Add(string channelId, string zoneId, string controlTag)
    {
        if (!zones.TryAdd(channelId, zoneId, controlTag))
        {
            log.Notice($"AddAudioZoneEnable: duplicate pair ('{channelId}', '{zoneId}') with tag '{controlTag}' dropped");
        }
    }

    /// <summary>Removes a zone-enable row. A no-op if the pair isn't registered.</summary>
    public void Remove(string channelId, string zoneId)
    {
        lock (_lock)
        {
            _awaitingConfirmation.Remove((channelId, zoneId));
        }

        zones.Remove(channelId, zoneId);
    }

    /// <summary>Sets a zone-enable state, updating the cache optimistically before the wire write. A no-op if the pair isn't registered.</summary>
    public void Set(string channelId, string zoneId, bool enable)
    {
        if (!zones.TryGetTag(channelId, zoneId, out var tag))
        {
            return;
        }

        SetOptimistic(channelId, zoneId, enable);
        sink.SetValue(tag!, enable);
    }

    /// <summary>Reads the cached state, flips it, and writes the inverted value. A no-op if the pair isn't registered.</summary>
    public void Toggle(string channelId, string zoneId)
    {
        if (!zones.TryGetTag(channelId, zoneId, out var tag))
        {
            return;
        }

        bool inverted;
        lock (_lock)
        {
            inverted = !zones.GetCached(channelId, zoneId);
        }

        SetOptimistic(channelId, zoneId, inverted);
        sink.SetValue(tag!, inverted);
    }

    /// <summary>Gets the cached zone-enable state, or false if the pair isn't registered/unpopulated.</summary>
    public bool Query(string channelId, string zoneId)
    {
        lock (_lock)
        {
            return zones.GetCached(channelId, zoneId);
        }
    }

    /// <summary>
    /// Attempts to claim an AutoPoll delta as belonging to a registered zone-enable tag, updating the
    /// cache and raising the changed event when the value differs from the cache or confirms a
    /// change this plugin just commanded.
    /// </summary>
    /// <param name="tag">The named-control tag the delta arrived on.</param>
    /// <param name="boolValue">The boolean value carried by the delta.</param>
    /// <returns>true if the tag belonged to a registered zone-enable pair.</returns>
    public bool TryHandleTag(string tag, bool boolValue)
    {
        if (!zones.TryResolveTag(tag, out var channelId, out var zoneId))
        {
            return false;
        }

        lock (_lock)
        {
            var confirmsCommand = _awaitingConfirmation.Remove((channelId!, zoneId!));
            if (!confirmsCommand && zones.GetCached(channelId!, zoneId!) == boolValue)
            {
                return true;
            }

            zones.SetCached(channelId!, zoneId!, boolValue);
        }

        ZoneEnableChanged?.Invoke(channelId!, zoneId!);
        return true;
    }

    private void SetOptimistic(string channelId, string zoneId, bool enable)
    {
        lock (_lock)
        {
            var changed = zones.GetCached(channelId, zoneId) != enable;
            zones.SetCached(channelId, zoneId, enable);

            // Only a value that differs from what the device already holds will be echoed back as
            // a delta, so only then is there a confirmation to wait for.
            if (changed)
            {
                _awaitingConfirmation.Add((channelId, zoneId));
            }
        }
    }
}
