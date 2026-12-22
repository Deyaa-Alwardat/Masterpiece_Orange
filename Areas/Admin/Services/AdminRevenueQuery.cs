using NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Services;

// Project both sources to identical SQL columns before combining and rounding them.
public static class AdminRevenueQuery
{
    public static IQueryable<AdminRevenueItem> All(NexusDbContext db)
    {
        var discounts = from use in db.OfferUses
                        join offer in db.Offers on use.OfferId equals offer.Id
                        where use.Status == "used" && offer.ProviderType == "owner"
                        select use;
        var bookingDiscounts = from use in discounts where use.BookingId != null group use by use.BookingId into g select new { Id = g.Key, Amount = (decimal?)g.Sum(x => x.DiscountAmount) };
        var sessionDiscounts = from use in discounts where use.ConsultationId != null group use by use.ConsultationId into g select new { Id = g.Key, Amount = (decimal?)g.Sum(x => x.DiscountAmount) };
        var spaces = from b in db.Bookings
                     join s in db.Spaces on b.SpaceId equals s.Id
                     join discount in bookingDiscounts on (int?)b.Id equals discount.Id into ds
                     from discount in ds.DefaultIfEmpty()
                     where b.PaymentStatus == "paid" && (b.Status == "confirmed" || b.Status == "completed" || b.Status == "cancelled" && b.CancelPenalty > 0)
                     select new { b.Id, Kind = "spaces", Name = s.Name, Date = b.BookingDate, b.PaidAt, b.Status, Total = b.TotalFee, Penalty = b.CancelPenalty, b.Payer, b.BaseFee, b.AddonsFee, b.ServiceFee, b.ServiceFeeRate, CustomerDiscount = b.DiscountAmount, Base = b.BaseFee + b.AddonsFee, Commission = b.OwnerCommission, Discount = discount.Amount ?? 0m };
        var sessions = from c in db.Consultations
                       join e in db.Experts on c.ExpertId equals e.Id
                       join user in db.Users on e.UserId equals user.Id
                       join discount in sessionDiscounts on (int?)c.Id equals discount.Id into ds
                       from discount in ds.DefaultIfEmpty()
                       where c.PaymentStatus == "paid" && (c.Status == "confirmed" || c.Status == "completed" || c.Status == "cancelled" && c.CancelPenalty > 0)
                       select new { c.Id, Kind = "sessions", Name = user.Name, Date = c.SessionDate, c.PaidAt, c.Status, Total = c.TotalFee, Penalty = c.CancelPenalty, c.Payer, c.BaseFee, AddonsFee = 0m, c.ServiceFee, ServiceFeeRate = (decimal?)null, CustomerDiscount = c.DiscountAmount, Base = c.BaseFee, Commission = c.ExpertCommission, Discount = discount.Amount ?? 0m };
        return from row in spaces.Concat(sessions)
               let ratio = row.Status == "cancelled" && row.Total > 0 ? (row.Penalty > row.Total ? 1m : row.Penalty / row.Total) : 1m
               let gross = row.Status == "cancelled" ? row.Penalty : row.Total
               let share = Math.Round(row.Base * ratio, 2) - Math.Round((row.Commission + row.Discount) * ratio, 2)
               let net = share < 0 ? 0m : share
               select new AdminRevenueItem { Id = row.Id, Kind = row.Kind, Name = row.Name, Date = row.Date, PaidAt = row.PaidAt, Status = row.Status, Gross = gross, Net = net, Cut = gross - net, Payer = row.Payer, BaseFee = row.BaseFee, AddonsFee = row.AddonsFee, ServiceFee = row.ServiceFee, ServiceFeeRate = row.ServiceFeeRate, Commission = row.Commission, CustomerDiscount = row.CustomerDiscount, ProviderDiscount = row.Discount };
    }
}
