using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Consultations.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Services;

public sealed class AdminOperationsService(NexusDbContext db, IDataProtectionProvider protection,
    IBookingWorkflowService bookings, ConsultationWorkflowService sessions, LoyaltyService loyalty)
{
    private readonly IDataProtector tokens = protection.CreateProtector("Nexus.Admin.Management.v1");
    private sealed record Review(int Actor, string Stamp, int Id, string Kind, string Action,
        string Version, decimal Total, string? NewRole, string? NewStatus, DateTime Expires);

    private async Task<string> RequireAdminAsync(int actor, string stamp, CancellationToken ct, bool locking = false)
    {
        if (locking) await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK,HOLDLOCK) WHERE id={actor}", ct);
        return await db.Users.AsNoTracking().Where(u => u.Id == actor && u.Role == "admin" && u.Status == "active" && u.SecurityStamp == stamp)
            .Select(u => u.Name).SingleOrDefaultAsync(ct) ?? throw new UnauthorizedAccessException();
    }

    private IQueryable<AdminManagementRecord> Rows(string tab)
    {
        if (tab == "accounts") return db.Users.AsNoTracking().Select(u => new AdminManagementRecord
        { Id = u.Id, UserId = u.Id, Kind = "accounts", Name = u.Name, Email = u.Email, Role = u.Role, Status = u.Status, CreatedAt = u.CreatedAt, Version = u.RowVersion });
        if (tab == "bookings") return from b in db.Bookings.AsNoTracking()
            join s in db.Spaces on b.SpaceId equals s.Id join u in db.Users on b.UserId equals u.Id
            select new AdminManagementRecord { Id = b.Id, UserId = u.Id, Kind = "bookings", Name = b.BookedBy ?? u.Name,
                Email = u.Email, Status = b.Status, Provider = s.Name, Payment = b.PaymentStatus, Method = b.PaymentMethod,
                CompanyId = b.CompanyId, Date = b.BookingDate, Start = b.StartTime, End = b.EndTime, Duration = b.DurationType,
                Total = b.TotalFee, CreatedAt = b.CreatedAt, Version = b.RowVersion, NoShowRecoveryEligible=b.NoShowRecoveryEligible, NoShowDeadline=b.NoShowDeadline, NoShowRecoveredAt=b.NoShowRecoveredAt };
        return from s in db.Consultations.AsNoTracking() join e in db.Experts on s.ExpertId equals e.Id
            join expert in db.Users on e.UserId equals expert.Id join u in db.Users on s.UserId equals u.Id
            select new AdminManagementRecord { Id = s.Id, UserId = u.Id, Kind = "sessions", Name = s.BookedBy ?? u.Name,
                Email = u.Email, Status = s.Status, Provider = expert.Name, Payment = s.PaymentStatus, Method = s.PaymentMethod,
                CompanyId = s.CompanyId, Date = s.SessionDate, Start = s.SessionTime, Total = s.TotalFee,
                Topic = s.Topic, CreatedAt = s.CreatedAt, Version = s.RowVersion };
    }

    public async Task<AdminManagementPage> ListAsync(int actor, string stamp, AdminManagementQuery query, CancellationToken ct)
    {
        var page = new AdminManagementPage { Name = await RequireAdminAsync(actor, stamp, ct), Query = query };
        var rows = Rows(query.Tab);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim(); int.TryParse(term, out var id);
            rows = query.Tab == "accounts"
                ? rows.Where(r => r.Id == id || r.Name.Contains(term) || r.Email.Contains(term))
                : rows.Where(r => r.Id == id || r.Name.Contains(term) || r.Email.Contains(term) || r.Provider.Contains(term));
        }
        if (!string.IsNullOrEmpty(query.Status)) rows = rows.Where(r => r.Status == query.Status);
        if (query.Tab == "accounts" && !string.IsNullOrEmpty(query.Role)) rows = rows.Where(r => r.Role == query.Role);
        page.Total = await rows.CountAsync(ct);
        query.Page = Math.Clamp(query.Page, 1, page.Pages);
        page.Records = await rows.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).Skip((query.Page - 1) * 12).Take(12).ToListAsync(ct);
        return page;
    }

    public async Task<AdminManagementPage?> DetailsAsync(int actor, string stamp, int id, string kind, string? action, CancellationToken ct)
    {
        var page = new AdminManagementPage { Name = await RequireAdminAsync(actor, stamp, ct) };
        var item = await Rows(kind).SingleOrDefaultAsync(r => r.Id == id, ct);
        if (item is null) return null;
        page.Record = item; page.IsSelf = actor == id && kind == "accounts";
        if (kind == "accounts")
        {
            if (!page.IsSelf) page.EditToken = Protect(actor, stamp, item, "account-edit");
            return page;
        }
        page.Actions = AllowedActions(item);
        if (string.IsNullOrEmpty(action)) return page;
        if (!page.Actions.Contains(action)) throw new AdminOperationException("This action is not available for the current reservation state.");
        page.Action = action; page.ConfirmToken = Protect(actor, stamp, item, action);
        page.Refund = action == "noshow" && kind != "bookings" ? item.Total - Math.Round(item.Total * .5m, 2) : action == "cancel" && item.Payment == "paid" ? item.Total : 0;
        page.Explanation = action switch
        {
            "approve" => "Approve this request using its current details. Company reservations are added to the company invoice; personal reservations still need payment.",
            "reject" => "Decline this unpaid request. No payment will be taken.",
            "cancel" => "Cancel this reservation. Verified personal wallet payments are refunded in full. Unpaid company invoice lines are removed only when no transfer is pending.",
            "noshow" when kind == "bookings" && item.CompanyId.HasValue => "Confirm the company did not attend. They have 24 hours to renew the paid reservation at no extra charge; if the deadline expires, 50% is retained and a 50% refund request is sent to Admin Support for manual refund via the original payment method.",
            "noshow" when kind == "bookings" => "Confirm the member did not attend. They have 24 hours to renew the paid reservation at no extra charge; only if the deadline expires will half the verified wallet payment be retained and the remainder returned.",
            "noshow" => "Record that the customer did not attend. Half the verified wallet payment is retained and the remainder is returned to the same customer's wallet.",
            _ => "Complete this paid reservation after its end time. Loyalty points are synchronized once."
        };
        return page;
    }

    private static List<string> AllowedActions(AdminManagementRecord item)
    {
        var actions = new List<string>();
        var start = item.Date is null ? DateTime.MinValue : BookingTime.StartUtc(item.Date.Value, item.Start);
        if (item.Status == (item.Kind == "bookings" ? "pending" : "requested") && item.Payment == "unpaid")
        { if (start > DateTime.UtcNow) actions.Add("approve"); actions.Add("reject"); }
        // Paid invoice/card refunds need a separate finance reconciliation; never turn them into wallet credits.
        if (item.Status is "approved" or "confirmed" && !item.HasEnded &&
            (item.Payment == "unpaid" || item.Payment == "invoiced" && item.CompanyId.HasValue ||
             item.Payment == "paid" && !item.CompanyId.HasValue && item.Method == "wallet")) actions.Add("cancel");
        if (item.Status == "confirmed" && item.Payment == "paid" && item.HasEnded)
        {
            var withinReportWindow = item.Kind == "bookings" && item.NoShowRecoveryEligible && item.Date.HasValue &&
                (item.CompanyId.HasValue || item.Method == "wallet") && BookingTime.JordanNow < item.BookingEnd.AddHours(24);
            if (!withinReportWindow) actions.Add("complete");
            if (item.Kind == "bookings" && withinReportWindow && item.NoShowDeadline == null && item.NoShowRecoveredAt == null)
                actions.Add("noshow");
            else if (item.Kind != "bookings" && !item.CompanyId.HasValue && item.Method == "wallet")
                actions.Add("noshow");
        }
        return actions;
    }

    private string Protect(int actor, string stamp, AdminManagementRecord item, string action, string? role = null, string? status = null) =>
        tokens.Protect(JsonSerializer.Serialize(new Review(actor, stamp, item.Id, item.Kind, action,
            Convert.ToBase64String(item.Version), item.Total, role, status, DateTime.UtcNow.AddMinutes(5))));

    private Review Unprotect(int actor, string stamp, string token)
    {
        Review review;
        try { review = JsonSerializer.Deserialize<Review>(tokens.Unprotect(token)) ?? throw new CryptographicException(); }
        catch (Exception ex) when (ex is CryptographicException or JsonException or ArgumentException)
        { throw new AdminOperationException("The confirmation is invalid. Reopen the record before trying again."); }
        if (review.Actor != actor || review.Stamp != stamp || review.Expires <= DateTime.UtcNow ||
            review.Id <= 0 || review.Kind is not ("accounts" or "bookings" or "sessions")) throw new DbUpdateConcurrencyException();
        return review;
    }

    private static void Check(Review review, AdminManagementRecord item)
    {
        if (review.Expires <= DateTime.UtcNow || review.Version != Convert.ToBase64String(item.Version) || review.Total != item.Total)
            throw new DbUpdateConcurrencyException();
    }

    public async Task<AdminManagementPage> ReviewAccountAsync(int actor, string stamp, ReviewAdminAccount form, CancellationToken ct)
    {
        var review = Unprotect(actor, stamp, form.Token);
        if (review.Kind != "accounts" || review.Action != "account-edit" || review.Id == actor) throw new UnauthorizedAccessException();
        var page = await DetailsAsync(actor, stamp, review.Id, "accounts", null, ct) ?? throw new KeyNotFoundException();
        Check(review, page.Record!);
        if (form.Role == page.Record!.Role && form.Status == page.Record.Status) throw new AdminOperationException("No account changes were selected.");
        await ValidateAccountChangeAsync(review.Id, form.Role, form.Status, ct);
        page.Action = "account-change"; page.NewRole = form.Role; page.NewStatus = form.Status; page.EditToken = null;
        page.ConfirmToken = Protect(actor, stamp, page.Record!, page.Action, form.Role, form.Status);
        page.Explanation = "Changing account role or status ends its existing sign-in sessions. This does not delete bookings, balances or provider records. Review the new permissions carefully.";
        return page;
    }

    private async Task ValidateAccountChangeAsync(int id, string role, string status, CancellationToken ct)
    {
        if (!AdminManagementPage.Roles.Contains(role) || !AdminManagementPage.AccountStates.Contains(status)) throw new AdminOperationException("Choose a valid account role and status.");
        var currentRole = await db.Users.Where(u => u.Id == id).Select(u => u.Role).SingleAsync(ct);
        if (role == currentRole) return;
        if (role == "owner" && !await db.Spaces.AnyAsync(s => s.OwnerId == id, ct)) throw new AdminOperationException("An owner role requires an existing workspace record. Use the approval process first.");
        if (role == "expert" && !await db.Experts.AnyAsync(e => e.UserId == id && e.Status == "approved", ct)) throw new AdminOperationException("An expert role requires an approved expert profile.");
        if (role == "company" && !await db.Users.AnyAsync(u => u.Id == id && db.Companies.Any(c => c.Id == u.CompanyId && c.Status == "approved"), ct))
            throw new AdminOperationException("A company role requires an approved primary company link.");
    }

    public async Task<string> ConfirmAsync(int actor, string stamp, string token, CancellationToken ct, bool attestNoShow = false)
    {
        var review = Unprotect(actor, stamp, token);
        if (review.Kind == "bookings" && review.Action == "noshow" && !attestNoShow)
            throw new AdminOperationException("Confirm that the reservation ended and the member did not attend.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (review.Kind == "accounts")
        {
            // One SQL application lock serializes account administration, including two admins demoting each other.
            await db.Database.ExecuteSqlRawAsync("DECLARE @result int; EXEC @result=sys.sp_getapplock @Resource=N'Nexus.Admin.AccountChanges', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000; IF @result<0 THROW 50001, 'Account changes are busy. Retry shortly.', 1;", ct);
        }
        await RequireAdminAsync(actor, stamp, ct, true);
        if (review.Kind == "accounts") await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK,HOLDLOCK) WHERE id={review.Id}", ct);
        else if (review.Kind == "bookings") await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.bookings WITH (UPDLOCK,HOLDLOCK) WHERE id={review.Id}", ct);
        else await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.consultations WITH (UPDLOCK,HOLDLOCK) WHERE id={review.Id}", ct);
        var item = await Rows(review.Kind).SingleOrDefaultAsync(r => r.Id == review.Id, ct) ?? throw new KeyNotFoundException();
        Check(review, item);
        if (review.Kind == "accounts") await ChangeAccountAsync(actor, review, item, ct);
        else
        {
            if (!AllowedActions(item).Contains(review.Action)) throw new DbUpdateConcurrencyException();
            await ChangeReservationAsync(actor, stamp, review, item, ct);
        }
        db.AuditLog.Add(new AuditLog { ActorId = actor, Action = "admin_management_" + review.Action,
            Detail = $"{review.Kind} {review.Id}: reviewed administration action completed." });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return review.Kind == "bookings" && review.Action == "noshow" ? "No-show recovery opened. The member has 24 hours; no refund was made yet." : "The reviewed change was saved. Refresh the record to see its latest state.";
    }

    private async Task ChangeAccountAsync(int actor, Review review, AdminManagementRecord item, CancellationToken ct)
    {
        if (review.Action != "account-change" || item.Id == actor) throw new UnauthorizedAccessException();
        await ValidateAccountChangeAsync(item.Id, review.NewRole ?? "", review.NewStatus ?? "", ct);
        var user = await db.Users.SingleAsync(u => u.Id == item.Id, ct);
        if (user.Role == review.NewRole && user.Status == review.NewStatus) throw new AdminOperationException("No account changes were selected.");
        if (user.Role == "admin" && (review.NewRole != "admin" || review.NewStatus != "active") &&
            !await db.Users.AnyAsync(u => u.Id != user.Id && u.Role == "admin" && u.Status == "active", ct))
            throw new AdminOperationException("At least one active administrator must remain.");
        user.Role = review.NewRole!; user.Status = review.NewStatus!;
        user.SecurityStamp = Guid.NewGuid().ToString("N");
    }

    private async Task ChangeReservationAsync(int actor, string stamp, Review review, AdminManagementRecord item, CancellationToken ct)
    {
        // A refund requires a matching stored payment record, not just a paid status flag.
        if (review.Action is "cancel" or "noshow" && item.Payment == "paid")
        {
            if (item.Kind == "bookings" && item.CompanyId.HasValue)
            {
                var invoices = await (from line in db.CompanyInvoiceLines.AsNoTracking()
                                      join invoice in db.CompanyInvoices.AsNoTracking() on line.InvoiceId equals invoice.Id
                                      where line.BookingId == item.Id && invoice.CompanyId == item.CompanyId.Value
                                      select new { invoice.Status, line.Amount }).ToListAsync(ct);
                if (invoices.Count != 1 || invoices[0].Status != "paid" || invoices[0].Amount != item.Total)
                    throw new AdminOperationException("The company invoice payment needs finance review before opening no-show recovery.");
            }
            else
            {
                var ledger = db.WalletTransactions.Where(w => w.UserId == item.UserId &&
                    (item.Kind == "bookings" ? w.BookingId == item.Id : w.ConsultationId == item.Id));
                var debit = await ledger.Where(w => w.Type == (item.Kind == "bookings" ? "booking" : "consultation") && w.Method == "wallet").SumAsync(w => (decimal?)w.Amount, ct) ?? 0;
                if (debit != -item.Total || await ledger.AnyAsync(w => w.Type == "refund", ct))
                    throw new AdminOperationException("The payment ledger needs finance review before a refund can be created.");
            }
        }
        if (review.Action == "approve" && (!await db.Users.AnyAsync(u => u.Id == item.UserId && u.Status == "active", ct) ||
            item.CompanyId.HasValue && !await db.Companies.AnyAsync(c => c.Id == item.CompanyId && c.Status == "approved", ct)))
            throw new AdminOperationException("The customer account or linked company is no longer active for this request.");
        if (review.Action == "approve" && item.Kind == "sessions")
        {
            var session = await db.Consultations.AsNoTracking().SingleAsync(s => s.Id == item.Id, ct);
            if (!await db.Experts.AnyAsync(e => e.Id == session.ExpertId && e.Status == "approved" &&
                db.Users.Any(u => u.Id == e.UserId && u.Role == "expert" && u.Status == "active"), ct) ||
                session.SpaceId.HasValue && !await db.Spaces.AnyAsync(s => s.Id == session.SpaceId && s.Status == "active", ct))
                throw new AdminOperationException("The expert or workspace is no longer available. Decline the request or review the provider first.");
        }
        var expected = new BookingActionReview(item.Version, item.Total, review.Action == "noshow" ? Math.Round(item.Total * .5m, 2) : 0) { ExpiresAt = review.Expires };
        bool changed;
        if (item.Kind == "bookings") changed = review.Action switch
        {
            "approve" => await bookings.ApproveAsync(item.Id, actor, true, ct, item.Version, stamp) is not null,
            "reject" => await bookings.DeclineAsync(item.Id, actor, true, ct, item.Version, stamp) is not null,
            "cancel" => await bookings.CancelAsync(item.Id, actor, true, false, ct, expected, stamp),
            "noshow" => await bookings.MarkNoShowAsync(item.Id, actor, true, ct, expected, stamp),
            "complete" => await CompleteAsync(item, ct), _ => false
        };
        else changed = review.Action switch
        {
            "approve" => await sessions.DecideAsync(item.Id, actor, true, true, ct, item.Version) is not null,
            "reject" => await sessions.DecideAsync(item.Id, actor, true, false, ct, item.Version) is not null,
            "cancel" => await sessions.CancelAsync(item.Id, actor, "admin", ct, expected),
            "noshow" => await sessions.MarkNoShowAsync(item.Id, actor, true, ct),
            "complete" => await CompleteAsync(item, ct), _ => false
        };
        if (!changed) throw new DbUpdateConcurrencyException();
        if (review.Action is "complete" or "noshow" or "cancel") await loyalty.SyncPointsAsync(item.UserId, ct);
    }

    private async Task<bool> CompleteAsync(AdminManagementRecord item, CancellationToken ct)
    {
        if (item.Kind == "bookings") (await db.Bookings.SingleAsync(b => b.Id == item.Id, ct)).Status = "completed";
        else (await db.Consultations.SingleAsync(s => s.Id == item.Id, ct)).Status = "completed";
        await db.SaveChangesAsync(ct);
        return true;
    }
}
