using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Services;

public sealed class ProviderFinancialService(NexusDbContext db, PayoutService payouts, IUserProfileService profiles, IDataProtectionProvider protection, PayPalPayoutSettings paypal)
{
    private const int PageSize = 4;
    private readonly IDataProtector reviews = protection.CreateProtector("Nexus.ProviderPayoutReview.v2");
    private sealed record Review(int UserId, string Role, string Stamp, Guid RequestId, decimal Amount, string Method, string? PayPalRecipient, decimal? PayPalAmountUsd, DateTime ExpiresAt);

    public async Task<ProviderFinancialPage?> LoadAsync(int userId, string? tab, string? status, string? q, int page, CancellationToken ct, string role = "expert")
    {
        if (role is not ("owner" or "expert") || !await db.Users.AnyAsync(u => u.Id == userId && u.Role == role && u.Status == "active", ct)) return null;
        var model = new ProviderFinancialPage { ProviderRole = role, Profile = await profiles.GetProfileAsync(userId, ct), Tab = tab == "payouts" ? "payouts" : "earnings", Q = (q ?? "").Trim() };
        if (model.Q.Length > 80) model.Q = model.Q[..80];
        model.ProviderStatus = role == "owner" ? "approved" : await db.Experts.Where(e => e.UserId == userId).Select(e => e.Status).SingleOrDefaultAsync(ct) ?? "missing";
        model.Status = model.Tab == "earnings" ? status is "completed" or "confirmed" ? status : "all" : status is "requested" or "approved" or "paid" or "rejected" ? status : "all";
        var earnings = await payouts.GetMineAsync(userId, role, ct);
        model.Available = earnings.Available; model.Upcoming = earnings.Upcoming; model.Reserved = earnings.Requested; model.Paid = earnings.Paid;
        var completed = earnings.Items.Where(i => i.Status == "completed");
        model.Gross = completed.Sum(i => i.Gross); model.Deductions = completed.Sum(i => i.Cut); model.Net = completed.Sum(i => i.Net);
        var setting = await db.Settings.Where(s => s.Name == "min_payout").Select(s => s.Value).SingleOrDefaultAsync(ct);
        var minimum = decimal.TryParse(setting, NumberStyles.Number, CultureInfo.InvariantCulture, out var min) ? Math.Max(1, min) : 1;
        model.Flow = new ProviderPayoutFlow { Minimum = minimum, Available = model.Available, Approved = model.ProviderStatus == "approved", PayPalAvailable = paypal.Available(db), PayPalRate = paypal.Rate };
        if (model.Flow.CanRequest && model.Adjustment == 0) model.Flow.Draft.Amount = Math.Floor(Math.Min(model.Available, 1_000_000m) * 100m) / 100m;
        if (model.Flow.PayPalAvailable) model.Flow.Draft.Method = "paypal";
        if (model.Tab == "earnings")
        {
            var rows = earnings.Items.Where(i => (model.Status == "all" || i.Status == model.Status) &&
                (model.Q.Length == 0 || i.Label.Contains(model.Q, StringComparison.OrdinalIgnoreCase) || ((role == "owner" ? "B-" : "S-") + i.Id.Replace("consultation-", "").Replace("booking-", "")).Contains(model.Q, StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(i => i.Date).ThenByDescending(i => int.Parse(i.Id.Replace("consultation-", "").Replace("booking-", ""), CultureInfo.InvariantCulture)).ToList();
            model.Total = rows.Count; model.Pages = Math.Max(1, (model.Total + PageSize - 1) / PageSize); model.Page = Math.Clamp(page, 1, model.Pages);
            model.Earnings = rows.Skip((model.Page - 1) * PageSize).Take(PageSize).ToList();
        }
        else
        {
            var rows = earnings.Payouts.Where(p => (model.Status == "all" || p.Status == model.Status) &&
                (model.Q.Length == 0 || ("P-" + p.Id).Contains(model.Q, StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(p => p.RequestedAt).ThenByDescending(p => p.Id).ToList();
            model.Total = rows.Count; model.Pages = Math.Max(1, (model.Total + PageSize - 1) / PageSize); model.Page = Math.Clamp(page, 1, model.Pages);
            model.Payouts = rows.Skip((model.Page - 1) * PageSize).Take(PageSize).Select(p => new ProviderPayoutItem(p.Id, p.Amount, ProviderPayoutFlow.DisplayMethod(p.Method), p.Status, p.RequestedAt, p.ResolvedAt, p.Note)).ToList();
        }
        return model;
    }

    public async Task<byte[]?> EarningPdfAsync(int userId,string stamp,string reference,CancellationToken ct,string role="expert")
    {
        if(role is not ("owner" or "expert") || string.IsNullOrWhiteSpace(reference) || reference.Length>40 ||
            !await db.Users.AnyAsync(u=>u.Id==userId&&u.Role==role&&u.Status=="active"&&u.SecurityStamp==stamp,ct)) return null;
        var data=await payouts.GetMineAsync(userId,role,ct);
        var earning=data.Items.SingleOrDefault(e=>e.Id==reference);
        if(earning is null)return null;
        var profile=await profiles.GetProfileAsync(userId,ct);
        var key=(role=="owner"?"B-":"S-")+earning.Id.Replace("booking-","").Replace("consultation-","");
        var facts=new List<(string Label,string Value)>{("Reservation",key),("Service",earning.Label),("Date",earning.Date),("Role",role=="owner"?"Space owner":"Expert"),("Earnings status",earning.Status=="completed"?"Earned":"Upcoming")};
        var charges=new List<(string Label,decimal Amount)>{("Gross earnings",earning.Gross),("Platform deductions",-earning.Cut)};
        return NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.Create("Earnings statement",key,profile?.Name??"NEXUS provider",earning.Status=="completed"?"Earned":"Upcoming",facts,charges,earning.Net,"JOD","Net provider earnings in the account ledger. This is not a payout transfer receipt.");
    }
    public static byte[] PayoutPdf(ProviderFinancialPage page)
    {
        var p=page.Selected!;
        var facts=new List<(string Label,string Value)>{("Payout reference","P-"+p.Id),("Method",p.Method),("Requested",NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.JordanDate(p.RequestedAt))};
        if(p.ResolvedAt.HasValue)facts.Add(("Reviewed",NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.JordanDate(p.ResolvedAt)));
        if(p.IsPayPal){facts.Add(("PayPal status",p.PayPalState??"Not recorded"));if(p.PayPalAmountUsd.HasValue)facts.Add(("PayPal amount",NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.Money(p.PayPalAmountUsd.Value,"USD")));}
        return NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.Create("Payout statement","P-"+p.Id,page.Profile?.Name??"NEXUS provider",p.StatusLabel,facts,new List<(string Label,decimal Amount)>{("Requested payout",p.Amount)},p.Amount,"JOD",p.IsPayPal?"PayPal Sandbox payout record.":"This statement records payout request status, not independent proof of a bank transfer.");
    }

    public async Task<ProviderFinancialPage?> ReviewAsync(int userId, string stamp, ProviderPayoutDraft draft, CancellationToken ct, string role = "expert")
    {
        var model = await LoadAsync(userId, null, null, null, 1, ct, role);
        if (model is null) return null;
        model.Flow.Draft = draft;
        if (!model.Flow.Approved) throw new InvalidOperationException("Your expert profile must be approved before requesting a payout.");
        if (draft.Method is not ("bank" or "cliq" or "paypal") || draft.RequestId == Guid.Empty) throw new InvalidOperationException("Choose a payout method and refresh the form if needed.");
        if (draft.Amount < model.Flow.Minimum || draft.Amount > 1_000_000 || decimal.Round(draft.Amount, 2) != draft.Amount)
            throw new InvalidOperationException("Check the minimum payout and enter an amount with at most two decimal places.");
        if (draft.Amount > model.Available) throw new InvalidOperationException("The requested amount exceeds your available completed earnings.");
        if (draft.Method == "paypal")
        {
            if (!model.Flow.PayPalAvailable) throw new InvalidOperationException("PayPal payouts are not available on this account.");
            draft.PayPalRecipient = PayPalPayoutSettings.ValidateRecipient(draft.PayPalRecipient);
            model.Flow.PayPalAmountUsd = paypal.Quote(draft.Amount);
        }
        else draft.PayPalRecipient = null;
        model.Flow.Confirm = true;
        model.Flow.Token = reviews.Protect(JsonSerializer.Serialize(new Review(userId, role, stamp, draft.RequestId, draft.Amount, draft.Method, draft.PayPalRecipient, model.Flow.PayPalAmountUsd, DateTime.UtcNow.AddMinutes(5))));
        return model;
    }

    public async Task<PayoutResponse> ConfirmAsync(int userId, string stamp, string token, CancellationToken ct, string role = "expert")
    {
        Review review;
        try { review = JsonSerializer.Deserialize<Review>(reviews.Unprotect(token))!; }
        catch (Exception ex) when (ex is CryptographicException or JsonException or ArgumentException) { throw new InvalidOperationException("The payout review expired or changed. Review your request again."); }
        if (review is null || review.UserId != userId || review.Role != role || review.Stamp != stamp || review.ExpiresAt <= DateTime.UtcNow || review.Method is not ("bank" or "cliq" or "paypal"))
            throw new InvalidOperationException("The payout review expired or changed. Review your request again.");
        return await payouts.RequestAsync(userId, role, new RequestPayoutRequest { Amount = review.Amount, Method = ProviderPayoutFlow.StoredMethod(review.Method), ClientRequestId = review.RequestId, PayPalRecipient = review.PayPalRecipient, PayPalAmountUsd = review.PayPalAmountUsd }, ct, stamp);
    }

    public async Task<ProviderFinancialPage?> DetailsAsync(int userId, int id, CancellationToken ct, string role = "expert")
    {
        if (role is not ("owner" or "expert") || !await db.Users.AnyAsync(u => u.Id == userId && u.Role == role && u.Status == "active", ct)) return null;
        var payout = await db.Payouts.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id && p.UserId == userId, ct);
        if (payout is null) return null;
        return new ProviderFinancialPage { ProviderRole = role, Profile = await profiles.GetProfileAsync(userId, ct), Selected = new ProviderPayoutItem(payout.Id, payout.Amount, ProviderPayoutFlow.DisplayMethod(payout.Method), payout.Status, payout.RequestedAt, payout.ResolvedAt, payout.Note, payout.PayPalState, payout.PayPalBatchId, payout.PayPalAmountUsd) };
    }
}
