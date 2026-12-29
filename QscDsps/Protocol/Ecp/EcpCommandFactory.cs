using System.Globalization;

namespace QscDsps.Protocol.Ecp;

/// <summary>Builds the specific ECP command-line strings this plugin sends. Encoding (the trailing LF) is applied by <see cref="EcpFramer"/>.</summary>
internal static class EcpCommandFactory
{
    /// <summary>Builds an <c>sg</c> (status get) command; also used as the 30 s keepalive.</summary>
    public static string StatusGet() => "sg";

    /// <summary>Builds a <c>login NAME PIN</c> command.</summary>
    /// <param name="username">The ECP user name.</param>
    /// <param name="password">The ECP PIN/password.</param>
    public static string Login(string username, string password) => $"login {username} {password}";

    /// <summary>Builds a <c>csv CONTROL_ID VALUE</c> command setting a control's raw device-native value.</summary>
    /// <param name="controlId">The named-control tag.</param>
    /// <param name="value">The raw device-native value.</param>
    public static string SetValue(string controlId, double value) =>
        $"csv {EcpTextCodec.Quote(controlId)} {value.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>Builds a <c>csv CONTROL_ID VALUE</c> command setting a boolean control (1 = true, 0 = false).</summary>
    /// <param name="controlId">The named-control tag.</param>
    /// <param name="value">The boolean value to set.</param>
    public static string SetValue(string controlId, bool value) =>
        $"csv {EcpTextCodec.Quote(controlId)} {(value ? 1 : 0)}";

    /// <summary>
    /// Builds a <c>csp CONTROL_ID POSITION</c> command setting a gain-style control by its normalized
    /// position (0.0-1.0). The device maps the position across the control's own configured range, so
    /// its internal bounds are honored without the plugin knowing them.
    /// </summary>
    /// <param name="controlId">The named-control tag.</param>
    /// <param name="position">The normalized position, 0.0-1.0.</param>
    public static string SetPosition(string controlId, double position) =>
        $"csp {EcpTextCodec.Quote(controlId)} {position.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>Builds a <c>ct CONTROL_ID</c> command, triggering a button-style control.</summary>
    /// <param name="controlId">The named-control tag.</param>
    public static string Trigger(string controlId) => $"ct {EcpTextCodec.Quote(controlId)}";

    /// <summary>Builds an <c>ssl BANK NUMBER RAMP_SEC</c> command recalling a snapshot with no ramp.</summary>
    /// <param name="bank">The snapshot bank name.</param>
    /// <param name="index">The snapshot index within the bank.</param>
    public static string SnapshotLoad(string bank, int index) => $"ssl {EcpTextCodec.Quote(bank)} {index} 0";

    /// <summary>Builds a <c>cgc GROUP_ID</c> command creating a change group.</summary>
    /// <param name="groupId">The 32-bit change group id.</param>
    public static string CreateChangeGroup(uint groupId) => $"cgc {groupId}";

    /// <summary>Builds a <c>cga GROUP_ID CONTROL_ID</c> command adding a control to a change group.</summary>
    /// <param name="groupId">The change group id.</param>
    /// <param name="controlId">The named-control tag to add.</param>
    public static string AddToChangeGroup(uint groupId, string controlId) => $"cga {groupId} {EcpTextCodec.Quote(controlId)}";

    /// <summary>Builds a <c>cgsna GROUP_ID PERIOD_MS</c> command starting a scheduled, no-ack poll.</summary>
    /// <param name="groupId">The change group id.</param>
    /// <param name="periodMs">The poll period, in milliseconds.</param>
    public static string ScheduleAutoPoll(uint groupId, int periodMs) => $"cgsna {groupId} {periodMs}";
}
