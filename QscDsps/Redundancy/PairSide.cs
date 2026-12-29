namespace QscDsps.Redundancy;

/// <summary>Which side of a redundant pair is currently routing writes.</summary>
internal enum PairSide
{
    /// <summary>Neither side is currently reporting <see cref="EngineState.Active"/>; writes are refused.</summary>
    None,

    /// <summary>The primary side is active.</summary>
    Primary,

    /// <summary>The backup side is active.</summary>
    Backup,
}
