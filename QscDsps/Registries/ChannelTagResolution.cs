namespace QscDsps.Registries;

/// <summary>The channel and role a named-control tag resolves to in <see cref="AudioChannelRegistry"/>.</summary>
/// <param name="ChannelId">The owning channel's framework id.</param>
/// <param name="IsInput">true if the tag belongs to an input channel; false for an output channel.</param>
/// <param name="Kind">Which role the tag plays for the channel.</param>
internal sealed record ChannelTagResolution(string ChannelId, bool IsInput, ChannelTagKind Kind);
