namespace QscDsps.Threading;

/// <summary>
/// Abstraction over wall-clock time and delay so that keepalive and reconnect
/// cadences never call <see cref="DateTime.UtcNow"/> or <see cref="Task.Delay(TimeSpan)"/> directly,
/// keeping every time-aware component swappable for a deterministic implementation.
/// </summary>
internal interface IQrcClock
{
    /// <summary>Gets the current UTC time.</summary>
    DateTime UtcNow { get; }

    /// <summary>Asynchronously waits for the given duration, honoring cancellation.</summary>
    /// <param name="delay">The amount of time to wait.</param>
    /// <param name="cancellationToken">Token used to cancel the wait early.</param>
    Task Delay(TimeSpan delay, CancellationToken cancellationToken);
}
