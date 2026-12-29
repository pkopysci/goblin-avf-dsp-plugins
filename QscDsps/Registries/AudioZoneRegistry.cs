namespace QscDsps.Registries;

/// <summary>
/// In-process registry of audio zone-enable toggles keyed by (channelId, zoneId), with the
/// optimistic enable-state cache and a named-control-tag reverse index for AutoPoll dispatch.
/// </summary>
internal sealed class AudioZoneRegistry
{
    private readonly Dictionary<(string ChannelId, string ZoneId), string> _tags = [];
    private readonly Dictionary<(string ChannelId, string ZoneId), bool> _cache = [];
    private readonly Dictionary<string, (string ChannelId, string ZoneId)> _tagIndex = [];

    /// <summary>
    /// Registers a (channelId, zoneId) pair's control tag. A pair that is already registered is left
    /// unchanged, per the framework's duplicate-drop contract.
    /// </summary>
    /// <param name="channelId">The channel id.</param>
    /// <param name="zoneId">The zone id.</param>
    /// <param name="controlTag">The named control tag.</param>
    /// <returns>true if newly added; false if the pair already existed and was dropped.</returns>
    public bool TryAdd(string channelId, string zoneId, string controlTag)
    {
        var key = (channelId, zoneId);
        if (!_tags.TryAdd(key, controlTag))
        {
            return false;
        }

        _tagIndex[controlTag] = key;
        return true;
    }

    /// <summary>Removes a (channelId, zoneId) row, if present. A no-op otherwise.</summary>
    /// <param name="channelId">The channel id.</param>
    /// <param name="zoneId">The zone id.</param>
    public void Remove(string channelId, string zoneId)
    {
        var key = (channelId, zoneId);
        if (_tags.Remove(key, out var tag))
        {
            _tagIndex.Remove(tag);
            _cache.Remove(key);
        }
    }

    /// <summary>Attempts to look up the control tag registered for a pair.</summary>
    /// <param name="channelId">The channel id.</param>
    /// <param name="zoneId">The zone id.</param>
    /// <param name="controlTag">The control tag, when found.</param>
    /// <returns>true if the pair is registered.</returns>
    public bool TryGetTag(string channelId, string zoneId, out string? controlTag) => _tags.TryGetValue((channelId, zoneId), out controlTag);

    /// <summary>Attempts to resolve a named-control tag back to the (channelId, zoneId) pair it belongs to.</summary>
    /// <param name="tag">The named control tag.</param>
    /// <param name="channelId">The channel id, when found.</param>
    /// <param name="zoneId">The zone id, when found.</param>
    /// <returns>true if the tag is registered.</returns>
    public bool TryResolveTag(string tag, out string? channelId, out string? zoneId)
    {
        if (_tagIndex.TryGetValue(tag, out var key))
        {
            channelId = key.ChannelId;
            zoneId = key.ZoneId;
            return true;
        }

        channelId = null;
        zoneId = null;
        return false;
    }

    /// <summary>Gets the cached enable state for a pair, defaulting to false when never observed.</summary>
    /// <param name="channelId">The channel id.</param>
    /// <param name="zoneId">The zone id.</param>
    public bool GetCached(string channelId, string zoneId) => _cache.GetValueOrDefault((channelId, zoneId));

    /// <summary>Updates the cached enable state for a pair.</summary>
    /// <param name="channelId">The channel id.</param>
    /// <param name="zoneId">The zone id.</param>
    /// <param name="enable">The new cached value.</param>
    public void SetCached(string channelId, string zoneId, bool enable) => _cache[(channelId, zoneId)] = enable;

    /// <summary>Enumerates every registered named-control tag.</summary>
    public IEnumerable<string> AllTags => _tags.Values;
}
