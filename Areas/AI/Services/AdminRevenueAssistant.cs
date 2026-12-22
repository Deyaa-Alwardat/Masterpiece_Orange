using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Admin.Services;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

internal static class AdminRevenueAssistant
{
    internal static bool Matches(string question)
    {
        var text = PlatformGuide.Clean(question);
        return Regex.IsMatch(text, @"ايراد|إيراد|ارباح|أرباح|حص[ةه]\s+(?:nexus|نيكسس|نيكوس|المنص[ةه])|دخل\s+(?:nexus|المنص[ةه])|\b(?:platform|nexus)\s+(?:revenue|share|earnings)\b|revenue breakdown",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    internal sealed record RevenuePeriod(DateTime From, DateTime Through, int? ReportDays);
    internal static RevenuePeriod Period(string prompt, DateTime today)
    {
        var text = PlatformGuide.Clean(prompt);
        bool Has(string pattern) => Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (Has(@"الاسبوع (?:الماضي|اللي راح)|last week|previous week"))
        {
            var weekStart = today.AddDays(-(int)today.DayOfWeek);
            return new(weekStart.AddDays(-7), weekStart.AddDays(-1), null);
        }
        if (Has(@"هالاسبوع|هذا الاسبوع|الاسبوع الحالي|this week|week to date"))
            return new(today.AddDays(-(int)today.DayOfWeek), today, null);
        var monthStart = new DateTime(today.Year, today.Month, 1);
        if (Has(@"الشهر (?:الماضي|اللي راح)|last month|previous month")) return new(monthStart.AddMonths(-1), monthStart.AddDays(-1), null);
        if (Has(@"هالشهر|هذا الشهر|الشهر الحالي|this month|month to date")) return new(monthStart, today, null);
        if (Has(@"\b(?:yesterday)\b|امبارح|مبارح|امس")) return new(today.AddDays(-1), today.AddDays(-1), null);
        if (Has(@"\btoday\b|اليوم|لليوم")) return new(today, today, null);
        var match = Regex.Match(text, @"(?:اخر|آخر|last|past)\s*(7|30|90|٧|٣٠|٩٠)\s*(?:ايام|يوم|days?)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (match.Success)
        {
            var days = match.Groups[1].Value switch { "90" or "٩٠" => 90, "30" or "٣٠" => 30, _ => 7 };
            return new(today.AddDays(1 - days), today, days);
        }
        return new(today.AddDays(-6), today, 7);
    }

    internal static async Task<AssistantReply> BuildAsync(NexusDbContext db, User account, AssistantRequest request, CancellationToken ct)
    {
        if (account.Role != "admin") throw new UnauthorizedAccessException();
        var ar = request.Language == "ar";
        string T(string en, string arabic) => ar ? arabic : en;
        string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture) + " JOD";
        var zone = AdminFinanceReportQuery.Amman;
        var period = Period(request.Prompt, TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone).Date);
        var startUtc = TimeZoneInfo.ConvertTimeToUtc(period.From, zone);
        var endUtc = TimeZoneInfo.ConvertTimeToUtc(period.Through.AddDays(1), zone);
        var totals = await AdminRevenueQuery.All(db)
            .Where(r => r.Status != "cancelled" && r.PaidAt >= startUtc && r.PaidAt < endUtc)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Count = g.Count(),
                Collected = g.Sum(r => r.Gross),
                Platform = g.Sum(r => r.Cut),
                MemberFees = g.Sum(r => r.Payer != "company" ? r.ServiceFee : 0m),
                CompanyFees = g.Sum(r => r.Payer == "company" ? r.ServiceFee : 0m),
                OwnerCommissions = g.Sum(r => r.Kind == "spaces" ? r.Commission : 0m),
                ExpertCommissions = g.Sum(r => r.Kind == "sessions" ? r.Commission : 0m),
                PlatformDiscount = g.Sum(r => r.CustomerDiscount > r.ProviderDiscount ? r.CustomerDiscount - r.ProviderDiscount : 0m)
            }).SingleOrDefaultAsync(ct);
        var dates = period.From == period.Through ? period.From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : period.From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " → " + period.Through.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var header = T("Payment dates (Amman): ", "تواريخ الدفع بتوقيت عمّان: ") + dates + ".";
        var reply = new AssistantReply
        {
            Intent = "admin_revenue_breakdown", Kind = "finance-review",
            Title = T("Where NEXUS revenue came from", "من وين إجت حصة NEXUS؟"),
            Source = T("NEXUS bookings and revenue report", "تقرير الحجوزات والإيرادات في NEXUS")
        };
        if (totals is null)
        {
            reply.Message = header + T(" No paid, non-cancelled bookings or sessions were recorded in this period.",
                " ما في حجوزات أو جلسات مدفوعة وغير ملغية مسجّلة بهالفترة.");
            return reply;
        }

        var facts = new List<AssistantFact>
        {
            new(T("Fees from individual users", "رسوم حجز اليوزر"), Money(totals.MemberFees)),
            new(T("Fees from companies", "رسوم حجز الشركات"), Money(totals.CompanyFees)),
            new(T("Space-owner commission", "عمولة صاحب المساحة"), Money(totals.OwnerCommissions)),
            new(T("Expert commission", "عمولة الخبير"), Money(totals.ExpertCommissions))
        };
        if (totals.PlatformDiscount > 0)
            facts.Add(new(T("NEXUS-funded discounts", "خصومات غطّاها NEXUS"), Money(-totals.PlatformDiscount)));
        var adjustment = totals.Platform - (totals.MemberFees + totals.CompanyFees + totals.OwnerCommissions + totals.ExpertCommissions - totals.PlatformDiscount);
        if (adjustment != 0)
            facts.Add(new(T("Ledger adjustment", "فرق التسوية بالسجل"), Money(adjustment)));
        reply.Message = header + T($" {totals.Count} paid bookings/sessions. Customers paid {Money(totals.Collected)} in total.",
            $" عدد الحجوزات والجلسات المدفوعة: {totals.Count}. مجموع اللي دفعوه: {Money(totals.Collected)}.");
        reply.Cards.Add(new(T("Total NEXUS share", "إجمالي حصة NEXUS"),
            T("Fees are paid by the booker; commissions come out of the provider's share. This is revenue before expenses, not net profit. Only paid, non-cancelled bookings and sessions are included.",
              "الرسوم على اللي حجز، والعمولة من مقدّم الخدمة. المبلغ قبل المصاريف وما بشمل الحجوزات الملغية."), Money(totals.Platform),
            period.ReportDays is int days ? new(T("View report (optional)", "عرض التقرير (اختياري)"), "/Admin/Financials/Report?days=" + days) : null)
        { Facts = facts });
        return reply;
    }
}
