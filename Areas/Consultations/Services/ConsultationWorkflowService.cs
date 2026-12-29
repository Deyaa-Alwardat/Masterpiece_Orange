using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Consultations.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;

namespace NEXUS_Masterpiece_Orange.Areas.Consultations.Services;

public class ConsultationWorkflowService(NexusDbContext db, NEXUS_Masterpiece_Orange.Areas.Payments.Services.LoyaltyService loyalty)
{
    public async Task<ConsultationResponse> CreateAsync(int userId, CreateConsultationRequest request, CancellationToken ct, decimal? reviewedTotal = null, bool personal = false, CompanySessionAuthorization? companyReview = null, string? actorStamp = null)
    {
        await using var tx = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        System.ComponentModel.DataAnnotations.Validator.ValidateObject(request,new System.ComponentModel.DataAnnotations.ValidationContext(request),true);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK,HOLDLOCK) WHERE id={userId}",ct);
        var user = await db.Users.SingleOrDefaultAsync(item => item.Id == userId && item.Status == "active", ct)
            ?? throw new ConsultationRuleException("An active account is required.");
        if(actorStamp is not null && (!personal || user.Role!="user" || user.SecurityStamp!=actorStamp)) throw new ConsultationRuleException("Sign in again before requesting a session.");
        int? companyId = null;
        if(user.Role=="company"||companyReview is not null)
        {
            if(personal||companyReview is null||user.Role!="company"||user.SecurityStamp!=companyReview.Stamp||user.CompanyId!=companyReview.CompanyId||
                request.ExpertId!=companyReview.ExpertId||request.SessionDate!=companyReview.Date||request.SessionTime!=companyReview.Time||request.Mode!="online"||
                companyReview.Expires<=DateTime.UtcNow||request.CompanyId!=companyReview.CompanyId)throw new ConsultationRuleException("Reopen the company session review before requesting a session.");
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.companies WITH (UPDLOCK,HOLDLOCK) WHERE id={companyReview.CompanyId}",ct);
            if(!await db.Companies.AnyAsync(company=>company.Id==companyReview.CompanyId&&company.Status=="approved",ct))throw new ConsultationRuleException("Your linked company must be approved.");
            companyId=companyReview.CompanyId;reviewedTotal=companyReview.Total;
            var existing=await db.Consultations.AsNoTracking().SingleOrDefaultAsync(session=>session.UserId==userId&&session.CompanyId==companyId&&session.Payer=="company"&&session.ExpertId==request.ExpertId&&session.SessionDate==request.SessionDate&&session.SessionTime==request.SessionTime&&session.Status!="cancelled"&&session.Status!="declined",ct);
            if(existing is not null){if(existing.Topic!=request.Topic.Trim()||existing.TotalFee!=companyReview.Total)throw new ConsultationRuleException("This expert time already has a different session request.");if(tx is not null) await tx.CommitAsync(ct);return ToResponse(existing);}
            if(companyReview.Expires<=DateTime.UtcNow)throw new ConsultationRuleException("The company session review expired.");
        }
        else if(request.CompanyId is not null)throw new ConsultationRuleException("Company sessions require the company portal.");
        if(await NEXUS_Masterpiece_Orange.Areas.Common.Services.PlatformAvailability.ReservationsPausedAsync(db,ct))
            throw new ConsultationRuleException("New reservations are temporarily paused. Existing bookings remain available.");

        if (request.Mode == "online" && request.SpaceId.HasValue || request.Mode == "space" && !request.SpaceId.HasValue)
            throw new ConsultationRuleException("Choose a workspace only for an in-person session.");

        var expert = await db.Experts.SingleOrDefaultAsync(item => item.Id == request.ExpertId && item.Status == "approved" && db.Users.Any(u=>u.Id==item.UserId&&u.Status=="active"&&u.Role=="expert"), ct)
            ?? throw new ConsultationRuleException("This expert is unavailable.");
        if (expert.UserId == userId) throw new ConsultationRuleException("You cannot request a session with yourself.");
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman"));
        var bookingRules=await WorkspaceBookingRules.RatesAsync(db,ct);
        if(request.SessionDate>DateOnly.FromDateTime(localNow).AddDays(bookingRules.AdvanceDays))
            throw new ConsultationRuleException("Choose a session within the platform's advance booking window.");
        if (request.SessionDate.ToDateTime(request.SessionTime) < localNow.AddHours(1))
            throw new ConsultationRuleException("Choose a session time at least one hour in the future.");
        if (request.SessionTime >= new TimeOnly(23, 0))
            throw new ConsultationRuleException("Consultations use one-hour time slots ending before midnight.");
        if (request.Mode == "space") await EnsureWorkspaceOpenAsync(request.SpaceId, request.SessionTime, ct);
        var weekday = (byte)request.SessionDate.DayOfWeek;
        var availability = await db.ExpertAvailability.Where(item => item.ExpertId == expert.Id && item.Weekday == weekday && (item.SpecificDate == null || item.SpecificDate == request.SessionDate) &&
            item.Mode == request.Mode && (request.Mode == "online" ? item.SpaceId == null : item.SpaceId == request.SpaceId)).ToListAsync(ct);
        var hasFullHourSlot = availability.Any(item => item.StartTime <= request.SessionTime &&
            item.EndTime >= request.SessionTime.AddHours(1) &&
            (request.SessionTime.Ticks - item.StartTime.Ticks) % TimeSpan.TicksPerHour == 0);
        if (!hasFullHourSlot) throw new ConsultationRuleException("The expert is not available at that time.");
        var sameDayStarts = await db.Consultations.Where(item => item.ExpertId == expert.Id && item.SessionDate == request.SessionDate &&
                item.Status != "cancelled" && item.Status != "declined")
            .Select(item => item.SessionTime).ToListAsync(ct);
        if (sameDayStarts.Any(start => start < request.SessionTime.AddHours(1) && start.AddHours(1) > request.SessionTime))
            throw new ConsultationRuleException("That expert time was just booked. Choose another slot.");

        var baseFee = expert.HourlyRate;
        var serviceFee = Math.Round(baseFee * await GetRateAsync("consultation_user_fee", 6m, ct) / 100m, 2);
        var commission = Math.Round(baseFee * await GetRateAsync("consultation_commission", 10m, ct) / 100m, 2);
        var discount=0m;
        if(companyReview is not null&&!string.IsNullOrWhiteSpace(companyReview.OfferCode)){
            try {var preview=await loyalty.PreviewCompanyAsync(userId,companyId!.Value,companyReview.OfferCode,"consultation",baseFee+serviceFee,baseFee-commission,null,expert.Id,ct);
                discount=preview.Discount;if(discount!=companyReview.Discount)throw new ConsultationRuleException("The offer changed. Review again.");}
            catch(LoyaltyRuleException ex){throw new ConsultationRuleException(ex.Message);}
        }
        if (reviewedTotal.HasValue && reviewedTotal.Value != baseFee + serviceFee-discount) throw new ConsultationRuleException("The session price changed. Open the expert details and review the latest total.");
        var consultation = new Consultation
        {
            UserId = userId,
            CompanyId = companyId,
            BookedBy = companyId.HasValue ? user.Name : null,
            Payer = companyId.HasValue ? "company" : "user",
            ExpertId = expert.Id,
            SpaceId = request.SpaceId,
            SessionDate = request.SessionDate,
            SessionTime = request.SessionTime,
            Mode = request.Mode,
            MeetingRoomCode = request.Mode == "online" ? "nexus-session-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant() : null,
            Topic = request.Topic.Trim(),
            Status = "requested",
            BaseFee = baseFee,
            ServiceFee = serviceFee,
            ExpertCommission = commission,
            TotalFee = baseFee + serviceFee,
            PaymentStatus = "unpaid",
            PaymentMethod = companyId.HasValue ? "invoice" : null,
            CreatedAt = DateTime.UtcNow
        };
        db.Consultations.Add(consultation);
        await db.SaveChangesAsync(ct);
        if(companyReview is not null&&!string.IsNullOrWhiteSpace(companyReview.OfferCode)){
            try {var applied=await loyalty.ApplyToConsultationAsync(userId,consultation,companyReview.OfferCode,ct);
                if(applied?.Discount!=discount||reviewedTotal!=consultation.TotalFee)throw new ConsultationRuleException("The offer changed. Review again.");}
            catch(LoyaltyRuleException ex){throw new ConsultationRuleException(ex.Message);}
        }
        db.Notifications.Add(new Notification
        {
            UserId = expert.UserId,
            ConsultationId = consultation.Id,
            Type = "request",
            Title = "New consultation request",
            Body = $"A consultation was requested for {request.SessionDate:yyyy-MM-dd} at {request.SessionTime:HH:mm}."
        });
        await db.SaveChangesAsync(ct);
        if(tx is not null) await tx.CommitAsync(ct);
        return ToResponse(consultation);
    }

    public async Task<IReadOnlyList<ConsultationResponse>> GetMineAsync(int userId, CancellationToken ct) =>
        (await db.Consultations.AsNoTracking().Where(item => item.UserId == userId)
            .OrderByDescending(item => item.SessionDate).ThenByDescending(item => item.SessionTime).ToListAsync(ct))
        .Select(ToResponse).ToArray();

    public async Task<IReadOnlyList<ConsultationResponse>> GetExpertQueueAsync(int expertUserId, bool isAdmin, CancellationToken ct)
    {
        var query = from consultation in db.Consultations.AsNoTracking()
                    join expert in db.Experts.AsNoTracking() on consultation.ExpertId equals expert.Id
                    where consultation.Status == "requested" && (isAdmin || expert.UserId == expertUserId)
                    orderby consultation.CreatedAt
                    select consultation;
        return (await query.ToListAsync(ct)).Select(ToResponse).ToArray();
    }

    public async Task<ConsultationResponse?> DecideAsync(int id, int actorId, bool isAdmin, bool approve, CancellationToken ct, byte[]? expectedVersion = null)
    {
        await using var tx = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        var item = await (from consultation in db.Consultations
                          join expert in db.Experts on consultation.ExpertId equals expert.Id
                          where consultation.Id == id && (isAdmin || expert.UserId == actorId)
                          select consultation).SingleOrDefaultAsync(ct);
        if (item is null || item.Status != "requested") return null;
        if (!isAdmin && !await db.Experts.AnyAsync(e => e.Id == item.ExpertId && e.UserId == actorId && e.Status == "approved" &&
                db.Users.Any(u => u.Id == actorId && u.Role == "expert" && u.Status == "active"), ct)) return null;
        if (expectedVersion is not null && !expectedVersion.SequenceEqual(item.RowVersion))
            throw new DbUpdateConcurrencyException("The session request changed.");
        var startsAt = BookingTime.StartUtc(item.SessionDate, item.SessionTime);
        if (approve && startsAt <= DateTime.UtcNow)
            throw new ConsultationRuleException("This session has already started. It can no longer be approved.");
        if (approve && item.Mode == "space") await EnsureWorkspaceOpenAsync(item.SpaceId, item.SessionTime, ct);
        item.Status = approve ? "approved" : "declined";
        if (approve)
        {
            item.ApprovedAt = DateTime.UtcNow;
            item.PayBy = DateTime.UtcNow.AddHours((double)await GetRateAsync("pay_hours", 24m, ct));
            if (item.PayBy > startsAt) item.PayBy = startsAt;
            if (item.CompanyId.HasValue) await IssueCompanyInvoiceAsync(item, ct);
        }
        else if(item.CompanyId.HasValue) await loyalty.ReleaseUseAsync(null,item.Id,true,ct);
        db.Notifications.Add(new Notification
        {
            UserId = item.UserId,
            ConsultationId = item.Id,
            Type = approve ? "approved" : "declined",
            Title = approve ? "Consultation approved" : "Consultation declined",
            Body = approve ? "Your expert session is ready for payment." : "Your expert session request was declined."
        });
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return ToResponse(item);
    }

    public async Task<ConsultationResponse?> PayAsync(int id, int userId, CancellationToken ct, string? couponCode = null, BookingActionReview? review = null)
    {
        // Reuse an outer checkout transaction so funding and booking confirmation are atomic.
        await using var tx = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        var item = await db.Consultations.SingleOrDefaultAsync(consultation => consultation.Id == id && consultation.UserId == userId, ct);
        if (item?.CompanyId is not null) throw new ConsultationRuleException("Company consultations are paid through their invoice.");
        if (item is null) return null;
        review?.Check(item.RowVersion, item.TotalFee);
        if (item.Status != "approved" || item.PaymentStatus != "unpaid" || item.PayBy <= DateTime.UtcNow) return null;
        if (BookingTime.StartUtc(item.SessionDate, item.SessionTime) <= DateTime.UtcNow)
            throw new ConsultationRuleException("This session has already started. Payment is no longer available.");
        if (item.Mode == "space") await EnsureWorkspaceOpenAsync(item.SpaceId, item.SessionTime, ct);
        if (item.CompanyId.HasValue && !string.IsNullOrWhiteSpace(couponCode))
            throw new ConsultationRuleException("Discount codes are not available on company invoice consultations.");
        var appliedOffer = await loyalty.ApplyToConsultationAsync(userId, item, couponCode, ct);
        review?.CheckOffer(appliedOffer);
        var balance = await db.WalletTransactions.Where(transaction => transaction.UserId == userId)
            .SumAsync(transaction => (decimal?)transaction.Amount, ct) ?? 0m;
        if (balance < item.TotalFee) throw new ConsultationRuleException("There is not enough money in the wallet.");
        var expertUserId = await db.Experts.Where(expert => expert.Id == item.ExpertId).Select(expert => expert.UserId).SingleAsync(ct);
        db.WalletTransactions.Add(new WalletTransaction
        {
            UserId = userId,
            ConsultationId = item.Id,
            Type = "consultation",
            Amount = -item.TotalFee,
            Method = "wallet",
            Description = "Expert consultation payment"
        });
        item.Status = "confirmed";
        item.PaymentStatus = "paid";
        item.PaymentMethod = "wallet";
        item.PaidAt = DateTime.UtcNow;
        db.Notifications.Add(new Notification
        {
            UserId = expertUserId,
            ConsultationId = item.Id,
            Type = "paid",
            Title = "Consultation confirmed",
            Body = "A customer paid for the consultation."
        });
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return ToResponse(item);
    }

    public async Task<bool> CancelAsync(int id, int actorId, string actorRole, CancellationToken ct, BookingActionReview? review = null)
    {
        await using var tx = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        int? companyId = actorRole == "company" ? await CompanyCancellationGuard.RequireAsync(db, actorId, review, ct) : null;
        if (companyId.HasValue)
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.consultations WITH (UPDLOCK, HOLDLOCK) WHERE id={id}", ct);
        var item = await db.Consultations.SingleOrDefaultAsync(consultation => consultation.Id == id &&
            (actorRole == "company" ? consultation.CompanyId == companyId && consultation.Payer == "company" : actorRole == "admin" || consultation.UserId == actorId ||
             actorRole == "expert" && db.Experts.Any(expert => expert.Id == consultation.ExpertId && expert.UserId == actorId)), ct);
        if (item is null || item.Status is not ("requested" or "approved" or "confirmed")) return false;
        var startsAt = BookingTime.StartUtc(item.SessionDate, item.SessionTime);
        if (actorRole is "user" or "company" or "expert" && startsAt <= DateTime.UtcNow)
            throw new ConsultationRuleException("This session has already started. Contact support if you need help.");
        var hours = await BookingTime.CancellationHoursAsync(db, ct);
        var expectedPenalty = actorRole is "user" or "company" ? BookingTime.Penalty(item.TotalFee, item.PaymentStatus, startsAt, hours) : 0m;
        review?.Check(item.RowVersion, item.TotalFee, expectedPenalty);
        if (item.CompanyId.HasValue && item.PaymentStatus == "paid")
            throw new ConsultationRuleException("Paid company invoices require an administrator credit before cancellation.");
        if (item.PaymentStatus == "paid")
        {
            var penalty = expectedPenalty;
            item.CancelPenalty = penalty;
            item.CancellationReason = penalty > 0 ? "late" : null;
            await loyalty.ReleaseUseAsync(null, item.Id, penalty == 0, ct);
            db.WalletTransactions.Add(new WalletTransaction
            {
                UserId = item.UserId,
                ConsultationId = item.Id,
                Type = "refund",
                Amount = item.TotalFee - penalty,
                Method = "wallet",
                Description = "Consultation cancellation refund"
            });
            item.PaymentStatus = penalty > 0 ? "paid" : "refunded";
        }
        if (companyId.HasValue) db.AuditLog.Add(new AuditLog { ActorId=actorId,Action="Company session cancelled",Detail=$"Session {item.Id}: {item.Status} -> cancelled" });
        item.Status = "cancelled";
        // Cancellation is a booking state. An unpaid request remains unpaid in the payment ledger.
        if (item.CompanyId.HasValue && item.PaymentStatus == "invoiced")
        {
            var line = await db.CompanyInvoiceLines.SingleOrDefaultAsync(invoiceLine => invoiceLine.ConsultationId == item.Id, ct);
            if (line is not null)
            {
                var invoice = await db.CompanyInvoices.SingleAsync(invoiceItem => invoiceItem.Id == line.InvoiceId, ct);
                if (invoice.CompanyId != item.CompanyId) throw new ConsultationRuleException("The invoice requires administrator review before cancellation.");
                var pendingPayment = await db.PaymentAttempts.AnyAsync(attempt => attempt.InvoiceId == invoice.Id && attempt.Status == "pending", ct);
                if (pendingPayment) throw new ConsultationRuleException("An invoice transfer is under review; try cancelling after it is resolved.");
                if (invoice.Status == "paid") throw new ConsultationRuleException("Paid company invoices require an administrator credit before cancellation.");
                db.CompanyInvoiceLines.Remove(line);
                await db.SaveChangesAsync(ct);
                invoice.Total = await db.CompanyInvoiceLines.Where(invoiceLine => invoiceLine.InvoiceId == invoice.Id)
                    .SumAsync(invoiceLine => (decimal?)invoiceLine.Amount, ct) ?? 0m;
                if (invoice.Total == 0) invoice.Status = "cancelled";
            }
            item.PaymentStatus = "unpaid";
        }
        if(item.CompanyId.HasValue)await loyalty.ReleaseUseAsync(null,item.Id,true,ct);
        db.Notifications.Add(new Notification
        {
            UserId = item.UserId,
            ConsultationId = item.Id,
            Type = "cancelled",
            Title = "Consultation cancelled",
            Body = actorRole is "expert" or "admin" ? "The expert session was cancelled by the provider." : "Your expert session was cancelled."
        });
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return true;
    }

    // Record an expert-session no-show after the one-hour appointment has ended.
    public async Task<bool> MarkNoShowAsync(int id, int actorId, bool isAdmin, CancellationToken ct)
    {
        await using var tx = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        var item = await db.Consultations.SingleOrDefaultAsync(consultation => consultation.Id == id &&
            (isAdmin || db.Experts.Any(expert => expert.Id == consultation.ExpertId && expert.UserId == actorId)), ct);
        if (item is null || item.Status is not ("approved" or "confirmed")) return false;
        if (item.CompanyId.HasValue && item.PaymentStatus is "paid" or "invoiced")
            throw new ConsultationRuleException("Company invoice sessions require an administrator credit before no-show processing.");
        var sessionEnd = TimeZoneInfo.ConvertTimeToUtc(item.SessionDate.ToDateTime(item.SessionTime).AddHours(1),
            TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman"));
        if (sessionEnd > DateTime.UtcNow) throw new ConsultationRuleException("The session must finish before it can be marked as a no-show.");

        item.Status = "cancelled";
        item.CancellationReason = "noshow";
        if (item.PaymentStatus == "paid" && item.PaymentMethod == "wallet")
        {
            var retained = Math.Round(item.TotalFee * 0.5m, 2);
            item.CancelPenalty = retained;
            item.PaymentStatus = "paid";
            db.WalletTransactions.Add(new WalletTransaction
            {
                UserId = item.UserId,
                ConsultationId = item.Id,
                Type = "refund",
                Amount = item.TotalFee - retained,
                Method = "wallet",
                Description = "Partial refund for consultation no-show"
            });
            await loyalty.ReleaseUseAsync(null, item.Id, fullyRefunded: false, ct);
        }
        else
        {
            item.CancelPenalty = 0;
            item.PaymentStatus = "unpaid";
        }
        db.Notifications.Add(new Notification
        {
            UserId = item.UserId,
            ConsultationId = item.Id,
            Type = "cancelled",
            Title = "Expert session marked as no-show",
            Body = item.CancelPenalty > 0 ? "Half of the session fee was returned to your wallet; the no-show fee was retained." : "The session was closed without a charge."
        });
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return true;
    }

    private async Task EnsureWorkspaceOpenAsync(int? spaceId, TimeOnly start, CancellationToken ct)
    {
        var space = await db.Spaces.AsNoTracking()
            .Where(s => s.Id == spaceId && s.Status == "active" && db.Users.Any(u => u.Id == s.OwnerId && u.Status == "active"))
            .Select(s => new { s.Name, s.OpeningHours }).SingleOrDefaultAsync(ct);
        if (space is null) throw new ConsultationRuleException("This workspace is unavailable. Choose another time or an online session.");
        if (!WorkspaceHours.TryRead(space.OpeningHours, out var hours))
            throw new ConsultationRuleException("This workspace has no valid published opening hours. Choose an online session or another workspace.");
        if (!hours.Contains(start, start.AddHours(1)))
            throw new ConsultationRuleException($"{space.Name} is open {hours.Canonical} (Amman time). Choose a session within its opening hours.");
    }

    private Task<decimal> GetRateAsync(string key, decimal fallback, CancellationToken ct) => ReadRateAsync(db,key,fallback,ct);

    internal static async Task<decimal> ReadRateAsync(NexusDbContext db,string key,decimal fallback,CancellationToken ct)
    {
        var value = await db.Settings.AsNoTracking().Where(item => item.Name == key).Select(item => item.Value).SingleOrDefaultAsync(ct);
        return decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var rate) && rate >= 0 ? rate : fallback;
    }

    private async Task<int?> ResolveCompanyIdAsync(int userId, int? linkedCompanyId, int? requestedCompanyId, CancellationToken ct)
    {
        var memberships = await db.CompanyMembers.Where(item => item.UserId == userId).Select(item => item.CompanyId).ToListAsync(ct);
        var allowed = memberships.Concat(linkedCompanyId.HasValue ? [linkedCompanyId.Value] : []).Distinct().ToArray();
        allowed = await db.Companies.Where(item => allowed.Contains(item.Id) && item.Status == "approved")
            .Select(item => item.Id).ToArrayAsync(ct);
        if (requestedCompanyId.HasValue)
            return allowed.Contains(requestedCompanyId.Value) ? requestedCompanyId : throw new ConsultationRuleException("You cannot book for this company.");
        if (allowed.Length > 1) throw new ConsultationRuleException("Choose which approved company should receive the invoice.");
        return allowed.SingleOrDefault() is var companyId && companyId != 0 ? companyId : null;
    }

    private async Task IssueCompanyInvoiceAsync(Consultation consultation, CancellationToken ct)
    {
        if (!consultation.CompanyId.HasValue) return;
        consultation.PaymentStatus = "invoiced";
        var now = DateTime.UtcNow;
        var invoice = new CompanyInvoice
        {
            CompanyId = consultation.CompanyId.Value,
            InvoiceNumber = $"NX-{consultation.CompanyId}-C{consultation.Id}",
            PeriodStart = consultation.SessionDate,
            PeriodEnd = consultation.SessionDate.AddDays(1),
            Currency = "JOD",
            Total = consultation.TotalFee,
            Status = "issued",
            IssuedAt = now,
            DueAt = now.AddDays(30),
            CreatedAt = now
        };
        db.CompanyInvoices.Add(invoice);
        await db.SaveChangesAsync(ct);
        db.CompanyInvoiceLines.Add(new CompanyInvoiceLine
        {
            InvoiceId = invoice.Id,
            ConsultationId = consultation.Id,
            Description = $"Expert consultation on {consultation.SessionDate:yyyy-MM-dd}"+(consultation.DiscountAmount>0?$" (promotion −{consultation.DiscountAmount:0.00} JOD)":""),
            Amount = consultation.TotalFee
        });
        await db.SaveChangesAsync(ct);
    }

    private static ConsultationResponse ToResponse(Consultation item) => new(item.Id, item.ExpertId, item.SpaceId,
        item.SessionDate, item.SessionTime, item.Mode, item.Topic, item.Status, item.TotalFee, item.PaymentStatus, item.PayBy,
        item.CancelPenalty, item.CancellationReason);
}

public sealed class ConsultationRuleException(string message) : InvalidOperationException(message);
