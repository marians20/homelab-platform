namespace Heating.Tests;

/// <summary>A clock the test moves by hand.</summary>
public sealed class FakeTimeProvider : TimeProvider
{
    /// <summary>Gets or sets the time: by default Wednesday 9 December 2026, 12:00 in Bucharest.</summary>
    public DateTimeOffset Now { get; set; } = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Now;
}
