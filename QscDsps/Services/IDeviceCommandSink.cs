namespace QscDsps.Services;

/// <summary>
/// Protocol-agnostic seam the audio/routing/zone/trigger services write through. A QRC-backed
/// connection emits JSON-RPC requests; an ECP-backed connection emits ECP command lines against
/// the same registered named-control tags.
/// </summary>
internal interface IDeviceCommandSink
{
    /// <summary>Sets a named control to a numeric device-native value.</summary>
    /// <param name="tag">The named-control tag.</param>
    /// <param name="deviceValue">The device-native value to set.</param>
    void SetValue(string tag, int deviceValue);

    /// <summary>
    /// Sets a gain-style named control by its normalized position (0.0-1.0) rather than a
    /// device-native value, letting the Core map the position across the control's own configured
    /// range (and taper). This is how level is written, so the device's internal min/max bounds are
    /// honored without the plugin needing to know them.
    /// </summary>
    /// <param name="tag">The named-control tag.</param>
    /// <param name="position">The normalized position, 0.0-1.0.</param>
    void SetPosition(string tag, double position);

    /// <summary>Sets a named control to a boolean value.</summary>
    /// <param name="tag">The named-control tag.</param>
    /// <param name="value">The boolean value to set.</param>
    void SetValue(string tag, bool value);

    /// <summary>Recalls a snapshot bank/index with no ramp.</summary>
    /// <param name="bank">The snapshot bank's Code Name.</param>
    /// <param name="index">The snapshot index within the bank.</param>
    void RecallPreset(string bank, int index);

    /// <summary>Pulses (activates) a trigger control.</summary>
    /// <param name="tag">The named-control tag.</param>
    void PulseTrigger(string tag);
}
