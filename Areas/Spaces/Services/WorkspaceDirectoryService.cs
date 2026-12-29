using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Spaces.Services;

public sealed class WorkspaceDirectoryService(NexusDbContext db)
{
    public IQueryable<Space> Active => db.Spaces.AsNoTracking().Where(s => s.Status == "active" &&
        db.Users.Any(owner => owner.Id == s.OwnerId && owner.Status == "active" && (owner.Role == "owner" || owner.Role == "admin")));

    public async Task<WorkspaceDirectoryPage> ListAsync(WorkspaceFilters filter, CancellationToken ct)
    {
        var rates = await WorkspaceBookingRules.RatesAsync(db, ct); filter.Normalize(rates.AdvanceDays);
        var date = filter.Date!.Value;
        var now = DateTime.UtcNow;
        var publishedHours=await Active.Select(s=>new{s.Id,s.OpeningHours}).ToListAsync(ct);
        var dailyAvailableIds=publishedHours.Where(s=>WorkspaceHours.TryRead(s.OpeningHours,out var h)&&h.SupportsDaily&&BookingTime.StartUtc(date,h.Opens)>now).Select(s=>s.Id).ToArray();
        var units = db.Units.AsNoTracking().Where(u => (filter.Type == "" || u.UnitType == filter.Type) && (filter.Zone == "" || u.Zone == filter.Zone));
        var available = units.Where(u => !u.IsBlocked && dailyAvailableIds.Contains(u.SpaceId) && !db.BookingUnits.Any(link => link.UnitId == u.Id && db.Bookings.Any(b => b.Id == link.BookingId && b.BookingDate == date && b.Status != "cancelled" && !(b.Status=="pending"&&b.ReviewBy!=null&&b.ReviewBy<=now) && !(b.Status == "approved" && b.PayBy != null && b.PayBy <= now))));
        var spaces = Active;
        var serviceOptions = await db.Services.AsNoTracking().Where(service => service.Kind == "addon" && service.Code != WorkspaceBookingRules.ComplimentaryWaterCode &&
            db.SpaceServices.Any(link => link.ServiceId == service.Id && Active.Any(space => space.Id == link.SpaceId)))
            .OrderBy(service => service.Name).Select(service => new WorkspaceServiceOption(service.Id, service.Name)).ToListAsync(ct);
        foreach (var selectedService in filter.ServiceIds)
            spaces = spaces.Where(space => db.SpaceServices.Any(link => link.SpaceId == space.Id && link.ServiceId == selectedService &&
                db.Services.Any(service => service.Id == link.ServiceId && service.Kind == "addon")));
        if (filter.InstantOnly) spaces = spaces.Where(s => s.InstantApproval);
        if (filter.MinRating.HasValue) spaces = spaces.Where(s => s.RatingAvg >= filter.MinRating.Value);
        if (filter.Q.Length > 0) spaces = spaces.Where(s => s.Name.Contains(filter.Q) || s.Area.Contains(filter.Q) || s.City.Contains(filter.Q));
        if (filter.Type != "" || filter.Zone != "") spaces = spaces.Where(s => units.Any(u => u.SpaceId == s.Id));
        if (filter.AvailableOnly) spaces = spaces.Where(s => available.Any(u => u.SpaceId == s.Id));
        // Join before MIN so SQL Server aggregates two local columns, not an outer reference.
        var prices = from unit in units
                     join workspace in Active on unit.SpaceId equals workspace.Id
                     where !unit.IsBlocked
                     select new { unit.SpaceId, Price = unit.DailyPrice ?? workspace.DailyPrice };
        var priceCeiling = Math.Max(1m, decimal.Ceiling(await Active.Select(s =>
            prices.Where(p => p.SpaceId == s.Id).Select(p => (decimal?)p.Price).Min() ?? s.DailyPrice)
            .Select(p => (decimal?)p).MaxAsync(ct) ?? 100m));
        if (filter.MaxPrice.HasValue) spaces = spaces.Where(s => (prices.Where(p => p.SpaceId == s.Id).Select(p => (decimal?)p.Price).Min() ?? s.DailyPrice) <= filter.MaxPrice.Value);
        var cities = await spaces.GroupBy(s => s.City).Select(g => new { City = g.Key, Count = g.Count() }).ToListAsync(ct);
        var counts = JordanGovernorates.All.ToDictionary(g => g.Key, g => cities.Where(c => g.Cities.Contains(c.City, StringComparer.OrdinalIgnoreCase)).Sum(c => c.Count));
        // Lightweight public map metadata spans all result pages and governorates.
        var mapItems = await spaces.OrderBy(s => s.Name).ThenBy(s => s.Id).Select(s => new WorkspaceCard {
            Id=s.Id, Name=s.Name, Area=s.Area, City=s.City, Instant=s.InstantApproval,
            Price=prices.Where(p=>p.SpaceId==s.Id).Select(p=>(decimal?)p.Price).Min()??s.DailyPrice
        }).ToListAsync(ct);
        var governorate = JordanGovernorates.Find(filter.City);
        if (governorate is not null) spaces = spaces.Where(s => governorate.Cities.Contains(s.City));
        var rows = spaces.Select(s => new WorkspaceCard
        {
            Id = s.Id, Name = s.Name, Area = s.Area, City = s.City, Description = s.Description, Instant = s.InstantApproval, Rating = s.RatingAvg,
            Price = prices.Where(p => p.SpaceId == s.Id).Select(p => (decimal?)p.Price).Min() ?? s.DailyPrice,
            Units = units.Count(u => u.SpaceId == s.Id), Free = available.Count(u => u.SpaceId == s.Id)
        });
        var page = new WorkspaceDirectoryPage { Filters = filter, Services = serviceOptions, GovernorateCounts = counts, MapItems = mapItems, Window = rates.AdvanceDays, PriceCeiling = priceCeiling, Count = await rows.CountAsync(ct) };
        filter.Page = Math.Min(filter.Page, page.Pages);
        var sorted = filter.Sort switch
        {
            "price" => rows.OrderBy(x => x.Price).ThenBy(x => x.Id),
            "price_desc" => rows.OrderByDescending(x => x.Price).ThenBy(x => x.Id),
            "free" => rows.OrderByDescending(x => x.Free).ThenBy(x => x.Id),
            "name" => rows.OrderBy(x => x.Name).ThenBy(x => x.Id),
            _ => rows.OrderByDescending(x => x.Rating).ThenBy(x => x.Id)
        };
        page.Items = await sorted.Skip((filter.Page - 1) * WorkspaceDirectoryPage.PageSize).Take(WorkspaceDirectoryPage.PageSize).ToListAsync(ct);
        var ids = page.Items.Select(s => s.Id).ToArray();
        var desks = await db.Units.AsNoTracking().Where(u => ids.Contains(u.SpaceId) && u.UnitType == "desk")
            .OrderBy(u => u.Code).Select(u => new { u.SpaceId, Available = !u.IsBlocked && dailyAvailableIds.Contains(u.SpaceId) && !db.BookingUnits.Any(link => link.UnitId == u.Id && db.Bookings.Any(b => b.Id == link.BookingId && b.BookingDate == date && b.Status != "cancelled" && !(b.Status=="pending"&&b.ReviewBy!=null&&b.ReviewBy<=now) && !(b.Status == "approved" && b.PayBy != null && b.PayBy <= now))) }).ToListAsync(ct);
        var amenities = await (from link in db.SpaceAmenities.AsNoTracking() join a in db.Amenities on link.AmenityId equals a.Id where ids.Contains(link.SpaceId) orderby a.Label select new { link.SpaceId, a.Label }).ToListAsync(ct);
        var photos = await db.SpaceImages.AsNoTracking().Where(i => ids.Contains(i.SpaceId) && i.Kind == "photo").OrderByDescending(i => i.IsCover).ThenBy(i => i.Id).Select(i => new { i.SpaceId, i.Id }).ToListAsync(ct);
        foreach (var item in page.Items)
        {
            item.CoverImageId = photos.Where(i => i.SpaceId == item.Id).Select(i => (int?)i.Id).FirstOrDefault();
            item.DeskAvailability = desks.Where(d => d.SpaceId == item.Id).Select(d => d.Available).ToList();
            item.Amenities = amenities.Where(a => a.SpaceId == item.Id).Select(a => a.Label).Take(3).ToList();
        }
        return page;
    }

    // Original visual floor-plan contract, populated exclusively from SQL.
    public async Task<object> VisualAsync(WorkspaceDetailsPage page, int? userId, CancellationToken ct)
    {
        var ids = page.Units.Select(u => u.Id).ToArray();
        var units = await db.Units.AsNoTracking().Where(u => u.SpaceId == page.Space.Id && ids.Contains(u.Id)).OrderBy(u => u.Code).ToListAsync(ct);
        var labels = WorkspaceUnitLabels.Create(page.Units);
        var layout = await WorkspaceFloorPlans.ReadAsync(db, page.Space.Id, page.Units, false, ct);
        object Unit(Unit u) => new
        {
            id = labels[u.Id], sqlId = u.Id, name = u.Name ?? u.Code,
            type = u.UnitType == "desk" ? (string?)null : u.UnitType, zone = u.Zone ?? "social", capacity = u.Capacity,
            price = u.DailyPrice ?? page.Space.DailyPrice, hourlyPrice = u.HourlyPrice ?? page.Space.HourlyPrice,
            blocked = u.IsBlocked, busy = !page.Units.Any(x => x.Id == u.Id && x.Available)
        };
        return new
        {
            space = new
            {
                id = page.Space.Id.ToString(), name = page.Space.Name, area = page.Space.Area, city = page.Space.City,
                description = page.Space.Description, address = page.Space.Address, hours = WorkspaceHours.TryRead(page.Space.OpeningHours,out var publishedHours)?publishedHours.Canonical:null,
                price = page.Space.DailyPrice, hourlyPrice = page.Space.HourlyPrice, rating = page.Space.RatingAvg,
                instant = page.Space.InstantApproval, hue = page.Space.Id % 3 switch { 1 => 300, 2 => 262, _ => 180 }, am = page.Amenities,
                cover = page.Images.Where(i => i.IsCover).Select(i => "/Spaces/Spaces/Photo/" + i.Id).FirstOrDefault(),
                photos = page.Images.Where(i => i.Kind == "photo").Select(i => "/Spaces/Spaces/Photo/" + i.Id), layout,
                desks = units.Where(u => u.UnitType == "desk").Select(Unit), rooms = units.Where(u => u.UnitType != "desk").Select(Unit),
                servicePrices = page.Addons.ToDictionary(a => "svc" + a.Id, a => a.Price),
                feedback = page.Reviews.Select(r => new { rating = r.Rating, text = r.Comment, fromName = "Verified guest" })
            },
            services = page.Addons.Select(a => new { key = "svc" + a.Id, id = a.Id, name = a.Name }),
            settings = new { bookingWindow = page.Window, workspaceUserFee = page.FeeRate },
            date = page.Schedule.Date?.ToString("yyyy-MM-dd"), selection = page.Selection.UnitIds,
            error = page.ScheduleValid ? null : page.Error, notice = page.Error,
            saved = userId.HasValue && await db.FavoriteSpaces.AsNoTracking().AnyAsync(f => f.UserId == userId && f.SpaceId == page.Space.Id, ct)
        };
    }

    public async Task<WorkspaceDetailsPage?> DetailsAsync(int id, WorkspaceSchedule schedule, CancellationToken ct)
    {
        var space = await Active.SingleOrDefaultAsync(s => s.Id == id, ct); if (space is null) return null;
        var rates = await WorkspaceBookingRules.RatesAsync(db, ct); schedule.Defaults();
        var page = new WorkspaceDetailsPage { Space = space, Schedule = schedule, FeeRate = rates.UserFee, Window = rates.AdvanceDays, Title = space.Name };
        try { WorkspaceBookingRules.ValidateSchedule(schedule.Request(id), space, rates.AdvanceDays); page.ScheduleValid = true; }
        catch (BookingRuleException ex) { page.Error = ex.Message; }
        var date = schedule.Date!.Value; var now = DateTime.UtcNow;
        var holding = db.Bookings.AsNoTracking().Where(b => b.SpaceId == id && b.BookingDate == date && b.Status != "cancelled" && !(b.Status=="pending"&&b.ReviewBy!=null&&b.ReviewBy<=now) && !(b.Status == "approved" && b.PayBy != null && b.PayBy <= now));
        if (schedule.DurationType == "hourly") holding = holding.Where(b => b.DurationType == "daily" || b.StartTime < schedule.EndTime && b.EndTime > schedule.StartTime);
        page.Units = await db.Units.AsNoTracking().Where(u => u.SpaceId == id && (schedule.Type == "" || u.UnitType == schedule.Type) && (schedule.Zone == "" || u.Zone == schedule.Zone))
            .OrderBy(u => u.UnitType).ThenBy(u => u.Code).Take(200)
            .Select(u => new WorkspaceUnit(u.Id, u.Code, u.Name, u.UnitType, u.Zone, u.Capacity,
                schedule.DurationType == "hourly" ? u.HourlyPrice ?? space.HourlyPrice : u.DailyPrice ?? space.DailyPrice,
                page.ScheduleValid && !u.IsBlocked && !db.BookingUnits.Any(link => link.UnitId == u.Id && holding.Any(b => b.Id == link.BookingId)))).ToListAsync(ct);
        page.Images = await db.SpaceImages.AsNoTracking().Where(i=>i.SpaceId==id).OrderByDescending(i=>i.IsCover).ThenBy(i=>i.Id).Select(i=>new WorkspaceImage(i.Id,i.Kind,i.IsCover)).ToListAsync(ct);
        page.Addons = await (from link in db.SpaceServices.AsNoTracking() join s in db.Services on link.ServiceId equals s.Id where link.SpaceId == id && s.Kind == "addon" && s.Code != WorkspaceBookingRules.ComplimentaryWaterCode orderby s.Name select new WorkspaceAddon(s.Id, s.Name, link.Price)).ToListAsync(ct);
        page.Amenities = await (from link in db.SpaceAmenities.AsNoTracking() join a in db.Amenities on link.AmenityId equals a.Id where link.SpaceId == id orderby a.Label select a.Label).ToListAsync(ct);
        page.Reviews = await (from r in db.Reviews.AsNoTracking() join b in db.Bookings on r.BookingId equals b.Id where b.SpaceId == id && b.Status == "completed" && b.UserId == r.AuthorId orderby r.CreatedAt descending select new WorkspaceFeedback(r.Rating, r.Comment, r.CreatedAt)).Take(4).ToListAsync(ct);
        page.Selection = new() { SpaceId = id, BookingDate = date, DurationType = schedule.DurationType, StartTime = schedule.StartTime, EndTime = schedule.EndTime };
        return page;
    }
}
