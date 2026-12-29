using QscDsps.Commands;
using QscDsps.Logging;
using QscDsps.Protocol.Qrc;
using Newtonsoft.Json.Linq;

namespace QscDsps.Services;

/// <summary>
/// Owns the single QRC AutoPoll change group (<c>qsc-plugin-state</c>, 250 ms / 4 Hz) this plugin
/// uses to mirror device state: hydration subscribes every registered tag, mid-session adds
/// subscribe newly-registered controls on the wire, and deltas are routed to a
/// <see cref="ControlUpdateFanout"/>.
/// </summary>
internal sealed class QrcChangeGroupManager(
    JsonRpcDispatcher dispatcher,
    ICommandQueue<JsonRpcRequest> queue,
    Func<long> nextId,
    ControlUpdateFanout fanout,
    PluginLog log)
{
    private const string GroupId = "qsc-plugin-state";
    private const double AutoPollRateSeconds = 0.25;

    private bool _hydrated;

    /// <summary>Gets the number of active change groups this plugin maintains (0 or 1).</summary>
    public int GroupCount => _hydrated ? 1 : 0;

    /// <summary>
    /// Rebuilds the change group from scratch: subscribes every tag currently known to the
    /// registries, then starts AutoPoll. Called after every (re)connect; never relies on the Core
    /// remembering a previous group.
    /// </summary>
    /// <param name="tags">Every level/mute/router/zone/trigger tag currently registered.</param>
    public void Hydrate(IEnumerable<string> tags)
    {
        var tagList = tags.Distinct().ToList();
        log.Debug($"{nameof(QrcChangeGroupManager)}.{nameof(Hydrate)}: group '{GroupId}' with {tagList.Count} tag(s): [{string.Join(", ", tagList)}]");
        if (tagList.Count > 0)
        {
            queue.TryEnqueue(QrcRequestFactory.ChangeGroupAddControl(nextId(), GroupId, tagList));
        }

        dispatcher.RegisterChangeGroup(GroupId, OnChanges);
        queue.TryEnqueue(QrcRequestFactory.ChangeGroupAutoPoll(nextId(), GroupId, AutoPollRateSeconds));
        _hydrated = true;
    }

    /// <summary>Subscribes a single newly-registered control mid-session, then seeds the cache with a one-shot poll.</summary>
    /// <param name="tag">The named-control tag to subscribe.</param>
    public void AddControlMidSession(string tag)
    {
        queue.TryEnqueue(QrcRequestFactory.ChangeGroupAddControl(nextId(), GroupId, [tag]));
        queue.TryEnqueue(QrcRequestFactory.ChangeGroupPoll(nextId(), GroupId));
    }

    /// <summary>
    /// Synchronously (bounded to a 1 s deadline) issues <c>ChangeGroup.Destroy</c> for the active
    /// group. Any failure or timeout is logged as a warning; disconnect proceeds regardless.
    /// </summary>
    public async Task DestroyAsync()
    {
        if (_hydrated)
        {
            dispatcher.UnregisterChangeGroup(GroupId);
            _hydrated = false;
        }

        try
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(1));
            var sendTask = dispatcher.SendAsync(QrcRequestFactory.ChangeGroupDestroy(nextId(), GroupId));
            var timeoutTask = Task.Delay(Timeout.Infinite, deadline.Token);
            var completed = await Task.WhenAny(sendTask, timeoutTask).ConfigureAwait(false);
            if (completed != sendTask)
            {
                log.Warn("ChangeGroup.Destroy timed out after 1s; proceeding with disconnect");
            }
        }
        catch (Exception ex)
        {
            log.Warn($"ChangeGroup.Destroy failed: {ex.Message}");
        }
    }

    private void OnChanges(JToken changes)
    {
        foreach (var change in changes)
        {
            if (change is not JObject changeObject)
            {
                log.Debug($"{nameof(QrcChangeGroupManager)}.{nameof(OnChanges)}: skipping change entry that isn't an object: {change}");
                continue;
            }

            var name = changeObject["Name"]?.Value<string>();
            if (string.IsNullOrEmpty(name))
            {
                log.Debug($"{nameof(QrcChangeGroupManager)}.{nameof(OnChanges)}: skipping change entry with no 'Name': {changeObject}");
                continue;
            }

            var valueToken = changeObject["Value"];
            var positionToken = changeObject["Position"];
            log.Debug($"{nameof(QrcChangeGroupManager)}.{nameof(OnChanges)}: Name='{name}', Value={valueToken}, Position={positionToken}");
            fanout.Dispatch(name, QrcValueExtraction.ToDouble(valueToken), QrcValueExtraction.ToDouble(positionToken), QrcValueExtraction.ToBool(valueToken));
        }
    }
}
