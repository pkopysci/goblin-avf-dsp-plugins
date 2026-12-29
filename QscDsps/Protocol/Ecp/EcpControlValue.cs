namespace QscDsps.Protocol.Ecp;

/// <summary>Parsed payload of an ECP <c>cv</c> (scalar control value) line.</summary>
/// <param name="ControlId">The control's named-control tag.</param>
/// <param name="DisplayString">The formatted, user-facing value string.</param>
/// <param name="Value">The raw device-native value.</param>
/// <param name="Position">The normalized 0.0-1.0 position, when applicable.</param>
internal sealed record EcpControlValue(string ControlId, string DisplayString, double Value, double Position);
