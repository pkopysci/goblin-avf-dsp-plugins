namespace QscDsps.Protocol.Qrc;

/// <summary>Builds the specific <see cref="JsonRpcRequest"/> shapes this plugin sends over QRC.</summary>
internal static class QrcRequestFactory
{
    /// <summary>Builds a <c>NoOp</c> keepalive notification (no <c>id</c>, no response).</summary>
    public static JsonRpcRequest NoOp() => new() { Method = "NoOp", Params = new { } };

    /// <summary>Builds a <c>Logon</c> request.</summary>
    /// <param name="id">The request id.</param>
    /// <param name="username">The Q-SYS user name.</param>
    /// <param name="password">The Q-SYS user PIN/password.</param>
    public static JsonRpcRequest Logon(long id, string username, string password) => new()
    {
        Id = id,
        Method = "Logon",
        Params = new { User = username, Password = password },
    };

    /// <summary>Builds a <c>Control.Set</c> request for a numeric or boolean named control value.</summary>
    /// <param name="id">The request id.</param>
    /// <param name="name">The named control's tag.</param>
    /// <param name="value">The value to set (numeric or boolean).</param>
    public static JsonRpcRequest ControlSet(long id, string name, object value) => new()
    {
        Id = id,
        Method = "Control.Set",
        Params = new { Name = name, Value = value },
    };

    /// <summary>
    /// Builds a <c>Control.Set</c> request that sets a gain-style named control by its normalized
    /// <c>Position</c> (0.0-1.0) instead of a device-native value. The Core maps the position across
    /// the control's own configured range and taper, so the device's internal bounds are honored
    /// without the plugin knowing them.
    /// </summary>
    /// <param name="id">The request id.</param>
    /// <param name="name">The named control's tag.</param>
    /// <param name="position">The normalized position, 0.0-1.0.</param>
    public static JsonRpcRequest ControlSetPosition(long id, string name, double position) => new()
    {
        Id = id,
        Method = "Control.Set",
        Params = new { Name = name, Position = position },
    };

    /// <summary>Builds a <c>Snapshot.Load</c> request. No <c>Ramp</c> field is included; the Core defaults to a zero-second ramp.</summary>
    /// <param name="id">The request id.</param>
    /// <param name="bank">The snapshot bank's Code Name.</param>
    /// <param name="index">The snapshot index within the bank.</param>
    public static JsonRpcRequest SnapshotLoad(long id, string bank, int index) => new()
    {
        Id = id,
        Method = "Snapshot.Load",
        Params = new { Name = bank, Bank = index },
    };

    /// <summary>Builds a <c>ChangeGroup.AddControl</c> request subscribing named controls to a change group.</summary>
    /// <param name="id">The request id.</param>
    /// <param name="groupId">The change group id.</param>
    /// <param name="controls">The named control tags to subscribe.</param>
    public static JsonRpcRequest ChangeGroupAddControl(long id, string groupId, IEnumerable<string> controls) => new()
    {
        Id = id,
        Method = "ChangeGroup.AddControl",
        Params = new { Id = groupId, Controls = controls },
    };

    /// <summary>Builds a <c>ChangeGroup.AutoPoll</c> request.</summary>
    /// <param name="id">The request id.</param>
    /// <param name="groupId">The change group id.</param>
    /// <param name="rateSeconds">The poll interval, in seconds.</param>
    public static JsonRpcRequest ChangeGroupAutoPoll(long id, string groupId, double rateSeconds) => new()
    {
        Id = id,
        Method = "ChangeGroup.AutoPoll",
        Params = new { Id = groupId, Rate = rateSeconds },
    };

    /// <summary>Builds a one-shot <c>ChangeGroup.Poll</c> request.</summary>
    /// <param name="id">The request id.</param>
    /// <param name="groupId">The change group id.</param>
    public static JsonRpcRequest ChangeGroupPoll(long id, string groupId) => new()
    {
        Id = id,
        Method = "ChangeGroup.Poll",
        Params = new { Id = groupId },
    };

    /// <summary>Builds a <c>ChangeGroup.Destroy</c> request.</summary>
    /// <param name="id">The request id.</param>
    /// <param name="groupId">The change group id.</param>
    public static JsonRpcRequest ChangeGroupDestroy(long id, string groupId) => new()
    {
        Id = id,
        Method = "ChangeGroup.Destroy",
        Params = new { Id = groupId },
    };
}
