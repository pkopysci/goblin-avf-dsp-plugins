using QscDsps.Logging;

namespace QscDsps.Threading;

/// <summary>
/// Runtime guard that tracks the plugin-owned background tasks for a single connection session
/// (README §4 restricts the plugin to at most 3 concurrent internal threads). Each long-running
/// loop registers a role on entry and unregisters on exit; a 4th simultaneous registration is a
/// budget breach.
/// </summary>
internal sealed class ThreadCensus(PluginLog log)
{
    private readonly object _lock = new();
    private readonly HashSet<string> _roles = [];
    private readonly PluginLog _log = log;

    /// <summary>Gets the number of plugin-owned roles currently registered as alive.</summary>
    public int AliveCount
    {
        get
        {
            lock (_lock)
            {
                return _roles.Count;
            }
        }
    }

    /// <summary>Returns a snapshot of the currently registered role names.</summary>
    public IReadOnlyCollection<string> Snapshot()
    {
        lock (_lock)
        {
            return [.. _roles];
        }
    }

    /// <summary>
    /// Registers a role as alive. Logs and refuses a 4th concurrent registration; in DEBUG builds
    /// this additionally fails fast so the breach surfaces immediately during development.
    /// </summary>
    /// <param name="role">The role name (e.g. "session", "send", "keepalive").</param>
    /// <returns>true if registration succeeded; false if the budget was already exhausted.</returns>
    public bool Register(string role)
    {
        lock (_lock)
        {
            if (_roles.Count >= 3 && !_roles.Contains(role))
            {
                var names = string.Join(", ", _roles);
                _log.Error($"thread budget breached: 4 plugin threads alive ({names}, {role})");
#if DEBUG
                Environment.FailFast($"thread budget breached: 4 plugin threads alive ({names}, {role})");
#endif
                return false;
            }

            _roles.Add(role);
            return true;
        }
    }

    /// <summary>Unregisters a role, marking it no longer alive.</summary>
    /// <param name="role">The role name previously passed to <see cref="Register"/>.</param>
    public void Unregister(string role)
    {
        lock (_lock)
        {
            _roles.Remove(role);
        }
    }
}
