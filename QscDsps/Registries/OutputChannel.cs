namespace QscDsps.Registries;

/// <summary>An audio output channel registered via <c>AddOutputChannel</c>.</summary>
/// <param name="Id">The channel's unique framework id.</param>
/// <param name="LevelTag">The named control tag for gain.</param>
/// <param name="MuteTag">The named control tag for mute.</param>
/// <param name="RouterTag">The named control tag for source selection, or empty if not routable.</param>
/// <param name="RouterIndex">The router output index, or 0 if not routable.</param>
/// <param name="BankIndex">The output number/position in a channel bank.</param>
/// <param name="LevelMax">The device-native maximum level as supplied at registration. Retained for reference; level is scaled via normalized position, so this is not used for scaling.</param>
/// <param name="LevelMin">The device-native minimum level as supplied at registration. Retained for reference; level is scaled via normalized position, so this is not used for scaling.</param>
/// <param name="Tags">Custom/plugin-specific keywords.</param>
internal sealed record OutputChannel(
    string Id,
    string LevelTag,
    string MuteTag,
    string RouterTag,
    int RouterIndex,
    int BankIndex,
    int LevelMax,
    int LevelMin,
    IReadOnlyList<string> Tags);
