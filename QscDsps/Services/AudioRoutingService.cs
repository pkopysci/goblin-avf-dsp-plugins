using QscDsps.Logging;
using QscDsps.Registries;

namespace QscDsps.Services;

/// <summary>
/// Services <c>IAudioRoutable</c>: maps route/clear calls onto an output's <c>routerTag</c> using
/// the source channel's router index (distinct from its bank index), serves the current source
/// from an optimistically-updated cache, and claims AutoPoll deltas on any registered router tag.
/// An optimistic update is remembered as awaiting confirmation so the device's echo of our own
/// command still raises <see cref="RouteChanged"/> once, instead of being suppressed as "unchanged".
/// </summary>
internal sealed class AudioRoutingService(AudioChannelRegistry channels, IDeviceCommandSink sink, PluginLog log)
{
    private readonly object _lock = new();
    private readonly Dictionary<string, string> _currentSource = [];
    private readonly HashSet<string> _awaitingConfirmation = [];

    /// <summary>Raised with the output id when its routed source changes, or when the device confirms a commanded route.</summary>
    public event Action<string>? RouteChanged;

    /// <summary>Routes an input source to an output, updating the cache optimistically before the wire write.</summary>
    public void Route(string sourceId, string outputId)
    {
        if (!channels.TryGetOutput(outputId, out var output))
        {
            log.Error($"RouteAudio: unknown output id '{outputId}'");
            return;
        }

        if (!channels.TryGetInput(sourceId, out var input))
        {
            log.Error($"RouteAudio: unknown source id '{sourceId}'");
            return;
        }

        SetOptimistic(outputId, sourceId);
        sink.SetValue(output!.RouterTag, input!.RouterIndex);
    }

    /// <summary>Clears an output's route, updating the cache to empty before the wire write.</summary>
    public void Clear(string outputId)
    {
        if (!channels.TryGetOutput(outputId, out var output))
        {
            log.Error($"ClearAudioRoute: unknown output id '{outputId}'");
            return;
        }

        SetOptimistic(outputId, string.Empty);
        sink.SetValue(output!.RouterTag, 0);
    }

    /// <summary>Gets the cached current source for an output, or the empty string if unknown/unpopulated/cleared.</summary>
    public string GetCurrentSource(string outputId)
    {
        lock (_lock)
        {
            return _currentSource.GetValueOrDefault(outputId, string.Empty);
        }
    }

    /// <summary>
    /// Attempts to claim an AutoPoll delta as belonging to a registered output's router tag. When
    /// claimed, resolves the device router index back to a source channel id (or empty when
    /// 0/unmapped) and raises <see cref="RouteChanged"/> if the resolved source differs from the
    /// cache, or if it confirms a route this plugin just commanded.
    /// </summary>
    /// <param name="tag">The named-control tag the delta arrived on.</param>
    /// <param name="numericValue">The device-native router index value.</param>
    /// <returns>true if the tag belonged to a registered output's router.</returns>
    public bool TryHandleTag(string tag, double numericValue)
    {
        if (!channels.TryResolveTag(tag, out var resolution) || resolution!.Kind != ChannelTagKind.Router)
        {
            return false;
        }

        var outputId = resolution.ChannelId;
        var routerIndex = (int)Math.Round(numericValue);
        var sourceId = routerIndex != 0 && channels.TryResolveRouterIndex(routerIndex, out var inputId) ? inputId! : string.Empty;

        lock (_lock)
        {
            var confirmsCommand = _awaitingConfirmation.Remove(outputId);
            if (!confirmsCommand && _currentSource.TryGetValue(outputId, out var prior) && prior == sourceId)
            {
                return true;
            }

            _currentSource[outputId] = sourceId;
        }

        RouteChanged?.Invoke(outputId);
        return true;
    }

    private void SetOptimistic(string outputId, string sourceId)
    {
        lock (_lock)
        {
            var changed = _currentSource.GetValueOrDefault(outputId, string.Empty) != sourceId;
            _currentSource[outputId] = sourceId;

            // Only a value that differs from what the device already holds will be echoed back as
            // a delta, so only then is there a confirmation to wait for.
            if (changed)
            {
                _awaitingConfirmation.Add(outputId);
            }
        }
    }
}
