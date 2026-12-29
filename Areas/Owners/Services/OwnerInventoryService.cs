using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Owners.Services;

public sealed class OwnerInventoryService(NexusDbContext db, IUserProfileService profiles, IDataProtectionProvider protection)
{
    private readonly IDataProtector tokens = protection.CreateProtector("Nexus.OwnerSpaceCreation.v1");
    private sealed record Creation(int UserId, string Stamp, Guid RequestId, DateTime Expires);
    public async Task<OwnerInventoryPage> LoadAsync(int ownerId, string stamp, string? q, string? status, int page, int? selected, CancellationToken ct)
    {
        q = (q ?? "").Trim();
        if (q.Length > 80)
            q = q[..80];
        status = status is "draft" or "active" or "paused" or "pending" or "rejected" or "archived" ? status : "";
        var model = new OwnerInventoryPage
        {
            Profile = await profiles.GetProfileAsync(ownerId, ct),
            Q = q,
            Status = status
        };
        var mine = db.Spaces.AsNoTracking().Where(s => s.OwnerId == ownerId);
        var removals = WorkspaceRemovalRules.Requests(db);
        var filtered = mine.Where(s => (q == "" || s.Name.Contains(q) || s.Area.Contains(q) || s.City.Contains(q)) &&
            (status == "" || status == "archived" && removals.Any(a => a.SpaceId == s.Id && a.Status == "approved") ||
            status == s.Status && !removals.Any(a => a.SpaceId == s.Id && a.Status == "approved")));
        model.Count = await filtered.CountAsync(ct);
        model.Page = Math.Clamp(page, 1, model.Pages);
        model.Items = await filtered.OrderByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id).Skip((model.Page - 1) * OwnerInventoryPage.PageSize).Take(OwnerInventoryPage.PageSize).Select(s => new OwnerInventoryCard(s.Id, s.Name, s.City, s.Area, s.Status, s.DailyPrice, s.HourlyPrice, db.Units.Count(u => u.SpaceId == s.Id), db.Units.Count(u => u.SpaceId == s.Id && u.IsBlocked), db.SpaceImages.Where(i => i.SpaceId == s.Id && i.Kind == "photo").OrderByDescending(i => i.IsCover).ThenBy(i => i.Id).Select(i => (int?)i.Id).FirstOrDefault()) { RowVersion = s.RowVersion, Rating = s.RatingAvg, Desks = db.Units.Count(u => u.SpaceId == s.Id && u.UnitType == "desk"), PrivateRooms = db.Units.Count(u => u.SpaceId == s.Id && u.UnitType == "private"), MeetingRooms = db.Units.Count(u => u.SpaceId == s.Id && u.UnitType == "team") }).ToListAsync(ct);
        model.Edit.CreateToken = tokens.Protect(JsonSerializer.Serialize(new Creation(ownerId, stamp, Guid.NewGuid(), DateTime.UtcNow.AddHours(1))));
        var cardIds = model.Items.Select(s => s.Id).ToArray();
        var deletable = await DeletableDrafts(mine.Where(s => cardIds.Contains(s.Id))).Select(s => s.Id).ToListAsync(ct);
        var removalStates = await removals.Where(a => a.SpaceId.HasValue && cardIds.Contains(a.SpaceId.Value) && (a.Status == "pending" || a.Status == "approved")).Select(a => new { a.SpaceId, a.Status }).ToListAsync(ct);
        foreach (var card in model.Items)
        {
            card.CanDeleteDraft = deletable.Contains(card.Id);
            card.Archived = removalStates.Any(a => a.SpaceId == card.Id && a.Status == "approved");
            card.RemovalPending = removalStates.Any(a => a.SpaceId == card.Id && a.Status == "pending");
        }
        var cardAmenities = await (from link in db.SpaceAmenities.AsNoTracking()
                                   join amenity in db.Amenities on link.AmenityId equals amenity.Id
                                   where cardIds.Contains(link.SpaceId)
                                   orderby amenity.Label
                                   select new { link.SpaceId, amenity.Label }).ToListAsync(ct);
        foreach (var card in model.Items) card.Amenities = cardAmenities.Where(a => a.SpaceId == card.Id).Select(a => a.Label).Take(3).ToList();
        if (selected.HasValue)
        {
            model.Selected = await mine.SingleOrDefaultAsync(s => s.Id == selected, ct);
            if (model.Selected is null)
                throw new KeyNotFoundException();
            var s = model.Selected;
            model.Archived = await removals.AnyAsync(a => a.SpaceId == s.Id && a.Status == "approved", ct);
            model.RemovalPending = await removals.AnyAsync(a => a.SpaceId == s.Id && a.Status == "pending", ct);
            var hours = ReadHours(s.OpeningHours);
            model.Edit = new()
            {
                Id = s.Id,
                Version = Convert.ToBase64String(s.RowVersion),
                Name = s.Name,
                Area = s.Area,
                City = s.City,
                Address = s.Address,
                MapLocation = NEXUS_Masterpiece_Orange.Areas.Spaces.Services.WorkspaceLocation.SavedPin(s)?.Text,
                Description = s.Description,
                DailyPrice = s.DailyPrice,
                HourlyPrice = s.HourlyPrice,
                InstantApproval = s.InstantApproval,
                Opens = hours?.Opens ?? new(9, 0),
                Closes = hours?.Closes ?? new(18, 0)
            };
            var units = await db.Units.AsNoTracking().Where(u => u.SpaceId == s.Id).OrderBy(u => u.UnitType).ThenBy(u => u.Code).ToListAsync(ct);
            var held = await HoldingUnits(s.Id).Select(b => b.UnitId).Distinct().ToListAsync(ct);
            model.Units = units.Select(u => new OwnerUnitCard(u, held.Contains(u.Id))).ToList();
            model.Images = await db.SpaceImages.AsNoTracking().Where(i => i.SpaceId == s.Id).OrderBy(i => i.Id).Select(i => new OwnerImageCard(i.Id, i.Kind, i.IsCover)).ToListAsync(ct);
            model.Edit.AmenityIds = await db.SpaceAmenities.AsNoTracking().Where(a => a.SpaceId == s.Id).Select(a => a.AmenityId).ToListAsync(ct);
            model.UnitEdit = new()
            {
                SpaceId = s.Id,
                Version = Convert.ToBase64String(s.RowVersion)
            };
            model.Batch = new() { SpaceId = s.Id, Version = Convert.ToBase64String(s.RowVersion), UseTotals = true, Desks = units.Count(u => u.UnitType == "desk"), PrivateRooms = units.Count(u => u.UnitType == "private"), TeamRooms = units.Count(u => u.UnitType == "team" && u.Capacity <= OwnerUnitEdit.MeetingRoomCapacity) };
            model.SetupIssues = await SetupIssuesAsync(s, ct);
            model.Visual = new {
                desks = units.Where(u => u.UnitType == "desk").Select(u => new { id = u.Id.ToString(), label = u.Code, zone = u.Zone ?? "quiet", busy = false, blocked = u.IsBlocked }),
                rooms = units.Where(u => u.UnitType != "desk").Select(u => new { id = u.Id.ToString(), name = u.Code, type = u.UnitType, capacity = u.Capacity, busy = false, blocked = u.IsBlocked }),
                layout = (object?)null
            };
        }

        var choices = await db.Amenities.AsNoTracking().OrderBy(a => a.Label).Take(60).ToListAsync(ct);
        model.Amenities = choices.Select(a => new OwnerAmenityOption(a.Id, a.Label, model.Edit.AmenityIds.Contains(a.Id))).ToList();
        var offered = await db.SpaceServices.AsNoTracking().Where(s => selected.HasValue && s.SpaceId == selected.Value).ToListAsync(ct);
        model.Addons = await db.Services.AsNoTracking().Where(s => s.Kind == "addon" && s.Code != WorkspaceBookingRules.ComplimentaryWaterCode).OrderBy(s => s.Name).Take(40).Select(s => new OwnerAddonEdit { Id = s.Id, Name = s.Name }).ToListAsync(ct);
        foreach (var addon in model.Addons)
        {
            var entry = offered.FirstOrDefault(o => o.ServiceId == addon.Id);
            addon.Enabled = entry is not null;
            addon.Price = entry?.Price ?? 0;
        }

        model.Edit.Addons = model.Addons;
        return model;
    }

    // Only draft inventory with no relationship/history beyond the owner's own setup may be deleted.
    // Keep non-setup dependencies even when their database FK happens to cascade.
    private IQueryable<Space> DeletableDrafts(IQueryable<Space> spaces) => spaces.Where(s =>
        s.Status == "draft" && (s.RatingAvg == null || s.RatingAvg == 0) &&
        !db.Bookings.Any(b => b.SpaceId == s.Id) &&
        !db.BookingUnits.Any(b => db.Units.Any(u => u.SpaceId == s.Id && u.Id == b.UnitId)) &&
        !db.ServiceRequests.Any(r => db.Units.Any(u => u.SpaceId == s.Id && u.Id == r.UnitId)) &&
        !db.Consultations.Any(c => c.SpaceId == s.Id) &&
        !db.Experts.Any(e => e.HomeSpaceId == s.Id) &&
        !db.ExpertAvailability.Any(a => a.SpaceId == s.Id) &&
        !db.Offers.Any(o => o.SpaceId == s.Id) &&
        !db.CompanyVenueOffers.Any(o => o.SpaceId == s.Id) &&
        !db.ApprovalRequests.Any(a => a.SpaceId == s.Id) &&
        !db.Threads.Any(t => t.SpaceId == s.Id) &&
        !db.FavoriteSpaces.Any(f => f.SpaceId == s.Id) &&
        !db.AiRecommendations.Any(a => a.SpaceId == s.Id) &&
        !db.SpaceFloorPlans.Any(p => p.SpaceId != s.Id && db.SpaceImages.Any(i => i.SpaceId == s.Id && i.Id == p.ImageId)));

    public async Task DeleteDraftAsync(int ownerId, string stamp, OwnerDraftDelete form, CancellationToken ct)
    {
        Validator.ValidateObject(form, new ValidationContext(form), true);
        if (!form.Confirmed) throw new ValidationException("Confirm the draft deletion before continuing.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await RequireOwnerAsync(ownerId, stamp, ct);
        var space = await OwnedAsync(ownerId, form.SpaceId, form.Version, ct);
        if (!await DeletableDrafts(db.Spaces.Where(s => s.OwnerId == ownerId && s.Id == space.Id)).AnyAsync(ct))
            throw new ValidationException("Only unpublished drafts with no booking, approval or other history can be deleted. Your workspace was kept.");
        // The floor plan references its image without cascading; remove it first inside this transaction.
        var plan = await db.SpaceFloorPlans.SingleOrDefaultAsync(p => p.SpaceId == space.Id, ct);
        if (plan is not null)
        {
            db.SpaceFloorPlans.Remove(plan);
            await db.SaveChangesAsync(ct);
        }
        // Space inventory (images, units, amenities and services) cascades by its existing FK mappings.
        // All historical dependencies were checked above; the database also protects non-cascading FKs.
        db.Spaces.Remove(space);
        db.AuditLog.Add(new AuditLog { ActorId = ownerId, Action = "owner_draft_deleted", Detail = $"Workspace {space.Id} draft deleted." });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
    public async Task RequestRemovalAsync(int ownerId, string stamp, OwnerDraftDelete form, CancellationToken ct)
    {
        Validator.ValidateObject(form, new ValidationContext(form), true);
        if (!form.Confirmed) throw new ValidationException("Confirm the removal request before continuing.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await RequireOwnerAsync(ownerId, stamp, ct);
        var space = await OwnedAsync(ownerId, form.SpaceId, form.Version, ct);
        if (space.Status == "draft" && await DeletableDrafts(db.Spaces.Where(s => s.Id == space.Id)).AnyAsync(ct))
            throw new ValidationException("This unpublished draft can be deleted directly.");
        var request = new ApprovalRequest { SpaceId = space.Id, SubmittedBy = ownerId, Kind = "space", DocType = WorkspaceRemovalRules.DocumentType, Status = "pending", SubmittedAt = DateTime.UtcNow, Note = "Owner requested workspace removal. Historical records will be retained." };
        db.ApprovalRequests.Add(request);
        db.Entry(space).Property(s => s.Name).IsModified = true;
        await db.SaveChangesAsync(ct);
        foreach (var admin in await db.Users.Where(u => u.Role == "admin" && u.Status == "active").Select(u => u.Id).ToListAsync(ct))
            db.Notifications.Add(new Notification { UserId = admin, Type = "request", Title = "Workspace removal requested", Href = $"/Admin/Approvals/Details/{request.Id}", Body = "An owner requests archival of a workspace. Review outstanding reservations and payments before approving." });
        Audit(ownerId, "owner_removal_requested", space.Id);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
    public async Task<int> SaveSpaceAsync(int ownerId, string stamp, OwnerSpaceEdit form, CancellationToken ct, OwnerUnitBatch? initialUnits = null, int initialHallCapacity = 0)
    {
        Validator.ValidateObject(form, new ValidationContext(form), true);
        foreach (var addon in form.Addons)
        {
            Validator.ValidateObject(addon, new ValidationContext(addon), true);
            if (decimal.Round(addon.Price, 2) != addon.Price)
                throw new ValidationException("Prices must use at most two decimal places.");
        }

        if (initialUnits is not null)
        {
            Validator.ValidateObject(initialUnits, new ValidationContext(initialUnits), true);
            if (form.Id != 0 || !initialUnits.UseTotals || initialHallCapacity != 0 && (initialHallCapacity <= OwnerUnitEdit.MeetingRoomCapacity || initialHallCapacity > OwnerUnitEdit.MaximumHallCapacity) ||
                initialUnits.Desks + initialUnits.PrivateRooms + initialUnits.TeamRooms + (initialHallCapacity > 0 ? 1 : 0) is < 1 or > 200)
                throw new ValidationException("Initial workspace units are invalid.");
        }
        else if (initialHallCapacity != 0) throw new ValidationException("Initial hall must be part of workspace creation.");

        Creation? creation = null;
        if (form.Id == 0)
        {
            try
            {
                creation = JsonSerializer.Deserialize<Creation>(tokens.Unprotect(form.CreateToken ?? ""));
            }
            catch (Exception ex) when (ex is System.Security.Cryptography.CryptographicException or JsonException)
            {
                throw new DbUpdateConcurrencyException();
            }

            if (creation is null || creation.UserId != ownerId || creation.Stamp != stamp || creation.Expires <= DateTime.UtcNow)
                throw new DbUpdateConcurrencyException();
        }

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await RequireOwnerAsync(ownerId, stamp, ct);
        if (creation is not null)
        {
            var existing = await db.Spaces.AsNoTracking().Where(s => s.OwnerId == ownerId && s.RequestId == creation.RequestId).Select(s => (int?)s.Id).SingleOrDefaultAsync(ct);
            if (existing.HasValue)
            {
                await tx.CommitAsync(ct);
                return existing.Value;
            }
        }

        var space = form.Id == 0 ? new Space
        {
            OwnerId = ownerId,
            RequestId = creation!.RequestId,
            Status = "draft"
        }

        : await OwnedAsync(ownerId, form.Id, form.Version, ct);
        var validAmenities = await db.Amenities.CountAsync(a => form.AmenityIds.Contains(a.Id), ct);
        var addonIds = form.Addons.Select(a => a.Id).ToArray();
        if (validAmenities != form.AmenityIds.Count || await db.Services.CountAsync(a => addonIds.Contains(a.Id) && a.Kind == "addon" && a.Code != WorkspaceBookingRules.ComplimentaryWaterCode, ct) != addonIds.Length)
            throw new ValidationException("Choose each valid amenity and add-on once.");
        var hours = form.Opens.ToString("HH:mm") + "-" + form.Closes.ToString("HH:mm");
        if (form.Id != 0 && ReadHours(space.OpeningHours) != (form.Opens, form.Closes))
        {
            var now = BookingTime.JordanNow;
            var today = DateOnly.FromDateTime(now);
            if (await db.Bookings.AnyAsync(b => b.SpaceId == space.Id && b.BookingDate >= today && (b.Status == "pending" || b.Status == "approved" || b.Status == "confirmed"), ct))
                throw new ValidationException("Opening hours cannot change while this space has current or upcoming reservations. Resolve those bookings first.");
        }

        space.Name = form.Name.Trim();
        space.Area = form.Area.Trim();
        space.City = UpdateProfileRequest.Governorates.First(g => g.Equals(form.City.Trim(), StringComparison.OrdinalIgnoreCase));
        space.DailyPrice = form.DailyPrice;
        space.HourlyPrice = form.HourlyPrice;
        space.Address = Clean(form.Address);
        if (!NEXUS_Masterpiece_Orange.Areas.Spaces.Services.WorkspaceLocation.TryParse(form.MapLocation,out var pin) || pin is null)
            throw new ValidationException(NEXUS_Masterpiece_Orange.Areas.Spaces.Services.WorkspaceLocation.ValidationMessage);
        space.MapLatitude = pin?.Latitude;
        space.MapLongitude = pin?.Longitude;
        space.Description = Clean(form.Description);
        space.OpeningHours = hours;
        space.InstantApproval = form.InstantApproval;
        if (form.Id == 0)
            db.Spaces.Add(space);
        else
            db.Entry(space).Property(s => s.Name).IsModified = true;
        await db.SaveChangesAsync(ct);
        db.SpaceAmenities.RemoveRange(await db.SpaceAmenities.Where(a => a.SpaceId == space.Id).ToListAsync(ct));
        db.SpaceServices.RemoveRange(await db.SpaceServices.Where(a => a.SpaceId == space.Id && !db.Services.Any(s => s.Id == a.ServiceId && s.Code == WorkspaceBookingRules.ComplimentaryWaterCode)).ToListAsync(ct));
        await db.SaveChangesAsync(ct);
        if (initialUnits is not null)
        {
            void Add(int count, string type, string prefix, int capacity, string zone)
            {
                for (int i=1; i<=count; i++)
                {
                    var code=prefix+"-"+i.ToString("D2");
                    db.Units.Add(new Unit { SpaceId=space.Id, Code=code, Name=code, UnitType=type, Capacity=capacity, Zone=zone });
                }
            }
            Add(initialUnits.Desks,"desk","D",1,initialUnits.Zone);
            Add(initialUnits.PrivateRooms,"private","P",initialUnits.PrivateCapacity,initialUnits.Zone);
            Add(initialUnits.TeamRooms,"team","M",initialUnits.TeamCapacity,initialUnits.Zone);
            if(initialHallCapacity>0)Add(1,"team","H",initialHallCapacity,"social");
        }
        db.SpaceAmenities.AddRange(form.AmenityIds.Select(id => new SpaceAmenity { SpaceId = space.Id, AmenityId = id }));
        db.SpaceServices.AddRange(form.Addons.Where(a => a.Enabled).Select(a => new SpaceService { SpaceId = space.Id, ServiceId = a.Id, Price = a.Price }));
        await WorkspaceDrafts.SaveAsync(db, space, ct);
        Audit(ownerId, "owner_space_saved", space.Id);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return space.Id;
    }

    public async Task SaveUnitAsync(int ownerId, string stamp, OwnerUnitEdit form, CancellationToken ct)
    {
        Validator.ValidateObject(form, new ValidationContext(form), true);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await RequireOwnerAsync(ownerId, stamp, ct);
        var space = await OwnedAsync(ownerId, form.SpaceId, form.Version, ct);
        Unit unit;
        if (form.Id == 0)
        {
            if (await db.Units.CountAsync(u => u.SpaceId == space.Id, ct) >= 200)
                throw new ValidationException("A space can contain up to 200 desks and rooms.");
            unit = new Unit
            {
                SpaceId = space.Id
            };
        }
        else
            unit = await db.Units.SingleOrDefaultAsync(u => u.Id == form.Id && u.SpaceId == space.Id, ct) ?? throw new KeyNotFoundException();
        var code = form.Code.Trim().ToUpperInvariant();
        if (await db.Units.AnyAsync(u => u.SpaceId == space.Id && u.Code == code && u.Id != form.Id, ct))
            throw new ValidationException("This unit code already exists in this workspace.");
        if (form.Id != 0 && await HoldingUnits(space.Id).AnyAsync(b => b.UnitId == unit.Id, ct) && (code != unit.Code || unit.UnitType != form.Type || unit.Capacity != form.Capacity || unit.Zone != Clean(form.Zone) || form.Blocked && !unit.IsBlocked))
            throw new ValidationException("This unit has current or upcoming reservations. Its code, type, capacity, zone and booking access must stay available until those bookings are resolved.");
        unit.Code = code;
        unit.Name = Clean(form.Name);
        if (unit.Id != 0 && unit.UnitType != form.Type) { unit.PlanX = null; unit.PlanY = null; }
        unit.UnitType = form.Type;
        unit.Capacity = form.Capacity;
        unit.Zone = Clean(form.Zone);
        unit.DailyPrice = form.DailyPrice;
        unit.HourlyPrice = form.HourlyPrice;
        unit.IsBlocked = form.Blocked;
        if (form.Id == 0)
            db.Units.Add(unit);
        await WorkspaceDrafts.SaveAsync(db, space, ct);
        db.Entry(space).Property(s => s.Name).IsModified = true;
        Audit(ownerId, "owner_unit_saved", space.Id);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task ChangeStateAsync(int ownerId, string stamp, OwnerInventoryAction form, CancellationToken ct)
    {
        Validator.ValidateObject(form, new ValidationContext(form), true);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await RequireOwnerAsync(ownerId, stamp, ct);
        var space = await OwnedAsync(ownerId, form.SpaceId, form.Version, ct);
        if (form.Action == "make-cover")
        {
            var chosen = await db.SpaceImages.SingleOrDefaultAsync(i => i.Id == form.ImageId && i.SpaceId == space.Id && i.Kind == "photo", ct) ?? throw new KeyNotFoundException();
            if (chosen.IsCover) { await tx.CommitAsync(ct); return; }
            foreach (var old in await db.SpaceImages.Where(i => i.SpaceId == space.Id && i.IsCover).ToListAsync(ct)) old.IsCover = false;
            await db.SaveChangesAsync(ct); // Release the unique cover slot inside this same transaction.
            chosen.IsCover = true;
            await WorkspaceDrafts.SaveAsync(db, space, ct);
        }
        else if (form.Action == "return-draft" && space.Status is "pending" or "rejected")
            await WorkspaceDrafts.SaveAsync(db, space, ct);
        else if (form.Action == "submit" && space.Status is "draft" or "rejected")
        {
            var issues = await SetupIssuesAsync(space, ct);
            if (issues.Count > 0) throw new ValidationException(string.Join(" ", issues));
            await SubmitForReviewAsync(space, ownerId, ct);
        }
        else if (form.Action == "pause" && space.Status == "active")
            space.Status = "paused";
        else if (form.Action == "resume" && space.Status == "paused")
            space.Status = "active";
        else if (form.Action == "remove-image")
        {
            var image = await db.SpaceImages.SingleOrDefaultAsync(i => i.Id == form.ImageId && i.SpaceId == space.Id, ct) ?? throw new KeyNotFoundException();
            if (image.Kind == "floor")
            {
                var layout = await db.SpaceFloorPlans.SingleOrDefaultAsync(p => p.SpaceId == space.Id, ct);
                if (layout is not null) db.SpaceFloorPlans.Remove(layout);
                foreach (var unit in await db.Units.Where(u => u.SpaceId == space.Id).ToListAsync(ct)) { unit.PlanX = null; unit.PlanY = null; }
                await db.SaveChangesAsync(ct);
            }
            db.SpaceImages.Remove(image);
            await WorkspaceDrafts.SaveAsync(db, space, ct);
        }
        else
            throw new ValidationException("This listing cannot make that status change. Admin approval is required before publishing.");
        db.Entry(space).Property(s => s.Name).IsModified = true;
        Audit(ownerId, "owner_inventory_action", space.Id);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task UploadAsync(int ownerId, string stamp, OwnerImageUpload form, CancellationToken ct)
    {
        Validator.ValidateObject(form, new ValidationContext(form), true);
        await UploadImagesAsync(ownerId, stamp, form.SpaceId, form.Version, form.Kind, [form.File], ct, true);
    }

    public async Task UploadPhotosAsync(int ownerId, string stamp, OwnerPhotoUpload form, CancellationToken ct)
    {
        Validator.ValidateObject(form, new ValidationContext(form), true);
        await UploadImagesAsync(ownerId, stamp, form.SpaceId, form.Version, "photo", form.Files, ct);
    }

    public async Task SaveCoverAsync(int ownerId, string stamp, OwnerImageUpload form, CancellationToken ct)
    {
        Validator.ValidateObject(form, new ValidationContext(form), true);
        if (form.Kind != "photo") throw new ValidationException("Choose a photo for the workspace cover.");
        var content = await WorkspaceImageService.ReadAsync(form.File, ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await RequireOwnerAsync(ownerId, stamp, ct);
        var space = await OwnedAsync(ownerId, form.SpaceId, form.Version, ct);
        var cover = await db.SpaceImages.SingleOrDefaultAsync(i => i.SpaceId == space.Id && i.IsCover, ct);
        if (cover is null)
        {
            if (await db.SpaceImages.CountAsync(i => i.SpaceId == space.Id && i.Kind == "photo", ct) >= 5)
                throw new ValidationException("Set an existing photo as cover, or remove one photo before uploading a new cover.");
            db.SpaceImages.Add(new SpaceImage { SpaceId = space.Id, Kind = "photo", IsCover = true, Content = content });
        }
        else cover.Content = content;
        await WorkspaceDrafts.SaveAsync(db, space, ct);
        db.Entry(space).Property(s => s.Name).IsModified = true;
        Audit(ownerId, "owner_cover_saved", space.Id);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private async Task UploadImagesAsync(int ownerId, string stamp, int spaceId, string version, string kind, IReadOnlyList<IFormFile> files, CancellationToken ct, bool autoCover = false)
    {
        // Decode every file before saving any of them: one invalid image rejects the whole batch.
        var images = new List<byte[]>();
        foreach (var file in files) images.Add(await WorkspaceImageService.ReadAsync(file, ct));
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await RequireOwnerAsync(ownerId, stamp, ct);
        var space = await OwnedAsync(ownerId, spaceId, version, ct);
        if (kind == "photo" && !autoCover && await db.SpaceImages.CountAsync(i => i.SpaceId == space.Id && i.Kind == "photo" && !i.IsCover, ct) + images.Count > 4)
            throw new ValidationException("Keep up to four extra photos in addition to the cover image.");
        if (await db.SpaceImages.CountAsync(i => i.SpaceId == space.Id && i.Kind == kind, ct) + images.Count > (kind == "floor" ? 1 : 5))
            throw new ValidationException("Keep up to five workspace photos and one floor plan. Remove an image before replacing it.");
        // Keep the old single-photo form compatible: its first photo becomes the cover.
        var makeCover = autoCover && kind == "photo" && !await db.SpaceImages.AnyAsync(i => i.SpaceId == space.Id && i.IsCover, ct);
        for (var i = 0; i < images.Count; i++)
            db.SpaceImages.Add(new SpaceImage { SpaceId = space.Id, Kind = kind, Content = images[i], IsCover = makeCover && i == 0 });
        await WorkspaceDrafts.SaveAsync(db, space, ct);
        db.Entry(space).Property(s => s.Name).IsModified = true;
        Audit(ownerId, "owner_space_image_saved", space.Id);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public Task<byte[]?> ImageAsync(int ownerId, int id, CancellationToken ct) => (
        from i in db.SpaceImages.AsNoTracking()
        join s in db.Spaces on i.SpaceId equals s.Id
        where i.Id == id && s.OwnerId == ownerId
        select i.Content).SingleOrDefaultAsync(ct);

    public async Task AddUnitsAsync(int ownerId, string stamp, OwnerUnitBatch form, CancellationToken ct)
    {
        Validator.ValidateObject(form, new ValidationContext(form), true);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await RequireOwnerAsync(ownerId, stamp, ct);
        var space = await OwnedAsync(ownerId, form.SpaceId, form.Version, ct);
        var codes = (await db.Units.Where(u => u.SpaceId == space.Id).Select(u => u.Code).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!form.UseTotals && codes.Count + form.Desks + form.PrivateRooms + form.TeamRooms > 200)
            throw new ValidationException("A space can contain up to 200 desks and rooms.");
        var desks = form.Desks; var privateRooms = form.PrivateRooms; var teamRooms = form.TeamRooms;
        if (form.UseTotals)
        {
            // Halls are adjusted individually; editing standard room totals must not remove them.
            var hallCount = await db.Units.CountAsync(u => u.SpaceId == space.Id && u.UnitType == "team" && u.Capacity > OwnerUnitEdit.MeetingRoomCapacity, ct);
            if (hallCount + form.Desks + form.PrivateRooms + form.TeamRooms is < 1 or > 200)
                throw new ValidationException("Keep between 1 and 200 units, including event halls.");
            async Task<int> Difference(string type, int target)
            {
                var unitsOfType = db.Units.Where(u => u.SpaceId == space.Id && u.UnitType == type && (type != "team" || u.Capacity <= OwnerUnitEdit.MeetingRoomCapacity));
                var current = await unitsOfType.CountAsync(ct);
                var remove = current - target;
                if (remove > 0)
                {
                    var unused = await unitsOfType.Where(u => !db.BookingUnits.Any(b => b.UnitId == u.Id) && !db.ServiceRequests.Any(r => r.UnitId == u.Id))
                        .OrderByDescending(u => u.Id).Take(remove).ToListAsync(ct);
                    if (unused.Count != remove) throw new ValidationException("Units with booking or service history cannot be removed by changing counts. Manage their booking access individually.");
                    db.Units.RemoveRange(unused);
                }
                return Math.Max(0, target - current);
            }
            desks = await Difference("desk", form.Desks);
            privateRooms = await Difference("private", form.PrivateRooms);
            teamRooms = await Difference("team", form.TeamRooms);
            if (desks + privateRooms + teamRooms == 0 && !db.ChangeTracker.Entries<Unit>().Any(e => e.State == EntityState.Deleted))
            { await tx.CommitAsync(ct); return; }
        }
        void Add(int count, string type, string prefix, int capacity)
        {
            var sequence = 1;
            for (var i = 0; i < count; i++)
            {
                string code;
                do { code = prefix + "-" + (sequence++).ToString("D2"); } while (!codes.Add(code));
                db.Units.Add(new Unit { SpaceId = space.Id, Code = code, Name = code, UnitType = type, Capacity = capacity, Zone = form.Zone });
            }
        }
        Add(desks, "desk", "D", 1);
        Add(privateRooms, "private", "P", form.PrivateCapacity);
        Add(teamRooms, "team", "M", form.TeamCapacity);
        await WorkspaceDrafts.SaveAsync(db, space, ct);
        db.Entry(space).Property(s => s.Name).IsModified = true;
        if (form.UseTotals)
            db.AuditLog.Add(new AuditLog { ActorId = ownerId, Action = "owner_unit_counts_saved", Detail = $"Workspace {space.Id}; desks {form.Desks}; private {form.PrivateRooms}; meeting {form.TeamRooms}." });
        else Audit(ownerId, "owner_units_added", space.Id);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private Task<List<string>> SetupIssuesAsync(Space space, CancellationToken ct) =>
        NEXUS_Masterpiece_Orange.Areas.Spaces.Services.WorkspaceSetupRules.IssuesAsync(db, space, ct);

    private async Task RequireOwnerAsync(int id, string stamp, CancellationToken ct)
    {
        // Lock one owner's writes consistently, including duplicate submissions and parallel unit additions.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK, HOLDLOCK) WHERE id={id}", ct);
        if (!await db.Users.AnyAsync(u => u.Id == id && u.Role == "owner" && u.Status == "active" && u.SecurityStamp == stamp, ct))
            throw new ValidationException("Your owner account is unavailable. Sign in again.");
    }

    private async Task<Space> OwnedAsync(int owner, int id, string? version, CancellationToken ct)
    {
        var space = await db.Spaces.SingleOrDefaultAsync(s => s.Id == id && s.OwnerId == owner, ct) ?? throw new KeyNotFoundException();
        byte[] parsed;
        try
        {
            parsed = Convert.FromBase64String(version ?? "");
        }
        catch (FormatException)
        {
            throw new DbUpdateConcurrencyException();
        }

        if (parsed.Length != 8 || !space.RowVersion.SequenceEqual(parsed))
            throw new DbUpdateConcurrencyException();
        await WorkspaceRemovalRules.EnsureEditableAsync(db, space.Id, ct);
        return space;
    }

    private IQueryable<Core.Entities.Payments.BookingUnit> HoldingUnits(int spaceId)
    {
        var today = DateOnly.FromDateTime(BookingTime.JordanNow);
        var time = TimeOnly.FromDateTime(BookingTime.JordanNow);
        var utc = DateTime.UtcNow;
        return
            from bu in db.BookingUnits.AsNoTracking()
            join b in db.Bookings.AsNoTracking() on bu.BookingId equals b.Id
            where b.SpaceId == spaceId && (b.BookingDate > today || b.BookingDate == today && (b.DurationType == "daily" || !b.EndTime.HasValue || b.EndTime > time)) && (b.Status == "pending" && (b.ReviewBy==null||b.ReviewBy>utc) || b.Status == "approved" && (!b.PayBy.HasValue || b.PayBy > utc) || b.Status == "confirmed")
            select bu;
    }

    private async Task SubmitForReviewAsync(Space space, int ownerId, CancellationToken ct)
    {
        space.Status = "pending";
        if (!await db.ApprovalRequests.AnyAsync(a => a.SpaceId == space.Id && a.Kind == "space" && a.DocType != WorkspaceRemovalRules.DocumentType && a.Status == "pending", ct))
        {
            var request = new ApprovalRequest { SpaceId = space.Id, SubmittedBy = ownerId, Kind = "space", Status = "pending", SubmittedAt = DateTime.UtcNow };
            db.ApprovalRequests.Add(request);
            await db.SaveChangesAsync(ct);
            var admins = await db.Users.Where(u => u.Role == "admin" && u.Status == "active").Select(u => u.Id).ToListAsync(ct);
            foreach (var admin in admins)
                db.Notifications.Add(new Notification { UserId = admin, Type = "request", Title = "Workspace listing to review", Href = $"/Common/Notifications/Approval/{request.Id}", Body = "A workspace listing is awaiting admin review." });
        }
    }

    private void Audit(int id, string action, int spaceId) => db.AuditLog.Add(new AuditLog { ActorId = id, Action = action, Detail = $"Workspace {spaceId} updated." });
    private static (TimeOnly Opens, TimeOnly Closes)? ReadHours(string? value)
    {
        var parts = (value ?? "").Replace('–', '-').Replace('—', '-').Split('-');
        return parts.Length == 2 && TimeOnly.TryParse(parts[0], System.Globalization.CultureInfo.InvariantCulture, out var opens) && TimeOnly.TryParse(parts[1], System.Globalization.CultureInfo.InvariantCulture, out var closes) ? (opens, closes) : null;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
