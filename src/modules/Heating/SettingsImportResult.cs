namespace Heating;

/// <summary>What an import changed.</summary>
/// <param name="Zones">The zones now configured.</param>
/// <param name="Holidays">The holidays now configured.</param>
/// <param name="Sensors">The sensors whose enabled flag was taken from the file.</param>
/// <param name="Actuators">The actuators whose kind was taken from the file.</param>
/// <param name="Warnings">What the file mentions that this database does not have, and so was left out.</param>
public sealed record SettingsImportResult(int Zones, int Holidays, int Sensors, int Actuators, IReadOnlyList<string> Warnings);
