using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
namespace NEXUS_Masterpiece_Orange.Areas.Common.Services;

public static class PlatformAvailability
{
    private static async Task<string?> ReadAsync(NexusDbContext db, string key, CancellationToken ct)
    {
        var row = await db.Settings.FromSqlInterpolated($"SELECT name,value,updated_at FROM dbo.settings WITH (HOLDLOCK) WHERE name={key}").AsNoTracking().SingleOrDefaultAsync(ct);
        return row?.Value;
    }
    public static async Task<bool> RegistrationsAllowedAsync(NexusDbContext db, CancellationToken ct)
    {
        var raw = await ReadAsync(db, "allow_signups", ct);
        return raw is null or "true"; // An invalid stored access flag fails closed.
    }
    public static async Task<bool> ReservationsPausedAsync(NexusDbContext db, CancellationToken ct)
    {
        var raw = await ReadAsync(db, "maintenance", ct);
        return raw is not (null or "false");
    }
}
