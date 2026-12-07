using Microsoft.Extensions.Time.Testing;

namespace RabbitMqAdapter.Reliability.Tests;

public sealed class CircuitBreakerTests
{
    private static readonly TimeSpan BreakDuration = TimeSpan.FromSeconds(30);
    private readonly FakeTimeProvider _time = new();

    [Fact]
    public void Opens_after_the_threshold_of_failures_in_a_row()
    {
        var breaker = new CircuitBreaker(failureThreshold: 3, BreakDuration, _time);

        Assert.False(breaker.RecordFailure());
        Assert.False(breaker.RecordFailure());
        Assert.True(breaker.RecordFailure());
        Assert.Equal(BreakDuration, breaker.RemainingBreak);
    }

    [Fact]
    public void A_success_resets_the_count()
    {
        var breaker = new CircuitBreaker(failureThreshold: 2, BreakDuration, _time);

        breaker.RecordFailure();
        breaker.RecordSuccess();

        Assert.False(breaker.RecordFailure());
        Assert.Equal(TimeSpan.Zero, breaker.RemainingBreak);
    }

    [Fact]
    public void Break_runs_out_and_a_failed_trial_opens_it_again()
    {
        var breaker = new CircuitBreaker(failureThreshold: 2, BreakDuration, _time);
        breaker.RecordFailure();
        breaker.RecordFailure();

        _time.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(TimeSpan.FromSeconds(20), breaker.RemainingBreak);

        _time.Advance(TimeSpan.FromSeconds(20));
        Assert.Equal(TimeSpan.Zero, breaker.RemainingBreak);

        Assert.True(breaker.RecordFailure());
        Assert.Equal(BreakDuration, breaker.RemainingBreak);
    }

    [Fact]
    public void Threshold_zero_never_opens()
    {
        var breaker = new CircuitBreaker(failureThreshold: 0, BreakDuration, _time);

        for (var i = 0; i < 100; i++)
        {
            Assert.False(breaker.RecordFailure());
        }

        Assert.Equal(TimeSpan.Zero, breaker.RemainingBreak);
    }
}
