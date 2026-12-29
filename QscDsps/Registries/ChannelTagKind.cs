namespace QscDsps.Registries;

/// <summary>Identifies which role a named-control tag plays for its owning audio channel.</summary>
internal enum ChannelTagKind
{
    /// <summary>The tag controls the channel's gain/level.</summary>
    Level,

    /// <summary>The tag controls the channel's mute state.</summary>
    Mute,

    /// <summary>The tag controls an output's router/source selection.</summary>
    Router,
}
