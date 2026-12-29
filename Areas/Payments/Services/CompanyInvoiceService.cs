using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Services;

public class CompanyInvoiceService(NexusDbContext db)
{
    public async Task<IReadOnlyList<CompanyInvoiceResponse>> MineAsync(int userId, CancellationToken ct)
    {
        var companyIds = await GetCompanyIdsAsync(userId, ct);
        return await db.CompanyInvoices.AsNoTracking().Where(item => companyIds.Contains(item.CompanyId))
            .OrderByDescending(item => item.CreatedAt).ThenByDescending(item => item.Id)
            .Select(item => new CompanyInvoiceResponse(item.Id, item.InvoiceNumber, item.PeriodStart, item.PeriodEnd,
                item.Total, item.Currency, item.Status, item.DueAt))
            .ToListAsync(ct);
    }

    public async Task<InvoiceTransferResponse?> SubmitTransferAsync(int userId, int invoiceId, string reference, CancellationToken ct)
    {
        var companyIds = await GetCompanyIdsAsync(userId, ct);
        reference = reference.Trim();
        if (reference.Length is < 3 or > 100) throw new InvalidOperationException("Enter a valid bank transfer reference.");
        var invoice = await db.CompanyInvoices.SingleOrDefaultAsync(
            item => item.Id == invoiceId && companyIds.Contains(item.CompanyId), ct);
        if (invoice is null) return null;
        if (invoice.Status is not ("issued" or "overdue")) throw new InvalidOperationException("This invoice is not awaiting payment.");
        if (invoice.Total <= 0) throw new InvalidOperationException("This invoice has no payable balance.");
        var existing = await db.PaymentAttempts.AnyAsync(item => item.InvoiceId == invoiceId && item.Status == "pending", ct);
        if (existing) throw new InvalidOperationException("A payment transfer for this invoice is already awaiting review.");

        var now = DateTime.UtcNow;
        var attempt = new PaymentAttempt
        {
            UserId = userId,
            InvoiceId = invoice.Id,
            Provider = "bank_transfer",
            ExternalPaymentId = reference,
            IdempotencyKey = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"invoice:{invoiceId}:{reference.ToUpperInvariant()}"))).ToLowerInvariant(),
            Amount = invoice.Total,
            Currency = invoice.Currency,
            Status = "pending",
            CreatedAt = now,
            UpdatedAt = now
        };
        db.PaymentAttempts.Add(attempt);
        await db.SaveChangesAsync(ct);
        return ToResponse(attempt);
    }

    public async Task<IReadOnlyList<InvoiceTransferResponse>> PendingTransfersAsync(CancellationToken ct) =>
        await db.PaymentAttempts.AsNoTracking()
            .Where(item => item.Provider == "bank_transfer" && item.InvoiceId != null && item.Status == "pending")
            .OrderByDescending(item => item.CreatedAt).ThenByDescending(item => item.Id)
            .Select(item => new InvoiceTransferResponse(item.Id, item.InvoiceId!.Value, item.ExternalPaymentId!, item.Amount, item.Status, item.CreatedAt))
            .ToListAsync(ct);


    private async Task<int[]> GetCompanyIdsAsync(int userId, CancellationToken ct)
    {
        // Only approved companies linked to this user or their company membership are visible.
        var owned = await db.Users.Where(item => item.Id == userId && item.CompanyId != null)
            .Select(item => item.CompanyId!.Value).ToListAsync(ct);
        var member = await db.CompanyMembers.Where(item => item.UserId == userId).Select(item => item.CompanyId).ToListAsync(ct);
        var ids = owned.Concat(member).Distinct().ToArray();
        return await db.Companies.Where(item => ids.Contains(item.Id) && item.Status == "approved")
            .Select(item => item.Id).ToArrayAsync(ct);
    }

    private static InvoiceTransferResponse ToResponse(PaymentAttempt item) =>
        new(item.Id, item.InvoiceId!.Value, item.ExternalPaymentId!, item.Amount, item.Status, item.CreatedAt);
}
