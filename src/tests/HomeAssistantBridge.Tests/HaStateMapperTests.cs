using System.Globalization;
using System.Text.Json;
using HomeAssistantBridge.Abstractions;
using HomeAssistantBridge.Dtos;

namespace HomeAssistantBridge.Tests;

public sealed class HaStateMapperTests
{
    private static readonly DateTimeOffset Changed = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Updated = Changed.AddMinutes(5);

    [Fact]
    public void Maps_numeric_state_with_unit_and_timestamps()
    {
        var reading = HaStateMapper.ToReading("room.temp", State("21.4", "°C"));

        Assert.Equal(new SensorReading("room.temp", "21.4", 21.4, "°C", SensorStatus.Ok, Changed, Updated), reading);
    }

    [Fact]
    public void Keeps_raw_value_for_non_numeric_state()
    {
        var reading = HaStateMapper.ToReading("door", State("on"));

        Assert.Equal(SensorStatus.Ok, reading.Status);
        Assert.Equal("on", reading.RawValue);
        Assert.Null(reading.NumericValue);
        Assert.Null(reading.Unit);
    }

    [Theory]
    [InlineData("unavailable", SensorStatus.Unavailable)]
    [InlineData("Unavailable", SensorStatus.Unavailable)]
    [InlineData("unknown", SensorStatus.Unknown)]
    [InlineData("", SensorStatus.Unknown)]
    public void Maps_missing_values_to_status_without_raw_value(string state, SensorStatus expected)
    {
        var reading = HaStateMapper.ToReading("room.temp", State(state, "°C"));

        Assert.Equal(expected, reading.Status);
        Assert.Null(reading.RawValue);
        Assert.Null(reading.NumericValue);
        Assert.Equal("°C", reading.Unit);
    }

    [Theory]
    [InlineData("0", 0d)]
    [InlineData("-3.5", -3.5)]
    [InlineData("1e3", 1000d)]
    [InlineData("1234.5678", 1234.5678)]
    public void Parses_numbers_invariantly(string raw, double expected) =>
        Assert.Equal(expected, HaStateMapper.ParseNumber(raw));

    [Theory]
    [InlineData("on")]
    [InlineData("21,4")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("2026-11-30T09:00:00+00:00")]
    public void Rejects_non_numeric_and_non_finite(string raw) =>
        Assert.Null(HaStateMapper.ParseNumber(raw));

    [Fact]
    public void Parsing_ignores_current_culture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ro-RO"); // ',' decimal separator
            Assert.Equal(21.4, HaStateMapper.ParseNumber("21.4"));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Ignores_non_string_unit_attribute()
    {
        var state = State("5") with
        {
            Attributes = new() { ["unit_of_measurement"] = JsonSerializer.SerializeToElement(42) },
        };

        Assert.Null(HaStateMapper.ToReading("x", state).Unit);
    }

    private static HaState State(string state, string? unit = null)
    {
        var attributes = new Dictionary<string, JsonElement>();
        if (unit is not null)
        {
            attributes["unit_of_measurement"] = JsonSerializer.SerializeToElement(unit);
        }

        return new HaState("sensor.x", state, attributes, Changed, Updated);
    }
}
