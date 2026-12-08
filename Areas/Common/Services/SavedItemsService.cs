using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Common.Services;

// One SQL implementation for personal shortlists. Controllers supply the role, never the form.
public sealed class SavedItemsService(NexusDbContext db)
{
    public async Task<MemberSavedPage?> LoadAsync(int userId, string role, string kind, string? q, int page, CancellationToken ct, string? stamp = null)
    {
        var allowed = Accounts(userId, role, stamp);
        if (!await allowed.AnyAsync(ct)) return null;
        var withExperts = role is "user" or "company";
        var size = role == "company" ? 8 : 12;
        var model = new MemberSavedPage { WithExperts = withExperts, Kind = withExperts && kind == "experts" ? "experts" : "spaces", Q = (q ?? "").Trim(), Page = role == "company" ? Math.Max(1, page) : Math.Clamp(page, 1, 1000) };
        if (model.Q.Length > 80) model.Q = model.Q[..80];

        model.SpaceCount = await db.FavoriteSpaces.CountAsync(f => f.UserId == userId && allowed.Any(), ct);
        model.ExpertCount = withExperts ? await db.FavoriteExperts.CountAsync(f => f.UserId == userId && allowed.Any(), ct) : 0;
        // Unavailable entries remain removable, without publishing inactive listing details.
        var spaces = from f in db.FavoriteSpaces.AsNoTracking()
                     join s in db.Spaces on f.SpaceId equals s.Id
                     join u in db.Users on s.OwnerId equals u.Id
                     where f.UserId == userId && allowed.Any()
                     select new MemberSavedItem
                     {
                         Id = s.Id,
                         Available = s.Status == "active" && u.Status == "active" && (u.Role == "owner" || u.Role == "admin"),
                         Name = s.Status == "active" && u.Status == "active" && (u.Role == "owner" || u.Role == "admin") ? s.Name : "Unavailable workspace",
                         Context = s.Status == "active" && u.Status == "active" && (u.Role == "owner" || u.Role == "admin") ? s.Area + ", " + s.City : "This listing is currently unavailable.",
                         Price = s.Status == "active" && u.Status == "active" && (u.Role == "owner" || u.Role == "admin") ? s.DailyPrice : 0,
                         Rating = s.Status == "active" && u.Status == "active" && (u.Role == "owner" || u.Role == "admin") ? s.RatingAvg : null,
                         SavedAt = f.SavedAt
                     };
        var experts = from f in db.FavoriteExperts.AsNoTracking()
                      join e in db.Experts on f.ExpertId equals e.Id
                      join u in db.Users on e.UserId equals u.Id
                      where f.UserId == userId && allowed.Any()
                      select new MemberSavedItem
                      {
                          Id = e.Id,
                          Available = e.Status == "approved" && u.Status == "active" && u.Role == "expert",
                          Name = e.Status == "approved" && u.Status == "active" && u.Role == "expert" ? u.Name : "Unavailable expert",
                          Context = e.Status == "approved" && u.Status == "active" && u.Role == "expert" ? e.Title : "This listing is currently unavailable.",
                          Price = e.Status == "approved" && u.Status == "active" && u.Role == "expert" ? e.HourlyRate : 0,
                          Rating = e.Status == "approved" && u.Status == "active" && u.Role == "expert" ? e.RatingAvg : null,
                          SavedAt = f.SavedAt
                      };
        var query = model.Kind == "experts" ? experts : spaces;
        if (model.Q.Length > 0) query = query.Where(i => i.Name.Contains(model.Q) || i.Context.Contains(model.Q));
        model.TotalCount = await query.CountAsync(ct);
        model.Page = Math.Clamp(model.Page, 1, Math.Max(1, (int)Math.Ceiling(model.TotalCount / (double)size)));
        model.Items = await query.OrderByDescending(i => i.SavedAt).ThenByDescending(i => i.Id)
            .Skip((model.Page - 1) * size).Take(size).ToListAsync(ct);
        model.HasNext = (long)model.Page * size < model.TotalCount;
        return model;
    }

    public async Task<bool> SaveAsync(int userId, string role, string kind, int id, CancellationToken ct, string? stamp = null)
    {
        if (role == "company") return await ChangeCompanyAsync(userId, stamp, kind, id, remove: false, ct);
        if (!ValidKind(role, kind) || id < 1 || !await ActiveAccountAsync(userId, role, ct)) return false;
        if (kind == "spaces")
        {
            if (!await db.Spaces.AnyAsync(s => s.Id == id && s.Status == "active" && db.Users.Any(u => u.Id == s.OwnerId && u.Status == "active" && (u.Role == "owner" || u.Role == "admin")), ct)) return false;
            if (!await db.FavoriteSpaces.AnyAsync(f => f.UserId == userId && f.SpaceId == id, ct))
                db.FavoriteSpaces.Add(new FavoriteSpace { UserId = userId, SpaceId = id, SavedAt = DateTime.UtcNow });
        }
        else
        {
            if (!await db.Experts.AnyAsync(e => e.Id == id && e.Status == "approved" && db.Users.Any(u => u.Id == e.UserId && u.Status == "active" && u.Role == "expert"), ct)) return false;
            if (!await db.FavoriteExperts.AnyAsync(f => f.UserId == userId && f.ExpertId == id, ct))
                db.FavoriteExperts.Add(new FavoriteExpert { UserId = userId, ExpertId = id, SavedAt = DateTime.UtcNow });
        }
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // A concurrent request is successful only if this account's exact favorite now exists.
            return kind == "spaces"
                ? await db.FavoriteSpaces.AsNoTracking().AnyAsync(f => f.UserId == userId && f.SpaceId == id, ct)
                : await db.FavoriteExperts.AsNoTracking().AnyAsync(f => f.UserId == userId && f.ExpertId == id, ct);
        }
        return true;
    }

    public async Task<bool> RemoveAsync(int userId, string role, string kind, int id, CancellationToken ct, string? stamp = null)
    {
        if (role == "company") return await ChangeCompanyAsync(userId, stamp, kind, id, remove: true, ct);
        if (!ValidKind(role, kind) || id < 1 || !await ActiveAccountAsync(userId, role, ct)) return false;
        // Never accept a posted account ID. Removing an already absent favorite is harmless.
        if (kind == "spaces") await db.FavoriteSpaces.Where(f => f.UserId == userId && f.SpaceId == id).ExecuteDeleteAsync(ct);
        else await db.FavoriteExperts.Where(f => f.UserId == userId && f.ExpertId == id).ExecuteDeleteAsync(ct);
        return true;
    }

    public static bool ValidKind(string role, string kind) => role is "user" or "expert" or "company" &&
        (kind == "spaces" || role is "user" or "company" && kind == "experts");

    private IQueryable<User> Accounts(int userId, string role, string? stamp = null) =>
        db.Users.Where(user => user.Id == userId && user.Role == role && user.Status == "active" &&
            (role == "user" || role == "expert" || role == "company" && stamp != null && user.SecurityStamp == stamp &&
                db.Companies.Any(company => company.Id == user.CompanyId && company.Status == "approved")));

    private Task<bool> ActiveAccountAsync(int userId, string role, CancellationToken ct) =>
        Accounts(userId, role).AnyAsync(ct);

    private async Task<bool> ChangeCompanyAsync(int userId, string? stamp, string kind, int id, bool remove, CancellationToken ct)
    {
        if (!ValidKind("company", kind) || id < 1 || string.IsNullOrEmpty(stamp)) return false;
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        // Serialize changes for this account and recheck approval before changing its private shortlist.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK,HOLDLOCK) WHERE id={userId}", ct);
        var companyId = await db.Users.AsNoTracking().Where(user => user.Id == userId && user.Role == "company" &&
            user.Status == "active" && user.SecurityStamp == stamp).Select(user => user.CompanyId).SingleOrDefaultAsync(ct);
        if (companyId is null) return false;
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.companies WITH (UPDLOCK,HOLDLOCK) WHERE id={companyId.Value}", ct);
        if (!await Accounts(userId, "company", stamp).AnyAsync(ct)) return false;
        if (remove)
        {
            if (kind == "spaces") await db.FavoriteSpaces.Where(favorite => favorite.UserId == userId && favorite.SpaceId == id).ExecuteDeleteAsync(ct);
            else await db.FavoriteExperts.Where(favorite => favorite.UserId == userId && favorite.ExpertId == id).ExecuteDeleteAsync(ct);
        }
        else if (kind == "spaces")
        {
            if (!await db.Spaces.AnyAsync(space => space.Id == id && space.Status == "active" && db.Users.Any(user => user.Id == space.OwnerId &&
                user.Status == "active" && (user.Role == "owner" || user.Role == "admin")), ct)) return false;
            if (!await db.FavoriteSpaces.AnyAsync(favorite => favorite.UserId == userId && favorite.SpaceId == id, ct))
                db.FavoriteSpaces.Add(new FavoriteSpace { UserId = userId, SpaceId = id, SavedAt = DateTime.UtcNow });
        }
        else
        {
            if (!await db.Experts.AnyAsync(expert => expert.Id == id && expert.Status == "approved" && db.Users.Any(user => user.Id == expert.UserId &&
                user.Status == "active" && user.Role == "expert"), ct)) return false;
            if (!await db.FavoriteExperts.AnyAsync(favorite => favorite.UserId == userId && favorite.ExpertId == id, ct))
                db.FavoriteExperts.Add(new FavoriteExpert { UserId = userId, ExpertId = id, SavedAt = DateTime.UtcNow });
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }
}
