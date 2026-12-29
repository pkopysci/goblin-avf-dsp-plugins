using QscDsps.Connection;
using QscDsps.Logging;
using QscDsps.Protocol.Qrc;
using QscDsps.Redundancy;
using QscDsps.Registries;
using QscDsps.Services;
using goblin_tools.GenericEventArgs;
using GoblinHardware.AudioDevices;
using GoblinHardware.BaseDevice;
using GoblinHardware.Redundancy;
using GoblinHardware.Routable;

namespace QscDsps;

/// <summary>
/// AV Framework hardware plugin for QSC Q-SYS Core DSP control. Speaks QRC (JSON-RPC 2.0, port
/// 1710) or ECP (ASCII line protocol, port 1702) depending on the port passed to
/// <see cref="Initialize"/>, supports an optional redundant backup Core, and mirrors device state
/// through a single AutoPoll/change-group subscription per connection.
/// </summary>
public sealed class QsysCoreDsp :
    BaseDevice,
    IDsp,
    IAudioRoutable,
    IAudioZoneEnabler,
    IRedundancySupport,
    IDspLogicTriggerSupport
{
    // README §"Device Connection" directs failover to follow "the recommended practices defined in
    // the Q-Sys QRC documentation" — QSC's official guidance is to NOT automatically switch back to
    // a recovered primary. That README instruction is authoritative over this project's changelog,
    // which had at one point described (and named a flag for) an opposite default.
    private const bool RespectQscFailoverGuidance = true;

    private readonly PluginLog _log = new();
    private readonly AudioChannelRegistry _channels = new();
    private readonly AudioZoneRegistry _zones = new();
    private readonly LogicTriggerRegistry _triggers = new();
    private readonly AudioPresetRegistry _presets = new();
    private readonly LevelScaler _levelScaler;
    private readonly DeviceCommandSinkProxy _sinkProxy;
    private readonly AudioControlService _audioControl;
    private readonly AudioRoutingService _routing;
    private readonly AudioZoneService _zoneService;
    private readonly LogicTriggerService _triggerService;
    private readonly ControlUpdateFanout _fanout;

    private string _hostname = string.Empty;
    private int _port;
    private string _username = string.Empty;
    private string _password = string.Empty;
    private DeviceProtocol _protocol = DeviceProtocol.Qrc;

    private bool _backupConfigured;
    private string _backupHostname = string.Empty;
    private int _backupPort;

    private ConnectionManager? _qrcPrimary;
    private ConnectionManager? _qrcBackup;
    private EcpConnectionManager? _ecpPrimary;
    private EcpConnectionManager? _ecpBackup;
    private RedundantConnectionPair<JsonRpcRequest>? _qrcPair;
    private RedundantConnectionPair<string>? _ecpPair;

    /// <summary>Initializes a new instance of the <see cref="QsysCoreDsp"/> class.</summary>
    public QsysCoreDsp()
    {
        Manufacturer = "QSC";
        Model = "Q-SYS Core";
        Label = Model;

        _levelScaler = new LevelScaler(_log);
        _sinkProxy = new DeviceCommandSinkProxy(_log);
        _audioControl = new AudioControlService(_channels, _presets, _levelScaler, _sinkProxy, _log);
        _routing = new AudioRoutingService(_channels, _sinkProxy, _log);
        _zoneService = new AudioZoneService(_zones, _sinkProxy, _log);
        _triggerService = new LogicTriggerService(_triggers, _sinkProxy, _log);
        _fanout = new ControlUpdateFanout(_routing, _zoneService, _triggerService, _audioControl, _channels, _log);

        _audioControl.InputLevelChanged += id => AudioInputLevelChanged?.Invoke(this, new GenericDualEventArgs<string, string>(Id, id));
        _audioControl.InputMuteChanged += id => AudioInputMuteChanged?.Invoke(this, new GenericDualEventArgs<string, string>(Id, id));
        _audioControl.OutputLevelChanged += id => AudioOutputLevelChanged?.Invoke(this, new GenericDualEventArgs<string, string>(Id, id));
        _audioControl.OutputMuteChanged += id => AudioOutputMuteChanged?.Invoke(this, new GenericDualEventArgs<string, string>(Id, id));
        _routing.RouteChanged += outputId => AudioRouteChanged?.Invoke(this, new GenericDualEventArgs<string, string>(Id, outputId));
        _zoneService.ZoneEnableChanged += (channelId, zoneId) => AudioZoneEnableChanged?.Invoke(this, new GenericDualEventArgs<string, string>(channelId, zoneId));
        _triggerService.TriggerStateChanged += id => DspLogicTriggerStateChanged?.Invoke(this, new GenericSingleEventArgs<string>(id));
    }

    /// <inheritdoc/>
    public event EventHandler<GenericDualEventArgs<string, string>> AudioInputLevelChanged = delegate { };

    /// <inheritdoc/>
    public event EventHandler<GenericDualEventArgs<string, string>> AudioInputMuteChanged = delegate { };

    /// <inheritdoc/>
    public event EventHandler<GenericDualEventArgs<string, string>> AudioOutputLevelChanged = delegate { };

    /// <inheritdoc/>
    public event EventHandler<GenericDualEventArgs<string, string>> AudioOutputMuteChanged = delegate { };

    /// <inheritdoc/>
    public event EventHandler<GenericDualEventArgs<string, string>> AudioRouteChanged = delegate { };

    /// <inheritdoc/>
    public event EventHandler<GenericDualEventArgs<string, string>> AudioZoneEnableChanged = delegate { };

    /// <inheritdoc/>
    public event EventHandler<GenericSingleEventArgs<string>> RedundancyStateChanged = delegate { };

    /// <inheritdoc/>
    public event EventHandler<GenericSingleEventArgs<string>> BackupDeviceConnectionChanged = delegate { };

    /// <inheritdoc/>
    public event EventHandler<GenericSingleEventArgs<string>>? DspLogicTriggerStateChanged;

    /// <inheritdoc/>
    public bool PrimaryDeviceActive => _backupConfigured
        ? _qrcPair?.PrimaryDeviceActive ?? _ecpPair?.PrimaryDeviceActive ?? false
        : IsOnline;

    /// <inheritdoc/>
    public bool BackupDeviceActive => _qrcPair?.BackupDeviceActive ?? _ecpPair?.BackupDeviceActive ?? false;

    /// <inheritdoc/>
    public bool BackupDeviceOnline => _qrcPair?.BackupDeviceOnline ?? _ecpPair?.BackupDeviceOnline ?? false;

    /// <inheritdoc/>
    public bool BackupDeviceExists => _backupConfigured;

    /// <inheritdoc/>
    public void Initialize(string hostId, int coreId, string hostname, int port, string username, string password)
    {
        Id = hostId;
        _log.DeviceId = hostId;
        _hostname = hostname;
        _port = port;
        _username = username;
        _password = password;
        _protocol = ResolveProtocol(port, _log);
        IsInitialized = true;
    }

    /// <inheritdoc/>
    public void SetBackupDeviceConnection(string hostname, int port)
    {
        var backupProtocol = ResolveProtocol(port, _log);
        if (backupProtocol != _protocol)
        {
            _log.Error("redundant pair must use same protocol on both sides; call refused");
            return;
        }

        _backupHostname = hostname;
        _backupPort = port;
        _backupConfigured = true;
    }

    /// <inheritdoc/>
    public override void Connect()
    {
        if (!IsInitialized)
        {
            _log.Error("Connect() called before Initialize()");
            return;
        }

        if (_protocol == DeviceProtocol.Qrc)
        {
            ConnectQrc();
        }
        else
        {
            ConnectEcp();
        }
    }

    /// <inheritdoc/>
    public override void Disconnect()
    {
        _qrcPair?.Disconnect();
        _ecpPair?.Disconnect();
        _qrcPrimary?.Disconnect();
        _qrcBackup?.Disconnect();
        _ecpPrimary?.Disconnect();
        _ecpBackup?.Disconnect();
    }

    /// <inheritdoc/>
    public IEnumerable<string> GetAudioPresetIds() => _audioControl.PresetIds;

    /// <inheritdoc/>
    public IEnumerable<string> GetAudioInputIds() => _audioControl.InputIds;

    /// <inheritdoc/>
    public IEnumerable<string> GetAudioOutputIds() => _audioControl.OutputIds;

    /// <inheritdoc/>
    public void SetAudioInputLevel(string id, int level) => _audioControl.SetInputLevel(id, level);

    /// <inheritdoc/>
    public int GetAudioInputLevel(string id) => _audioControl.GetInputLevel(id);

    /// <inheritdoc/>
    public void SetAudioInputMute(string id, bool mute) => _audioControl.SetInputMute(id, mute);

    /// <inheritdoc/>
    public bool GetAudioInputMute(string id) => _audioControl.GetInputMute(id);

    /// <inheritdoc/>
    public void SetAudioOutputLevel(string id, int level) => _audioControl.SetOutputLevel(id, level);

    /// <inheritdoc/>
    public int GetAudioOutputLevel(string id) => _audioControl.GetOutputLevel(id);

    /// <inheritdoc/>
    public void SetAudioOutputMute(string id, bool mute) => _audioControl.SetOutputMute(id, mute);

    /// <inheritdoc/>
    public bool GetAudioOutputMute(string id) => _audioControl.GetOutputMute(id);

    /// <inheritdoc/>
    public void RecallAudioPreset(string id) => _audioControl.RecallPreset(id);

    /// <inheritdoc/>
    public void AddInputChannel(string id, string levelTag, string muteTag, int bankIndex, int levelMax, int levelMin, int routerIndex, List<string> tags)
    {
        _log.Debug($"{nameof(QsysCoreDsp)}.{nameof(AddInputChannel)}({id}, {levelTag}, {muteTag}, {bankIndex}, {levelMax}, {levelMin}, {routerIndex}, ...)");
        _channels.AddInput(new InputChannel(id, levelTag, muteTag, bankIndex, levelMax, levelMin, routerIndex, tags));
        AddControlMidSessionIfNeeded([levelTag, muteTag]);
    }

    /// <inheritdoc/>
    public void AddOutputChannel(string id, string levelTag, string muteTag, string routerTag, int routerIndex, int bankIndex, int levelMax, int levelMin, List<string> tags)
    {
        _log.Debug($"{nameof(QsysCoreDsp)}.{nameof(AddOutputChannel)}({id}, {levelTag}, {muteTag}, {bankIndex}, {levelMax}, {levelMin}, {routerIndex}, ...)");
        _channels.AddOutput(new OutputChannel(id, levelTag, muteTag, routerTag, routerIndex, bankIndex, levelMax, levelMin, tags));
        List<string> midSessionTags = string.IsNullOrEmpty(routerTag) ? [levelTag, muteTag] : [levelTag, muteTag, routerTag];
        AddControlMidSessionIfNeeded(midSessionTags);
    }

    /// <inheritdoc/>
    public void AddPreset(string id, string bank, int index) => _presets.Add(id, bank, index);

    /// <inheritdoc/>
    public string GetCurrentAudioSource(string outputId) => _routing.GetCurrentSource(outputId);

    /// <inheritdoc/>
    public void RouteAudio(string sourceId, string outputId) => _routing.Route(sourceId, outputId);

    /// <inheritdoc/>
    public void ClearAudioRoute(string outputId) => _routing.Clear(outputId);

    /// <inheritdoc/>
    public void AddAudioZoneEnable(string channelId, string zoneId, string controlTag)
    {
        _zoneService.Add(channelId, zoneId, controlTag);
        AddControlMidSessionIfNeeded([controlTag]);
    }

    /// <inheritdoc/>
    public void RemoveAudioZoneEnable(string channelId, string zoneId) => _zoneService.Remove(channelId, zoneId);

    /// <inheritdoc/>
    public void ToggleAudioZoneEnable(string channelId, string zoneId) => _zoneService.Toggle(channelId, zoneId);

    /// <inheritdoc/>
    public void SetAudioZoneEnable(string channelId, string zoneId, bool enable) => _zoneService.Set(channelId, zoneId, enable);

    /// <inheritdoc/>
    public bool QueryAudioZoneEnable(string channelId, string zoneId) => _zoneService.Query(channelId, zoneId);

    /// <inheritdoc/>
    public void AddDspLogicTrigger(string id, string tagName, List<string> tags)
    {
        _triggerService.Add(id, tagName);
        AddControlMidSessionIfNeeded([tagName]);
    }

    /// <inheritdoc/>
    public void PulseDspLogicTrigger(string id) => _triggerService.Pulse(id);

    /// <inheritdoc/>
    public void Dispose()
    {
        Disconnect();
        _qrcPrimary?.Dispose();
        _qrcBackup?.Dispose();
        _ecpPrimary?.Dispose();
        _ecpBackup?.Dispose();
        GC.SuppressFinalize(this);
    }

    private static DeviceProtocol ResolveProtocol(int port, PluginLog log) => port switch
    {
        1710 => DeviceProtocol.Qrc,
        1702 => DeviceProtocol.Ecp,
        _ => LogNonStandardPortAndAssumeQrc(log),
    };

    private static DeviceProtocol LogNonStandardPortAndAssumeQrc(PluginLog log)
    {
        log.Notice("non-standard port; assuming QRC — call SetEcpProtocol() if this is an ECP Core");
        return DeviceProtocol.Qrc;
    }

    private void ConnectQrc()
    {
        _log.Debug($"{nameof(QsysCoreDsp)}.{nameof(ConnectQrc)}: connecting to {_hostname}:{_port} (backupConfigured={_backupConfigured})");

        _qrcPrimary = new ConnectionManager(_hostname, _port, _username, _password, () => _channels.AllTags.Concat(_zones.AllTags).Concat(_triggers.AllTags), _fanout, _log);
        _qrcPrimary.ConnectionStateChanged += OnPrimaryConnectionStateChanged;

        if (!_backupConfigured)
        {
            _sinkProxy.Inner = new QrcCommandSink(_qrcPrimary.Queue, _qrcPrimary.Dispatcher.NextId, _log);
            _qrcPrimary.Connect();
            return;
        }

        _qrcBackup = new ConnectionManager(_backupHostname, _backupPort, _username, _password, () => _channels.AllTags.Concat(_zones.AllTags).Concat(_triggers.AllTags), _fanout, _log);
        _qrcPair = new RedundantConnectionPair<JsonRpcRequest>(
            _qrcPrimary, _qrcPrimary.Queue, _qrcPrimary.Connect, _qrcPrimary.Disconnect,
            _qrcBackup, _qrcBackup.Queue, _qrcBackup.Connect, _qrcBackup.Disconnect,
            RespectQscFailoverGuidance, _log);
        _qrcPair.RedundancyStateChanged += () => RedundancyStateChanged?.Invoke(this, new GenericSingleEventArgs<string>(Id));
        _qrcPair.BackupDeviceConnectionChanged += () => BackupDeviceConnectionChanged?.Invoke(this, new GenericSingleEventArgs<string>(Id));

        var routingQueue = new RoutingCommandQueue<JsonRpcRequest>(_qrcPair, _log);
        _sinkProxy.Inner = new QrcCommandSink(routingQueue, () => (_qrcPair.ActiveSide == PairSide.Backup ? _qrcBackup : _qrcPrimary).Dispatcher.NextId(), _log);
        _qrcPair.Connect();
    }

    private void ConnectEcp()
    {
        _log.Debug($"{nameof(QsysCoreDsp)}.{nameof(ConnectEcp)}: connecting to {_hostname}:{_port} (backupConfigured={_backupConfigured})");

        _ecpPrimary = new EcpConnectionManager(_hostname, _port, _username, _password, () => _channels.AllTags.Concat(_zones.AllTags).Concat(_triggers.AllTags), _fanout, _log);
        _ecpPrimary.ConnectionStateChanged += OnPrimaryConnectionStateChanged;

        if (!_backupConfigured)
        {
            _sinkProxy.Inner = new EcpCommandSink(_ecpPrimary.Queue, _log);
            _ecpPrimary.Connect();
            return;
        }

        _ecpBackup = new EcpConnectionManager(_backupHostname, _backupPort, _username, _password, () => _channels.AllTags.Concat(_zones.AllTags).Concat(_triggers.AllTags), _fanout, _log);
        _ecpPair = new RedundantConnectionPair<string>(
            _ecpPrimary, _ecpPrimary.Queue, _ecpPrimary.Connect, _ecpPrimary.Disconnect,
            _ecpBackup, _ecpBackup.Queue, _ecpBackup.Connect, _ecpBackup.Disconnect,
            RespectQscFailoverGuidance, _log);
        _ecpPair.RedundancyStateChanged += () => RedundancyStateChanged?.Invoke(this, new GenericSingleEventArgs<string>(Id));
        _ecpPair.BackupDeviceConnectionChanged += () => BackupDeviceConnectionChanged?.Invoke(this, new GenericSingleEventArgs<string>(Id));

        var routingQueue = new RoutingCommandQueue<string>(_ecpPair, _log);
        _sinkProxy.Inner = new EcpCommandSink(routingQueue, _log);
        _ecpPair.Connect();
    }

    private void OnPrimaryConnectionStateChanged(ConnectionState state)
    {
        var isOnline = state == ConnectionState.Connected;
        if (isOnline == IsOnline)
        {
            return;
        }

        IsOnline = isOnline;
        NotifyOnlineStatus();
    }

    private void AddControlMidSessionIfNeeded(IEnumerable<string> tags)
    {
        if (_protocol != DeviceProtocol.Qrc)
        {
            return;
        }

        foreach (var tag in tags)
        {
            if (string.IsNullOrEmpty(tag))
            {
                continue;
            }

            if (_qrcPrimary?.State == ConnectionState.Connected)
            {
                _qrcPrimary.ChangeGroups.AddControlMidSession(tag);
            }

            if (_qrcBackup?.State == ConnectionState.Connected)
            {
                _qrcBackup.ChangeGroups.AddControlMidSession(tag);
            }
        }
    }
}
