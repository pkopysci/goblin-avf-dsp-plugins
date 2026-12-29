using goblin_tools.GenericEventArgs;
using goblin_tools.NetComs;

namespace QscDsps.Transport;

/// <summary>
/// <see cref="IConnectionTransport"/> implementation wrapping the framework-sanctioned
/// <see cref="Net8TcpClient"/> (README §4). Reconnect scheduling is intentionally left to the
/// owning connection manager, so the wrapped client's own auto-reconnect is never enabled.
/// </summary>
internal sealed class Net8TcpClientTransport : IConnectionTransport
{
    private readonly Net8TcpClient _client;
    private bool _disposed;

    /// <summary>Initializes a new instance of the <see cref="Net8TcpClientTransport"/> class.</summary>
    /// <param name="hostname">The hostname or IP address of the remote host.</param>
    /// <param name="port">The TCP port to connect to.</param>
    /// <param name="bufferSize">The receive buffer size, in bytes.</param>
    public Net8TcpClientTransport(string hostname, int port, int bufferSize = 16384)
    {
        _client = new Net8TcpClient(hostname, port, bufferSize) { EnableReconnect = false };
        _client.ClientConnected += OnClientConnected;
        _client.ConnectionFailed += OnConnectionFailed;
        _client.StatusChanged += OnStatusChanged;
        _client.RxBytesReceived += OnRxBytesReceived;
    }

    /// <inheritdoc/>
    public event EventHandler<GenericSingleEventArgs<byte[]>>? RxReceived;

    /// <inheritdoc/>
    public event EventHandler<GenericSingleEventArgs<string>>? ConnectionFailed;

    /// <inheritdoc/>
    public event EventHandler? Connected;

    /// <inheritdoc/>
    public bool IsConnected => _client.Connected;

    /// <inheritdoc/>
    public void Connect() => _client.Connect();

    /// <inheritdoc/>
    public void Disconnect() => _client.Disconnect();

    /// <inheritdoc/>
    public void Send(byte[] data) => _client.Send(data);

    private void OnClientConnected(object? sender, EventArgs e) => Connected?.Invoke(this, EventArgs.Empty);

    private void OnConnectionFailed(object? sender, GenericSingleEventArgs<Exception> e) =>
        ConnectionFailed?.Invoke(this, new GenericSingleEventArgs<string>(e.Arg.Message));

    private void OnStatusChanged(object? sender, EventArgs e)
    {
        if (!_client.Connected)
        {
            ConnectionFailed?.Invoke(this, new GenericSingleEventArgs<string>("connection dropped unexpectedly"));
        }
    }

    private void OnRxBytesReceived(object? sender, GenericSingleEventArgs<byte[]> e) => RxReceived?.Invoke(this, e);

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _client.ClientConnected -= OnClientConnected;
        _client.ConnectionFailed -= OnConnectionFailed;
        _client.StatusChanged -= OnStatusChanged;
        _client.RxBytesReceived -= OnRxBytesReceived;
        _client.Dispose();
        _disposed = true;
    }
}
