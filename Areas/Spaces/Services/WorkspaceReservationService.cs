using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Spaces.Services;

public sealed class WorkspaceReservationService(NexusDbContext db, WorkspaceDirectoryService directory, IDataProtectionProvider protection, LoyaltyService loyalty)
{
    private readonly IDataProtector quotes = protection.CreateProtector("Nexus.WorkspaceReservation.v1");

    public async Task<WorkspaceReviewPage> ReviewAsync(int userId, string stamp, WorkspaceSelection selection, CancellationToken ct, string role = "user", int? companyId = null)
    {
        Validator.ValidateObject(selection, new ValidationContext(selection), true);
        if (role is not ("user" or "company")) throw new BookingRuleException("Use a member or approved company account to reserve a workspace.");
        var actor = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId && u.Role == role && u.Status == "active" && u.SecurityStamp == stamp, ct)
            ?? throw new BookingRuleException("Sign in with an active account before reviewing a reservation.");
        if (role == "company" && (!companyId.HasValue || actor.CompanyId != companyId || !await db.Companies.AnyAsync(c => c.Id == companyId && c.Status == "approved", ct)))
            throw new BookingRuleException("An approved linked company is required for company bookings.");
        var request = selection.Request();
        if (role == "company") { request.PersonalBooking = false; request.CompanyId = companyId; }
        var space = await directory.Active.SingleOrDefaultAsync(x => x.Id == selection.SpaceId, ct) ?? throw new BookingRuleException("This workspace is not available.");
        var rates = await WorkspaceBookingRules.RatesAsync(db, ct); WorkspaceBookingRules.ValidateSchedule(request, space, rates.AdvanceDays);
        var units = await db.Units.AsNoTracking().Where(x => x.SpaceId == space.Id && selection.UnitIds.Contains(x.Id) && !x.IsBlocked).ToListAsync(ct);
        if (units.Count != selection.UnitIds.Count || selection.People > units.Sum(x => x.Capacity)) throw new BookingRuleException("Choose available units with enough capacity for your group.");
        var page = await directory.DetailsAsync(space.Id, new() { Date = selection.BookingDate, DurationType = selection.DurationType, StartTime = selection.StartTime, EndTime = selection.EndTime }, ct);
        if (page is null || units.Any(u => !page.Units.Any(x => x.Id == u.Id && x.Available))) throw new BookingRuleException("A selected desk or room is no longer available. Refresh availability and choose again.");
        var addons = page.Addons.Where(x => selection.ServiceIds.Contains(x.Id)).ToArray();
        if (addons.Length != selection.ServiceIds.Count) throw new BookingRuleException("One or more add-on services are unavailable.");
        var price = WorkspaceBookingRules.Calculate(space, units, request, addons.Sum(x => x.Price), rates);
        var offerCode = role=="company" ? selection.OfferCode?.Trim().ToUpperInvariant() : null;
        if(!string.IsNullOrWhiteSpace(offerCode))
        {
            try {
                var offer=await loyalty.PreviewCompanyAsync(userId,companyId!.Value,offerCode,"space",price.Total,price.Base+price.Addons-price.Commission,space.Id,null,ct);
                price=price with {Total=offer.PayableAmount,Discount=offer.Discount};
            } catch(LoyaltyRuleException ex){throw new BookingRuleException(ex.Message);}
        }
        var review = new WorkspaceReviewPage
        {
            OfferCode=offerCode, SpaceId = space.Id, Name = space.Name, Location = space.Area + " · " + space.City, Request = request, Price = price,
            Units = units.Select(x => x.Name ?? x.Code).ToArray(), Addons = addons.Select(x => x.Name).ToArray(), Instant = space.InstantApproval, Title = "Review your reservation"
        };
        review.Token = quotes.Protect(JsonSerializer.Serialize(new Quote(userId, role, stamp, Guid.NewGuid(), request, price, space.InstantApproval, DateTime.UtcNow.AddMinutes(5), WorkspaceHours.Read(space.OpeningHours).Canonical,offerCode)));
        return review;
    }

    public (CreateBookingRequest Request, WorkspaceBookingReview Review) Read(string token, int userId, string stamp, string role = "user", int? companyId = null)
    {
        try
        {
            var quote = JsonSerializer.Deserialize<Quote>(quotes.Unprotect(token));
            if (quote is null || quote.UserId != userId || quote.Stamp != stamp || quote.Expires <= DateTime.UtcNow || quote.Role != role || quote.RequestId == Guid.Empty || (role == "user" ? !quote.Request.PersonalBooking || quote.Request.CompanyId is not null : role != "company" || quote.Request.PersonalBooking || !companyId.HasValue || quote.Request.CompanyId != companyId))
                throw new CryptographicException();
            return (quote.Request, new WorkspaceBookingReview(quote.RequestId, quote.Price, quote.Instant) { ActorRole = role, ActorStamp = stamp, ExpiresAt = quote.Expires, ExpectedHours=quote.Hours, OfferCode=quote.OfferCode });
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or ArgumentException)
        { throw new DbUpdateConcurrencyException("This reservation review expired or changed. Choose your units and review again."); }
    }

    private sealed record Quote(int UserId, string Role, string Stamp, Guid RequestId, CreateBookingRequest Request, WorkspacePrice Price, bool Instant, DateTime Expires, string? Hours=null,string? OfferCode=null);
}
