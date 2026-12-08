using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Persistence;
using Persistence.Entities;

namespace Heating;

internal sealed class HeatingHolidays(
    IDbContextFactory<HomelabDbContext> dbFactory,
    TimeProvider time,
    ILogger<HeatingHolidays> logger) : IHeatingHolidays
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<HolidayInfo>> ListAsync(CancellationToken cancellationToken = default)
    {
        var now = time.GetUtcNow();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var holidays = await db.HeatingHolidays.AsNoTracking()
            .Where(h => h.End > now)
            .OrderBy(h => h.Start).ThenBy(h => h.Id)
            .ToListAsync(cancellationToken);
        return holidays.Select(ToInfo).ToList();
    }

    /// <inheritdoc />
    public async Task<HolidayInfo> CreateAsync(HolidayDefinition holiday, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = new HeatingHoliday { Name = holiday.Name };
        await ApplyAsync(db, row, holiday, cancellationToken);
        db.HeatingHolidays.Add(row);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Heating holiday {HolidayId} added: {@Holiday}", row.Id, holiday);
        return ToInfo(row);
    }

    /// <inheritdoc />
    public async Task<HolidayInfo> UpdateAsync(int id, HolidayDefinition holiday, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await db.HeatingHolidays.SingleOrDefaultAsync(h => h.Id == id, cancellationToken)
            ?? throw new HeatingNotFoundException("holiday", id);
        await ApplyAsync(db, row, holiday, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Heating holiday {HolidayId} changed: {@Holiday}", row.Id, holiday);
        return ToInfo(row);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (await db.HeatingHolidays.Where(h => h.Id == id).ExecuteDeleteAsync(cancellationToken) == 0)
        {
            throw new HeatingNotFoundException("holiday", id);
        }

        logger.LogInformation("Heating holiday {HolidayId} deleted", id);
    }

    private static HolidayInfo ToInfo(HeatingHoliday h) => new(h.Id, h.Name, h.Start, h.End, h.Level, h.Priority, h.ZoneId);

    private static async Task ApplyAsync(HomelabDbContext db, HeatingHoliday row, HolidayDefinition holiday, CancellationToken cancellationToken)
    {
        if (holiday.End <= holiday.Start)
        {
            throw new HeatingValidationException("A holiday must end after it starts.");
        }

        if (holiday.ZoneId is { } zoneId && !await db.HeatingZones.AnyAsync(z => z.Id == zoneId, cancellationToken))
        {
            throw new HeatingValidationException($"There is no heating zone {zoneId}.");
        }

        // Postgres keeps instants in UTC, and Npgsql refuses to write any other offset.
        row.Name = holiday.Name.Trim();
        row.Start = holiday.Start.ToUniversalTime();
        row.End = holiday.End.ToUniversalTime();
        row.Level = holiday.Level;
        row.Priority = holiday.Priority;
        row.ZoneId = holiday.ZoneId;
    }
}
