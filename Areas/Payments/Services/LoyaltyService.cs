using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Services;

public class LoyaltyService(NexusDbContext db)
{
    // Return the member pass after syncing new points and expired coupons.
    public async Task<PassSnapshotResponse> GetSnapshotAsync(int userId, CancellationToken ct)
    {
        await SyncPointsAsync(userId, ct);
        var today = JordanToday();
        var coupons = await db.Coupons.Where(item => item.UserId == userId && item.Status == "unused" &&
                item.ExpiresAt.HasValue && item.ExpiresAt < today)
            .ToListAsync(ct);
        foreach (var coupon in coupons) coupon.Status = "expired";
        if (coupons.Count != 0) await db.SaveChangesAsync(ct);

        var ledger = await db.PointsLedger.AsNoTracking().Where(item => item.UserId == userId)
            .OrderByDescending(item => item.CreatedAt)
            .Select(item => new PointsLedgerResponse(item.Id, item.Points, item.Reason, item.Reason, item.CreatedAt))
            .ToListAsync(ct);
        var offers = await db.Offers.AsNoTracking().Where(item => item.RecipientRole != "company").OrderBy(item => item.Title).ToListAsync(ct);
        var uses = await db.OfferUses.AsNoTracking().Where(item => item.Status == "used").ToListAsync(ct);
        var memberUses = uses.Where(item => item.UserId == userId && item.CompanyId == null).ToArray();
        var allCoupons = await db.Coupons.AsNoTracking().Where(item => item.UserId == userId).ToListAsync(ct);
        var completed = await CountCompletedAsync(userId, ct);
        var pointsPerJod = await GetIntSettingAsync("points_per_jod", 10, ct);
        var balance = ledger.Sum(item => item.Points);
        var rewardTotals = await RewardClaimCountsAsync(ct);
        var offerCards = offers.Select(offer => ToOfferResponse(offer, balance, completed, uses, memberUses, allCoupons, today, rewardTotals)).ToArray();
        var couponCards = await (from coupon in db.Coupons.AsNoTracking().Where(item => item.UserId == userId)
                                 join offer in db.Offers.AsNoTracking() on coupon.OfferId equals offer.Id
                                 orderby coupon.CreatedAt descending
                                 select new CouponResponse(coupon.Id, coupon.OfferId, coupon.Code, offer.Title,
                                     offer.Description, coupon.Status, coupon.ExpiresAt, coupon.CreatedAt, coupon.UsedAt))
            .ToListAsync(ct);
        return new PassSnapshotResponse(balance,
            ledger.Where(item => item.Reason == "earn").Sum(item => item.Points),
            -ledger.Where(item => item.Reason == "redeem").Sum(item => item.Points),
            -ledger.Where(item => item.Reason == "adjust").Sum(item => item.Points),
            completed, pointsPerJod, offerCards, couponCards, ledger);
    }

    // Check a code against the selected purchase before charging the wallet.
    public async Task<OfferValidationResponse> ValidateCodeAsync(int userId, ValidateOfferRequest request, CancellationToken ct)
    {
        if (request.Kind == "space" && !request.SpaceId.HasValue || request.Kind == "consultation" && !request.ExpertId.HasValue)
            throw new LoyaltyRuleException("Choose the workspace or expert this code will apply to.");
        var validated = await ValidateCoreAsync(userId, request.Code, request.Kind, request.Amount,
            request.SpaceId, request.ExpertId, ct);
        return ToValidationResponse(validated, request.Amount);
    }

    // Preview company offers without reserving a use; final transaction revalidates.
    public async Task<OfferValidationResponse> PreviewCompanyAsync(int userId, int companyId, string code, string kind, decimal total, decimal providerNet, int? spaceId, int? expertId, CancellationToken ct)
    {
        var validated = await ValidateCoreAsync(userId, code, kind, total, spaceId, expertId, ct, companyId);
        if (validated.Offer.ProviderType != "owner" || validated.Discount > Math.Max(0, providerNet))
            throw new LoyaltyRuleException("This discount exceeds the provider's available earnings.");
        return ToValidationResponse(validated, total);
    }

    // Apply and record a workspace discount within the caller's payment transaction.
    public async Task<OfferValidationResponse?> ApplyToBookingAsync(int userId, Booking booking, string? code, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        var discountBase = booking.TotalFee;
        var validated = await ValidateCoreAsync(userId, code, "space", discountBase, booking.SpaceId, null, ct, booking.CompanyId);
        if (validated.Offer.ProviderType == "owner" && validated.Discount > Math.Max(0, booking.BaseFee + booking.AddonsFee - booking.OwnerCommission))
            throw new LoyaltyRuleException("This owner-funded discount exceeds the workspace's net earnings.");
        booking.DiscountAmount = validated.Discount;
        booking.CouponId = validated.Coupon?.Id;
        booking.TotalFee = decimal.Round(discountBase - validated.Discount, 2);
        await RecordUseAsync(userId, validated, booking.Id, null, ct, booking.CompanyId);
        return ToValidationResponse(validated, discountBase);
    }

    // Apply and record an expert-session discount within the caller's payment transaction.
    public async Task<OfferValidationResponse?> ApplyToConsultationAsync(int userId, Consultation consultation, string? code, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        var discountBase = consultation.TotalFee;
        var validated = await ValidateCoreAsync(userId, code, "consultation", discountBase, consultation.SpaceId,
            consultation.ExpertId, ct, consultation.CompanyId);
        if (validated.Offer.ProviderType == "owner" && validated.Discount > Math.Max(0, consultation.BaseFee - consultation.ExpertCommission))
            throw new LoyaltyRuleException("This expert-funded discount exceeds the expert's net earnings.");
        consultation.DiscountAmount = validated.Discount;
        consultation.CouponId = validated.Coupon?.Id;
        consultation.TotalFee = decimal.Round(discountBase - validated.Discount, 2);
        await RecordUseAsync(userId, validated, null, consultation.Id, ct, consultation.CompanyId);
        return ToValidationResponse(validated, discountBase);
    }

    // Restore a reward coupon only when the purchase was fully refunded.
    public async Task ReleaseUseAsync(int? bookingId, int? consultationId, bool fullyRefunded, CancellationToken ct)
    {
        if (!fullyRefunded) return;
        var usage = await db.OfferUses.SingleOrDefaultAsync(item => item.Status == "used" &&
            (bookingId.HasValue ? item.BookingId == bookingId : item.ConsultationId == consultationId), ct);
        if (usage is null) return;
        usage.Status = "released";
        usage.ReleasedAt = DateTime.UtcNow;
        if (usage.CouponId.HasValue)
        {
            var coupon = await db.Coupons.SingleOrDefaultAsync(item => item.Id == usage.CouponId, ct);
            if (coupon is not null && (!coupon.ExpiresAt.HasValue || coupon.ExpiresAt >= JordanToday()))
            {
                coupon.Status = "unused";
                coupon.UsedAt = null;
            }
        }
    }

    // List current offers with member-specific availability when signed in.
    public async Task<IReadOnlyList<OfferResponse>> GetOffersAsync(int? userId, CancellationToken ct)
    {
        var offers = await db.Offers.AsNoTracking().Where(item => item.RecipientRole != "company").OrderBy(item => item.Title).ToListAsync(ct);
        var uses = await db.OfferUses.AsNoTracking().Where(item => item.Status == "used").ToListAsync(ct);
        var coupons = userId.HasValue
            ? await db.Coupons.AsNoTracking().Where(item => item.UserId == userId).ToListAsync(ct)
            : [];
        var memberUses = userId.HasValue ? uses.Where(item => item.UserId == userId && item.CompanyId == null).ToArray() : [];
        var balance = userId.HasValue
            ? await db.PointsLedger.Where(item => item.UserId == userId).SumAsync(item => (int?)item.Points, ct) ?? 0
            : 0;
        var completed = userId.HasValue ? await CountCompletedAsync(userId.Value, ct) : 0;
        var rewardTotals = await RewardClaimCountsAsync(ct);
        return offers.Select(offer => ToOfferResponse(offer, balance, completed, uses, memberUses, coupons, JordanToday(), rewardTotals)).ToArray();
    }

    // Return all offers for the admin management screen.
    public async Task<IReadOnlyList<OfferResponse>> GetAdminOffersAsync(CancellationToken ct)
    {
        var offers = await db.Offers.AsNoTracking().OrderByDescending(item => item.Id).ToListAsync(ct);
        var uses = await db.OfferUses.AsNoTracking().Where(item => item.Status == "used").ToListAsync(ct);
        var rewardTotals = await RewardClaimCountsAsync(ct);
        return offers.Select(item => ToOfferResponse(item, 0, 0, uses, [], [], JordanToday(), rewardTotals)).ToArray();
    }

    // Create or update one database-backed offer.
    public async Task SaveOfferAsync(int? id, SaveOfferRequest request, CancellationToken ct)
    {
        if (request.DiscountType == "percent" && request.DiscountValue > 100)
            throw new LoyaltyRuleException("Percentage discounts cannot exceed 100%.");
        if (request.Audience == "reward" && !request.PointsCost.HasValue)
            throw new LoyaltyRuleException("Reward offers need a points cost.");
        if (request.Audience != "reward" && request.PointsCost.HasValue)
            throw new LoyaltyRuleException("Only reward offers have a points cost.");
        if (request.SpaceId.HasValue && !await db.Spaces.AnyAsync(item => item.Id == request.SpaceId, ct))
            throw new LoyaltyRuleException("The selected workspace does not exist.");
        if (request.ExpertId.HasValue && !await db.Experts.AnyAsync(item => item.Id == request.ExpertId, ct))
            throw new LoyaltyRuleException("The selected expert does not exist.");
        if (request.SpaceId.HasValue && request.ExpertId.HasValue)
            throw new LoyaltyRuleException("An offer can target one workspace or one expert, not both.");
        if (request.SpaceId.HasValue && request.AppliesTo == "consultation" ||
            request.ExpertId.HasValue && request.AppliesTo == "space")
            throw new LoyaltyRuleException("The selected provider does not match the offer type.");

        var offer = id.HasValue ? await db.Offers.SingleOrDefaultAsync(item => item.Id == id, ct) : null;
        if (id.HasValue && offer is null) throw new LoyaltyRuleException("Offer not found.");
        if (offer?.CreatedByProviderUserId is not null)
            throw new LoyaltyRuleException("Provider promotions are managed from their provider portal.");
        offer ??= new Offer();
        var code = string.IsNullOrWhiteSpace(request.Code) ? null : request.Code.Trim().ToUpperInvariant();
        if (request.Audience == "reward" && code is not null)
            throw new LoyaltyRuleException("Reward offers use generated coupons instead of a public code.");
        if (code is not null && (await db.Offers.AnyAsync(item => item.Id != offer.Id && item.Code == code, ct) ||
                                 await db.Coupons.AnyAsync(item => item.Code == code, ct)))
            throw new LoyaltyRuleException("This offer code is already in use.");
        offer.Code = code;
        offer.Title = request.Title.Trim();
        offer.Description = Clean(request.Description);
        offer.Audience = request.Audience;
        offer.DiscountType = request.DiscountType;
        offer.DiscountValue = request.DiscountValue;
        offer.MaxDiscount = request.MaxDiscount;
        offer.MinSpend = request.MinSpend;
        offer.AppliesTo = request.AppliesTo;
        offer.ProviderType = request.ProviderType;
        offer.PointsCost = request.PointsCost;
        offer.PerUserLimit = request.PerUserLimit;
        offer.TotalLimit = request.TotalLimit;
        offer.MinCompletedBookings = request.MinCompletedBookings;
        offer.SpaceId = request.SpaceId;
        offer.ExpertId = request.ExpertId;
        offer.ExpiresAt = request.ExpiresAt;
        offer.IsActive = request.IsActive;
        if (!id.HasValue) db.Offers.Add(offer);
        await db.SaveChangesAsync(ct);
    }

    // Redeem points and issue a personal coupon as one atomic operation.
    public async Task<CouponResponse> RedeemAsync(int userId, int offerId, CancellationToken ct, int? expectedCouponCount = null, string? expectedTerms = null)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (!await db.Users.AnyAsync(u => u.Id == userId && u.Status == "active" && u.Role == "user", ct))
            throw new LoyaltyRuleException("An active member account is required.");
        await SyncPointsCoreAsync(userId, ct);
        var offer = await db.Offers.SingleOrDefaultAsync(item => item.Id == offerId, ct)
            ?? throw new LoyaltyRuleException("This reward is not available.");
        if (offer.Audience != "reward" || !offer.IsActive || offer.PointsCost is null or <= 0)
            throw new LoyaltyRuleException("This reward is not available.");
        if (offer.ExpiresAt < JordanToday()) throw new LoyaltyRuleException("This reward has expired.");
        if (expectedCouponCount.HasValue && await db.Coupons.CountAsync(c => c.UserId == userId && c.OfferId == offer.Id, ct) != expectedCouponCount)
            throw new LoyaltyRuleException("This confirmation was already used or your coupons changed. Refresh your Pass before trying again.");
        if (expectedTerms is not null && expectedTerms != RedemptionTerms(offer))
            throw new LoyaltyRuleException("This reward changed. Refresh your Pass and review its latest terms.");
        if (await CountCompletedAsync(userId, ct) < offer.MinCompletedBookings)
            throw new LoyaltyRuleException("Complete more paid bookings or sessions to unlock this offer.");
        if (offer.SpaceId.HasValue && !await db.Spaces.AnyAsync(s => s.Id == offer.SpaceId && s.Status == "active" && db.Users.Any(u => u.Id == s.OwnerId && u.Status == "active"), ct))
            throw new LoyaltyRuleException("This reward's workspace is unavailable.");
        if (offer.ExpertId.HasValue && !await db.Experts.AnyAsync(e => e.Id == offer.ExpertId && e.Status == "approved" && db.Users.Any(u => u.Id == e.UserId && u.Status == "active"), ct))
            throw new LoyaltyRuleException("This reward's expert is unavailable.");
        var couponCount = await db.Coupons.CountAsync(item => item.UserId == userId && item.OfferId == offer.Id && item.Status != "void", ct);
        if (offer.PerUserLimit > 0 && couponCount >= offer.PerUserLimit)
            throw new LoyaltyRuleException("You reached the redemption limit for this reward.");
        var totalRedeemed = await db.Coupons.CountAsync(item => item.OfferId == offer.Id && item.Status != "void", ct);
        if (offer.TotalLimit > 0 && totalRedeemed >= offer.TotalLimit)
            throw new LoyaltyRuleException("All redemptions for this reward have been claimed.");
        var balance = await GetBalanceAsync(userId, ct);
        if (balance < offer.PointsCost.Value) throw new LoyaltyRuleException("There are not enough points for this reward.");

        var now = DateTime.UtcNow;
        var code = await GenerateCouponCodeAsync(ct);
        var days = Math.Clamp(await GetIntSettingAsync("coupon_valid_days", 30, ct), 1, 3650);
        var expiry = JordanToday().AddDays(days);
        if (offer.ExpiresAt.HasValue && offer.ExpiresAt.Value < expiry) expiry = offer.ExpiresAt.Value;
        var coupon = new Coupon
        {
            UserId = userId,
            OfferId = offer.Id,
            Code = code,
            Status = "unused",
            ExpiresAt = expiry,
            CreatedAt = now
        };
        db.Coupons.Add(coupon);
        db.PointsLedger.Add(new PointsLedger
        {
            UserId = userId,
            OfferId = offer.Id,
            Points = -offer.PointsCost.Value,
            Reason = "redeem",
            CreatedAt = now
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new CouponResponse(coupon.Id, offer.Id, coupon.Code, offer.Title, offer.Description,
            coupon.Status, coupon.ExpiresAt, coupon.CreatedAt, null);
    }

    // Reconcile completed paid activity with the idempotent points ledger.
    public async Task SyncPointsAsync(int userId, CancellationToken ct)
    {
        await using var tx = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        await SyncPointsCoreAsync(userId, ct);
        if (tx is not null) await tx.CommitAsync(ct);
    }

    private async Task SyncPointsCoreAsync(int userId, CancellationToken ct)
    {
        var pointsPerJod = await GetIntSettingAsync("points_per_jod", 10, ct);
        // Disabling new awards must still reverse points from refunded/cancelled activity.
        pointsPerJod = Math.Max(0, pointsPerJod);
        var points = await db.PointsLedger.Where(item => item.UserId == userId).ToListAsync(ct);
        var earnedBookings = points.Where(item => item.BookingId.HasValue && item.Reason == "earn")
            .Select(item => item.BookingId!.Value).ToHashSet();
        var reversedBookings = points.Where(item => item.BookingId.HasValue && item.Reason == "adjust")
            .Select(item => item.BookingId!.Value).ToHashSet();
        var earnedConsultations = points.Where(item => item.ConsultationId.HasValue && item.Reason == "earn")
            .Select(item => item.ConsultationId!.Value).ToHashSet();
        var reversedConsultations = points.Where(item => item.ConsultationId.HasValue && item.Reason == "adjust")
            .Select(item => item.ConsultationId!.Value).ToHashSet();

        var bookings = await db.Bookings.Where(item => item.UserId == userId && item.CompanyId == null).ToListAsync(ct);
        foreach (var booking in bookings)
        {
            if (booking.Status == "completed" && booking.PaymentStatus == "paid" && !earnedBookings.Contains(booking.Id))
            {
                var amount = (int)Math.Floor(booking.BaseFee * pointsPerJod);
                if (amount > 0) db.PointsLedger.Add(new PointsLedger { UserId = userId, BookingId = booking.Id, Points = amount, Reason = "earn", CreatedAt = booking.PaidAt ?? DateTime.UtcNow });
            }
            else if ((booking.Status == "cancelled" || booking.PaymentStatus == "refunded") && earnedBookings.Contains(booking.Id) && !reversedBookings.Contains(booking.Id))
            {
                var earned = points.Single(item => item.BookingId == booking.Id && item.Reason == "earn");
                db.PointsLedger.Add(new PointsLedger { UserId = userId, BookingId = booking.Id, Points = -earned.Points, Reason = "adjust", CreatedAt = DateTime.UtcNow });
            }
        }

        var consultations = await db.Consultations.Where(item => item.UserId == userId && item.CompanyId == null).ToListAsync(ct);
        foreach (var consultation in consultations)
        {
            if (consultation.Status == "completed" && consultation.PaymentStatus == "paid" && !earnedConsultations.Contains(consultation.Id))
            {
                var amount = (int)Math.Floor(consultation.BaseFee * pointsPerJod);
                if (amount > 0) db.PointsLedger.Add(new PointsLedger { UserId = userId, ConsultationId = consultation.Id, Points = amount, Reason = "earn", CreatedAt = consultation.PaidAt ?? DateTime.UtcNow });
            }
            else if ((consultation.Status == "cancelled" || consultation.PaymentStatus == "refunded") && earnedConsultations.Contains(consultation.Id) && !reversedConsultations.Contains(consultation.Id))
            {
                var earned = points.Single(item => item.ConsultationId == consultation.Id && item.Reason == "earn");
                db.PointsLedger.Add(new PointsLedger { UserId = userId, ConsultationId = consultation.Id, Points = -earned.Points, Reason = "adjust", CreatedAt = DateTime.UtcNow });
            }
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task<ValidatedOffer> ValidateCoreAsync(int userId, string rawCode, string kind, decimal amount,
        int? spaceId, int? expertId, CancellationToken ct, int? companyId = null)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(item => item.Id == userId && item.Status == "active", ct)
            ?? throw new LoyaltyRuleException("An active member account is required.");
        if (companyId.HasValue)
        {
            if (user.Role != "company" || user.CompanyId != companyId || !await db.Companies.AnyAsync(c => c.Id == companyId && c.Status == "approved", ct))
                throw new LoyaltyRuleException("An approved company account is required.");
        }
        else if (user.Role != "user") throw new LoyaltyRuleException("Offer codes are available to member accounts.");
        var code = rawCode.Trim().ToUpperInvariant();
        if (code.Length is < 3 or > 30) throw new LoyaltyRuleException("Enter a valid offer code.");
        var coupon = await db.Coupons.SingleOrDefaultAsync(item => item.Code == code, ct);
        Offer? offer;
        if (coupon is not null)
        {
            if (companyId.HasValue) throw new LoyaltyRuleException("Personal reward coupons cannot be used on company invoices.");
            if (coupon.UserId != userId) throw new LoyaltyRuleException("This coupon is not assigned to your account.");
            if (coupon.Status != "unused") throw new LoyaltyRuleException("This coupon has already been used or is unavailable.");
            if (coupon.ExpiresAt.HasValue && coupon.ExpiresAt < JordanToday()) throw new LoyaltyRuleException("This coupon has expired.");
            offer = await db.Offers.SingleOrDefaultAsync(item => item.Id == coupon.OfferId, ct);
        }
        else
        {
            offer = await db.Offers.SingleOrDefaultAsync(item => item.Code == code, ct);
        }
        if (offer is null || !offer.IsActive) throw new LoyaltyRuleException("This offer is unavailable.");
        if (companyId.HasValue ? offer.RecipientRole == "user" || offer.Audience != "public" || offer.ProviderType != "owner" : offer.RecipientRole == "company")
            throw new LoyaltyRuleException("This offer is not available to your account type.");
        if (offer.CreatedByProviderUserId.HasValue &&
            (offer.SpaceId.HasValue && !await db.Spaces.AnyAsync(s => s.Id == offer.SpaceId && s.OwnerId == offer.CreatedByProviderUserId && s.Status == "active" && db.Users.Any(u => u.Id == s.OwnerId && u.Status == "active" && u.Role == "owner"), ct) ||
             offer.ExpertId.HasValue && !await db.Experts.AnyAsync(e => e.Id == offer.ExpertId && e.UserId == offer.CreatedByProviderUserId && e.Status == "approved" && db.Users.Any(u => u.Id == e.UserId && u.Status == "active" && u.Role == "expert"), ct)))
            throw new LoyaltyRuleException("The provider is no longer available.");
        if (offer.ExpiresAt.HasValue && offer.ExpiresAt < JordanToday()) throw new LoyaltyRuleException("This offer has expired.");
        if (coupon is null && offer.Audience == "reward") throw new LoyaltyRuleException("Redeem this reward first to get its personal coupon.");
        if (offer.AppliesTo != "any" && offer.AppliesTo != kind) throw new LoyaltyRuleException("This code does not apply to this type of booking.");
        if (offer.SpaceId.HasValue && offer.SpaceId != spaceId) throw new LoyaltyRuleException("This code is only valid for its selected workspace.");
        if (offer.ExpertId.HasValue && offer.ExpertId != expertId) throw new LoyaltyRuleException("This code is only valid for its selected expert.");
        if (amount < offer.MinSpend) throw new LoyaltyRuleException($"This offer requires a minimum spend of {offer.MinSpend:0.00} JOD.");

        var used = await db.OfferUses.Where(item => item.OfferId == offer.Id && item.Status == "used").ToListAsync(ct);
        if (offer.TotalLimit > 0 && used.Count >= offer.TotalLimit) throw new LoyaltyRuleException("This offer has reached its use limit.");
        if (offer.PerUserLimit > 0 && used.Count(item => companyId.HasValue ? item.CompanyId == companyId : item.CompanyId == null && item.UserId == userId) >= offer.PerUserLimit)
            throw new LoyaltyRuleException("You have already used this offer the maximum number of times.");
        if (offer.Audience == "member" && await CountCompletedAsync(userId, ct) < offer.MinCompletedBookings)
            throw new LoyaltyRuleException("Complete more paid bookings or sessions to unlock this offer.");

        var discount = offer.DiscountType == "percent" ? amount * offer.DiscountValue / 100m : offer.DiscountValue;
        if (offer.MaxDiscount > 0) discount = Math.Min(discount, offer.MaxDiscount);
        discount = decimal.Round(Math.Min(discount, amount), 2);
        if (discount <= 0) throw new LoyaltyRuleException("This offer does not reduce the current price.");
        return new ValidatedOffer(offer, coupon, code, discount);
    }

    private async Task RecordUseAsync(int userId, ValidatedOffer offer, int? bookingId, int? consultationId, CancellationToken ct, int? companyId = null)
    {
        db.OfferUses.Add(new OfferUse
        {
            UserId = userId,
            OfferId = offer.Offer.Id,
            CompanyId = companyId,
            CouponId = offer.Coupon?.Id,
            BookingId = bookingId,
            ConsultationId = consultationId,
            Code = offer.Code,
            DiscountAmount = offer.Discount,
            Status = "used",
            CreatedAt = DateTime.UtcNow
        });
        if (offer.Coupon is not null)
        {
            offer.Coupon.Status = "used";
            offer.Coupon.UsedAt = DateTime.UtcNow;
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task<int> CountCompletedAsync(int userId, CancellationToken ct) =>
        await db.Bookings.CountAsync(item => item.UserId == userId && item.CompanyId == null && item.Status == "completed" && item.PaymentStatus == "paid", ct) +
        await db.Consultations.CountAsync(item => item.UserId == userId && item.CompanyId == null && item.Status == "completed" && item.PaymentStatus == "paid", ct);

    private async Task<int> GetBalanceAsync(int userId, CancellationToken ct) =>
        await db.PointsLedger.Where(item => item.UserId == userId).SumAsync(item => (int?)item.Points, ct) ?? 0;

    private async Task<int> GetIntSettingAsync(string name, int fallback, CancellationToken ct)
    {
        var value = await db.Settings.AsNoTracking().Where(item => item.Name == name).Select(item => item.Value).SingleOrDefaultAsync(ct);
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) && result >= 0 ? result : fallback;
    }

    private async Task<string> GenerateCouponCodeAsync(CancellationToken ct)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var code = "NXP-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(5));
            var offerExists = await db.Offers.AnyAsync(item => item.Code == code, ct);
            var couponExists = await db.Coupons.AnyAsync(item => item.Code == code, ct);
            if (!offerExists && !couponExists) return code;
        }
        throw new LoyaltyRuleException("A unique coupon code could not be generated. Try again.");
    }

    private Task<Dictionary<int, int>> RewardClaimCountsAsync(CancellationToken ct) =>
        db.Coupons.AsNoTracking().Where(coupon => coupon.Status != "void")
            .GroupBy(coupon => coupon.OfferId).Select(group => new { OfferId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.OfferId, row => row.Count, ct);

    private OfferResponse ToOfferResponse(Offer offer, int balance, int completed, IReadOnlyList<OfferUse> allUses,
        IReadOnlyList<OfferUse> userUses, IReadOnlyList<Coupon> coupons, DateOnly today, IReadOnlyDictionary<int, int> rewardTotals)
    {
        var state = "available";
        string? reason = null;
        var uses = allUses.Count(item => item.OfferId == offer.Id);
        var personalUses = userUses.Count(item => item.OfferId == offer.Id);
        var claimedCoupons = coupons.Count(item => item.OfferId == offer.Id && item.Status != "void");
        if (!offer.IsActive) { state = "inactive"; reason = "This offer is paused."; }
        else if (offer.ExpiresAt.HasValue && offer.ExpiresAt.Value < today) { state = "expired"; reason = "This offer has expired."; }
        else if (offer.TotalLimit > 0 && (offer.Audience == "reward" ? rewardTotals.GetValueOrDefault(offer.Id) : uses) >= offer.TotalLimit)
        { state = "inactive"; reason = "This offer has reached its use limit."; }
        else if (offer.Audience == "reward" && offer.PerUserLimit > 0 && claimedCoupons >= offer.PerUserLimit)
        { state = "locked"; reason = "You reached the redemption limit for this reward."; }
        else if (offer.Audience == "reward" && balance < (offer.PointsCost ?? int.MaxValue))
        { state = "locked"; reason = "There are not enough points for this reward."; }
        else if ((offer.Audience == "member" || offer.Audience == "reward") && completed < offer.MinCompletedBookings)
        { state = "locked"; reason = "Complete more paid bookings or sessions to unlock this offer."; }
        else if (offer.Audience != "reward" && offer.PerUserLimit > 0 && personalUses >= offer.PerUserLimit)
        { state = "used"; reason = "You already used this offer."; }
        return new OfferResponse(offer.Id, offer.Code, offer.Title, offer.Description, offer.Audience,
            offer.DiscountType, offer.DiscountValue, offer.MaxDiscount, offer.MinSpend, offer.AppliesTo,
            offer.ProviderType, offer.PointsCost, offer.PerUserLimit, offer.TotalLimit, offer.MinCompletedBookings,
            offer.SpaceId, offer.ExpertId, offer.IsActive, offer.ExpiresAt, state, reason, uses);
    }

    private static OfferValidationResponse ToValidationResponse(ValidatedOffer value, decimal amount) =>
        new(value.Offer.Id, value.Coupon?.Id, value.Code, value.Offer.Title, value.Discount,
            decimal.Round(amount - value.Discount, 2), value.Offer.ProviderType);

    public static string RedemptionTerms(Offer offer)
    {
        // Normalize decimal scale so reloading 1.00 as 1 never changes the confirmation.
        var terms = new {
            offer.Id, offer.SpaceId, offer.ExpertId, offer.Code, offer.Title, offer.Description,
            offer.Audience, offer.DiscountType,
            Value = offer.DiscountValue.ToString("G29", CultureInfo.InvariantCulture),
            Maximum = offer.MaxDiscount.ToString("G29", CultureInfo.InvariantCulture),
            Minimum = offer.MinSpend.ToString("G29", CultureInfo.InvariantCulture),
            offer.AppliesTo, offer.ProviderType, offer.PointsCost, offer.PerUserLimit,
            offer.TotalLimit, offer.MinCompletedBookings, offer.IsActive, offer.ExpiresAt
        };
        return Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(terms))));
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static DateOnly JordanToday() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(
        DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Amman")));

    private record ValidatedOffer(Offer Offer, Coupon? Coupon, string Code, decimal Discount);
}

public sealed class LoyaltyRuleException(string message) : InvalidOperationException(message);
