using System.Data;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Services;

public class WalletTopUpService(NexusDbContext db)
{
    public async Task<WalletTopUpResponse> RequestAsync(int userId, CreateWalletTopUpRequest request, CancellationToken ct)
    {
        // Company accounts use invoices, so they cannot request wallet credit.
        var role = await db.Users.AsNoTracking()
            .Where(item => item.Id == userId && item.Status == "active")
            .Select(item => item.Role)
            .SingleOrDefaultAsync(ct);
        if (role is null) throw new InvalidOperationException("An active account is required.");
        if (role != "user") throw new InvalidOperationException("Only member accounts can receive personal wallet credit.");

        var reference = request.Reference.Trim();
        if (reference.Length is < 3 or > 100) throw new InvalidOperationException("Enter a valid transfer reference.");
        var item = new WalletTopUp
        {
            UserId = userId,
            Amount = decimal.Round(request.Amount, 2),
            Reference = reference,
            Status = "requested",
            RequestedAt = DateTime.UtcNow
        };
        db.WalletTopUps.Add(item);
        await db.SaveChangesAsync(ct);
        return ToResponse(item);
    }

    public async Task<IReadOnlyList<WalletTopUpResponse>> MineAsync(int userId, CancellationToken ct) =>
        await db.WalletTopUps.AsNoTracking().Where(item => item.UserId == userId)
            .OrderByDescending(item => item.RequestedAt)
            .Select(item => new WalletTopUpResponse(item.Id, item.Amount, item.Reference, item.Status, item.RequestedAt, item.ResolvedAt))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<WalletTopUpResponse>> PendingAsync(CancellationToken ct) =>
        await db.WalletTopUps.AsNoTracking().Where(item => item.Status == "requested")
            .OrderByDescending(item => item.RequestedAt).ThenByDescending(item => item.Id)
            .Select(item => new WalletTopUpResponse(item.Id, item.Amount, item.Reference, item.Status, item.RequestedAt, item.ResolvedAt))
            .ToListAsync(ct);

    public async Task<bool> DecideAsync(int id, int adminId, string decision, CancellationToken ct)
    {
        if (decision is not ("approved" or "rejected")) throw new InvalidOperationException("Decision must be approved or rejected.");
        // Native administration supplies the outer transaction; standalone callers own theirs.
        await using var tx = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        if (!await db.Users.AnyAsync(u => u.Id == adminId && u.Role == "admin" && u.Status == "active", ct))
            throw new InvalidOperationException("An active administrator is required.");
        var topUp = await db.WalletTopUps.SingleOrDefaultAsync(item => item.Id == id && item.Status == "requested", ct);
        if (topUp is null) return false;
        if (decision == "approved" && await db.Users.AsNoTracking()
                .AnyAsync(item => item.Id == topUp.UserId && item.Role != "user", ct))
            throw new InvalidOperationException("Only member accounts can receive personal wallet credit.");

        topUp.Status = decision;
        topUp.ResolvedBy = adminId;
        topUp.ResolvedAt = DateTime.UtcNow;
        if (decision == "approved")
        {
            // Only an administrator's approval creates wallet credit; the unique link prevents duplicate credits.
            db.WalletTransactions.Add(new WalletTransaction
            {
                UserId = topUp.UserId,
                WalletTopUpId = topUp.Id,
                Type = "topup",
                Amount = topUp.Amount,
                Method = "transfer",
                Description = "Verified bank transfer wallet top-up"
            });
        }
        db.Notifications.Add(new Notification
        {
            UserId = topUp.UserId,
            Type = decision == "approved" ? "paid" : "declined",
            Title = decision == "approved" ? "Wallet top-up approved" : "Wallet top-up declined",
            Body = decision == "approved" ? "Your verified transfer has been added to your wallet." : "Your transfer request was declined."
        });
        db.AuditLog.Add(new AuditLog { ActorId = adminId, Action = "wallet_topup_" + decision, Detail = $"Top-up {topUp.Id} was {decision}." });
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return true;
    }

    private static WalletTopUpResponse ToResponse(WalletTopUp item) =>
        new(item.Id, item.Amount, item.Reference, item.Status, item.RequestedAt, item.ResolvedAt);
}
