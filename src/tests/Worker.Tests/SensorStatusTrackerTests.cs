using Messaging.Sensors;

namespace Worker.Tests;

public sealed class SensorStatusTrackerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);
    private readonly SensorStatusTracker _tracker = new();

    [Fact]
    public void First_reading_is_the_baseline_not_a_change()
    {
        Assert.Null(_tracker.ChangeFrom(Reading(SensorState.Unavailable)));
    }

    [Fact]
    public void Same_status_is_not_a_change()
    {
        _tracker.Remember(Reading(SensorState.Ok));

        Assert.Null(_tracker.ChangeFrom(Reading(SensorState.Ok)));
    }

    [Fact]
    public void Different_status_is_a_change_from_the_remembered_one()
    {
        _tracker.Remember(Reading(SensorState.Ok));

        var change = _tracker.ChangeFrom(Reading(SensorState.Unavailable, Now.AddMinutes(1)));

        Assert.Equal(new SensorStatusChangedMessage("kitchen.temperature", SensorState.Ok, SensorState.Unavailable, Now.AddMinutes(1)), change);
    }

    [Fact]
    public void Change_stays_pending_until_it_is_remembered()
    {
        _tracker.Remember(Reading(SensorState.Ok));
        Assert.NotNull(_tracker.ChangeFrom(Reading(SensorState.Unavailable)));

        // Publishing failed, so nothing was remembered: the next poll reports the same change.
        Assert.NotNull(_tracker.ChangeFrom(Reading(SensorState.Unavailable)));

        _tracker.Remember(Reading(SensorState.Unavailable));
        Assert.Null(_tracker.ChangeFrom(Reading(SensorState.Unavailable)));
    }

    [Fact]
    public void Sensors_are_tracked_separately()
    {
        _tracker.Remember(Reading(SensorState.Ok));

        Assert.Null(_tracker.ChangeFrom(Reading(SensorState.Unavailable) with { SensorId = "front-door" }));
    }

    private static SensorReadingMessage Reading(SensorState status, DateTimeOffset? changed = null) =>
        new("kitchen.temperature", "21.5", 21.5, "°C", status, changed ?? Now, changed ?? Now);
}
