using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Services;

public class SubscriptionService(NexusDbContext db)
{
    public async Task<IReadOnlyList<SubscriptionPlanResponse>> GetPlansAsync(bool activeOnly, CancellationToken ct) =>
        await db.SubscriptionPlans.AsNoTracking().Where(item => !activeOnly || item.IsActive)
            .OrderBy(item => item.Price)
            .Select(item => new SubscriptionPlanResponse(item.Code, item.Name, item.Price, item.Currency, item.BillingInterval, item.IsActive, item.FeaturesJson))
            .ToListAsync(ct);

    public async Task<bool> SavePlanAsync(string code, SaveSubscriptionPlanRequest request, CancellationToken ct)
    {
        code = code.Trim().ToLowerInvariant();
        if (code.Length is < 2 or > 30 || code.Any(character => !char.IsAsciiLetterOrDigit(character) && character != '-'))
            throw new InvalidOperationException("Plan code can contain lowercase letters, numbers and dashes.");
        if (!string.IsNullOrWhiteSpace(request.FeaturesJson))
        {
            try { using var _ = JsonDocument.Parse(request.FeaturesJson); }
            catch (JsonException) { throw new InvalidOperationException("Features must be valid JSON."); }
        }
        var plan = await db.SubscriptionPlans.SingleOrDefaultAsync(item => item.Code == code, ct);
        if (plan is null)
        {
            plan = new SubscriptionPlan { Code = code, CreatedAt = DateTime.UtcNow };
            db.SubscriptionPlans.Add(plan);
        }
        plan.Name = request.Name.Trim();
        plan.Price = request.Price;
        plan.Currency = request.Currency;
        plan.BillingInterval = request.BillingInterval;
        plan.IsActive = request.IsActive;
        plan.FeaturesJson = string.IsNullOrWhiteSpace(request.FeaturesJson) ? null : request.FeaturesJson.Trim();
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<SubscriptionResponse>> MineAsync(int userId, CancellationToken ct)
    {
        var companyIds = await GetCompanyIdsAsync(userId, ct);
        var now = DateTime.UtcNow;
        await db.Subscriptions.Where(item => item.UserId == userId && item.Status == "active" && item.PeriodEnd <= now)
            .ExecuteUpdateAsync(updates => updates.SetProperty(item => item.Status,
                item => item.CancelAtPeriodEnd ? "cancelled" : "expired").SetProperty(item => item.UpdatedAt, now), ct);
        if (companyIds.Length > 0)
            await db.Subscriptions.Where(item => item.CompanyId != null && companyIds.Contains(item.CompanyId.Value) && item.Status == "active" && item.PeriodEnd <= now)
                .ExecuteUpdateAsync(updates => updates.SetProperty(item => item.Status,
                    item => item.CancelAtPeriodEnd ? "cancelled" : "expired").SetProperty(item => item.UpdatedAt, now), ct);
        return await (from subscription in db.Subscriptions.AsNoTracking()
                      join plan in db.SubscriptionPlans.AsNoTracking() on subscription.PlanCode equals plan.Code
                      where subscription.UserId == userId || subscription.CompanyId != null && companyIds.Contains(subscription.CompanyId.Value)
                      orderby subscription.CreatedAt descending
                      select new SubscriptionResponse(subscription.Id, subscription.CompanyId, subscription.PlanCode,
                          plan.Name, subscription.Status, subscription.Provider, subscription.PeriodStart, subscription.PeriodEnd, subscription.CancelAtPeriodEnd))
            .ToListAsync(ct);
    }

    public async Task<SubscriptionResponse> SubscribeAsync(int userId, SubscribeRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var user = await db.Users.SingleOrDefaultAsync(item => item.Id == userId && item.Status == "active", ct)
            ?? throw new InvalidOperationException("An active account is required.");
        var plan = await db.SubscriptionPlans.SingleOrDefaultAsync(item => item.Code == request.PlanCode && item.IsActive, ct)
            ?? throw new InvalidOperationException("This subscription plan is unavailable.");
        if (user.Role is not ("user" or "company")) throw new InvalidOperationException("This account type cannot subscribe.");
        if (user.Role == "user" && request.CompanyId.HasValue) throw new InvalidOperationException("Personal subscriptions cannot use a company account.");
        var companyId = user.Role == "company" ? await ResolveCompanyIdAsync(userId, user.CompanyId, request.CompanyId, ct) : null;
        if (user.Role == "company" && companyId is null) throw new InvalidOperationException("An approved company account is required.");
        if (plan.Price > 0 && request.PaymentMethod == "invoice" && !companyId.HasValue)
            throw new InvalidOperationException("Company invoicing requires a verified company membership.");
        if (plan.Price > 0 && companyId.HasValue && request.PaymentMethod == "wallet")
            throw new InvalidOperationException("Company subscriptions are paid through invoices.");
        if (await db.Subscriptions.AnyAsync(item => (item.Status == "active" || item.Status == "pending") && item.PeriodEnd > DateTime.UtcNow &&
            (companyId.HasValue ? item.CompanyId == companyId : item.UserId == userId), ct))
            throw new InvalidOperationException("An active subscription already exists for this account.");

        var now = DateTime.UtcNow;
        var periodEnd = plan.BillingInterval switch
        {
            "month" => now.AddMonths(1),
            "year" => now.AddYears(1),
            _ => throw new InvalidOperationException("This plan uses an unsupported billing interval.")
        };
        var free = plan.Price == 0;
        var invoice = request.PaymentMethod == "invoice" && !free;
        var subscription = new Subscription
        {
            UserId = companyId.HasValue ? null : userId,
            CompanyId = companyId,
            PlanCode = plan.Code,
            Status = invoice ? "pending" : "active",
            Provider = free ? "free" : invoice ? "invoice" : "wallet",
            StartedAt = now,
            PeriodStart = now,
            PeriodEnd = periodEnd,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Subscriptions.Add(subscription);
        await db.SaveChangesAsync(ct);

        if (invoice)
        {
            var company = await db.Companies.SingleAsync(item => item.Id == companyId, ct);
            var invoiceRecord = new CompanyInvoice
            {
                CompanyId = company.Id,
                InvoiceNumber = $"NX-{company.Id}-S{subscription.Id}",
                PeriodStart = DateOnly.FromDateTime(now),
                PeriodEnd = DateOnly.FromDateTime(now).AddDays(1),
                Currency = plan.Currency,
                Total = plan.Price,
                Status = "issued",
                IssuedAt = now,
                DueAt = now.AddDays(30),
                CreatedAt = now
            };
            db.CompanyInvoices.Add(invoiceRecord);
            await db.SaveChangesAsync(ct);
            db.CompanyInvoiceLines.Add(new CompanyInvoiceLine
            {
                InvoiceId = invoiceRecord.Id,
                SubscriptionId = subscription.Id,
                Description = $"{plan.Name} subscription ({plan.BillingInterval})",
                Amount = plan.Price
            });
            await db.SaveChangesAsync(ct);
        }
        else if (!free)
        {
            var balance = await db.WalletTransactions.Where(item => item.UserId == userId)
                .SumAsync(item => (decimal?)item.Amount, ct) ?? 0m;
            if (balance < plan.Price) throw new InvalidOperationException("There is not enough money in the wallet.");
            db.WalletTransactions.Add(new WalletTransaction
            {
                UserId = userId,
                Type = "adjustment",
                Amount = -plan.Price,
                Method = "wallet",
                Description = $"Subscription: {plan.Name}"
            });
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return new SubscriptionResponse(subscription.Id, companyId, plan.Code, plan.Name, subscription.Status,
            subscription.Provider, subscription.PeriodStart, subscription.PeriodEnd, subscription.CancelAtPeriodEnd);
    }

    public async Task<bool> CancelAtPeriodEndAsync(int id, int userId, CancellationToken ct)
    {
        var companyIds = await GetCompanyIdsAsync(userId, ct);
        var item = await db.Subscriptions.SingleOrDefaultAsync(subscription => subscription.Id == id &&
            (subscription.UserId == userId || subscription.CompanyId != null && companyIds.Contains(subscription.CompanyId.Value)), ct);
        if (item is null || item.Status != "active") return false;
        item.CancelAtPeriodEnd = true;
        item.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }

    private async Task<int[]> GetCompanyIdsAsync(int userId, CancellationToken ct)
    {
        var ids = await db.Users.Where(item => item.Id == userId && item.Role == "company" && item.Status == "active" && item.CompanyId.HasValue)
            .Select(item => item.CompanyId!.Value).ToArrayAsync(ct);
        return await db.Companies.Where(item => ids.Contains(item.Id) && item.Status == "approved")
            .Select(item => item.Id).ToArrayAsync(ct);
    }

    private async Task<int?> ResolveCompanyIdAsync(int userId, int? linkedCompanyId, int? requestedCompanyId, CancellationToken ct)
    {
        var allowed = linkedCompanyId.HasValue ? new[] { linkedCompanyId.Value } : Array.Empty<int>();
        allowed = await db.Companies.Where(item => allowed.Contains(item.Id) && item.Status == "approved")
            .Select(item => item.Id).ToArrayAsync(ct);
        if (requestedCompanyId.HasValue)
            return allowed.Contains(requestedCompanyId.Value) ? requestedCompanyId : throw new InvalidOperationException("You cannot subscribe for this company.");
        if (allowed.Length > 1) throw new InvalidOperationException("Choose which approved company should own the subscription.");
        return allowed.SingleOrDefault() is var companyId && companyId != 0 ? companyId : null;
    }
}
