namespace QscDsps.Protocol.Qrc;

/// <summary>Typed QRC / JSON-RPC error codes, per the QRC protocol research and the QSC error code table.</summary>
internal enum QrcErrorCode
{
    /// <summary>An error code with no recognized mapping.</summary>
    ServerError = 0,

    /// <summary>Standard JSON-RPC: invalid JSON was received (-32700).</summary>
    ParseError = -32700,

    /// <summary>Standard JSON-RPC: the request object was invalid (-32600).</summary>
    InvalidRequest = -32600,

    /// <summary>Standard JSON-RPC: the method does not exist (-32601).</summary>
    MethodNotFound = -32601,

    /// <summary>Standard JSON-RPC: invalid method parameters (-32602).</summary>
    InvalidParams = -32602,

    /// <summary>Standard JSON-RPC: internal server error (-32603).</summary>
    InternalError = -32603,

    /// <summary>Q-SYS specific: the Core is on Standby in a redundant pair (-32604).</summary>
    CoreOnStandby = -32604,

    /// <summary>Q-SYS specific: the connection already has the maximum of 4 change groups (5).</summary>
    ChangeGroupsExhausted = 5,

    /// <summary>Q-SYS specific: the referenced change group id is unknown (6).</summary>
    UnknownChangeGroup = 6,

    /// <summary>Q-SYS specific: the referenced component name is unknown (7).</summary>
    UnknownComponentName = 7,

    /// <summary>Q-SYS specific: the referenced control is unknown (8).</summary>
    UnknownControl = 8,

    /// <summary>Q-SYS specific: an illegal mixer channel index was supplied (9).</summary>
    IllegalMixerChannelIndex = 9,

    /// <summary>Q-SYS specific: a Logon is required before this command will be accepted (10).</summary>
    LogonRequired = 10,
}
