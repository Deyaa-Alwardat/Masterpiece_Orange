using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Data;

// Complete the original sample floor once, without resetting accounts or reservations.
public sealed class DevelopmentFloorSeeder(NexusDbContext db)
{
    private const string Marker = "development_original_floor_v1";
    public async Task CompleteAsync(CancellationToken ct = default)
    {
        var connection = new SqlConnectionStringBuilder(db.Database.GetConnectionString());
        if (connection.InitialCatalog != DevelopmentDatabase.DatabaseName ||
            !await db.Settings.AnyAsync(s => s.Name == "nexus_development_dataset" && s.Value == "nexus-development-data-v1", ct))
            throw new InvalidOperationException("The sample floor can only be completed in the owned development database.");
        if (await db.Settings.AnyAsync(s => s.Name == Marker, ct)) return;
        var space = await (from s in db.Spaces join u in db.Users on s.OwnerId equals u.Id
                           where u.Email == "owner.omar@example.test" && s.Name == "Amman Innovation Hub - Instant Booking"
                           select s).SingleOrDefaultAsync(ct);
        if (space is null) throw new InvalidOperationException("The original seeded space was changed. No floor inventory was added.");
        var existing = await db.Units.Where(u => u.SpaceId == space.Id).ToListAsync(ct);
        for (var n = 1; n <= 12; n++)
        {
            var code = $"AM-D{n:00}";
            if (existing.Any(u => u.Code == code)) continue;
            db.Units.Add(new Unit { SpaceId = space.Id, Code = code, Name = $"Desk {n}", UnitType = "desk", Zone = n <= 6 ? "quiet" : "social", Capacity = 1, DailyPrice = 12, HourlyPrice = 3 });
        }
        foreach (var (code, name, type, capacity, daily, hourly) in new[] {
            ("AM-P01", "Private room 1", "private", 2, 30m, 8m),
            ("AM-P02", "Private room 2", "private", 4, 48m, 12m),
            ("AM-R02", "Team room 2", "team", 12, 90m, 24m) })
        {
            if (existing.Any(u => u.Code == code)) continue;
            db.Units.Add(new Unit { SpaceId = space.Id, Code = code, Name = name, UnitType = type, Zone = "quiet", Capacity = capacity, DailyPrice = daily, HourlyPrice = hourly });
        }
        // Only correct the unchanged default fixture; preserve any subsequently customised room.
        var meeting = existing.SingleOrDefault(u => u.Code == "AM-R01" && u.Name == "Team Meeting Room" && u.UnitType == "team" && u.Capacity == 6);
        if (meeting is not null) meeting.Capacity = 8;
        db.Settings.Add(new() { Name = Marker, Value = "complete", UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync(ct);
    }
}
