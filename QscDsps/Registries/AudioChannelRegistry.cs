namespace QscDsps.Registries;

/// <summary>
/// In-process registry of audio input/output channels added via <c>AddInputChannel</c> /
/// <c>AddOutputChannel</c>, indexed for O(1) lookup by id, by named-control tag (for AutoPoll
/// delta dispatch), and by router index (for router-value-to-source-channel reverse lookup —
/// distinct from <see cref="InputChannel.BankIndex"/>, which is not a routing address).
/// Synchronized: registration can run concurrently with framework calls on the caller's own thread.
/// </summary>
internal sealed class AudioChannelRegistry
{
    private readonly object _lock = new();
    private readonly Dictionary<string, InputChannel> _inputs = [];
    private readonly Dictionary<string, OutputChannel> _outputs = [];
    private readonly Dictionary<string, ChannelTagResolution> _tagIndex = [];
    private readonly Dictionary<int, string> _routerIndexToInputId = [];

    /// <summary>Gets a snapshot of the ids of all registered input channels.</summary>
    public IEnumerable<string> InputIds
    {
        get
        {
            lock (_lock)
            {
                return [.. _inputs.Keys];
            }
        }
    }

    /// <summary>Gets a snapshot of the ids of all registered output channels.</summary>
    public IEnumerable<string> OutputIds
    {
        get
        {
            lock (_lock)
            {
                return [.. _outputs.Keys];
            }
        }
    }

    /// <summary>Registers (or replaces) an input channel and indexes its tags.</summary>
    /// <param name="channel">The channel to register.</param>
    public void AddInput(InputChannel channel)
    {
        lock (_lock)
        {
            _inputs[channel.Id] = channel;
            _tagIndex[channel.LevelTag] = new ChannelTagResolution(channel.Id, true, ChannelTagKind.Level);
            _tagIndex[channel.MuteTag] = new ChannelTagResolution(channel.Id, true, ChannelTagKind.Mute);
            _routerIndexToInputId[channel.RouterIndex] = channel.Id;
        }
    }

    /// <summary>Registers (or replaces) an output channel and indexes its tags.</summary>
    /// <param name="channel">The channel to register.</param>
    public void AddOutput(OutputChannel channel)
    {
        lock (_lock)
        {
            _outputs[channel.Id] = channel;
            _tagIndex[channel.LevelTag] = new ChannelTagResolution(channel.Id, false, ChannelTagKind.Level);
            _tagIndex[channel.MuteTag] = new ChannelTagResolution(channel.Id, false, ChannelTagKind.Mute);
            if (!string.IsNullOrEmpty(channel.RouterTag))
            {
                _tagIndex[channel.RouterTag] = new ChannelTagResolution(channel.Id, false, ChannelTagKind.Router);
            }
        }
    }

    /// <summary>Attempts to look up a registered input channel by id.</summary>
    /// <param name="id">The channel id.</param>
    /// <param name="channel">The channel, when found.</param>
    /// <returns>true if found.</returns>
    public bool TryGetInput(string id, out InputChannel? channel)
    {
        lock (_lock)
        {
            return _inputs.TryGetValue(id, out channel);
        }
    }

    /// <summary>Attempts to look up a registered output channel by id.</summary>
    /// <param name="id">The channel id.</param>
    /// <param name="channel">The channel, when found.</param>
    /// <returns>true if found.</returns>
    public bool TryGetOutput(string id, out OutputChannel? channel)
    {
        lock (_lock)
        {
            return _outputs.TryGetValue(id, out channel);
        }
    }

    /// <summary>Attempts to resolve a named-control tag back to its owning channel and role.</summary>
    /// <param name="tag">The named-control tag.</param>
    /// <param name="resolution">The resolution, when found.</param>
    /// <returns>true if the tag is registered.</returns>
    public bool TryResolveTag(string tag, out ChannelTagResolution? resolution)
    {
        lock (_lock)
        {
            return _tagIndex.TryGetValue(tag, out resolution);
        }
    }

    /// <summary>Attempts to resolve a router value (an input's <see cref="InputChannel.RouterIndex"/>) to the input channel id it represents.</summary>
    /// <param name="routerIndex">The router index value carried by a router control.</param>
    /// <param name="inputId">The input channel id, when found.</param>
    /// <returns>true if a matching input channel is registered.</returns>
    public bool TryResolveRouterIndex(int routerIndex, out string? inputId)
    {
        lock (_lock)
        {
            return _routerIndexToInputId.TryGetValue(routerIndex, out inputId);
        }
    }

    /// <summary>Gets a snapshot of every distinct named-control tag registered by any input or output channel.</summary>
    public IEnumerable<string> AllTags
    {
        get
        {
            lock (_lock)
            {
                return [.. _tagIndex.Keys];
            }
        }
    }
}
