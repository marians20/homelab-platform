namespace SensorCatalog;

/// <summary>What one discovery run changed in the catalog.</summary>
/// <param name="Added">Sensors found for the first time, added enabled.</param>
/// <param name="Updated">Known sensors whose name, area or unit changed, or that came back after being missing.</param>
/// <param name="Missing">Sensors no longer found in Home Assistant, newly flagged as missing.</param>
/// <param name="Total">Sensors in the catalog after the run, missing ones included.</param>
public sealed record DiscoveryResult(int Added, int Updated, int Missing, int Total);
