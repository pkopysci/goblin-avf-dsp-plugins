namespace QscDsps.Connection;

/// <summary>The lifecycle states of a single QRC or ECP session, owned by a connection manager.</summary>
internal enum ConnectionState
{
    /// <summary>No transport connection is active and none is being attempted.</summary>
    Disconnected,

    /// <summary>A transport connection attempt is in progress, or post-connect hydration is running.</summary>
    Connecting,

    /// <summary>The transport is connected and hydration has completed.</summary>
    Connected,

    /// <summary>A graceful teardown (change group destroy, queue drain, thread join) is in progress.</summary>
    Disconnecting,
}
