using QscDsps.Commands;
using QscDsps.Connection;
using QscDsps.Logging;

namespace QscDsps.Redundancy;

/// <summary>
/// Coordinates a primary/backup pair of same-protocol connections: maintains both TCP sessions
/// simultaneously, tracks each side's most recently observed <see cref="EngineState"/>, and decides
/// which side's command queue is currently active for writes. The default policy (matching the
/// framework's README, not QSC's own guidance) switches back to the primary the instant it reports
/// Active again; setting <see cref="RespectQscFailoverGuidance"/> keeps routing to whichever side is
/// active until that side itself stops being Active.
/// </summary>
/// <typeparam name="TCommand">The protocol-specific wire command type shared by both sides.</typeparam>
internal sealed class RedundantConnectionPair<TCommand>(
    IEngineStateSource primaryStateSource,
    ICommandQueue<TCommand> primaryQueue,
    Action primaryConnect,
    Action primaryDisconnect,
    IEngineStateSource backupStateSource,
    ICommandQueue<TCommand> backupQueue,
    Action backupConnect,
    Action backupDisconnect,
    bool respectQscFailoverGuidance,
    PluginLog log)
{
    private EngineState _primaryState = EngineState.Unknown;
    private EngineState _backupState = EngineState.Unknown;
    private bool _backupConnected;

    /// <summary>Raised whenever the active side switches between primary and backup.</summary>
    public event Action? RedundancyStateChanged;

    /// <summary>Raised whenever the backup connection's TCP session transitions into or out of Connected.</summary>
    public event Action? BackupDeviceConnectionChanged;

    /// <summary>Gets which side is currently routing writes.</summary>
    public PairSide ActiveSide { get; private set; } = PairSide.None;

    /// <summary>Gets a value indicating whether the primary side is currently active.</summary>
    public bool PrimaryDeviceActive => ActiveSide == PairSide.Primary;

    /// <summary>Gets a value indicating whether the backup side is currently active.</summary>
    public bool BackupDeviceActive => ActiveSide == PairSide.Backup;

    /// <summary>Gets a value indicating whether the backup connection currently reports a Connected TCP session.</summary>
    public bool BackupDeviceOnline => _backupConnected;

    /// <summary>Gets the currently active side's command queue, or null when neither side is active.</summary>
    public ICommandQueue<TCommand>? ActiveQueue => ActiveSide switch
    {
        PairSide.Primary => primaryQueue,
        PairSide.Backup => backupQueue,
        _ => null,
    };

    /// <summary>Begins connecting both sides and starts tracking their engine/connection state.</summary>
    public void Connect()
    {
        primaryStateSource.EngineStateChanged += OnPrimaryEngineState;
        backupStateSource.EngineStateChanged += OnBackupEngineState;
        backupStateSource.ConnectionStateChanged += OnBackupConnectionState;
        primaryConnect();
        backupConnect();
    }

    /// <summary>Disconnects both sides and stops tracking their state.</summary>
    public void Disconnect()
    {
        primaryDisconnect();
        backupDisconnect();
        primaryStateSource.EngineStateChanged -= OnPrimaryEngineState;
        backupStateSource.EngineStateChanged -= OnBackupEngineState;
        backupStateSource.ConnectionStateChanged -= OnBackupConnectionState;
        ActiveSide = PairSide.None;
    }

    private void OnPrimaryEngineState(EngineState state)
    {
        _primaryState = state;
        Evaluate();
    }

    private void OnBackupEngineState(EngineState state)
    {
        _backupState = state;
        Evaluate();
    }

    private void OnBackupConnectionState(ConnectionState state)
    {
        var wasConnected = _backupConnected;
        _backupConnected = state == ConnectionState.Connected;
        if (wasConnected != _backupConnected)
        {
            BackupDeviceConnectionChanged?.Invoke();
        }
    }

    private void Evaluate()
    {
        var previous = ActiveSide;

        PairSide next;
        if (!respectQscFailoverGuidance && _primaryState == EngineState.Active)
        {
            next = PairSide.Primary;
        }
        else if (previous == PairSide.Primary && _primaryState == EngineState.Active)
        {
            next = PairSide.Primary;
        }
        else if (previous == PairSide.Backup && _backupState == EngineState.Active)
        {
            next = PairSide.Backup;
        }
        else if (_backupState == EngineState.Active)
        {
            next = PairSide.Backup;
        }
        else if (_primaryState == EngineState.Active)
        {
            next = PairSide.Primary;
        }
        else
        {
            next = PairSide.None;
        }

        if (next == previous)
        {
            return;
        }

        ActiveSide = next;
        log.Notice($"redundancy active side {previous} -> {next}");
        RedundancyStateChanged?.Invoke();
    }
}
