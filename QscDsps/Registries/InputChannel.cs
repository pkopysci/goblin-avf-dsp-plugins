namespace QscDsps.Registries;

/// <summary>An audio input channel registered via <c>AddInputChannel</c>.</summary>
/// <param name="Id">The channel's unique framework id.</param>
/// <param name="LevelTag">The named control tag for gain.</param>
/// <param name="MuteTag">The named control tag for mute.</param>
/// <param name="BankIndex">The input number/position in a channel bank. Not a routing address — see <paramref name="RouterIndex"/>.</param>
/// <param name="LevelMax">The device-native maximum level as supplied at registration. Retained for reference; level is scaled via normalized position, so this is not used for scaling.</param>
/// <param name="LevelMin">The device-native minimum level as supplied at registration. Retained for reference; level is scaled via normalized position, so this is not used for scaling.</param>
/// <param name="RouterIndex">The router input index used as the routing source value, or 0 if unused.</param>
/// <param name="Tags">Custom/plugin-specific keywords.</param>
internal sealed record InputChannel(
    string Id,
    string LevelTag,
    string MuteTag,
    int BankIndex,
    int LevelMax,
    int LevelMin,
    int RouterIndex,
    IReadOnlyList<string> Tags);
