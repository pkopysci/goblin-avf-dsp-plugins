namespace QscDsps.Threading;

/// <summary>
/// Production <see cref="IQrcClock"/> implementation backed by the real system clock and <see cref="Task.Delay(TimeSpan, CancellationToken)"/>.
/// </summary>
internal sealed class SystemClock : IQrcClock
{
    /// <summary>Gets the shared singleton instance.</summary>
    public static SystemClock Instance { get; } = new();

    private SystemClock()
    {
    }

    /// <inheritdoc/>
    public DateTime UtcNow => DateTime.UtcNow;

    /// <inheritdoc/>
    public Task Delay(TimeSpan delay, CancellationToken cancellationToken) => Task.Delay(delay, cancellationToken);
}
