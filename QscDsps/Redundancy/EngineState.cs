namespace QscDsps.Redundancy;

/// <summary>The Q-SYS Core engine state reported by <c>EngineStatus</c> (QRC) or <c>sg</c>/<c>sr</c> (ECP), used to pick the active side of a redundant pair.</summary>
internal enum EngineState
{
    /// <summary>No engine state has been observed yet.</summary>
    Unknown,

    /// <summary>The design is loaded but the Core is neither Active nor Standby (e.g. still booting).</summary>
    Idle,

    /// <summary>This Core is the active engine of the pair (or a non-redundant single Core).</summary>
    Active,

    /// <summary>This Core is the standby engine of a redundant pair.</summary>
    Standby,
}
