using Persistence.Entities;

namespace Heating;

/// <summary>A manual hold or boost that is still running.</summary>
/// <param name="Kind">Hold or Boost.</param>
/// <param name="Temperature">The temperature a hold keeps, in °C; <c>null</c> for a boost.</param>
/// <param name="Until">When it ends.</param>
public sealed record OverrideInfo(HeatingOverrideKind Kind, decimal? Temperature, DateTimeOffset Until);
