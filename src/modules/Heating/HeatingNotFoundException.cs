namespace Heating;

/// <summary>A zone or holiday with the given id does not exist.</summary>
public sealed class HeatingNotFoundException(string what, int id)
    : Exception($"There is no {what} {id}.");
