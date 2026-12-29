using QscDsps.Commands;
using QscDsps.Logging;
using QscDsps.Protocol.Qrc;
using QscDsps.Redundancy;
using QscDsps.Services;
using QscDsps.Threading;
using QscDsps.Transport;
using Newtonsoft.Json.Linq;

namespace QscDsps.Connection;

/// <summary>
/// Owns one QRC session's full lifecycle: the Disconnected/Connecting/Connected/Disconnecting
/// state machine, the 15 s reconnect cadence, the post-connect Logon + change-group hydration
/// sequence, the 30 s <c>NoOp</c> keepalive, and graceful teardown (destroy, drain, join).
/// </summary>
internal sealed class ConnectionManager : IEngineStateSource, IDisposable
{
    private readonly IConnectionTransport _transport;
    private readonly JsonRpcDispatcher _dispatcher;
    private readonly CommandQueue<JsonRpcRequest> _queue;
    private readonly QrcChangeGroupManager _changeGroups;
    private readonly ThreadCensus _census;
    private readonly KeepaliveTimer _keepalive;
    private readonly IQrcClock _clock;
    private readonly PluginLog _log;
    private readonly string _username;
    private readonly string _password;
    private readonly Func<IEnumerable<string>> _tagsProvider;

    private CancellationTokenSource? _outerCts;
    private CancellationTokenSource? _sendCts;
    private CancellationTokenSource? _keepaliveCts;
    private Task? _sessionTask;
    private Task? _sendTask;
    private Task? _keepaliveTask;
    private TaskCompletionSource<bool>? _disconnectRequestedTcs;

    /// <summary>Initializes a new instance of the <see cref="ConnectionManager"/> class.</summary>
    /// <param name="hostname">The Q-SYS Core hostname or IP address.</param>
    /// <param name="port">The QRC TCP port (conventionally 1710).</param>
    /// <param name="username">The Logon user name, or empty to skip Logon.</param>
    /// <param name="password">The Logon password/PIN, or empty to skip Logon.</param>
    /// <param name="tagsProvider">Supplies every currently-registered named-control tag at hydration time.</param>
    /// <param name="fanout">Receives AutoPoll deltas for dispatch to the audio/routing/zone/trigger services.</param>
    /// <param name="log">The log sink for this connection.</param>
    /// <param name="clock">The clock abstraction used for keepalive and reconnect timing.</param>
    public ConnectionManager(
        string hostname,
        int port,
        string username,
        string password,
        Func<IEnumerable<string>> tagsProvider,
        ControlUpdateFanout fanout,
        PluginLog log,
        IQrcClock? clock = null)
    {
        _username = username;
        _password = password;
        _tagsProvider = tagsProvider;
        _log = log;
        _clock = clock ?? SystemClock.Instance;
        _census = new ThreadCensus(log);

        _transport = new Net8TcpClientTransport(hostname, port);
        _dispatcher = new JsonRpcDispatcher(_transport, log);
        _dispatcher.NotificationReceived += OnNotification;
        _queue = new CommandQueue<JsonRpcRequest>(() => State == ConnectionState.Connected, log);
        _changeGroups = new QrcChangeGroupManager(_dispatcher, _queue, _dispatcher.NextId, fanout, log);
        _keepalive = new KeepaliveTimer(TimeSpan.FromSeconds(30), _clock, () => _dispatcher.Send(QrcRequestFactory.NoOp()));
    }

    /// <inheritdoc/>
    public event Action<EngineState>? EngineStateChanged;

    /// <inheritdoc/>
    public event Action<ConnectionState>? ConnectionStateChanged;

    /// <summary>Gets the current session state.</summary>
    public ConnectionState State { get; private set; } = ConnectionState.Disconnected;

    /// <inheritdoc/>
    public EngineState CurrentEngineState { get; private set; } = EngineState.Unknown;

    /// <inheritdoc/>
    ConnectionState IEngineStateSource.CurrentConnectionState => State;

    /// <summary>Gets the outbound command queue for this session.</summary>
    public ICommandQueue<JsonRpcRequest> Queue => _queue;

    /// <summary>Gets the request dispatcher, used to allocate ids for outbound requests.</summary>
    public JsonRpcDispatcher Dispatcher => _dispatcher;

    /// <summary>Gets the change-group manager for this session, used for mid-session control adds.</summary>
    public QrcChangeGroupManager ChangeGroups => _changeGroups;

    /// <inheritdoc/>
    public void Connect()
    {
        if (_sessionTask is { IsCompleted: false })
        {
            return;
        }

        _outerCts = new CancellationTokenSource();
        _disconnectRequestedTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _sessionTask = Task.Run(() => RunSessionAsync(_outerCts.Token));
    }

    /// <inheritdoc/>
    public void Disconnect()
    {
        _disconnectRequestedTcs?.TrySetResult(true);
        _outerCts?.Cancel();
        try
        {
            _sessionTask?.Wait(TimeSpan.FromSeconds(5));
        }
        catch (AggregateException)
        {
            // session loop already unwound via cancellation
        }
    }

    private async Task RunSessionAsync(CancellationToken outerToken)
    {
        _census.Register("session");
        try
        {
            while (!outerToken.IsCancellationRequested)
            {
                var connected = await TryConnectTransportAsync(outerToken).ConfigureAwait(false);
                if (!connected)
                {
                    if (outerToken.IsCancellationRequested)
                    {
                        break;
                    }

                    await WaitReconnectDelayAsync(outerToken).ConfigureAwait(false);
                    continue;
                }

                await StartSendAndKeepaliveAsync(outerToken).ConfigureAwait(false);
                SetState(ConnectionState.Connected, "transport connected");
                await RunPostConnectHydrationAsync().ConfigureAwait(false);

                var wasFault = await WaitForFaultOrDisconnectAsync().ConfigureAwait(false);
                await TeardownSessionAsync(wasFault ? "unexpected disconnect" : "Disconnect() called").ConfigureAwait(false);

                if (!wasFault || outerToken.IsCancellationRequested)
                {
                    break;
                }

                await WaitReconnectDelayAsync(outerToken).ConfigureAwait(false);
            }
        }
        finally
        {
            _census.Unregister("session");
        }
    }

    private async Task<bool> TryConnectTransportAsync(CancellationToken outerToken)
    {
        SetState(ConnectionState.Connecting, "Connect() called");
        var connectTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        void OnConnected(object? s, EventArgs e) => connectTcs.TrySetResult(true);
        void OnFailed(object? s, goblin_tools.GenericEventArgs.GenericSingleEventArgs<string> e) => connectTcs.TrySetResult(false);

        _transport.Connected += OnConnected;
        _transport.ConnectionFailed += OnFailed;
        try
        {
            _transport.Connect();
            using var registration = outerToken.Register(() => connectTcs.TrySetResult(false));
            var success = await connectTcs.Task.ConfigureAwait(false);
            if (!success)
            {
                _log.Error("failed to connect to QSC Core");
                SetState(ConnectionState.Disconnected, "connect attempt failed");
            }

            return success;
        }
        finally
        {
            _transport.Connected -= OnConnected;
            _transport.ConnectionFailed -= OnFailed;
        }
    }

    private Task StartSendAndKeepaliveAsync(CancellationToken outerToken)
    {
        _sendCts = CancellationTokenSource.CreateLinkedTokenSource(outerToken);
        _census.Register("send");
        _sendTask = Task.Run(() => RunSendLoopAsync(_sendCts.Token));

        _keepaliveCts = CancellationTokenSource.CreateLinkedTokenSource(outerToken);
        _census.Register("keepalive");
        _keepaliveTask = Task.Run(() => _keepalive.RunAsync(_keepaliveCts.Token));

        return Task.CompletedTask;
    }

    private async Task RunPostConnectHydrationAsync()
    {
        if (!string.IsNullOrEmpty(_username) && !string.IsNullOrEmpty(_password))
        {
            try
            {
                var response = await _dispatcher.SendAsync(QrcRequestFactory.Logon(_dispatcher.NextId(), _username, _password)).ConfigureAwait(false);
                if (response.Error != null)
                {
                    _log.Warn($"Logon returned an error (code {response.Error.Code}): {response.Error.Message}");
                }
            }
            catch (Exception ex)
            {
                _log.Warn($"Logon failed: {ex.Message}");
            }
        }

        _changeGroups.Hydrate(_tagsProvider());
    }

    private async Task<bool> WaitForFaultOrDisconnectAsync()
    {
        var faultTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnFault(object? s, goblin_tools.GenericEventArgs.GenericSingleEventArgs<string> e) => faultTcs.TrySetResult(true);
        void OnFrameFault(Exception ex) => faultTcs.TrySetResult(true);

        _transport.ConnectionFailed += OnFault;
        _dispatcher.FrameFault += OnFrameFault;
        try
        {
            var completed = await Task.WhenAny(faultTcs.Task, _disconnectRequestedTcs!.Task).ConfigureAwait(false);
            return completed == faultTcs.Task;
        }
        finally
        {
            _transport.ConnectionFailed -= OnFault;
            _dispatcher.FrameFault -= OnFrameFault;
        }
    }

    private async Task TeardownSessionAsync(string cause)
    {
        SetState(ConnectionState.Disconnecting, cause);

        if (_transport.IsConnected)
        {
            await _changeGroups.DestroyAsync().ConfigureAwait(false);
        }

        _queue.Drain();

        _sendCts?.Cancel();
        _keepaliveCts?.Cancel();
        var toJoin = new List<Task>();
        if (_sendTask != null)
        {
            toJoin.Add(_sendTask);
        }

        if (_keepaliveTask != null)
        {
            toJoin.Add(_keepaliveTask);
        }

        if (toJoin.Count > 0)
        {
            await Task.WhenAll(toJoin).ConfigureAwait(false);
        }

        _census.Unregister("send");
        _census.Unregister("keepalive");
        _transport.Disconnect();

        _disconnectRequestedTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        SetState(ConnectionState.Disconnected, cause);
    }

    private async Task RunSendLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            if (_queue.TryDequeue(out var command) && command != null)
            {
                _dispatcher.Send(command);
                _keepalive.Touch();
                continue;
            }

            try
            {
                await _clock.Delay(TimeSpan.FromMilliseconds(20), token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task WaitReconnectDelayAsync(CancellationToken token)
    {
        try
        {
            await _clock.Delay(TimeSpan.FromSeconds(15), token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Disconnect() requested during the reconnect wait.
        }
    }

    private void SetState(ConnectionState newState, string cause)
    {
        var previous = State;
        State = newState;
        _log.Notice($"connection state {previous} -> {newState} ({cause})");
        ConnectionStateChanged?.Invoke(newState);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Disconnect();
        _dispatcher.NotificationReceived -= OnNotification;
        _transport.Dispose();
    }

    private void OnNotification(JsonRpcNotification notification)
    {
        if (notification.Method != "EngineStatus")
        {
            return;
        }

        var stateText = (notification.Params as JObject)?["State"]?.Value<string>();
        CurrentEngineState = stateText switch
        {
            "Active" => EngineState.Active,
            "Standby" => EngineState.Standby,
            "Idle" => EngineState.Idle,
            _ => EngineState.Unknown,
        };
        EngineStateChanged?.Invoke(CurrentEngineState);
    }
}
