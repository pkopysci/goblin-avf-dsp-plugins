using QscDsps.Logging;

namespace QscDsps.Commands;

/// <summary>
/// Bounded (1024 entries), FIFO outbound command queue for a single connection. Refuses new
/// commands while the owning connection is not accepting them, drops the oldest entry on
/// saturation, and is atomically drained on disconnect.
/// </summary>
/// <typeparam name="TCommand">The protocol-specific wire command type.</typeparam>
internal sealed class CommandQueue<TCommand>(Func<bool> isAccepting, PluginLog log) : ICommandQueue<TCommand>
{
    private const int Capacity = 1024;

    private readonly object _lock = new();
    private readonly Queue<TCommand> _queue = new(Capacity);
    private readonly Func<bool> _isAccepting = isAccepting;
    private readonly PluginLog _log = log;

    /// <summary>Gets the number of commands currently queued.</summary>
    public int Count
    {
        get
        {
            lock (_lock)
            {
                return _queue.Count;
            }
        }
    }

    /// <summary>
    /// Attempts to enqueue a command. Refused with a logged error while the connection is not
    /// accepting commands. When full, the oldest entry is dropped (logged as a warning) to make room.
    /// </summary>
    /// <param name="command">The command to enqueue.</param>
    /// <returns>true if the command was accepted.</returns>
    public bool TryEnqueue(TCommand command)
    {
        if (!_isAccepting())
        {
            _log.Error("command attempted while disconnected");
            return false;
        }

        lock (_lock)
        {
            if (_queue.Count >= Capacity)
            {
                _queue.Dequeue();
                _log.Warn("command queue saturated; oldest command dropped");
            }

            _queue.Enqueue(command);
            return true;
        }
    }

    /// <summary>Attempts to dequeue the next command in FIFO order.</summary>
    /// <param name="command">The dequeued command, when successful.</param>
    /// <returns>true if a command was available.</returns>
    public bool TryDequeue(out TCommand? command)
    {
        lock (_lock)
        {
            if (_queue.Count == 0)
            {
                command = default;
                return false;
            }

            command = _queue.Dequeue();
            return true;
        }
    }

    /// <summary>Atomically empties the queue, logging the number of dropped commands (if any) at Notice level.</summary>
    public void Drain()
    {
        int dropped;
        lock (_lock)
        {
            dropped = _queue.Count;
            _queue.Clear();
        }

        if (dropped > 0)
        {
            _log.Notice($"command queue drained; {dropped} command(s) dropped");
        }
    }
}
