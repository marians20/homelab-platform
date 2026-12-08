namespace Heating;

/// <summary>A change to the heating was refused because it does not make sense, e.g. a duplicate zone name.</summary>
public sealed class HeatingValidationException(string message) : Exception(message);
