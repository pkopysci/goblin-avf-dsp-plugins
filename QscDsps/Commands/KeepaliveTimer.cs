using QscDsps.Threading;

namespace QscDsps.Commands;

/// <summary>
/// Fires a keepalive callback after a configurable duration of outbound silence, resetting on
/// every call to <see cref="Touch"/> (any other outbound frame). Shared by the QRC (<c>NoOp</c>,
/// 30 s) and ECP (<c>sg</c>, 30 s) connection managers.
/// </summary>
internal sealed class KeepaliveTimer(TimeSpan silenceThreshold, IQrcClock clock, Action onSilenceElapsed)
{
    private readonly object _lock = new();
    private readonly TimeSpan _silenceThreshold = silenceThreshold;
    private readonly IQrcClock _clock = clock;
    private readonly Action _onSilenceElapsed = onSilenceElapsed;
    private DateTime _lastActivityUtc;

    /// <summary>Resets the silence window, e.g. because a different outbound frame was just written.</summary>
    public void Touch()
    {
        lock (_lock)
        {
            _lastActivityUtc = _clock.UtcNow;
        }
    }

    /// <summary>Runs the keepalive loop until <paramref name="cancellationToken"/> is cancelled.</summary>
    /// <param name="cancellationToken">Token that stops the loop.</param>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        Touch();
        while (!cancellationToken.IsCancellationRequested)
        {
            TimeSpan remaining;
            lock (_lock)
            {
                remaining = _silenceThreshold - (_clock.UtcNow - _lastActivityUtc);
            }

            if (remaining <= TimeSpan.Zero)
            {
                _onSilenceElapsed();
                Touch();
                continue;
            }

            try
            {
                await _clock.Delay(remaining, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
