using QscDsps.Logging;
using QscDsps.Registries;

namespace QscDsps.Services;

/// <summary>
/// Services <c>IAudioControl</c>'s level/mute/preset surface: translates Set calls into device
/// writes via <see cref="IDeviceCommandSink"/>, serves Get calls from an in-process cache, and
/// applies AutoPoll deltas claimed for a level/mute tag back into that cache.
/// </summary>
internal sealed class AudioControlService(
    AudioChannelRegistry channels,
    AudioPresetRegistry presets,
    LevelScaler levelScaler,
    IDeviceCommandSink sink,
    PluginLog log)
{
    private readonly Dictionary<string, int> _inputLevelCache = [];
    private readonly Dictionary<string, bool> _inputMuteCache = [];
    private readonly Dictionary<string, int> _outputLevelCache = [];
    private readonly Dictionary<string, bool> _outputMuteCache = [];

    /// <summary>Raised with the channel id when a cached input level changes.</summary>
    public event Action<string>? InputLevelChanged;

    /// <summary>Raised with the channel id when a cached input mute changes.</summary>
    public event Action<string>? InputMuteChanged;

    /// <summary>Raised with the channel id when a cached output level changes.</summary>
    public event Action<string>? OutputLevelChanged;

    /// <summary>Raised with the channel id when a cached output mute changes.</summary>
    public event Action<string>? OutputMuteChanged;

    /// <summary>Gets the ids of all registered presets.</summary>
    public IEnumerable<string> PresetIds => presets.Ids;

    /// <summary>Gets the ids of all registered input channels.</summary>
    public IEnumerable<string> InputIds => channels.InputIds;

    /// <summary>Gets the ids of all registered output channels.</summary>
    public IEnumerable<string> OutputIds => channels.OutputIds;

    /// <summary>Sets an input channel's level, scaling from the framework's 0-100 range to a normalized device position.</summary>
    public void SetInputLevel(string id, int level)
    {
        if (!channels.TryGetInput(id, out var channel))
        {
            log.Error($"SetAudioInputLevel: unknown input channel id '{id}'");
            return;
        }

        var position = levelScaler.ToPosition(id, level);
        log.Debug($"{nameof(AudioControlService)}.{nameof(SetInputLevel)}: input '{id}', level={level} -> SetPosition(tag='{channel!.LevelTag}', position={position})");
        sink.SetPosition(channel.LevelTag, position);
    }

    /// <summary>Gets an input channel's cached level, or 0 if unknown/unpopulated.</summary>
    public int GetInputLevel(string id) => _inputLevelCache.GetValueOrDefault(id);

    /// <summary>Sets an input channel's mute state.</summary>
    public void SetInputMute(string id, bool mute)
    {
        if (!channels.TryGetInput(id, out var channel))
        {
            log.Error($"SetAudioInputMute: unknown input channel id '{id}'");
            return;
        }

        sink.SetValue(channel!.MuteTag, mute);
    }

    /// <summary>Gets an input channel's cached mute state, or false if unknown/unpopulated.</summary>
    public bool GetInputMute(string id) => _inputMuteCache.GetValueOrDefault(id);

    /// <summary>Sets an output channel's level, scaling from the framework's 0-100 range to a normalized device position.</summary>
    public void SetOutputLevel(string id, int level)
    {
        if (!channels.TryGetOutput(id, out var channel))
        {
            log.Error($"SetAudioOutputLevel: unknown output channel id '{id}'");
            return;
        }

        var position = levelScaler.ToPosition(id, level);
        log.Debug($"{nameof(AudioControlService)}.{nameof(SetOutputLevel)}: output '{id}', level={level} -> SetPosition(tag='{channel!.LevelTag}', position={position})");
        sink.SetPosition(channel.LevelTag, position);
    }

    /// <summary>Gets an output channel's cached level, or 0 if unknown/unpopulated.</summary>
    public int GetOutputLevel(string id) => _outputLevelCache.GetValueOrDefault(id);

    /// <summary>Sets an output channel's mute state.</summary>
    public void SetOutputMute(string id, bool mute)
    {
        if (!channels.TryGetOutput(id, out var channel))
        {
            log.Error($"SetAudioOutputMute: unknown output channel id '{id}'");
            return;
        }

        sink.SetValue(channel!.MuteTag, mute);
    }

    /// <summary>Gets an output channel's cached mute state, or false if unknown/unpopulated.</summary>
    public bool GetOutputMute(string id) => _outputMuteCache.GetValueOrDefault(id);

    /// <summary>Recalls a registered preset by id.</summary>
    public void RecallPreset(string id)
    {
        if (!presets.TryGet(id, out var bank, out var index))
        {
            log.Error($"RecallAudioPreset: unknown preset id '{id}'");
            return;
        }

        sink.RecallPreset(bank!, index);
    }

    /// <summary>
    /// Applies an AutoPoll delta claimed for a level/mute tag: updates the owning channel's cache and
    /// raises the matching changed event, but only when the cached value actually differs.
    /// </summary>
    /// <param name="channelId">The owning channel id.</param>
    /// <param name="isInput">true for an input channel; false for output.</param>
    /// <param name="kind">Whether the tag is a level or mute control.</param>
    /// <param name="position">The normalized device position 0.0-1.0 (used for level tags).</param>
    /// <param name="boolValue">The boolean value (used for mute tags).</param>
    public void ApplyUpdate(string channelId, bool isInput, ChannelTagKind kind, double position, bool boolValue)
    {
        switch (kind)
        {
            case ChannelTagKind.Level:
                ApplyLevelUpdate(channelId, isInput, position);
                break;
            case ChannelTagKind.Mute:
                ApplyMuteUpdate(channelId, isInput, boolValue);
                break;
            case ChannelTagKind.Router:
            default:
                break;
        }
    }

    private void ApplyLevelUpdate(string channelId, bool isInput, double position)
    {
        var registered = isInput ? channels.TryGetInput(channelId, out _) : channels.TryGetOutput(channelId, out _);
        if (!registered)
        {
            return;
        }

        var frameworkLevel = LevelScaler.ToFramework(position);
        var cache = isInput ? _inputLevelCache : _outputLevelCache;
        if (cache.TryGetValue(channelId, out var prior) && prior == frameworkLevel)
        {
            log.Debug($"{nameof(AudioControlService)}.{nameof(ApplyLevelUpdate)}: channel '{channelId}' (isInput={isInput}), position {position} -> framework {frameworkLevel}, unchanged from cache; no event raised");
            return;
        }

        log.Debug($"{nameof(AudioControlService)}.{nameof(ApplyLevelUpdate)}: channel '{channelId}' (isInput={isInput}), position {position} -> framework {frameworkLevel}, was {(cache.ContainsKey(channelId) ? prior.ToString() : "unset")}; raising {(isInput ? nameof(InputLevelChanged) : nameof(OutputLevelChanged))}");

        cache[channelId] = frameworkLevel;
        if (isInput)
        {
            InputLevelChanged?.Invoke(channelId);
        }
        else
        {
            OutputLevelChanged?.Invoke(channelId);
        }
    }

    private void ApplyMuteUpdate(string channelId, bool isInput, bool value)
    {
        var cache = isInput ? _inputMuteCache : _outputMuteCache;
        if (cache.TryGetValue(channelId, out var prior) && prior == value)
        {
            log.Debug($"{nameof(AudioControlService)}.{nameof(ApplyMuteUpdate)}: channel '{channelId}' (isInput={isInput}), mute {value}, unchanged from cache; no event raised");
            return;
        }

        log.Debug($"{nameof(AudioControlService)}.{nameof(ApplyMuteUpdate)}: channel '{channelId}' (isInput={isInput}), mute {value}, was {(cache.ContainsKey(channelId) ? prior.ToString() : "unset")}; raising {(isInput ? nameof(InputMuteChanged) : nameof(OutputMuteChanged))}");
        cache[channelId] = value;
        if (isInput)
        {
            InputMuteChanged?.Invoke(channelId);
        }
        else
        {
            OutputMuteChanged?.Invoke(channelId);
        }
    }
}
