using QscDsps.Logging;

namespace QscDsps.Services;

/// <summary>
/// Converts levels between the framework's 0-100 range and a control's normalized device position
/// (0.0-1.0). Level is written and read as a position, letting the Core/device map it across the
/// control's own configured range and taper, so the device's internal min/max bounds are honored
/// without the plugin needing to know them. Out-of-range framework inputs are clamped to the
/// boundary, warning once per offending channel id.
/// </summary>
internal sealed class LevelScaler(PluginLog log)
{
    private readonly object _lock = new();
    private readonly HashSet<string> _warnedChannelIds = [];
    private readonly PluginLog _log = log;

    /// <summary>Converts a framework 0-100 level to a normalized device position (0.0-1.0) for the given channel.</summary>
    /// <param name="channelId">The channel id, used to rate-limit the out-of-range warning.</param>
    /// <param name="frameworkLevel">The framework-side level, expected in 0-100.</param>
    /// <returns>The normalized position, 0.0-1.0.</returns>
    public double ToPosition(string channelId, int frameworkLevel)
    {
        var clamped = ClampFrameworkLevel(channelId, frameworkLevel);
        var position = clamped / 100.0;
        _log.Debug($"{nameof(LevelScaler)}.{nameof(ToPosition)}: channel '{channelId}', framework {frameworkLevel} (clamped {clamped}) -> position {position}");
        return position;
    }

    /// <summary>Converts a normalized device position (0.0-1.0) back to the framework's 0-100 range.</summary>
    /// <param name="position">The normalized position, as reported by the hardware.</param>
    /// <returns>The framework-side 0-100 level.</returns>
    public static int ToFramework(double position)
    {
        var raw = Math.Clamp(position * 100.0, 0, 100);
        return (int)Math.Round(raw, MidpointRounding.AwayFromZero);
    }

    private int ClampFrameworkLevel(string channelId, int level)
    {
        if (level is >= 0 and <= 100)
        {
            return level;
        }

        var clamped = Math.Clamp(level, 0, 100);
        lock (_lock)
        {
            if (_warnedChannelIds.Add(channelId))
            {
                _log.Warn($"level for channel '{channelId}' out of range 0-100; clamped to {clamped}");
            }
        }

        return clamped;
    }
}
