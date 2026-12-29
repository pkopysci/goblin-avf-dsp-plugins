using goblin_tools.GenericEventArgs;

namespace QscDsps.Transport;

/// <summary>
/// Byte-oriented abstraction over the underlying TCP client so the connection managers and
/// protocol framers never depend on a specific transport implementation directly.
/// </summary>
internal interface IConnectionTransport : IDisposable
{
    /// <summary>Raised whenever bytes are received from the remote host.</summary>
    event EventHandler<GenericSingleEventArgs<byte[]>>? RxReceived;

    /// <summary>Raised when the connection attempt fails or an established connection drops unexpectedly.</summary>
    event EventHandler<GenericSingleEventArgs<string>>? ConnectionFailed;

    /// <summary>Raised when the transport establishes a connection.</summary>
    event EventHandler? Connected;

    /// <summary>Gets a value indicating whether the transport currently reports a connected socket.</summary>
    bool IsConnected { get; }

    /// <summary>Begins connecting to the configured remote host. Never throws across the boundary; failures are reported via <see cref="ConnectionFailed"/>.</summary>
    void Connect();

    /// <summary>Disconnects the transport, if connected.</summary>
    void Disconnect();

    /// <summary>Writes raw bytes to the remote host.</summary>
    /// <param name="data">The bytes to send.</param>
    void Send(byte[] data);
}
