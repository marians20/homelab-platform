namespace ErrorReporting.Tests;

public sealed class ErrorDefinitionTests
{
    [Fact]
    public void Fills_the_placeholders_in_order()
    {
        var error = new ErrorDefinition("HEAT-0001", "Zone {ZoneId} '{Zone}' is not here.");

        Assert.Equal("Zone 7 'Office' is not here.", error.Format(7, "Office"));
        Assert.Equal(["ZoneId", "Zone"], error.Placeholders);
    }

    [Fact]
    public void Formats_values_with_the_invariant_culture_and_their_format()
    {
        var error = new ErrorDefinition("HEAT-0002", "{Temperature} °C at {Time:HH\\:mm}");

        Assert.Equal("21.5 °C at 06:30", error.Format(21.5m, new TimeOnly(6, 30)));
    }

    [Fact]
    public void Writes_nothing_for_a_null_value()
    {
        Assert.Equal("Version  of HA", new ErrorDefinition("HA-0001", "Version {Version} of HA").Format([null]));
    }

    [Fact]
    public void Refuses_the_wrong_number_of_values()
    {
        var error = new ErrorDefinition("HEAT-0001", "There is no heating zone {ZoneId}.");

        Assert.Throws<ArgumentException>(() => error.Format());
        Assert.Throws<ArgumentException>(() => error.Format(1, 2));
    }

    [Theory]
    [InlineData("HEAT-1")]
    [InlineData("heat-0001")]
    [InlineData("0001")]
    [InlineData("HEAT0001")]
    public void Refuses_a_code_that_is_not_a_prefix_and_four_digits(string code)
    {
        Assert.Throws<ArgumentException>(() => new ErrorDefinition(code, "Anything."));
    }
}
