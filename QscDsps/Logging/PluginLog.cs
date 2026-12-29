using goblin_tools.Logging;
using goblin_tools.Logging.LoggingTypes;

namespace QscDsps.Logging;

/// <summary>
/// Thin wrapper around <see cref="Logger"/> that binds every call to this plugin's
/// fixed <see cref="LogServiceTypes.Hardware"/> / <see cref="LogDeviceTypes.Dsp"/> classification
/// and a specific device id, so call sites don't repeat that boilerplate.
/// </summary>
internal sealed class PluginLog(string deviceId = "")
{
    /// <summary>Gets or sets the device id every subsequent log call is tagged with. Updated in place by <c>Initialize</c> so services constructed before it runs still log under the right id afterward.</summary>
    public string DeviceId { get; set; } = deviceId;

    /// <summary>Writes an error-level message.</summary>
    public void Error(string message) => Logger.Error(LogServiceTypes.Hardware, LogDeviceTypes.Dsp, DeviceId, message);

    /// <summary>Writes an error-level message for an exception.</summary>
    public void Error(Exception exception) => Logger.Error(LogServiceTypes.Hardware, LogDeviceTypes.Dsp, DeviceId, exception);

    /// <summary>Writes a warning-level message.</summary>
    public void Warn(string message) => Logger.Warn(LogServiceTypes.Hardware, LogDeviceTypes.Dsp, DeviceId, message);

    /// <summary>Writes a notice-level (informational) message.</summary>
    public void Notice(string message) => Logger.Notice(LogServiceTypes.Hardware, LogDeviceTypes.Dsp, DeviceId, message);

    /// <summary>
    /// Writes a debug-level message. Call sites should prefix <paramref name="message"/> with
    /// <c>$"{nameof(ThisClass)}.{nameof(ThisMethod)}: "</c> so debug traces are attributable.
    /// </summary>
    public void Debug(string message) => Logger.Debug(LogServiceTypes.Hardware, LogDeviceTypes.Dsp, DeviceId, message);
}
