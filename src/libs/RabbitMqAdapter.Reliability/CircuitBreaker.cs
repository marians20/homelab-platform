namespace RabbitMqAdapter.Reliability;

/// <summary>
/// Opens after <c>failureThreshold</c> failures in a row and stays open for <c>breakDuration</c>. Once that has
/// passed, the next attempt is the trial: a success closes the circuit, a failure opens it again at once.
/// </summary>
/// <remarks>Not thread-safe: a consumer hands it one delivery at a time.</remarks>
internal sealed class CircuitBreaker(int failureThreshold, TimeSpan breakDuration, TimeProvider time)
{
    private int _failures;
    private DateTimeOffset _openUntil = DateTimeOffset.MinValue;

    /// <summary>Gets how long the circuit stays open from now; <see cref="TimeSpan.Zero"/> when attempts may go ahead.</summary>
    public TimeSpan RemainingBreak
    {
        get
        {
            var remaining = _openUntil - time.GetUtcNow();
            return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
        }
    }

    public void RecordSuccess()
    {
        _failures = 0;
        _openUntil = DateTimeOffset.MinValue;
    }

    /// <summary>Counts a failure.</summary>
    /// <returns><see langword="true"/> when this failure opened the circuit.</returns>
    public bool RecordFailure()
    {
        _failures++;
        if (failureThreshold == 0 || _failures < failureThreshold)
        {
            return false;
        }

        _openUntil = time.GetUtcNow() + breakDuration;
        return true;
    }
}
