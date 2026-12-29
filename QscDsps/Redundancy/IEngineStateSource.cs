using QscDsps.Connection;

namespace QscDsps.Redundancy;

/// <summary>
/// Exposes one side of a redundant pair's connectivity and engine-active state to
/// <see cref="RedundantConnectionPair{TCommand}"/>, independent of the underlying protocol
/// (QRC's <c>EngineStatus</c> push, or ECP's polled <c>sg</c>).
/// </summary>
internal interface IEngineStateSource
{
    /// <summary>Raised whenever this side's observed <see cref="EngineState"/> changes.</summary>
    event Action<EngineState>? EngineStateChanged;

    /// <summary>Raised whenever this side's <see cref="ConnectionState"/> changes.</summary>
    event Action<ConnectionState>? ConnectionStateChanged;

    /// <summary>Gets the most recently observed engine state.</summary>
    EngineState CurrentEngineState { get; }

    /// <summary>Gets the current connection (TCP session) state.</summary>
    ConnectionState CurrentConnectionState { get; }

    /// <summary>Begins connecting this side.</summary>
    void Connect();

    /// <summary>Disconnects this side.</summary>
    void Disconnect();
}
