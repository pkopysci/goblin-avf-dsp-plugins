namespace QscDsps.Commands;

/// <summary>
/// FIFO outbound command queue abstraction. Implemented directly by <see cref="CommandQueue{TCommand}"/>
/// for a single connection, and by the redundancy routing facade that forwards to whichever side of a
/// redundant pair is currently active.
/// </summary>
/// <typeparam name="TCommand">The protocol-specific wire command type (e.g. a QRC JSON-RPC request or an ECP command line).</typeparam>
internal interface ICommandQueue<TCommand>
{
    /// <summary>Attempts to enqueue a command for the send loop to transmit.</summary>
    /// <param name="command">The command to enqueue.</param>
    /// <returns>true if the command was accepted; false if it was refused (e.g. not connected).</returns>
    bool TryEnqueue(TCommand command);
}
