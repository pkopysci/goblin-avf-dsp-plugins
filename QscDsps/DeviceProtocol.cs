namespace QscDsps;

/// <summary>Which Q-SYS external control protocol this plugin instance is speaking.</summary>
internal enum DeviceProtocol
{
    /// <summary>QRC: null-terminated JSON-RPC 2.0 over TCP, conventionally port 1710.</summary>
    Qrc,

    /// <summary>ECP: line-oriented ASCII control protocol over TCP, conventionally port 1702.</summary>
    Ecp,
}
