using System.Globalization;
using Persistence.Entities;

namespace Heating.Tests;

public sealed class BoilerDecisionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

    private readonly HeatingSettings _settings = new()
    {
        Enabled = true,
        TimeZone = "Europe/Bucharest",
        FrostFloor = 5m,
        TurnOnBelow = 0.3m,
        TurnOffAbove = 0.2m,
        MinimumOnMinutes = 5,
        MinimumOffMinutes = 5,
        GuardMargin = 0.5m,
        LeadCeiling = 1.5m,
        MaximumRunMinutes = 240,
    };

    [Theory]
    [InlineData("20.7", false)]
    [InlineData("20.69", true)]
    public void A_leading_zone_asks_for_heat_only_below_target_minus_the_on_margin(string temperature, bool on)
    {
        var decision = Decide([Zone("Living Room", decimal.Parse(temperature, CultureInfo.InvariantCulture), Leading(21m))]);

        Assert.Equal(on, decision.On);
        Assert.Equal(on, decision.Zones[0].LeadDemand);
    }

    [Theory]
    [InlineData("21.19", true)]
    [InlineData("21.2", false)]
    public void A_leading_zone_that_asked_keeps_asking_until_above_target_plus_the_off_margin(string temperature, bool asks)
    {
        var decision = Decide(
            [Zone("Living Room", decimal.Parse(temperature, CultureInfo.InvariantCulture), Leading(21m)) with { LeadDemand = true }],
            boilerOn: true);

        Assert.Equal(asks, decision.Zones[0].LeadDemand);
        Assert.Equal(asks, decision.On);
    }

    [Fact]
    public void The_reason_names_the_zone_that_asked()
    {
        var decision = Decide([Zone("Office", 20.0m, Following(21m)), Zone("Living Room", 19.5m, Leading(21m))]);

        Assert.True(decision.On);
        Assert.Equal("On: Living Room is 19.5 °C, heating to 21.0 °C", decision.Reason);
    }

    [Fact]
    public void A_zone_that_does_not_lead_never_starts_the_boiler_above_its_minimum()
    {
        var decision = Decide([Zone("Office", 17m, Following(21m))]);

        Assert.False(decision.On);
        Assert.Equal("Off: No zone needs heat", decision.Reason);
    }

    [Fact]
    public void A_zone_below_its_minimum_starts_the_boiler_and_asks_until_minimum_plus_the_guard_margin()
    {
        var cold = Decide([Zone("Office", 15.9m, Following(18m))]);
        var warming = Decide([Zone("Office", 16.4m, Following(18m)) with { GuardDemand = true }], boilerOn: true);
        var warm = Decide([Zone("Office", 16.5m, Following(18m)) with { GuardDemand = true }], boilerOn: true);

        Assert.True(cold.On);
        Assert.Equal("On: Office is 15.9 °C, below its minimum 16.0 °C", cold.Reason);
        Assert.True(warming.On);
        Assert.False(warm.On);
    }

    [Fact]
    public void A_cold_zone_does_not_overheat_a_leading_zone_past_its_ceiling()
    {
        var decision = Decide(
        [
            Zone("Office", 15.5m, Following(18m)),
            Zone("Living Room", 22.5m, Leading(21m)),
        ]);

        Assert.False(decision.On);
        Assert.True(decision.Zones[0].GuardDemand);
        Assert.Equal("Off: Office is below its minimum, but Living Room is already 22.5 °C", decision.Reason);
    }

    [Fact]
    public void A_boost_heats_past_the_target_up_to_the_ceiling()
    {
        var boost = new ZoneTarget(21m, HeatingLevel.Comfort, TargetSource.Boost, true, Now.AddMinutes(30));

        var heating = Decide([Zone("Office", 22m, boost)]);
        var done = Decide([Zone("Office", 22.5m, boost)], boilerOn: true);

        Assert.True(heating.On);
        Assert.Equal("On: Office is boosted until 12:30", heating.Reason);
        Assert.False(done.On);
    }

    [Fact]
    public void With_heating_off_only_the_frost_floor_counts_not_the_minimum()
    {
        var off = new ZoneTarget(5m, null, TargetSource.Off, true, null);

        var mild = Decide([Zone("Office", 12m, off)]);
        var freezing = Decide([Zone("Office", 4.5m, off)]);

        Assert.False(mild.On);
        Assert.False(mild.Zones[0].GuardDemand);
        Assert.True(freezing.On);
        Assert.Equal("On: Office is 4.5 °C, below the frost floor 5.0 °C", freezing.Reason);
    }

    [Fact]
    public void A_zone_without_a_reading_asks_for_nothing()
    {
        var decision = Decide([Zone("Office", null, Leading(21m)) with { LeadDemand = true, GuardDemand = true }], boilerOn: true);

        Assert.False(decision.On);
        Assert.Equal(new ZoneDemand(1, false, false), decision.Zones[0]);
    }

    [Fact]
    public void The_boiler_stays_on_for_the_minimum_on_time()
    {
        var zones = new[] { Zone("Living Room", 21.5m, Leading(21m)) };

        var early = Decide(zones, boilerOn: true, switchedAt: Now.AddMinutes(-4));
        var later = Decide(zones, boilerOn: true, switchedAt: Now.AddMinutes(-5));

        Assert.True(early.On);
        Assert.Equal("On for the minimum on time, then off: No zone needs heat", early.Reason);
        Assert.False(later.On);
    }

    [Fact]
    public void The_boiler_stays_off_for_the_minimum_off_time()
    {
        var zones = new[] { Zone("Living Room", 20m, Leading(21m)) };

        var early = Decide(zones, boilerOn: false, switchedAt: Now.AddMinutes(-4));
        var later = Decide(zones, boilerOn: false, switchedAt: Now.AddMinutes(-5));

        Assert.False(early.On);
        Assert.StartsWith("Off for the minimum off time, then on:", early.Reason);
        Assert.True(later.On);
    }

    [Fact]
    public void The_boiler_takes_a_break_after_the_maximum_run_even_when_a_zone_is_cold()
    {
        var decision = Decide([Zone("Living Room", 18m, Leading(21m))], boilerOn: true, switchedAt: Now.AddMinutes(-240));

        Assert.False(decision.On);
        Assert.Equal("Off: ran the maximum 240 min without a break", decision.Reason);
        Assert.True(decision.Zones[0].LeadDemand);
    }

    private static ZoneTarget Leading(decimal temperature) => new(temperature, HeatingLevel.Comfort, TargetSource.Program, true, null);

    private static ZoneTarget Following(decimal temperature) => new(temperature, HeatingLevel.Eco, TargetSource.Program, false, null);

    private static ZoneInput Zone(string name, decimal? temperature, ZoneTarget target) =>
        new(1, name, 16m, target, temperature, false, false);

    private BoilerDecision Decide(IReadOnlyList<ZoneInput> zones, bool boilerOn = false, DateTimeOffset? switchedAt = null) =>
        BoilerDecision.Decide(_settings, zones, boilerOn, switchedAt ?? Now.AddHours(-1), Now);
}
