namespace Heating.Tests;

public sealed class ValveDecisionTests
{
    private static readonly IReadOnlySet<string> NoneOpen = new HashSet<string>();

    [Fact]
    public void The_valves_of_a_zone_asking_for_heat_open_and_the_others_close()
    {
        var decision = ValveDecision.Decide(
            [new(1, ["living-a", "living-b"]), new(2, ["bedroom"])],
            [new(1, true, false), new(2, false, false)],
            boilerOn: true,
            NoneOpen);

        Assert.Equal(["living-a", "living-b"], decision.Open.Order());
        Assert.False(decision.KeptForFlow);
    }

    [Fact]
    public void A_zone_below_its_minimum_opens_its_valves_too()
    {
        var decision = ValveDecision.Decide([new(1, ["office"])], [new(1, false, true)], boilerOn: true, NoneOpen);

        Assert.Equal(["office"], decision.Open);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void A_shared_valve_opens_when_any_of_its_zones_asks(bool firstAsks, bool secondAsks)
    {
        var decision = ValveDecision.Decide(
            [new(1, ["upstairs", "bedroom"]), new(2, ["upstairs", "bathroom"])],
            [new(1, firstAsks, false), new(2, secondAsks, false)],
            boilerOn: true,
            NoneOpen);

        Assert.Contains("upstairs", decision.Open);
        Assert.Equal(firstAsks, decision.Open.Contains("bedroom"));
        Assert.Equal(secondAsks, decision.Open.Contains("bathroom"));
    }

    [Fact]
    public void With_the_boiler_off_and_no_zone_asking_every_valve_closes()
    {
        var decision = ValveDecision.Decide(
            [new(1, ["living"]), new(2, ["bedroom"])],
            [new(1, false, false), new(2, false, false)],
            boilerOn: false,
            new HashSet<string> { "living" });

        Assert.Empty(decision.Open);
        Assert.False(decision.KeptForFlow);
    }

    [Fact]
    public void A_zone_asking_while_the_boiler_waits_out_its_off_time_already_has_its_valves_open()
    {
        var decision = ValveDecision.Decide([new(1, ["living"])], [new(1, true, false)], boilerOn: false, NoneOpen);

        Assert.Equal(["living"], decision.Open);
    }

    [Fact]
    public void While_the_boiler_runs_with_no_zone_asking_the_open_valves_stay_open()
    {
        var decision = ValveDecision.Decide(
            [new(1, ["living"]), new(2, ["bedroom"])],
            [new(1, false, false), new(2, false, false)],
            boilerOn: true,
            new HashSet<string> { "bedroom" });

        Assert.Equal(["bedroom"], decision.Open);
        Assert.True(decision.KeptForFlow);
    }

    [Fact]
    public void While_the_boiler_runs_with_no_zone_asking_and_every_valve_closed_they_all_open()
    {
        var decision = ValveDecision.Decide(
            [new(1, ["living"]), new(2, ["bedroom"])],
            [new(1, false, false), new(2, false, false)],
            boilerOn: true,
            NoneOpen);

        Assert.Equal(["bedroom", "living"], decision.Open.Order());
        Assert.True(decision.KeptForFlow);
    }

    [Fact]
    public void A_zone_without_valves_is_an_open_circuit_so_valves_are_not_kept_open_for_the_boiler()
    {
        var decision = ValveDecision.Decide(
            [new(1, ["living"]), new(2, [])],
            [new(1, false, false), new(2, true, false)],
            boilerOn: true,
            new HashSet<string> { "living" });

        Assert.Empty(decision.Open);
        Assert.False(decision.KeptForFlow);
    }
}
