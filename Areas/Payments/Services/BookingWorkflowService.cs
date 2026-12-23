using System.Data;
using System.Globalization;
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Services;

public class BookingWorkflowService(NexusDbContext dbContext, LoyaltyService loyalty) : IBookingWorkflowService
{
    public async Task<BookingResponse> CreateAsync(int userId, CreateBookingRequest request, CancellationToken cancellationToken, WorkspaceBookingReview? review = null)
    {
        Validator.ValidateObject(request, new ValidationContext(request), validateAllProperties: true);
        // A serializable transaction prevents two requests from reserving the same unit at once.
        await using var transaction = dbContext.Database.CurrentTransaction is null
            ? await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken) : null;
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK, HOLDLOCK) WHERE id = {userId}", cancellationToken);
        var user = await dbContext.Users.SingleOrDefaultAsync(item => item.Id == userId && item.Status == "active", cancellationToken)
            ?? throw new BookingRuleException("An active account is required to book a workspace.");
        if (user.Role is not ("user" or "company")) throw new BookingRuleException("Use a member or approved company account to reserve a workspace.");
        if (review is not null && ((review.ActorRole != null && review.ActorRole != user.Role) || (review.ActorStamp != null && review.ActorStamp != user.SecurityStamp)))
            throw new BookingRuleException("Your account changed. Sign in and review the reservation again.");
        if (request.PersonalBooking && (user.Role != "user" || request.CompanyId.HasValue)) throw new BookingRuleException("Personal bookings require a member account.");
        if (user.Role == "company" && (review?.ActorRole != "company" || review.ActorStamp is null || !user.CompanyId.HasValue || request.CompanyId != user.CompanyId))
            throw new BookingRuleException("Review company bookings from the protected company booking page.");
        var companyId = request.PersonalBooking ? null : await GetApprovedCompanyIdAsync(user.Id, user.CompanyId, request.CompanyId, cancellationToken);
        if (user.Role == "company" && !companyId.HasValue) throw new BookingRuleException("An approved company is required for company bookings.");
        if (review is not null)
        {
            var existing = await dbContext.Bookings.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == userId && x.RequestId == review.RequestId, cancellationToken);
            if (existing is not null)
            {
                if (existing.CompanyId != companyId || existing.SpaceId != request.SpaceId) throw new BookingRuleException("This reservation request was already used. Review a new selection.");
                if (transaction is not null) await transaction.CommitAsync(cancellationToken);
                return ToResponse(existing);
            }
        }
        var isCompanyBooking = companyId.HasValue;
        if (await NEXUS_Masterpiece_Orange.Areas.Common.Services.PlatformAvailability.ReservationsPausedAsync(dbContext,cancellationToken))
            throw new BookingRuleException("New reservations are temporarily paused. Existing bookings remain available.");


        // Serialize reservations for one workspace before checking overlapping units.
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.spaces WITH (UPDLOCK, HOLDLOCK) WHERE id = {request.SpaceId}", cancellationToken);
        var space = await dbContext.Spaces.SingleOrDefaultAsync(item => item.Id == request.SpaceId && item.Status == "active" &&
                dbContext.Users.Any(owner => owner.Id == item.OwnerId && owner.Status == "active" && (owner.Role == "owner" || owner.Role == "admin")), cancellationToken)
            ?? throw new BookingRuleException("This workspace is not available.");
        var unitIds = request.UnitIds.Distinct().ToArray();
        if (unitIds.Length != request.UnitIds.Count)
            throw new BookingRuleException("Choose each desk or room only once.");

        var units = await dbContext.Units
            .Where(item => item.SpaceId == space.Id && unitIds.Contains(item.Id) && !item.IsBlocked)
            .ToListAsync(cancellationToken);
        if (units.Count != unitIds.Length)
            throw new BookingRuleException("One or more selected desks are unavailable.");

        var rates = await WorkspaceBookingRules.RatesAsync(dbContext, cancellationToken);
        WorkspaceBookingRules.ValidateSchedule(request, space, rates.AdvanceDays);

        if (request.People.HasValue && request.People.Value > units.Sum(item => item.Capacity))
            throw new BookingRuleException("The selected desks do not have enough capacity.");

        await EnsureUnitsAreFreeAsync(unitIds, request, cancellationToken);
        var services = await GetAddonPricesAsync(space.Id, request.ServiceIds, cancellationToken);
        var waterId = await dbContext.Services.AsNoTracking().Where(item => item.Code == WorkspaceBookingRules.ComplimentaryWaterCode)
            .Select(item => item.Id).SingleAsync(cancellationToken);
        services.Add((waterId, 0m));
        var offeredBase = review?.ApprovedCompanyOfferBase;
        if (offeredBase.HasValue && (!isCompanyBooking || user.Role != "company" || dbContext.Database.CurrentTransaction?.GetDbTransaction().IsolationLevel != IsolationLevel.Serializable))
            throw new BookingRuleException("An owner-approved offer must be accepted from the company quote flow.");
        // Awarded offers carry the quoted rate into the booking. Pre-change quotes have
        // no stored rate, so keep their quoted fee rather than repricing them at award.
        var feeRate = offeredBase.HasValue ? review!.ApprovedCompanyOfferFeeRate : rates.UserFee;
        var bookingRates = rates with { UserFee = feeRate ?? rates.UserFee };
        var legacyVenueOfferFee = offeredBase.HasValue && feeRate is null ? review!.Price.Service : (decimal?)null;
        var price = WorkspaceBookingRules.Calculate(space, units, request, services.Sum(item => item.Price), bookingRates, offeredBase, legacyVenueOfferFee);
        var hours=WorkspaceHours.Read(space.OpeningHours);
        var originalPrice=price;
        var offerCode=review?.OfferCode;
        if(!string.IsNullOrWhiteSpace(offerCode))
        {
            if(!isCompanyBooking || user.Role!="company" || offeredBase.HasValue)throw new BookingRuleException("Promotion codes apply to regular company bookings only.");
            try{
                var offer=await loyalty.PreviewCompanyAsync(userId,companyId!.Value,offerCode,"space",price.Total,price.Base+price.Addons-price.Commission,space.Id,null,cancellationToken);
                price=price with {Total=offer.PayableAmount,Discount=offer.Discount};
            }catch(LoyaltyRuleException ex){throw new BookingRuleException(ex.Message);}
        }
        review?.Check(price, space.InstantApproval || offeredBase.HasValue,hours.Canonical);
        var instant = space.InstantApproval || offeredBase.HasValue;
        var now = DateTime.UtcNow;
        var reviewHours=await BookingReviewExpiryService.HoursAsync(dbContext,cancellationToken);
        var booking = new Booking
        {
            UserId = user.Id,
            RequestId = review?.RequestId,
            CompanyId = companyId,
            BookedBy = isCompanyBooking ? user.Name : null,
            Payer = isCompanyBooking ? "company" : "user",
            SpaceId = space.Id,
            BookingDate = request.BookingDate,
            DurationType = request.DurationType,
            StartTime = request.DurationType=="daily"?hours.Opens:request.StartTime,
            EndTime = request.DurationType=="daily"?hours.DailyEnd:request.EndTime,
            People = request.People,
            Status = instant ? "approved" : "pending",
            BaseFee = price.Base,
            ServiceFee = price.Service,
            ServiceFeeRate = feeRate,
            AddonsFee = price.Addons,
            TotalFee = originalPrice.Total,
            OwnerCommission = price.Commission,
            PaymentStatus = isCompanyBooking && instant ? "invoiced" : "unpaid",
            PaymentMethod = isCompanyBooking ? "invoice" : null,
            ApprovedAt = instant ? now : null,
            ReviewBy = instant?null:new[]{now.AddHours(reviewHours),BookingTime.StartUtc(request.BookingDate,request.DurationType=="daily"?hours.Opens:request.StartTime)}.Min(),
            PayBy = instant ? new[] { now.AddHours(rates.PaymentHours), BookingTime.StartUtc(request.BookingDate, request.DurationType == "hourly" ? request.StartTime : hours.Opens) }.Min() : null
        };

        dbContext.Bookings.Add(booking);
        await dbContext.SaveChangesAsync(cancellationToken);
        if(!string.IsNullOrWhiteSpace(offerCode))
        {
            try{var applied=await loyalty.ApplyToBookingAsync(userId,booking,offerCode,cancellationToken);
                if(applied?.Discount!=price.Discount||booking.TotalFee!=price.Total)throw new DbUpdateConcurrencyException("The promotion changed. Review again.");
            }catch(LoyaltyRuleException ex){throw new BookingRuleException(ex.Message);}
        }
        foreach (var unit in units)
            dbContext.BookingUnits.Add(new BookingUnit { BookingId = booking.Id, UnitId = unit.Id });
        foreach (var service in services)
            dbContext.BookingServices.Add(new BookingService { BookingId = booking.Id, ServiceId = service.ServiceId, Price = service.Price });

        // Issue an invoice immediately for instant approvals; manual approvals issue one later.
        if (isCompanyBooking && instant)
            await IssueCompanyInvoiceAsync(booking, space.Name, cancellationToken);

        // Keep the member and workspace owner informed of the new request.
        dbContext.Notifications.Add(new Notification
        {
            UserId = space.OwnerId,
            BookingId = booking.Id,
            Type = "request",
            Title = "New workspace request",
            Body = $"A customer requested {space.Name} for {request.BookingDate:yyyy-MM-dd}."
        });
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return ToResponse(booking);
    }

    public async Task<IReadOnlyList<BookingResponse>> GetMineAsync(int userId, CancellationToken cancellationToken)
    {
        // Every personal booking query is constrained by the signed-in UserId.
        var bookings = await dbContext.Bookings.AsNoTracking()
            .Where(item => item.UserId == userId)
            .OrderByDescending(item => item.CreatedAt)
            .ToListAsync(cancellationToken);
        return bookings.Select(ToResponse).ToArray();
    }

    public async Task<IReadOnlyList<BookingResponse>> GetOwnerQueueAsync(int ownerId, bool isAdmin, CancellationToken cancellationToken)
    {
        // Owners only see bookings for spaces they own; admins can review the full queue.
        var query = from booking in dbContext.Bookings.AsNoTracking()
                    join space in dbContext.Spaces.AsNoTracking() on booking.SpaceId equals space.Id
                    where booking.Status == "pending" && (isAdmin || space.OwnerId == ownerId)
                    orderby booking.CreatedAt
                    select booking;
        return (await query.ToListAsync(cancellationToken)).Select(ToResponse).ToArray();
    }

    public Task<BookingResponse?> ApproveAsync(int bookingId, int actorId, bool isAdmin, CancellationToken cancellationToken, byte[]? expectedVersion = null, string? expectedActorStamp = null) =>
        SetOwnerDecisionAsync(bookingId, actorId, isAdmin, true, cancellationToken, expectedVersion, expectedActorStamp);

    public Task<BookingResponse?> DeclineAsync(int bookingId, int actorId, bool isAdmin, CancellationToken cancellationToken, byte[]? expectedVersion = null, string? expectedActorStamp = null) =>
        SetOwnerDecisionAsync(bookingId, actorId, isAdmin, false, cancellationToken, expectedVersion, expectedActorStamp);

    private async Task<BookingResponse?> SetOwnerDecisionAsync(int bookingId, int actorId, bool isAdmin, bool approve, CancellationToken cancellationToken, byte[]? expectedVersion, string? expectedActorStamp)
    {
        // Lock the pending booking before reading it so simultaneous owner decisions cannot create duplicate invoices.
        await using var transaction = dbContext.Database.CurrentTransaction is null
            ? await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken) : null;
        await RequireOwnerActorAsync(actorId, isAdmin, expectedActorStamp, cancellationToken);
        var result = await (from booking in dbContext.Bookings
                            join space in dbContext.Spaces on booking.SpaceId equals space.Id
                            where booking.Id == bookingId && (isAdmin || space.OwnerId == actorId)
                            select new { Booking = booking, Space = space }).SingleOrDefaultAsync(cancellationToken);
        if (result is null || result.Booking.Status != "pending" || result.Booking.ReviewBy<=DateTime.UtcNow) return null;

        var bookingRecord = result.Booking;
        if (bookingRecord.PaymentStatus != "unpaid") throw new BookingRuleException("This pending request has a payment attached. Contact support before changing it.");
        if (expectedVersion is not null && !bookingRecord.RowVersion.SequenceEqual(expectedVersion))
            throw new DbUpdateConcurrencyException("This booking changed. Refresh before confirming again.");
        var now = DateTime.UtcNow;
        var start = BookingTime.StartUtc(bookingRecord.BookingDate, bookingRecord.StartTime);
        if (approve && (start <= now || result.Space.Status != "active" ||
            !await dbContext.Users.AnyAsync(x => x.Id == result.Space.OwnerId && x.Status == "active" && (x.Role == "owner" || x.Role == "admin"), cancellationToken))) return null;
        var previousStatus = bookingRecord.Status;
        bookingRecord.Status = approve ? "approved" : "cancelled";
        AddStatusAudit(bookingRecord.Id, actorId, previousStatus, bookingRecord.Status);
        if (approve)
        {
            var rates = await WorkspaceBookingRules.RatesAsync(dbContext, cancellationToken);
            bookingRecord.ApprovedAt = now;
            bookingRecord.PayBy = new[] { now.AddHours(rates.PaymentHours), start }.Min();
            if (bookingRecord.CompanyId.HasValue)
                await IssueCompanyInvoiceAsync(bookingRecord, result.Space.Name, cancellationToken);
        }
        else if(bookingRecord.CompanyId.HasValue) await loyalty.ReleaseUseAsync(bookingRecord.Id,null,true,cancellationToken);
        dbContext.Notifications.Add(new Notification
        {
            UserId = bookingRecord.UserId,
            BookingId = bookingRecord.Id,
            Type = approve ? "approved" : "declined",
            Title = approve ? "Workspace request approved" : "Workspace request declined",
            Body = approve ? $"Your request for {result.Space.Name} is ready for payment." : $"Your request for {result.Space.Name} was declined."
        });
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return ToResponse(bookingRecord);
    }

    public async Task<BookingResponse?> PayFromWalletAsync(int bookingId, int userId, CancellationToken cancellationToken, string? couponCode = null, BookingActionReview? review = null)
    {
        // Balance check and debit happen in one transaction to prevent double spending.
        // Reuse an outer checkout transaction so funding and booking confirmation are atomic.
        await using var transaction = dbContext.Database.CurrentTransaction is null
            ? await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken) : null;
        var booking = await dbContext.Bookings.SingleOrDefaultAsync(
            item => item.Id == bookingId && item.UserId == userId, cancellationToken);
        if (booking is null) return null;
        review?.Check(booking.RowVersion, booking.TotalFee);
        if (booking.CompanyId.HasValue)
            throw new BookingRuleException("Company bookings are paid through their invoice, not the member wallet.");
        if (booking.Status != "approved" || booking.PaymentStatus != "unpaid" || (booking.PayBy.HasValue && booking.PayBy <= DateTime.UtcNow)) return null;
        if (BookingTime.StartUtc(booking.BookingDate, booking.StartTime) <= DateTime.UtcNow)
            throw new BookingRuleException("This booking has already started. Payment is no longer available.");
        try { var applied = await loyalty.ApplyToBookingAsync(userId, booking, couponCode, cancellationToken); review?.CheckOffer(applied); }
        catch (DbUpdateConcurrencyException) { throw; }
        catch (InvalidOperationException exception) { throw new BookingRuleException(exception.Message); }

        var balance = await dbContext.WalletTransactions
            .Where(item => item.UserId == userId)
            .SumAsync(item => (decimal?)item.Amount, cancellationToken) ?? 0m;
        if (balance < booking.TotalFee)
            throw new BookingRuleException("There is not enough money in the wallet.");

        dbContext.WalletTransactions.Add(new WalletTransaction
        {
            UserId = userId,
            BookingId = booking.Id,
            Type = "booking",
            Amount = -booking.TotalFee,
            Method = "wallet",
            Description = "Workspace booking payment"
        });
        var previousStatus = booking.Status;
        booking.Status = "confirmed";
        AddStatusAudit(booking.Id, userId, previousStatus, booking.Status);
        booking.PaymentStatus = "paid";
        booking.PaymentMethod = "wallet";
        booking.PaidAt = DateTime.UtcNow;
        dbContext.Notifications.Add(new Notification
        {
            UserId = (await dbContext.Spaces.SingleAsync(item => item.Id == booking.SpaceId, cancellationToken)).OwnerId,
            BookingId = booking.Id,
            Type = "paid",
            Title = "Workspace booking paid",
            Body = "A member has paid for the booking."
        });
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return ToResponse(booking);
    }

    public async Task<bool> CancelAsync(int bookingId, int userId, bool isAdmin, bool isOwner, CancellationToken cancellationToken, BookingActionReview? review = null, string? expectedActorStamp = null)
    {
        // A member can cancel only their own booking; admins may cancel any booking.
        await using var transaction = dbContext.Database.CurrentTransaction is null
            ? await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken) : null;
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK, HOLDLOCK) WHERE id={userId}", cancellationToken);
        var companyActor = await dbContext.Users.AnyAsync(u => u.Id == userId && u.Role == "company", cancellationToken);
        int? companyId = companyActor || review?.CompanyId is not null ? await CompanyCancellationGuard.RequireAsync(dbContext, userId, review, cancellationToken) : null;
        if (companyId.HasValue)
            await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.bookings WITH (UPDLOCK, HOLDLOCK) WHERE id={bookingId}", cancellationToken);
        if (expectedActorStamp is not null) await RequireOwnerActorAsync(userId, isAdmin, expectedActorStamp, cancellationToken);
        var booking = await dbContext.Bookings.SingleOrDefaultAsync(item => item.Id == bookingId &&
            (companyId.HasValue ? item.CompanyId == companyId && item.Payer == "company" : isAdmin || item.UserId == userId || isOwner && dbContext.Spaces.Any(space => space.Id == item.SpaceId && space.OwnerId == userId)), cancellationToken);
        if (booking is null || booking.Status is not ("pending" or "approved" or "confirmed")) return false;
        var providerCancellation = isOwner && await dbContext.Spaces.AnyAsync(space => space.Id == booking.SpaceId && space.OwnerId == userId, cancellationToken);
        var startsAt = BookingTime.StartUtc(booking.BookingDate, booking.StartTime);
        if (providerCancellation && booking.PaymentStatus == "paid" && BookingTime.HasEnded(booking))
            throw new BookingRuleException("This paid booking has ended. Contact support if a refund needs review.");
        if (!isAdmin && !providerCancellation && startsAt <= DateTime.UtcNow)
            throw new BookingRuleException("This booking has already started. Contact support if you need help.");
        var hours = await BookingTime.CancellationHoursAsync(dbContext, cancellationToken);
        var expectedPenalty = isAdmin || providerCancellation ? 0m : BookingTime.Penalty(booking.TotalFee, booking.PaymentStatus, startsAt, hours);
        review?.Check(booking.RowVersion, booking.TotalFee, expectedPenalty);

        if (booking.CompanyId.HasValue && booking.PaymentStatus == "paid")
            throw new BookingRuleException("Paid company bookings require an administrator to issue an invoice credit before cancellation.");

        if (booking.CompanyId.HasValue && booking.PaymentStatus == "invoiced")
        {
            // Remove the uncollected booking from its invoice; do not leave a cancelled service billed.
            var line = await dbContext.CompanyInvoiceLines.SingleOrDefaultAsync(item => item.BookingId == booking.Id, cancellationToken);
            if (line is not null)
            {
                var invoice = await dbContext.CompanyInvoices.SingleAsync(item => item.Id == line.InvoiceId, cancellationToken);
                if (invoice.CompanyId != booking.CompanyId) throw new BookingRuleException("The invoice requires administrator review before cancellation.");
                var awaitingPayment = await dbContext.PaymentAttempts.AnyAsync(
                    item => item.InvoiceId == invoice.Id && item.Status == "pending", cancellationToken);
                if (awaitingPayment) throw new BookingRuleException("An invoice transfer is under review; try cancelling after it is resolved.");
                if (invoice.Status == "paid")
                    throw new BookingRuleException("Paid company invoices require an administrator credit before cancellation.");
                dbContext.CompanyInvoiceLines.Remove(line);
                await dbContext.SaveChangesAsync(cancellationToken);
                var remainingTotal = await dbContext.CompanyInvoiceLines.Where(item => item.InvoiceId == invoice.Id)
                    .SumAsync(item => (decimal?)item.Amount, cancellationToken) ?? 0m;
                invoice.Total = remainingTotal;
                if (remainingTotal == 0) invoice.Status = "cancelled";
            }
        }

        if (booking.PaymentStatus == "paid")
        {
            var penalty = expectedPenalty;
            booking.CancelPenalty = penalty;
            booking.CancellationReason = penalty > 0 ? "late" : null;
            booking.PaymentStatus = penalty > 0 ? "paid" : "refunded";
            dbContext.WalletTransactions.Add(new WalletTransaction
            {
                UserId = booking.UserId,
                BookingId = booking.Id,
                Type = "refund",
                Amount = booking.TotalFee - penalty,
                Method = "wallet",
                Description = "Workspace booking cancellation refund"
            });
            await loyalty.ReleaseUseAsync(booking.Id, null, penalty == 0, cancellationToken);
            dbContext.Notifications.Add(new Notification
            {
                UserId = booking.UserId,
                BookingId = booking.Id,
                Type = "cancelled",
                Title = "Booking cancelled",
                Body = penalty == 0 ? "Your booking was cancelled and the full payment was returned to your wallet." : "Your booking was cancelled; the late-cancellation fee was kept."
            });
        }

        var previousStatus = booking.Status;
        booking.Status = "cancelled";
        AddStatusAudit(booking.Id, userId, previousStatus, booking.Status);
        if (booking.CompanyId.HasValue) { booking.PaymentStatus = "unpaid"; await loyalty.ReleaseUseAsync(booking.Id,null,true,cancellationToken); }
        if (booking.PaymentStatus != "paid" && booking.PaymentStatus != "refunded")
            dbContext.Notifications.Add(new Notification { UserId = booking.UserId, BookingId = booking.Id, Type = "cancelled", Title = "Booking cancelled", Body = "Your workspace request was cancelled. No wallet payment was taken." });
        await dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return true;
    }

    // Record a no-show after a paid workspace booking has ended.
    public async Task<bool> MarkNoShowAsync(int bookingId, int actorId, bool isAdmin, CancellationToken ct, BookingActionReview? review = null, string? expectedActorStamp = null)
    {
        await using var tx = dbContext.Database.CurrentTransaction is null
            ? await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        await RequireOwnerActorAsync(actorId, isAdmin, expectedActorStamp, ct);
        var booking = await dbContext.Bookings.SingleOrDefaultAsync(item => item.Id == bookingId &&
            (isAdmin || dbContext.Spaces.Any(space => space.Id == item.SpaceId && space.OwnerId == actorId)), ct);
        if (booking is null || booking.Status is not ("confirmed" or "completed")) return false;
        if (booking.CompanyId.HasValue || booking.PaymentStatus != "paid" || booking.PaymentMethod != "wallet")
            throw new BookingRuleException("No-show fees can only be applied to paid member wallet bookings.");

        if (!BookingTime.HasEnded(booking)) throw new BookingRuleException("The booking must finish before it can be marked as a no-show.");
        if (!isAdmin && (BookingTime.JordanNow > BookingTime.EndLocal(booking).AddHours(24) ||
            await dbContext.Reviews.AnyAsync(r => r.BookingId == booking.Id && r.AuthorId == booking.UserId, ct)))
            throw new BookingRuleException("No-show changes require support review after 24 hours or once the guest has reviewed the booking.");
        var retained = Math.Round(booking.TotalFee * 0.5m, 2);
        review?.Check(booking.RowVersion, booking.TotalFee, retained);
        var previousStatus = booking.Status;
        booking.Status = "cancelled";
        AddStatusAudit(booking.Id, actorId, previousStatus, booking.Status);
        booking.PaymentStatus = "paid";
        booking.CancelPenalty = retained;
        booking.CancellationReason = "noshow";
        dbContext.WalletTransactions.Add(new WalletTransaction
        {
            UserId = booking.UserId,
            BookingId = booking.Id,
            Type = "refund",
            Amount = booking.TotalFee - retained,
            Method = "wallet",
            Description = "Partial refund for workspace no-show"
        });
        await loyalty.ReleaseUseAsync(booking.Id, null, fullyRefunded: false, ct);
        dbContext.Notifications.Add(new Notification
        {
            UserId = booking.UserId,
            BookingId = booking.Id,
            Type = "cancelled",
            Title = "Workspace booking marked as no-show",
            Body = "Half of the booking fee was returned to your wallet; the no-show fee was retained."
        });
        await dbContext.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return true;
    }

    private async Task RequireOwnerActorAsync(int actorId, bool isAdmin, string? stamp, CancellationToken ct)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK, HOLDLOCK) WHERE id={actorId}", ct);
        var role = isAdmin ? "admin" : "owner";
        if (!await dbContext.Users.AnyAsync(u => u.Id == actorId && u.Role == role && u.Status == "active" && (stamp == null || u.SecurityStamp == stamp), ct))
            throw new BookingRuleException("Your account is no longer authorised for this action. Sign in again.");
    }

    private async Task EnsureUnitsAreFreeAsync(int[] unitIds, CreateBookingRequest request, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var currentBookings = await (
            from bookingUnit in dbContext.BookingUnits.AsNoTracking()
            join booking in dbContext.Bookings.AsNoTracking() on bookingUnit.BookingId equals booking.Id
            where unitIds.Contains(bookingUnit.UnitId)
                && booking.BookingDate == request.BookingDate
                && booking.Status != "cancelled"
                && !(booking.Status=="pending"&&booking.ReviewBy!=null&&booking.ReviewBy<=now)
                && !(booking.Status == "approved" && booking.PayBy.HasValue && booking.PayBy.Value <= now)
            select new { booking.DurationType, booking.StartTime, booking.EndTime })
            .ToListAsync(cancellationToken);

        foreach (var existing in currentBookings)
        {
            var overlaps = request.DurationType == "daily" || existing.DurationType == "daily" ||
                (existing.StartTime.HasValue && existing.EndTime.HasValue && request.StartTime.HasValue && request.EndTime.HasValue &&
                 request.StartTime.Value < existing.EndTime.Value && request.EndTime.Value > existing.StartTime.Value);
            if (overlaps) throw new BookingRuleException("One of the selected desks is already booked for that time.");
        }
    }

    private async Task<List<(int ServiceId, decimal Price)>> GetAddonPricesAsync(int spaceId, List<int> requestedIds, CancellationToken cancellationToken)
    {
        var ids = requestedIds.Distinct().ToArray();
        if (ids.Length != requestedIds.Count) throw new BookingRuleException("Choose each add-on only once.");
        if (ids.Length == 0) return [];

        var prices = await (from spaceService in dbContext.SpaceServices.AsNoTracking()
                            join service in dbContext.Services.AsNoTracking() on spaceService.ServiceId equals service.Id
                            where spaceService.SpaceId == spaceId && ids.Contains(spaceService.ServiceId) && service.Kind == "addon" && service.Code != WorkspaceBookingRules.ComplimentaryWaterCode
                            select new { spaceService.ServiceId, spaceService.Price })
            .ToListAsync(cancellationToken);
        if (prices.Count != ids.Length) throw new BookingRuleException("One or more add-on services are unavailable.");
        return prices.Select(item => (item.ServiceId, item.Price)).ToList();
    }

    private async Task<decimal> GetRateAsync(string key, decimal fallback, CancellationToken cancellationToken)
    {
        var value = await dbContext.Settings.AsNoTracking().Where(item => item.Name == key)
            .Select(item => item.Value).SingleOrDefaultAsync(cancellationToken);
        return decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var rate) && rate >= 0
            ? rate
            : fallback;
    }

    private async Task<int?> GetApprovedCompanyIdAsync(int userId, int? linkedCompanyId, int? requestedCompanyId, CancellationToken ct)
    {
        // Resolve billing only from a verified company linked to this user or their employee membership.
        var memberIds = await dbContext.CompanyMembers.Where(item => item.UserId == userId)
            .Select(item => item.CompanyId).ToListAsync(ct);
        var allowed = memberIds.Concat(linkedCompanyId.HasValue ? [linkedCompanyId.Value] : []).Distinct().ToArray();
        allowed = await dbContext.Companies.Where(item => allowed.Contains(item.Id) && item.Status == "approved")
            .Select(item => item.Id).ToArrayAsync(ct);
        if (requestedCompanyId.HasValue)
            return allowed.Contains(requestedCompanyId.Value) ? requestedCompanyId : throw new BookingRuleException("You cannot book for this company.");
        if (allowed.Length > 1) throw new BookingRuleException("Choose which approved company should receive the invoice.");
        return allowed.SingleOrDefault() is var companyId && companyId != 0 ? companyId : null;
    }

    private async Task IssueCompanyInvoiceAsync(Booking booking, string spaceName, CancellationToken ct)
    {
        if (!booking.CompanyId.HasValue) return;
        booking.PaymentStatus = "invoiced";
        booking.PaymentMethod = "invoice";
        var now = DateTime.UtcNow;
        var companyId = booking.CompanyId.Value;
        var invoice = new CompanyInvoice
        {
            CompanyId = companyId,
            InvoiceNumber = $"NX-{companyId}-{booking.Id}",
            PeriodStart = booking.BookingDate,
            PeriodEnd = booking.BookingDate.AddDays(1),
            Currency = "JOD",
            Total = booking.TotalFee,
            Status = "issued",
            IssuedAt = now,
            DueAt = now.AddDays(30),
            CreatedAt = now
        };
        dbContext.CompanyInvoices.Add(invoice);
        await dbContext.SaveChangesAsync(ct);
        dbContext.CompanyInvoiceLines.Add(new CompanyInvoiceLine
        {
            InvoiceId = invoice.Id,
            BookingId = booking.Id,
            Description = $"Workspace booking: {spaceName} on {booking.BookingDate:yyyy-MM-dd}"+(booking.DiscountAmount>0?$" (promotion −{booking.DiscountAmount:0.00} JOD)":""),
            Amount = booking.TotalFee
        });
        await dbContext.SaveChangesAsync(ct);
    }

    private static decimal GetHours(TimeOnly? start, TimeOnly? end) =>
        start.HasValue && end.HasValue && end > start ? (decimal)(end.Value - start.Value).TotalHours : 0m;

    private static DateOnly GetJordanDate(DateTime utc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman")));

    private static DateTime GetJordanDateTime(DateOnly date, TimeOnly time) =>
        TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(time), TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman"));

    // Preserve the status-change audit that the reviewed SQL trigger wrote for bookings.
    private void AddStatusAudit(int bookingId, int? actorId, string previousStatus, string currentStatus)
    {
        if (previousStatus == currentStatus) return;
        dbContext.AuditLog.Add(new AuditLog
        {
            ActorId = actorId,
            Action = "Booking status changed",
            Detail = $"Booking {bookingId}: {previousStatus} -> {currentStatus}"
        });
    }

    private static BookingResponse ToResponse(Booking item) => new(
        item.Id, item.SpaceId, item.BookingDate, item.Status, item.PaymentStatus,
        item.BaseFee, item.ServiceFee, item.AddonsFee, item.TotalFee, item.PayBy, item.CancelPenalty, item.CancellationReason);
}

public class BookingRuleException(string message) : Exception(message);
