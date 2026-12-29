using QscDsps.Commands;
using QscDsps.Logging;

namespace QscDsps.Redundancy;

/// <summary>
/// <see cref="ICommandQueue{TCommand}"/> facade for a redundant pair: forwards to whichever side's
/// queue is currently active, refusing (and logging) when neither side is active.
/// </summary>
/// <typeparam name="TCommand">The protocol-specific wire command type.</typeparam>
internal sealed class RoutingCommandQueue<TCommand>(RedundantConnectionPair<TCommand> pair, PluginLog log) : ICommandQueue<TCommand>
{
    /// <inheritdoc/>
    public bool TryEnqueue(TCommand command)
    {
        var activeQueue = pair.ActiveQueue;
        if (activeQueue == null)
        {
            log.Error("command attempted while no redundant-pair side is active");
            return false;
        }

        return activeQueue.TryEnqueue(command);
    }
}
