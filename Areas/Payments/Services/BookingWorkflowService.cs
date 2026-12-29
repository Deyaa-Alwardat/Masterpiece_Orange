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
            NoShowRecoveryEligible = true,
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
                    orderby booking.CreatedAt descending, booking.Id descending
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
        if (booking.NoShowRecoveredAt.HasValue && !isAdmin && !providerCancellation)
            throw new BookingRuleException("A recovered paid reservation cannot be cancelled again from your account. Contact support.");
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

    // Attendance is reported explicitly by the assigned owner or administrator.
    // No debit/refund is made on report; the member or company receives 24 hours to move the paid booking.
    public async Task<bool> MarkNoShowAsync(int bookingId, int actorId, bool isAdmin, CancellationToken ct, BookingActionReview? review = null, string? expectedActorStamp = null)
    {
        await using var tx = dbContext.Database.CurrentTransaction is null
            ? await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        await RequireOwnerActorAsync(actorId, isAdmin, expectedActorStamp, ct);
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.bookings WITH (UPDLOCK,HOLDLOCK) WHERE id={bookingId}", ct);
        var booking = await dbContext.Bookings.SingleOrDefaultAsync(item => item.Id == bookingId &&
            (isAdmin || dbContext.Spaces.Any(space => space.Id == item.SpaceId && space.OwnerId == actorId)), ct);
        if (booking is null || booking.Status != "confirmed") return false;
        if (review is null || expectedActorStamp is null) throw new BookingRuleException("Review and confirm attendance in the protected reservation page.");
        if (!booking.NoShowRecoveryEligible || booking.NoShowRecoveredAt.HasValue || booking.NoShowDeadline.HasValue)
            throw new BookingRuleException("This booking needs support review; automatic recovery is available once per eligible payment.");
        var isCompany = booking.CompanyId.HasValue && booking.Payer == "company";
        if (isCompany)
        {
            if (booking.PaymentStatus != "paid" || booking.TotalFee <= 0)
                throw new BookingRuleException("No-show recovery is only available to paid bookings.");
        }
        else if (booking.CompanyId.HasValue || booking.Payer != "user" || booking.PaymentStatus != "paid" || booking.PaymentMethod != "wallet" || booking.TotalFee <= 0)
        {
            throw new BookingRuleException("No-show recovery is only available to paid personal wallet or paid company bookings.");
        }
        var now = DateTime.UtcNow;
        var ended = BookingTime.EndLocal(booking);
        if (ended > BookingTime.JordanNow || BookingTime.JordanNow >= ended.AddHours(24))
            throw new BookingRuleException("Record attendance after the booking ends and within 24 hours; later changes require support review.");
        if (await dbContext.Reviews.AnyAsync(r => r.BookingId == booking.Id, ct) ||
            await dbContext.PointsLedger.AnyAsync(r => r.BookingId == booking.Id && r.Reason == "earn", ct) ||
            await dbContext.ServiceRequests.AnyAsync(r => r.BookingId == booking.Id, ct))
            throw new BookingRuleException("The booking has evidence of activity and needs support review before a no-show can be recorded.");
        if (isCompany) await RequireVerifiedCompanyInvoicePaymentAsync(booking, ct);
        else await RequireVerifiedWalletPaymentAsync(booking, ct);
        var retained = Math.Round(booking.TotalFee * .5m, 2);
        var refund = booking.TotalFee - retained;
        review.Check(booking.RowVersion, booking.TotalFee, retained);
        booking.NoShowDeadline = now.AddHours(24);
        booking.Status = "no_show_grace";
        AddStatusAudit(booking.Id, actorId, "confirmed", booking.Status);
        dbContext.AuditLog.Add(new AuditLog { ActorId = actorId, Action = "Workspace no-show recovery opened",
            Detail = $"Booking {booking.Id} ({(isCompany ? "company" : "user")}): explicit no-show report; recovery deadline {booking.NoShowDeadline:O}; no payment adjustment yet." });
        var deadline = TimeZoneInfo.ConvertTimeFromUtc(booking.NoShowDeadline.Value, BookingTime.Jordan);
        var outcomeText = isCompany
            ? $"If no replacement is confirmed, {retained:0.00} JOD is retained and a refund request for {refund:0.00} JOD is sent to Admin/Finance."
            : $"If no replacement is confirmed, {retained:0.00} JOD is retained and {refund:0.00} JOD returns to your wallet.";
        dbContext.Notifications.Add(new Notification
        {
            UserId = booking.UserId, BookingId = booking.Id, Type = "request",
            Title = "Missed workspace booking: choose a new time",
            Body = $"Choose a replacement slot by {deadline:yyyy-MM-dd HH:mm} (Amman) at no additional charge. {outcomeText}",
            Href = isCompany ? $"/Companies/Bookings/Details/{booking.Id}?kind=spaces" : $"/Users/Bookings/Details/{booking.Id}?kind=spaces"
        });
        await dbContext.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return true;
    }

    public async Task<bool> RecoverNoShowAsync(int bookingId, int userId, string stamp, DateOnly date, TimeOnly? start, CancellationToken ct)
    {
        await using var tx = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK,HOLDLOCK) WHERE id={userId}", ct);
        var actor = await dbContext.Users.AsNoTracking()
            .Where(u => u.Id == userId && u.Status == "active" && u.SecurityStamp == stamp && (u.Role == "user" || u.Role == "company"))
            .Select(u => new { u.Id, u.Role, u.CompanyId })
            .SingleOrDefaultAsync(ct)
            ?? throw new BookingRuleException("Sign in again as the account that paid for this reservation.");
        var isCompany = actor.Role == "company";
        if (isCompany && (!actor.CompanyId.HasValue || !await dbContext.Companies.AnyAsync(c => c.Id == actor.CompanyId && c.Status == "approved", ct)))
            throw new BookingRuleException("An approved company account is required to renew this booking.");
        var spaceId = await dbContext.Bookings.AsNoTracking()
            .Where(b => b.Id == bookingId && (isCompany ? b.CompanyId == actor.CompanyId && b.Payer == "company" : b.UserId == userId && b.CompanyId == null))
            .Select(b => (int?)b.SpaceId).SingleOrDefaultAsync(ct);
        if (!spaceId.HasValue) return false;
        // Same workspace lock as ordinary booking creation; concurrent slot reservations cannot both succeed.
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.spaces WITH (UPDLOCK,HOLDLOCK) WHERE id={spaceId.Value}", ct);
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.bookings WITH (UPDLOCK,HOLDLOCK) WHERE id={bookingId}", ct);
        var booking = await dbContext.Bookings.SingleOrDefaultAsync(
            b => b.Id == bookingId && (isCompany ? b.CompanyId == actor.CompanyId && b.Payer == "company" : b.UserId == userId && b.CompanyId == null), ct);
        if (booking is null) return false;
        if (booking.Status != "no_show_grace" || !booking.NoShowDeadline.HasValue || booking.NoShowRecoveredAt.HasValue ||
            !booking.NoShowRecoveryEligible || booking.NoShowDeadline <= DateTime.UtcNow)
            throw new BookingRuleException("The recovery window has ended or this booking has already been renewed.");
        if (isCompany)
        {
            if (booking.PaymentStatus != "paid")
                throw new BookingRuleException("The original company payment needs finance review.");
            await RequireVerifiedCompanyInvoicePaymentAsync(booking, ct);
        }
        else
        {
            if (booking.PaymentMethod != "wallet" || booking.PaymentStatus != "paid" || booking.Payer != "user")
                throw new BookingRuleException("The original payment needs finance review.");
            await RequireVerifiedWalletPaymentAsync(booking, ct);
        }
        if (await NEXUS_Masterpiece_Orange.Areas.Common.Services.PlatformAvailability.ReservationsPausedAsync(dbContext, ct))
            throw new BookingRuleException("Reservations are temporarily paused. Contact support before the recovery deadline.");
        var space = await dbContext.Spaces.SingleOrDefaultAsync(x => x.Id == booking.SpaceId && x.Status == "active" &&
            dbContext.Users.Any(u => u.Id == x.OwnerId && (u.Role == "owner" || u.Role == "admin") && u.Status == "active"), ct)
            ?? throw new BookingRuleException("The original workspace is unavailable. Contact support before the recovery deadline.");
        var units = await dbContext.BookingUnits.Where(x => x.BookingId == bookingId).Select(x => x.UnitId).ToArrayAsync(ct);
        if (units.Length == 0 || await dbContext.Units.CountAsync(u => u.SpaceId == space.Id && units.Contains(u.Id) && !u.IsBlocked, ct) != units.Length)
            throw new BookingRuleException("The original reserved units are unavailable. Contact support before the deadline.");
        var availableCapacity = await dbContext.Units.Where(u => units.Contains(u.Id)).SumAsync(u => u.Capacity, ct);
        if (booking.People > availableCapacity) throw new BookingRuleException("The original rooms no longer have enough capacity.");
        var request = new CreateBookingRequest { SpaceId = booking.SpaceId, PersonalBooking = !isCompany, CompanyId = isCompany ? booking.CompanyId : null, UnitIds = units.ToList(),
            BookingDate = date, DurationType = booking.DurationType, People = booking.People };
        var hours = WorkspaceHours.Read(space.OpeningHours);
        if (booking.DurationType == "hourly")
        {
            if (!booking.StartTime.HasValue || !booking.EndTime.HasValue || !start.HasValue) throw new BookingRuleException("Choose a replacement start time.");
            var duration = booking.EndTime.Value - booking.StartTime.Value;
            if (duration <= TimeSpan.Zero || start.Value.ToTimeSpan()+duration >= TimeSpan.FromDays(1))
                throw new BookingRuleException("Choose a start that fits the original duration within one day.");
            request.StartTime = start;
            request.EndTime = TimeOnly.FromTimeSpan(start.Value.ToTimeSpan()+duration);
        }
        else if (start.HasValue) throw new BookingRuleException("Choose only a date for the full-day reservation.");
        var rates = await WorkspaceBookingRules.RatesAsync(dbContext, ct);
        WorkspaceBookingRules.ValidateSchedule(request, space, rates.AdvanceDays);
        await EnsureUnitsAreFreeAsync(units, request, ct);
        // Keep the originally paid add-ons and price, but never promise a removed service.
        var paidServices = await (from link in dbContext.BookingServices
            join service in dbContext.Services on link.ServiceId equals service.Id
            where link.BookingId == bookingId && service.Code != WorkspaceBookingRules.ComplimentaryWaterCode
            select link.ServiceId).ToArrayAsync(ct);
        if (await dbContext.SpaceServices.CountAsync(x => x.SpaceId == space.Id && paidServices.Contains(x.ServiceId), ct) != paidServices.Length)
            throw new BookingRuleException("An original add-on is unavailable. Contact support before the deadline.");
        var accepted = DateTime.UtcNow;
        if (booking.NoShowDeadline <= accepted) throw new BookingRuleException("The recovery deadline has passed; refresh before trying another action.");
        var original = $"{booking.BookingDate:yyyy-MM-dd} {booking.StartTime:HH:mm}-{booking.EndTime:HH:mm}";
        booking.BookingDate = date;
        booking.StartTime = booking.DurationType == "daily" ? hours.Opens : request.StartTime;
        booking.EndTime = booking.DurationType == "daily" ? hours.DailyEnd : request.EndTime;
        booking.NoShowRecoveredAt = accepted;
        booking.Status = "confirmed";
        // The original payment, paid timestamp, units, add-ons, coupon and pricing stay intact.
        AddStatusAudit(booking.Id, userId, "no_show_grace", "confirmed");
        dbContext.AuditLog.Add(new AuditLog { ActorId = userId, Action = "Workspace no-show reservation renewed",
            Detail = $"Booking {booking.Id} ({(isCompany ? "company" : "user")}): {original} changed to {date:yyyy-MM-dd} {booking.StartTime:HH:mm}-{booking.EndTime:HH:mm}; original payment retained." });
        var detailHref = isCompany ? $"/Companies/Bookings/Details/{bookingId}?kind=spaces" : $"/Users/Bookings/Details/{bookingId}?kind=spaces";
        var paymentWord = isCompany ? "company payment" : "wallet payment";
        dbContext.Notifications.AddRange(
            new Notification { UserId = userId, BookingId = bookingId, Type = "approved", Title = "Replacement booking confirmed",
                Body = $"Your original {paymentWord} covers the replacement reservation. No additional payment was taken.", Href = detailHref },
            new Notification { UserId = space.OwnerId, BookingId = bookingId, Type = "request", Title = "Missed booking renewed",
                Body = $"Reservation B-{bookingId} was renewed for {date:yyyy-MM-dd}. The original {paymentWord} is unchanged.", Href = $"/Owners/Bookings/Details/{bookingId}" });
        await dbContext.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    public async Task ExpireNoShowRecoveriesAsync(CancellationToken ct)
    {
        var cutoff = DateTime.UtcNow;
        DateTime? lastDeadline = null;
        var lastId = 0;
        // Walk a stable (deadline, id) cursor even if a finance-review row remains unchanged.
        // Otherwise a permanently unresolved first page can starve eligible bookings behind it.
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var query = dbContext.Bookings.AsNoTracking().Where(b => b.Status == "no_show_grace" && b.NoShowDeadline <= cutoff);
            if (lastDeadline.HasValue)
            {
                var after = lastDeadline.Value;
                var afterId = lastId;
                query = query.Where(b => b.NoShowDeadline > after || b.NoShowDeadline == after && b.Id > afterId);
            }
            var due = await query.OrderBy(b => b.NoShowDeadline).ThenBy(b => b.Id).Take(100)
                .Select(b => new { b.Id, b.UserId, Deadline = b.NoShowDeadline!.Value }).ToListAsync(ct);
            if (due.Count == 0) break;
            foreach (var item in due)
            {
                // Always advance before any continued/skipped item; no status update is required to progress.
                lastDeadline = item.Deadline;
                lastId = item.Id;
                await using var tx = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK,HOLDLOCK) WHERE id={item.UserId}", ct);
                await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.bookings WITH (UPDLOCK,HOLDLOCK) WHERE id={item.Id}", ct);
                var booking = await dbContext.Bookings.SingleOrDefaultAsync(b => b.Id == item.Id && b.Status == "no_show_grace" && b.NoShowDeadline <= DateTime.UtcNow, ct);
                if (booking is null) { await tx.CommitAsync(ct); continue; }
                var isCompany = booking.CompanyId.HasValue && booking.Payer == "company";
                string? invoiceNumber = null;
                try
                {
                    if (!booking.NoShowRecoveryEligible || booking.NoShowRecoveredAt.HasValue || booking.PaymentStatus != "paid" || booking.TotalFee <= 0)
                        throw new BookingRuleException("The paid booking cannot be verified.");
                    if (isCompany) invoiceNumber = await RequireVerifiedCompanyInvoicePaymentAsync(booking, ct);
                    else
                    {
                        if (booking.CompanyId.HasValue || booking.Payer != "user" || booking.PaymentMethod != "wallet")
                            throw new BookingRuleException("The paid personal wallet booking cannot be verified.");
                        await RequireVerifiedWalletPaymentAsync(booking, ct);
                    }
                }
                catch (BookingRuleException)
                {
                    // Never credit questionable money; surface the record once, without blocking later valid recoveries.
                    const string action = "Workspace no-show finance review needed";
                    var detail = $"Booking {booking.Id}: expired recovery requires finance review; no automatic wallet change.";
                    if (!await dbContext.AuditLog.AnyAsync(x => x.Action == action && x.Detail == detail, ct))
                    {
                        dbContext.AuditLog.Add(new AuditLog { Action = action, Detail = detail });
                        var admins = await dbContext.Users.Where(u => u.Role == "admin" && u.Status == "active").Select(u => u.Id).ToListAsync(ct);
                        foreach (var admin in admins)
                            dbContext.Notifications.Add(new Notification { UserId = admin, BookingId = booking.Id, Type = "request",
                                Title = "No-show recovery needs finance review", Body = $"Review booking B-{booking.Id}; the payment could not be verified. No automatic refund was made.",
                                Href = $"/Admin/Management/Details/{booking.Id}?kind=bookings" });
                        await dbContext.SaveChangesAsync(ct);
                    }
                    await tx.CommitAsync(ct);
                    dbContext.ChangeTracker.Clear();
                    continue;
                }
                var retained = Math.Round(booking.TotalFee * .5m, 2);
                var refund = booking.TotalFee - retained;
                booking.Status = "cancelled";
                booking.CancelPenalty = retained;
                booking.CancellationReason = "noshow";
                if (isCompany)
                {
                    // Company payments (PayPal / transfer) never credit a personal wallet; open an Admin refund ticket.
                    booking.PaymentStatus = retained > 0 ? "paid" : "refunded";
                    AddStatusAudit(booking.Id, null, "no_show_grace", "cancelled");
                    await loyalty.ReleaseUseAsync(booking.Id, null, fullyRefunded: retained == 0, ct);
                    var ticketSubject = $"Company no-show refund: B-{booking.Id} ({refund:0.00} JOD)";
                    var ticketExists = await dbContext.SupportTickets.AnyAsync(t => t.Category == "No-show refund" && t.Subject.StartsWith($"Company no-show refund: B-{booking.Id} "), ct);
                    SupportTicket? ticket = null;
                    if (!ticketExists && refund > 0)
                    {
                        ticket = new SupportTicket
                        {
                            UserId = booking.UserId,
                            Category = "No-show refund",
                            Subject = ticketSubject,
                            Status = "open",
                            Message = $"Automatic refund request created after the 24-hour no-show renewal window expired without rebooking.\n"
                                + $"Booking: B-{booking.Id}\n"
                                + $"Invoice: {invoiceNumber ?? "N/A"}\n"
                                + $"Original paid total: {booking.TotalFee:0.00} JOD\n"
                                + $"Retained no-show fee (50%): {retained:0.00} JOD\n"
                                + $"Requested refund (50%): {refund:0.00} JOD\n\n"
                                + "Admin steps:\n"
                                + "1. Verify the original company invoice payment (PayPal / bank transfer).\n"
                                + "2. Issue the 50% refund through the original payment method.\n"
                                + "3. Reply here with the refund reference and mark this request closed."
                        };
                        dbContext.SupportTickets.Add(ticket);
                        await dbContext.SaveChangesAsync(ct);
                    }
                    dbContext.AuditLog.Add(new AuditLog { Action = "Company no-show refund requested",
                        Detail = $"Booking {booking.Id}: {retained:0.00} JOD retained, {refund:0.00} JOD refund requested via Admin Support" + (ticket is null ? "." : $" (#{ticket.Id}).") });
                    var ticketHref = ticket is null ? $"/Admin/Management/Details/{booking.Id}?kind=bookings" : $"/Admin/Support?status=open&request={ticket.Id}#support-detail";
                    var admins = await dbContext.Users.Where(u => u.Role == "admin" && u.Status == "active").Select(u => u.Id).ToListAsync(ct);
                    foreach (var admin in admins)
                        dbContext.Notifications.Add(new Notification { UserId = admin, BookingId = booking.Id, Type = "request",
                            Title = "Company no-show refund request",
                            Body = $"Booking B-{booking.Id} missed the 24-hour renewal window. Review refund of {refund:0.00} JOD (50% retained: {retained:0.00} JOD).",
                            Href = ticketHref });
                    dbContext.Notifications.Add(new Notification { UserId = booking.UserId, BookingId = booking.Id, Type = "expired",
                        Title = "No-show refund request sent to Admin",
                        Body = $"{retained:0.00} JOD is retained and a refund request{(ticket is null ? "" : $" (#{ticket.Id})")} for {refund:0.00} JOD has been sent to Admin/Finance.",
                        Href = $"/Companies/Bookings/Details/{booking.Id}?kind=spaces" });
                }
                else
                {
                    booking.PaymentStatus = retained > 0 ? "paid" : "refunded";
                    AddStatusAudit(booking.Id, null, "no_show_grace", "cancelled");
                    if (refund > 0)
                        dbContext.WalletTransactions.Add(new WalletTransaction { UserId = booking.UserId, BookingId = booking.Id, Type = "refund",
                            Amount = refund, Method = "wallet", Description = "No-show recovery deadline expired: partial refund" });
                    await loyalty.ReleaseUseAsync(booking.Id, null, fullyRefunded: retained == 0, ct);
                    dbContext.AuditLog.Add(new AuditLog { Action = "Workspace no-show recovery expired",
                        Detail = $"Booking {booking.Id}: {retained:0.00} JOD retained, {refund:0.00} JOD credited to original wallet." });
                    dbContext.Notifications.Add(new Notification { UserId = booking.UserId, BookingId = booking.Id, Type = "expired",
                        Title = "No-show recovery window expired", Body = $"{retained:0.00} JOD was retained and {refund:0.00} JOD returned to your wallet because no replacement booking was confirmed.",
                        Href = $"/Users/Bookings/Details/{booking.Id}?kind=spaces" });
                }
                await dbContext.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                dbContext.ChangeTracker.Clear();
            }
            if (due.Count < 100) break;
        }
    }

    private async Task RequireVerifiedWalletPaymentAsync(Booking booking, CancellationToken ct)
    {
        var ledger = dbContext.WalletTransactions.Where(w => w.UserId == booking.UserId && w.BookingId == booking.Id);
        var paid = await ledger.Where(w => w.Type == "booking" && w.Method == "wallet").SumAsync(w => (decimal?)w.Amount, ct) ?? 0m;
        if (paid != -booking.TotalFee || await ledger.AnyAsync(w => w.Type == "refund", ct))
            throw new BookingRuleException("The payment history needs finance review; no wallet adjustment was made.");
    }

    private async Task<string> RequireVerifiedCompanyInvoicePaymentAsync(Booking booking, CancellationToken ct)
    {
        if (!booking.CompanyId.HasValue || booking.PaymentStatus != "paid")
            throw new BookingRuleException("The company invoice payment needs finance review before recovery.");
        var invoices = await (from line in dbContext.CompanyInvoiceLines.AsNoTracking()
                              join invoice in dbContext.CompanyInvoices.AsNoTracking() on line.InvoiceId equals invoice.Id
                              where line.BookingId == booking.Id && invoice.CompanyId == booking.CompanyId.Value
                              select new { invoice.InvoiceNumber, invoice.Status, line.Amount }).ToListAsync(ct);
        if (invoices.Count != 1 || invoices[0].Status != "paid" || invoices[0].Amount != booking.TotalFee)
            throw new BookingRuleException("The paid company invoice could not be uniquely verified; contact support for finance review.");
        return invoices[0].InvoiceNumber;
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
                && booking.Status != "cancelled" && booking.Status != "no_show_grace"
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
