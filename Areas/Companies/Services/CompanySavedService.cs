using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.Services;

public sealed class CompanySavedService(NexusDbContext db, CompanyBookingService accounts, SavedItemsService saved)
{
    public async Task<CompanySavedPage?> LoadAsync(int actor, string stamp, string kind, string? q, int page, CancellationToken ct)
    {
        var account = await accounts.AccessAsync(actor, stamp, ct);
        if (account is null) return null;
        var model = new CompanySavedPage { Account = account };
        if (!account.CanBook) return model;
        var items = await saved.LoadAsync(actor, "company", kind, q, page, ct, stamp);
        if (items is null) return null;
        model.Saved = items;
        return model;
    }

    public async Task<CompanySavedPage?> BrowseAsync(int actor, string stamp, string kind, string? q, int page, CancellationToken ct)
    {
        var account = await accounts.AccessAsync(actor, stamp, ct);
        if (account?.CanBook != true) return null;
        var model = new CompanySavedPage
        {
            Account = account,
            PickerKind = kind == "experts" ? "experts" : "spaces",
            PickerSearch = (q ?? "").Trim(),
            PickerPage = Math.Max(1, page)
        };
        if (model.PickerSearch.Length > 80) model.PickerSearch = model.PickerSearch[..80];
        var rows = Catalog(actor, stamp, account.CompanyId!.Value, model.PickerKind);
        if (model.PickerSearch.Length > 0) rows = rows.Where(item => item.Name.Contains(model.PickerSearch) || item.Context.Contains(model.PickerSearch));
        model.PickerTotal = await rows.CountAsync(ct); model.PickerPage = Math.Min(model.PickerPage, model.PickerPages);
        model.Candidates = await rows.OrderBy(item => item.IsSaved).ThenBy(item => item.Name).ThenBy(item => item.Id)
            .Skip((model.PickerPage - 1) * 8).Take(8).ToListAsync(ct);
        return model;
    }

    public async Task<CompanySavedPage?> DetailsAsync(int actor, string stamp, string kind, int id, CancellationToken ct)
    {
        if (id < 1 || !SavedItemsService.ValidKind("company", kind)) return null;
        var account = await accounts.AccessAsync(actor, stamp, ct); if (account?.CanBook != true) return null;
        var selected = await Catalog(actor, stamp, account.CompanyId!.Value, kind).SingleOrDefaultAsync(item => item.Id == id, ct);
        return selected is null ? null : new CompanySavedPage { Account = account, PickerKind = kind, Selected = selected };
    }

    private IQueryable<CompanySavedCandidate> Catalog(int actor, string stamp, int companyId, string kind)
    {
        // Only public, active listings. Favorites belong to the actor, not the company team.
        var allowed = db.Users.Where(user => user.Id == actor && user.Role == "company" && user.Status == "active" &&
            user.SecurityStamp == stamp && user.CompanyId == companyId &&
            db.Companies.Any(company => company.Id == user.CompanyId && company.Status == "approved"));
        var spaces = from space in db.Spaces.AsNoTracking()
                     join owner in db.Users on space.OwnerId equals owner.Id
                     where allowed.Any() && space.Status == "active" && owner.Status == "active" && (owner.Role == "owner" || owner.Role == "admin")
                     select new CompanySavedCandidate
                     {
                         Id = space.Id,
                         Name = space.Name,
                         Context = space.Area + " · " + space.City,
                         Description = space.Description,
                         Price = space.DailyPrice,
                         Rating = space.RatingAvg,
                         IsSaved = db.FavoriteSpaces.Any(f => f.UserId == actor && f.SpaceId == space.Id)
                     };
        var experts = from expert in db.Experts.AsNoTracking()
                      join user in db.Users on expert.UserId equals user.Id
                      where allowed.Any() && expert.Status == "approved" && user.Status == "active" && user.Role == "expert"
                      select new CompanySavedCandidate
                      {
                          Id = expert.Id,
                          Name = user.Name,
                          Context = expert.Title,
                          Description = expert.Bio,
                          Price = expert.HourlyRate,
                          Rating = expert.RatingAvg,
                          IsSaved = db.FavoriteExperts.Any(f => f.UserId == actor && f.ExpertId == expert.Id)
                      };
        return kind == "experts" ? experts : spaces;
    }
}
