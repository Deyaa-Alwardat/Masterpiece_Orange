using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.Services;

public sealed class CompanyVenueQuoteService(NexusDbContext db, WorkspaceDirectoryService directory, IBookingWorkflowService bookings)
{
    private static readonly string[] RoomTypes=["team","private"];
    private async Task<int> CompanyAsync(int actor,string stamp,CancellationToken ct)
    {
        return await (from u in db.Users.AsNoTracking() join c in db.Companies.AsNoTracking() on u.CompanyId equals c.Id
            where u.Id==actor && u.Status=="active" && u.Role=="company" && u.SecurityStamp==stamp && c.Status=="approved"
            select (int?)c.Id).SingleOrDefaultAsync(ct) ?? throw new UnauthorizedAccessException();
    }
    private async Task RequireOwnerAsync(int actor,string stamp,CancellationToken ct)
    {
        if(!await db.Users.AsNoTracking().AnyAsync(u=>u.Id==actor && u.Role=="owner" && u.Status=="active" && u.SecurityStamp==stamp,ct))
            throw new UnauthorizedAccessException();
    }

    public async Task<CompanyVenueQuotePage?> CompanyPageAsync(int actor,string stamp,int? id,CancellationToken ct)
    {
        var own=await CompanyAsync(actor,stamp,ct);
        var query=db.CompanyVenueRequests.AsNoTracking().Where(x=>x.CompanyId==own);
        var page=new CompanyVenueQuotePage{Requests=await query.OrderByDescending(x=>x.CreatedAt).ThenByDescending(x=>x.Id).Take(60).ToListAsync(ct)};
        if(!id.HasValue) return page;
        page.Request=await query.SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(page.Request is null) return null;
        page.EditBlockReason=await EditBlockReasonAsync(page.Request,ct);
        page.Offers=await (from o in db.CompanyVenueOffers.AsNoTracking() join s in db.Spaces.AsNoTracking() on o.SpaceId equals s.Id
            where o.RequestId==id && (page.Request.WithdrawnAt.HasValue || o.Id==page.Request.AcceptedOfferId || s.Status=="active" && s.OwnerId==o.OwnerId &&
                db.Users.Any(u=>u.Id==o.OwnerId&&u.Role=="owner"&&u.Status=="active"))
            orderby o.Total,o.Id select new VenueOfferCard(o,s.Name)).Take(40).ToListAsync(ct);
        if(page.Request.BookingId is int bookingId)
        {
            var bookingIds=page.Request.BookingIds is {Length:>0} raw?JsonSerializer.Deserialize<List<int>>(raw)??[bookingId]:[bookingId];
            var days = await db.Bookings.AsNoTracking().Where(x => bookingIds.Contains(x.Id) && x.CompanyId == own && x.Payer == "company")
                .OrderBy(x => x.BookingDate).ThenBy(x => x.Id).Select(x => new { x.Id, x.BookingDate, x.Status }).ToListAsync(ct);
            var invoices = await (from line in db.CompanyInvoiceLines.AsNoTracking()
                join invoice in db.CompanyInvoices.AsNoTracking() on line.InvoiceId equals invoice.Id
                where line.BookingId.HasValue && bookingIds.Contains(line.BookingId.Value) && invoice.CompanyId == own
                orderby (invoice.Status == "cancelled" ? 1 : 0), invoice.Id descending
                select new { BookingId = line.BookingId!.Value, InvoiceId = invoice.Id, line.Amount, invoice.Status,
                    AwaitingReview = db.PaymentAttempts.AsNoTracking().Any(attempt => attempt.InvoiceId == invoice.Id && attempt.Status == "pending") }).ToListAsync(ct);
            var latest = invoices.GroupBy(line => line.BookingId).ToDictionary(rows => rows.Key, rows => rows.First());
            page.BookedDays = days.Select(day =>
            {
                latest.TryGetValue(day.Id, out var invoice);
                return new VenueBookedDay(day.Id, day.BookingDate, invoice?.InvoiceId, invoice?.Amount ?? 0m,
                    day.Status == "cancelled" ? "cancelled" : invoice?.Status ?? "unknown", invoice?.AwaitingReview == true);
            }).ToList();
            page.InvoiceId=page.BookedDays.FirstOrDefault()?.InvoiceId;
        }
        return page;
    }

    public static string BriefVersion(CompanyVenueRequest req) => Convert.ToHexString(SHA256.HashData(
        JsonSerializer.SerializeToUtf8Bytes(new {req.Id,req.CompanyId,req.Title,req.City,req.VisitDate,req.EndDate,
            req.Starts,req.Ends,req.People,req.SingleRoom,req.Needs})));

    private async Task<string?> EditBlockReasonAsync(CompanyVenueRequest req,CancellationToken ct)
    {
        if(req.BookingId.HasValue||req.AcceptedOfferId.HasValue)
            return "This request is booked. Manage the reservations from the event bookings.";
        if(req.WithdrawnAt.HasValue) return "This request was withdrawn and cannot be edited.";
        if(!HasFutureStart(req.VisitDate,req.Starts,BookingTime.JordanNow)) return "Past requests cannot be edited.";
        if(await db.CompanyVenueOffers.AnyAsync(o=>o.RequestId==req.Id,ct))
            return "This request has already received an offer. To protect quoted prices, it cannot be edited, even if the offer expires.";
        return null;
    }

    public const string EventStartPassed = "Choose a future start time. For an event today, enter specific hours that have not started.";
    public const string EventTimeConflict = "Your company already has an active event at this time. Choose a non-overlapping date or time.";

    internal static bool HasFutureStart(DateOnly day, TimeOnly? starts, DateTime jordanNow)
    {
        var today = DateOnly.FromDateTime(jordanNow);
        return day > today || day == today && starts.HasValue && starts.Value > TimeOnly.FromDateTime(jordanNow);
    }

    internal static bool TimesOverlap(TimeOnly? aStart, TimeOnly? aEnd, TimeOnly? bStart, TimeOnly? bEnd)
        => !aStart.HasValue || !aEnd.HasValue || !bStart.HasValue || !bEnd.HasValue ||
           aStart.Value < bEnd.Value && bStart.Value < aEnd.Value;

    private async Task CheckEventConflictAsync(int companyId, CompanyVenueRequest next, int? excludeId, CancellationToken ct)
    {
        var last = next.EndDate ?? next.VisitDate;
        var candidates = await db.CompanyVenueRequests.AsNoTracking()
            .Where(x => x.CompanyId == companyId && x.WithdrawnAt == null &&
                (!excludeId.HasValue || x.Id != excludeId.Value) &&
                x.VisitDate <= last && (x.EndDate ?? x.VisitDate) >= next.VisitDate)
            .ToListAsync(ct);
        foreach (var existing in candidates)
        {
            if (!TimesOverlap(next.Starts, next.Ends, existing.Starts, existing.Ends)) continue;
            if (!existing.BookingId.HasValue) throw new BookingRuleException(EventTimeConflict);
            // Booked events only occupy days whose actual linked reservations are not cancelled.
            var ids = existing.BookingIds is {Length:>0} raw
                ? JsonSerializer.Deserialize<List<int>>(raw) ?? [existing.BookingId.Value]
                : [existing.BookingId.Value];
            if (await db.Bookings.AsNoTracking().AnyAsync(b => ids.Contains(b.Id) &&
                b.CompanyId == companyId && b.BookingDate >= next.VisitDate &&
                b.BookingDate <= last && b.Status != "cancelled", ct))
                throw new BookingRuleException(EventTimeConflict);
        }
    }

    public async Task ValidateEventPreviewAsync(int actor, string stamp, VenueRequestForm form, CancellationToken ct)
    {
        var own = await CompanyAsync(actor, stamp, ct);
        var next = await NormalizeBriefAsync(form, ct);
        await CheckEventConflictAsync(own, next, null, ct);
    }

    private async Task<CompanyVenueRequest> NormalizeBriefAsync(VenueRequestForm form,CancellationToken ct)
    {
        Validator.ValidateObject(form,new ValidationContext(form),true);
        var city=JordanGovernorates.Find(form.City)??throw new BookingRuleException("Choose a supported city.");
        var title=form.Title.Trim(); if(title.Length<4) throw new BookingRuleException("Give the event a short title.");
        var day=form.VisitDate!.Value; var now=BookingTime.JordanNow; var today=DateOnly.FromDateTime(now);
        var rates=await WorkspaceBookingRules.RatesAsync(db,ct);
        var last=form.EndDate??day;
        if(day<today||last<day||last>today.AddDays(rates.AdvanceDays))
            throw new BookingRuleException("Choose a start and end date in order, within the booking window.");
        if(last.DayNumber-day.DayNumber>6) throw new BookingRuleException("One request can cover up to seven consecutive days.");
        if(form.SameHoursEachDay==true&&(!form.Starts.HasValue||!form.Ends.HasValue))
            throw new BookingRuleException("Enter a start and end time for every day of the event.");
        if(form.SameHoursEachDay==false&&(form.Starts.HasValue||form.Ends.HasValue))
            throw new BookingRuleException("Choose same hours each day before entering times, or leave them blank for full days.");
        if(form.Starts.HasValue!=form.Ends.HasValue || form.Starts.HasValue && (form.Ends!.Value<=form.Starts.Value ||
            form.Starts.Value.Minute%30!=0 || form.Ends.Value.Minute%30!=0 || form.Starts.Value.Second!=0 || form.Ends.Value.Second!=0))
            throw new BookingRuleException("Leave both times blank for a full day, or enter a valid Amman-time range in 30-minute steps.");
        if(!HasFutureStart(day,form.Starts,now)) throw new BookingRuleException(EventStartPassed);
        return new CompanyVenueRequest{Title=title,City=city.Name,VisitDate=day,EndDate=form.EndDate,Starts=form.Starts,Ends=form.Ends,
            People=form.People,SingleRoom=form.SingleRoom,Needs=form.Needs?.Trim()??""};
    }

    public async Task<int> PublishAsync(int actor,string stamp,VenueRequestForm form,CancellationToken ct)
    {
        var own=await CompanyAsync(actor,stamp,ct);
        var req=await NormalizeBriefAsync(form,ct);
        // Serialize event creation and editing per company before validating overlaps.
        await using var tx=db.Database.CurrentTransaction is null?await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct):null;
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.companies WITH (UPDLOCK,HOLDLOCK) WHERE id={own}",ct);
        await CheckEventConflictAsync(own,req,null,ct);
        if(!HasFutureStart(req.VisitDate,req.Starts,BookingTime.JordanNow)) throw new BookingRuleException(EventStartPassed);
        var today=DateOnly.FromDateTime(BookingTime.JordanNow);
        if(await db.CompanyVenueRequests.CountAsync(x=>x.CompanyId==own && x.BookingId==null && x.WithdrawnAt==null && x.VisitDate>=today,ct)>=20)
            throw new BookingRuleException("Your company already has 20 open event requests.");
        req.CompanyId=own;
        req.CreatedAt=DateTime.UtcNow;
        // Persist the published event and its in-app notifications together. No external payment or booking.

        var matches=await EligibleSpacesAsync(req,null,false,ct);
        db.CompanyVenueRequests.Add(req); await db.SaveChangesAsync(ct);
        foreach(var owner in matches.Select(x=>x.Space.OwnerId).Distinct())
            db.Notifications.Add(new Notification { UserId=owner, Type="request", Title="New matching company event",
                Body=$"{req.Title} · {req.City} · {req.VisitDate:dd/MM/yyyy} · {req.People} people. Review the request and submit an offer if you wish.",
                Href=$"/Owners/VenueQuotes?id={req.Id}", CreatedAt=DateTime.UtcNow });
        await db.SaveChangesAsync(ct);
        if(tx is not null)await tx.CommitAsync(ct);
        return req.Id;
    }

    public async Task EditAsync(int actor,string stamp,int requestId,string briefVersion,VenueRequestForm form,CancellationToken ct)
    {
        var own=await CompanyAsync(actor,stamp,ct);
        await using var tx=db.Database.CurrentTransaction is null?await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct):null;
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.companies WITH (UPDLOCK,HOLDLOCK) WHERE id={own}",ct);
        // Editing, withdrawal, acceptance and offer submission serialize on the same row.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT Id FROM dbo.company_venue_requests WITH (UPDLOCK,HOLDLOCK) WHERE Id={requestId} AND CompanyId={own}",ct);
        var req=await db.CompanyVenueRequests.SingleOrDefaultAsync(x=>x.Id==requestId&&x.CompanyId==own,ct)??throw new KeyNotFoundException();
        if(await EditBlockReasonAsync(req,ct) is string locked) throw new BookingRuleException(locked);
        if(!string.Equals(briefVersion,BriefVersion(req),StringComparison.Ordinal))
            throw new DbUpdateConcurrencyException("The event brief changed. Open the latest details before editing.");
        var next=await NormalizeBriefAsync(form,ct);
        await CheckEventConflictAsync(own,next,requestId,ct);
        if(!HasFutureStart(next.VisitDate,next.Starts,BookingTime.JordanNow)) throw new BookingRuleException(EventStartPassed);
        req.Title=next.Title; req.City=next.City; req.VisitDate=next.VisitDate; req.EndDate=next.EndDate;
        req.Starts=next.Starts; req.Ends=next.Ends; req.People=next.People; req.SingleRoom=next.SingleRoom; req.Needs=next.Needs;
        await db.SaveChangesAsync(ct);
        if(tx is not null) await tx.CommitAsync(ct);
    }

    public async Task WithdrawAsync(int actor,string stamp,int requestId,CancellationToken ct)
    {
        var own=await CompanyAsync(actor,stamp,ct);
        await using var tx=db.Database.CurrentTransaction is null?await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct):null;
        // The same request-row update lock is acquired by Accept and SubmitOffer.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT Id FROM dbo.company_venue_requests WITH (UPDLOCK,HOLDLOCK) WHERE Id={requestId} AND CompanyId={own}",ct);
        var req=await db.CompanyVenueRequests.SingleOrDefaultAsync(x=>x.Id==requestId&&x.CompanyId==own,ct)??throw new KeyNotFoundException();
        if(req.BookingId.HasValue||req.AcceptedOfferId.HasValue)
            throw new BookingRuleException("An offer has already been accepted. Manage reservations from the event bookings.");
        if(req.WithdrawnAt is null)
        {
            if(req.VisitDate<DateOnly.FromDateTime(BookingTime.JordanNow))
                throw new BookingRuleException("This request is in the past and cannot be withdrawn.");
            req.WithdrawnAt=DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }
        if(tx is not null)await tx.CommitAsync(ct);
    }

    // Match the same room types, combined capacity, dates and actual availability used by the offer form.
    // A workspace with just desks, blocked rooms, or no free room is never an eligible event venue.
    private async Task<List<(Space Space,WorkspaceDetailsPage Availability)>> EligibleSpacesAsync(CompanyVenueRequest req,int? actor,bool firstOnly,CancellationToken ct)
    {
        var spaces=directory.Active.Where(s=>s.City==req.City && db.Users.Any(u=>u.Id==s.OwnerId&&u.Role=="owner"&&u.Status=="active"));
        if(actor.HasValue)spaces=spaces.Where(s=>s.OwnerId==actor.Value);
        if(req.Id!=0)spaces=spaces.Where(s=>!db.CompanyVenueOffers.Any(o=>o.RequestId==req.Id&&o.SpaceId==s.Id));
        var candidates=await spaces.Where(s=>db.Units.Any(u=>u.SpaceId==s.Id&&!u.IsBlocked&&RoomTypes.Contains(u.UnitType)&&(!req.SingleRoom||u.Capacity>=req.People)))
            .OrderBy(s=>s.Id).ToListAsync(ct);
        var result=new List<(Space Space,WorkspaceDetailsPage Availability)>();
        foreach(var candidate in candidates)
        {
            var page=await AvailabilityAsync(candidate.Id,req,ct);
            if(page is not {ScheduleValid:true})continue;
            var free=page.Units.Where(u=>u.Available&&RoomTypes.Contains(u.Type)).OrderByDescending(u=>u.Capacity).Take(20).ToArray();
            if(req.SingleRoom?!free.Any(u=>u.Capacity>=req.People):free.Sum(u=>u.Capacity)<req.People)continue;
            result.Add((candidate,page)); if(firstOnly)break;
        }
        return result;
    }
    private IQueryable<Space> OwnerSpaces(int actor)=>directory.Active.Where(s=>s.OwnerId==actor);
    public async Task<CompanyVenueQuotePage?> OwnerPageAsync(int actor,string stamp,int? id,int? spaceId,CancellationToken ct)
    {
        await RequireOwnerAsync(actor,stamp,ct);
        var spaces=OwnerSpaces(actor);
        var today=DateOnly.FromDateTime(BookingTime.JordanNow);
        var cities=await spaces.Select(s=>s.City).Distinct().ToListAsync(ct);
        var query=db.CompanyVenueRequests.AsNoTracking().Where(x=>x.VisitDate>=today &&
            db.Companies.Any(c=>c.Id==x.CompanyId&&c.Status=="approved") &&
            (x.BookingId==null&&x.WithdrawnAt==null&&cities.Contains(x.City)||db.CompanyVenueOffers.Any(o=>o.RequestId==x.Id&&o.OwnerId==actor)));
        var page=new CompanyVenueQuotePage{Owner=true};
        var offeredIds=await db.CompanyVenueOffers.AsNoTracking().Where(o=>o.OwnerId==actor).Select(o=>o.RequestId).Distinct().ToListAsync(ct);
        var recent=await query.OrderByDescending(x=>x.CreatedAt).ThenByDescending(x=>x.Id).Take(60).ToListAsync(ct);
        foreach(var req in recent)
        {
            var eligible=req.BookingId==null&&req.WithdrawnAt==null&&(await EligibleSpacesAsync(req,actor,true,ct)).Count>0;
            if(eligible)page.EligibleRequestIds.Add(req.Id);
            if(eligible||offeredIds.Contains(req.Id))page.Requests.Add(req);
        }
        if(!id.HasValue) return page;
        page.Request=await query.SingleOrDefaultAsync(x=>x.Id==id,ct);
        if(page.Request is null) return null;
        page.Offers=await (from o in db.CompanyVenueOffers.AsNoTracking() join s in db.Spaces.AsNoTracking() on o.SpaceId equals s.Id
            where o.RequestId==id&&o.OwnerId==actor orderby o.CreatedAt descending,o.Id descending select new VenueOfferCard(o,s.Name)).ToListAsync(ct);
        if(page.Request.BookingId.HasValue||page.Request.WithdrawnAt.HasValue) return page;
        var eligibleSpaces=await EligibleSpacesAsync(page.Request,actor,false,ct);
        if(eligibleSpaces.Count==0&&page.Offers.Count==0)return null;
        page.Spaces=eligibleSpaces.Select(x=>x.Space).OrderBy(x=>x.Name).Take(30).ToList();
        if(!spaceId.HasValue && page.Spaces.Count==1) spaceId=page.Spaces[0].Id;
        if(spaceId.HasValue && page.Spaces.Any(x=>x.Id==spaceId))
            page.SelectedSpace=eligibleSpaces.First(x=>x.Space.Id==spaceId).Availability;
        page.FeePercent=WorkspaceBookingRules.VenueOfferServiceFeeRate;
        return page;
    }

    public async Task SubmitOfferAsync(int actor,string stamp,VenueOfferForm form,CancellationToken ct)
    {
        Validator.ValidateObject(form,new ValidationContext(form),true);
        await RequireOwnerAsync(actor,stamp,ct);
        await using var tx=db.Database.CurrentTransaction is null?await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct):null;
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT Id FROM dbo.company_venue_requests WITH (UPDLOCK,HOLDLOCK) WHERE Id={form.RequestId}",ct);
        var req=await db.CompanyVenueRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==form.RequestId &&
            db.Companies.Any(c=>c.Id==x.CompanyId&&c.Status=="approved"),ct)??throw new UnauthorizedAccessException();
        if(req.WithdrawnAt.HasValue) throw new BookingRuleException("This event request has been withdrawn. You cannot send another offer.");
        if(req.BookingId.HasValue) throw new BookingRuleException("The company already accepted an offer.");
        if(!string.Equals(form.BriefVersion,BriefVersion(req),StringComparison.Ordinal))
            throw new DbUpdateConcurrencyException("The company updated this event brief. Check the latest details and re-enter your offer.");
        var space=await OwnerSpaces(actor).SingleOrDefaultAsync(x=>x.Id==form.SpaceId&&x.City==req.City,ct)??throw new UnauthorizedAccessException();
        if(await db.CompanyVenueOffers.AnyAsync(x=>x.RequestId==req.Id&&x.SpaceId==space.Id,ct))
            throw new BookingRuleException("You already sent an offer for this workspace.");
        if(form.UnitIds.Count is <1 or >20 || form.ServiceIds.Count>20 || form.UnitIds.Distinct().Count()!=form.UnitIds.Count ||
            form.ServiceIds.Distinct().Count()!=form.ServiceIds.Count) throw new BookingRuleException("Choose up to 20 distinct rooms and add-ons.");
        var booking=Booking(req,space.Id,form.UnitIds,form.ServiceIds);
        var rates=await WorkspaceBookingRules.RatesAsync(db,ct); WorkspaceBookingRules.ValidateSchedule(booking,space,rates.AdvanceDays);
        var units=await db.Units.AsNoTracking().Where(u=>u.SpaceId==space.Id && form.UnitIds.Contains(u.Id) && !u.IsBlocked && RoomTypes.Contains(u.UnitType)).ToListAsync(ct);
        Capacity(req,units,form.UnitIds.Count);
        var availability=await AvailabilityAsync(space.Id,req,ct);
        if(availability is null||units.Any(u=>!availability.Units.Any(x=>x.Id==u.Id&&x.Available)))
            throw new BookingRuleException("A selected room is not available for every day in the requested range.");
        var addons=availability.Addons.Where(a=>form.ServiceIds.Contains(a.Id)).ToArray();
        if(addons.Length!=form.ServiceIds.Count) throw new BookingRuleException("A selected service is not available.");
        var offerRates = rates with { UserFee = WorkspaceBookingRules.VenueOfferServiceFeeRate };
        var price=WorkspaceBookingRules.Calculate(space,units,booking,addons.Sum(x=>x.Price),offerRates,form.BasePrice);
        var hours=WorkspaceHours.Read(space.OpeningHours);
        var now=DateTime.UtcNow;
        var expires=new[]{now.AddHours(form.ValidHours),BookingTime.StartUtc(req.VisitDate,req.Starts??hours.Opens)}.Min();
        if(expires<=now) throw new BookingRuleException("The selected event start has passed.");
        db.CompanyVenueOffers.Add(new CompanyVenueOffer{RequestId=req.Id,SpaceId=space.Id,OwnerId=actor,UnitIds=JsonSerializer.Serialize(form.UnitIds),
            ServiceIds=JsonSerializer.Serialize(form.ServiceIds),Rooms=Clip(string.Join(", ",units.OrderBy(u=>u.Code).Select(u=>u.Name??u.Code)),1200),
            Addons=Clip(string.Join(", ",addons.Select(a=>a.Name)),1200),Included=form.Included?.Trim()??"",Capacity=units.Any()?units.Sum(x=>x.Capacity):0,
            Hours=hours.Canonical,BasePrice=price.Base,Fee=price.Service,ServiceFeeRate=offerRates.UserFee,AddonPrice=price.Addons,Commission=price.Commission,Total=price.Total,
            CreatedAt=now,ExpiresAt=expires});
        await db.SaveChangesAsync(ct); if(tx is not null) await tx.CommitAsync(ct);
    }

    public async Task<int> AcceptAsync(int actor,string stamp,int requestId,int offerId,CancellationToken ct)
    {
        var own=await CompanyAsync(actor,stamp,ct);
        await using var tx=db.Database.CurrentTransaction is null?await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct):null;
        // Exactly one accepted offer per request. Every day commits together with the award.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT Id FROM dbo.company_venue_requests WITH (UPDLOCK,HOLDLOCK) WHERE Id={requestId} AND CompanyId={own}",ct);
        var req=await db.CompanyVenueRequests.SingleOrDefaultAsync(x=>x.Id==requestId&&x.CompanyId==own,ct)??throw new UnauthorizedAccessException();
        if(req.WithdrawnAt.HasValue) throw new BookingRuleException("This event request has been withdrawn. No booking or invoice was created.");
        if(req.BookingId is int existing)
        {
            if(req.AcceptedOfferId==offerId) return existing;
            throw new BookingRuleException("Another offer has already been accepted for this request.");
        }
        var offer=await db.CompanyVenueOffers.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==offerId&&x.RequestId==req.Id,ct)??throw new UnauthorizedAccessException();
        if(offer.ExpiresAt<=DateTime.UtcNow) throw new BookingRuleException("This offer expired. Choose another active offer.");
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK,HOLDLOCK) WHERE id={actor}",ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.spaces WITH (UPDLOCK,HOLDLOCK) WHERE id={offer.SpaceId}",ct);
        var space=await OwnerSpaces(offer.OwnerId).SingleOrDefaultAsync(x=>x.Id==offer.SpaceId&&x.City==req.City,ct)??throw new BookingRuleException("This workspace no longer accepts this offer.");
        if(!await db.Users.AsNoTracking().AnyAsync(u=>u.Id==offer.OwnerId&&u.Role=="owner"&&u.Status=="active",ct))
            throw new BookingRuleException("The offer provider is no longer active.");
        var units=JsonSerializer.Deserialize<List<int>>(offer.UnitIds)!;
        var addons=JsonSerializer.Deserialize<List<int>>(offer.ServiceIds)!;
        var selected=await db.Units.AsNoTracking().Where(u=>u.SpaceId==space.Id&&units.Contains(u.Id)&&!u.IsBlocked&&RoomTypes.Contains(u.UnitType)).ToListAsync(ct);
        Capacity(req,selected,units.Count);
        // Preflight each day before creating any records; booking workflow checks again within these locks.
        var available=await AvailabilityAsync(space.Id,req,ct);
        if(available is null||selected.Any(u=>!available.Units.Any(a=>a.Id==u.Id&&a.Available)))
            throw new BookingRuleException("A room was taken or is unavailable on at least one event day. No days were booked.");
        var expected=new WorkspacePrice(offer.BasePrice,offer.Fee,offer.AddonPrice,offer.Commission,offer.Total);
        var ids=new List<int>();
        var ambient=db.Database.CurrentTransaction;
        var savepoint=tx is null && ambient?.SupportsSavepoints==true ? "VQ_"+Guid.NewGuid().ToString("N")[..20]:null;
        if(tx is null&&savepoint is null) throw new InvalidOperationException("Event quote acceptance requires transactional rollback.");
        if(savepoint is not null) await ambient!.CreateSavepointAsync(savepoint,ct);
        try
        {
            foreach(var day in EventDays(req))
            {
                var review=new WorkspaceBookingReview(Guid.NewGuid(),expected,true)
                    {ActorRole="company",ActorStamp=stamp,ExpectedHours=offer.Hours,ExpiresAt=offer.ExpiresAt,ApprovedCompanyOfferBase=offer.BasePrice,ApprovedCompanyOfferFeeRate=offer.ServiceFeeRate};
                var input=Booking(req,space.Id,units,addons); input.BookingDate=day;
                var booked=await bookings.CreateAsync(actor,input,ct,review);
                ids.Add(booked.Id);
            }
            req.AcceptedOfferId=offer.Id; req.BookingId=ids[0]; req.BookingIds=JsonSerializer.Serialize(ids);
            await db.SaveChangesAsync(ct); if(tx is not null) await tx.CommitAsync(ct);
            return ids[0];
        }
        catch
        {
            if(savepoint is not null){await ambient!.RollbackToSavepointAsync(savepoint,CancellationToken.None);db.ChangeTracker.Clear();}
            throw;
        }
    }

    private async Task<WorkspaceDetailsPage?> AvailabilityAsync(int spaceId,CompanyVenueRequest req,CancellationToken ct)
    {
        WorkspaceDetailsPage? combined=null;
        foreach(var day in EventDays(req))
        {
            var schedule=Schedule(req);schedule.Date=day;
            var availability=await directory.DetailsAsync(spaceId,schedule,ct);
            if(availability is null) return null;
            if(combined is null){combined=availability;continue;}
            var free=availability.Units.Where(x=>x.Available).Select(x=>x.Id).ToHashSet();
            if(!availability.ScheduleValid) { combined.ScheduleValid=false; combined.Error??=availability.Error; }
            combined.Units=combined.Units.Select(x=>x with {Available=x.Available&&free.Contains(x.Id)}).ToArray();
            var addons=availability.Addons.Select(x=>x.Id).ToHashSet();
            combined.Addons=combined.Addons.Where(x=>addons.Contains(x.Id)).ToArray();
        }
        return combined;
    }
    private static IEnumerable<DateOnly> EventDays(CompanyVenueRequest req)
        => Enumerable.Range(0,req.DayCount).Select(req.VisitDate.AddDays);

    private static void Capacity(CompanyVenueRequest req,List<Unit> units,int count)
    {
        if(count<1||units.Count!=count||req.SingleRoom&&(units.Count!=1||units[0].Capacity<req.People)||
            !req.SingleRoom&&units.Sum(x=>x.Capacity)<req.People)
            throw new BookingRuleException(req.SingleRoom?"Choose one available room with capacity for the entire group.":"Choose available rooms with enough combined capacity.");
    }
    private static string Clip(string s,int max)=>s.Length<=max?s:s[..max];
    private static WorkspaceSchedule Schedule(CompanyVenueRequest req)=>new(){Date=req.VisitDate,DurationType=req.Starts.HasValue?"hourly":"daily",StartTime=req.Starts,EndTime=req.Ends};
    private static CreateBookingRequest Booking(CompanyVenueRequest req,int space,List<int> units,List<int> services)=>
        new(){CompanyId=req.CompanyId,PersonalBooking=false,SpaceId=space,BookingDate=req.VisitDate,DurationType=req.Starts.HasValue?"hourly":"daily",
            StartTime=req.Starts,EndTime=req.Ends,UnitIds=units,ServiceIds=services,People=req.People};
}
