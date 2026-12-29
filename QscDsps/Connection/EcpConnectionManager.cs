using QscDsps.Commands;
using QscDsps.Exceptions;
using QscDsps.Logging;
using QscDsps.Protocol.Ecp;
using QscDsps.Redundancy;
using QscDsps.Services;
using QscDsps.Threading;
using QscDsps.Transport;
using goblin_tools.GenericEventArgs;

namespace QscDsps.Connection;

/// <summary>
/// Owns one ECP session's full lifecycle, mirroring <see cref="ConnectionManager"/>'s QRC state
/// machine and reconnect cadence: the <c>login_required</c> handshake, change-group hydration
/// (<c>cgc</c>/<c>cga</c>/<c>cgsna</c>), and a combined keepalive/status poll every 2 s (which both
/// satisfies the 30 s <c>sg</c> silence bound and feeds the redundancy engine-state seam far more
/// often than required).
/// </summary>
internal sealed class EcpConnectionManager : IEngineStateSource, IDisposable
{
    private static readonly TimeSpan BannerWaitTimeout = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan LoginTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan StatusPollInterval = TimeSpan.FromSeconds(2);

    private readonly IConnectionTransport _transport;
    private readonly EcpFramer _framer = new();
    private readonly CommandQueue<string> _queue;
    private readonly ThreadCensus _census;
    private readonly IQrcClock _clock;
    private readonly PluginLog _log;
    private readonly string _username;
    private readonly string _password;
    private readonly Func<IEnumerable<string>> _tagsProvider;
    private readonly ControlUpdateFanout _fanout;
    private const uint ChangeGroupId = 1;

    private CancellationTokenSource? _outerCts;
    private CancellationTokenSource? _sendCts;
    private CancellationTokenSource? _pollCts;
    private Task? _sessionTask;
    private Task? _sendTask;
    private Task? _pollTask;
    private TaskCompletionSource<bool>? _disconnectRequestedTcs;
    private TaskCompletionSource<bool>? _bannerTcs;
    private TaskCompletionSource<bool>? _loginResultTcs;
    private TaskCompletionSource<bool>? _connectionFaultTcs;

    /// <summary>Initializes a new instance of the <see cref="EcpConnectionManager"/> class.</summary>
    /// <param name="hostname">The Q-SYS Core hostname or IP address.</param>
    /// <param name="port">The ECP TCP port (conventionally 1702).</param>
    /// <param name="username">The login user name, or empty to skip login.</param>
    /// <param name="password">The login PIN/password, or empty to skip login.</param>
    /// <param name="tagsProvider">Supplies every currently-registered named-control tag at hydration time.</param>
    /// <param name="fanout">Receives AutoPoll deltas for dispatch to the audio/routing/zone/trigger services.</param>
    /// <param name="log">The log sink for this connection.</param>
    /// <param name="clock">The clock abstraction used for polling and reconnect timing.</param>
    public EcpConnectionManager(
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
        _fanout = fanout;
        _log = log;
        _clock = clock ?? SystemClock.Instance;
        _census = new ThreadCensus(log);

        _transport = new Net8TcpClientTransport(hostname, port);
        _transport.RxReceived += OnRxReceived;
        _queue = new CommandQueue<string>(() => State == ConnectionState.Connected, log);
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
    public ICommandQueue<string> Queue => _queue;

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
                var authenticated = await TryConnectAndAuthenticateAsync(outerToken).ConfigureAwait(false);
                if (!authenticated)
                {
                    if (outerToken.IsCancellationRequested)
                    {
                        break;
                    }

                    await WaitReconnectDelayAsync(outerToken).ConfigureAwait(false);
                    continue;
                }

                StartSendAndPollRoles(outerToken);
                SetState(ConnectionState.Connected, "transport connected");
                Hydrate();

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

    private async Task<bool> TryConnectAndAuthenticateAsync(CancellationToken outerToken)
    {
        SetState(ConnectionState.Connecting, "Connect() called");
        var connectTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        void OnConnected(object? s, EventArgs e) => connectTcs.TrySetResult(true);
        void OnFailed(object? s, GenericSingleEventArgs<string> e) => connectTcs.TrySetResult(false);

        _transport.Connected += OnConnected;
        _transport.ConnectionFailed += OnFailed;
        bool connected;
        try
        {
            _transport.Connect();
            using var registration = outerToken.Register(() => connectTcs.TrySetResult(false));
            connected = await connectTcs.Task.ConfigureAwait(false);
        }
        finally
        {
            _transport.Connected -= OnConnected;
            _transport.ConnectionFailed -= OnFailed;
        }

        if (!connected)
        {
            _log.Error("failed to connect to QSC Core");
            SetState(ConnectionState.Disconnected, "connect attempt failed");
            return false;
        }

        _bannerTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        await Task.WhenAny(_bannerTcs.Task, _clock.Delay(BannerWaitTimeout, outerToken)).ConfigureAwait(false);
        var bannerSeen = _bannerTcs.Task.IsCompletedSuccessfully;
        _bannerTcs = null;

        if (!bannerSeen)
        {
            return true;
        }

        _loginResultTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        SendLine(EcpCommandFactory.Login(_username, _password));
        await Task.WhenAny(_loginResultTcs.Task, _clock.Delay(LoginTimeout, outerToken)).ConfigureAwait(false);
        var loginOk = _loginResultTcs.Task.IsCompletedSuccessfully && _loginResultTcs.Task.Result;
        _loginResultTcs = null;

        if (loginOk)
        {
            return true;
        }

        SetState(ConnectionState.Disconnected, "ECP login failed");
        return false;
    }

    private void StartSendAndPollRoles(CancellationToken outerToken)
    {
        _sendCts = CancellationTokenSource.CreateLinkedTokenSource(outerToken);
        _census.Register("send");
        _sendTask = Task.Run(() => RunSendLoopAsync(_sendCts.Token));

        _pollCts = CancellationTokenSource.CreateLinkedTokenSource(outerToken);
        _census.Register("keepalive");
        _pollTask = Task.Run(() => RunStatusPollLoopAsync(_pollCts.Token));
    }

    private void Hydrate()
    {
        SendLine(EcpCommandFactory.CreateChangeGroup(ChangeGroupId));
        foreach (var tag in _tagsProvider().Distinct())
        {
            SendLine(EcpCommandFactory.AddToChangeGroup(ChangeGroupId, tag));
        }

        SendLine(EcpCommandFactory.ScheduleAutoPoll(ChangeGroupId, (int)StatusPollInterval.TotalMilliseconds));
    }

    private async Task<bool> WaitForFaultOrDisconnectAsync()
    {
        _connectionFaultTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnFault(object? s, GenericSingleEventArgs<string> e) => _connectionFaultTcs?.TrySetResult(true);

        _transport.ConnectionFailed += OnFault;
        try
        {
            var completed = await Task.WhenAny(_connectionFaultTcs.Task, _disconnectRequestedTcs!.Task).ConfigureAwait(false);
            return completed == _connectionFaultTcs.Task;
        }
        finally
        {
            _transport.ConnectionFailed -= OnFault;
            _connectionFaultTcs = null;
        }
    }

    private async Task TeardownSessionAsync(string cause)
    {
        SetState(ConnectionState.Disconnecting, cause);

        _queue.Drain();

        _sendCts?.Cancel();
        _pollCts?.Cancel();
        var toJoin = new List<Task>();
        if (_sendTask != null)
        {
            toJoin.Add(_sendTask);
        }

        if (_pollTask != null)
        {
            toJoin.Add(_pollTask);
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
                SendLine(command);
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

    private async Task RunStatusPollLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            SendLine(EcpCommandFactory.StatusGet());
            try
            {
                await _clock.Delay(StatusPollInterval, token).ConfigureAwait(false);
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

    private void SendLine(string commandText) => _transport.Send(EcpFramer.Encode(commandText));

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
        _transport.RxReceived -= OnRxReceived;
        _transport.Dispose();
    }

    private void OnRxReceived(object? sender, GenericSingleEventArgs<byte[]> e)
    {
        List<string> lines;
        try
        {
            lines = _framer.Process(e.Arg);
        }
        catch (FrameTooLargeException ex)
        {
            _log.Error(ex);
            _connectionFaultTcs?.TrySetResult(true);
            return;
        }

        foreach (var line in lines)
        {
            try
            {
                HandleLine(line);
            }
            catch (Exception ex)
            {
                // A single malformed/unexpected line must never take down the receive loop (and,
                // by extension, the TCP connection) — log it and keep processing subsequent lines.
                _log.Error(ex);
            }
        }
    }

    private void HandleLine(string line)
    {
        switch (line)
        {
            case EcpLineParser.LoginRequired:
                _bannerTcs?.TrySetResult(true);
                break;
            case EcpLineParser.LoginSuccess:
                _loginResultTcs?.TrySetResult(true);
                break;
            case EcpLineParser.LoginFailed:
                _log.Error("ECP login_failed");
                _loginResultTcs?.TrySetResult(false);
                _connectionFaultTcs?.TrySetResult(true);
                break;
            default:
                HandleDataLine(line);
                break;
        }
    }

    private void HandleDataLine(string line)
    {
        if (EcpLineParser.TryParseStatus(line, out var status) && status != null)
        {
            CurrentEngineState = status.IsActive ? EngineState.Active : EngineState.Standby;
            EngineStateChanged?.Invoke(CurrentEngineState);
            return;
        }

        if (EcpLineParser.TryParseControlValue(line, out var value) && value != null)
        {
            _fanout.Dispatch(value.ControlId, value.Value, value.Position, value.Value != 0);
        }
    }
}
