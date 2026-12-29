using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Services;

public sealed class AdminFinancialService(NexusDbContext db, IDataProtectionProvider protection, PayoutService payouts, WalletTopUpService topUps, LoyaltyService loyalty, PayPalPayoutSettings paypal)
{
    private readonly IDataProtector tokens = protection.CreateProtector("Nexus.Admin.FinancialReview.v1");
    private sealed record Review(int Actor, string Stamp, int Id, string Kind, string Hash, string? Decision, string? Note, DateTime Expires);
    private sealed record Snapshot(AdminFinancialPage Page, string Hash);
    private async Task<string> RequireAdmin(int actor, string stamp, CancellationToken ct) => await db.Users.AsNoTracking()
        .Where(u => u.Id == actor && u.Role == "admin" && u.Status == "active" && u.SecurityStamp == stamp).Select(u => u.Name).SingleOrDefaultAsync(ct) ?? throw new UnauthorizedAccessException();

    private IQueryable<AdminFinancialRecord> Records(string kind)
    {
        if (kind == "payouts") return from p in db.Payouts.AsNoTracking()
                                      join user in db.Users on p.UserId equals user.Id
                                      select new AdminFinancialRecord { Id = p.Id, Kind = "payouts", UserId = p.UserId, Name = user.Name, Role = user.Role, Status = p.Status, Amount = p.Amount, Reference = p.Method, Note = p.Note, CreatedAt = p.RequestedAt, ResolvedAt = p.ResolvedAt };
        if (kind == "topups") return from t in db.WalletTopUps.AsNoTracking()
                                     join user in db.Users on t.UserId equals user.Id
                                     select new AdminFinancialRecord { Id = t.Id, Kind = "topups", UserId = t.UserId, Name = user.Name, Role = user.Role, Status = t.Status, Amount = t.Amount, Reference = t.Reference, CreatedAt = t.RequestedAt, ResolvedAt = t.ResolvedAt };
        return from p in db.PaymentAttempts.AsNoTracking()
               join i in db.CompanyInvoices on p.InvoiceId equals i.Id
               join c in db.Companies on i.CompanyId equals c.Id
               join user in db.Users on p.UserId equals user.Id
               where p.Provider == "bank_transfer"
               select new AdminFinancialRecord { Id = p.Id, Kind = "invoices", UserId = p.UserId, InvoiceId = i.Id, Name = c.Name, Role = user.Role, Status = p.Status, Amount = p.Amount, Currency = p.Currency, Reference = p.ExternalPaymentId, CreatedAt = p.CreatedAt, ResolvedAt = p.CompletedAt };
    }
    private IQueryable<AdminFinancialRecord> Filter(AdminFinancialQuery query)
    {
        var rows = Records(query.Tab);
        if (query.State != "all") rows = rows.Where(r => query.Tab == "invoices" ? (query.State == "pending" ? r.Status == "pending" : r.Status != "pending") :
            query.Tab == "payouts" ? (query.State == "pending" ? (r.Status == "requested" || r.Status == "approved") : (r.Status != "requested" && r.Status != "approved")) : (query.State == "pending" ? r.Status == "requested" : r.Status != "requested"));
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            if (IsPayoutReference(term))
            {
                // An explicit payout reference identifies an ID only in the payout tab.
                return query.Tab == "payouts" &&
                    int.TryParse(term.AsSpan(4), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var payoutId) && payoutId > 0
                    ? rows.Where(row => row.Id == payoutId)
                    : rows.Where(_ => false);
            }

            int.TryParse(term, out var id);
            rows = rows.Where(row => row.Id == id || row.Name.Contains(term) || row.Reference != null && row.Reference.Contains(term));
        }
        return rows;
    }
    private static bool IsPayoutReference(string term) => term.StartsWith("PAY-", StringComparison.OrdinalIgnoreCase);

    private IQueryable<AdminRevenueItem> Ledger(AdminFinancialQuery query)
    {
        var rows = AdminRevenueQuery.All(db).AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            if (IsPayoutReference(term)) return rows.Where(_ => false);
            if (term.StartsWith("BK-", StringComparison.OrdinalIgnoreCase) && int.TryParse(term.AsSpan(3), out var bookingId) && bookingId > 0)
                rows = rows.Where(row => row.Kind == "spaces" && row.Id == bookingId);
            else if (term.StartsWith("EX-", StringComparison.OrdinalIgnoreCase) && int.TryParse(term.AsSpan(3), out var sessionId) && sessionId > 0)
                rows = rows.Where(row => row.Kind == "sessions" && row.Id == sessionId);
            else if (int.TryParse(term, out var id) && id > 0)
                rows = rows.Where(row => row.Id == id || row.Name.Contains(term));
            else
                rows = rows.Where(row => row.Name.Contains(term));
        }
        return rows;
    }
    public async Task<AdminFinancialPage> ReportAsync(int actor, string stamp, int days, bool includeFollowUp, CancellationToken ct)
    {
        var name = await RequireAdmin(actor, stamp, ct);
        return new() { Name = name, Report = await AdminFinanceReportQuery.LoadAsync(db, days, DateTime.UtcNow, includeFollowUp, ct) };
    }
    public async Task<AdminFinancialPage> ListAsync(int actor, string stamp, AdminFinancialQuery query, CancellationToken ct)
    {
        var page = new AdminFinancialPage { Name = await RequireAdmin(actor, stamp, ct), Query = query };
        var revenue = AdminRevenueQuery.All(db); page.Gross = await revenue.SumAsync(r => (decimal?)r.Gross, ct) ?? 0; page.Revenue = await revenue.SumAsync(r => (decimal?)r.Cut, ct) ?? 0;
        page.AwaitingPayout = await db.Payouts.Where(p => p.Status == "requested" || p.Status == "approved").SumAsync(p => (decimal?)p.Amount, ct) ?? 0;
        page.PaidOut = await db.Payouts.Where(p => p.Status == "paid").SumAsync(p => (decimal?)p.Amount, ct) ?? 0;
        page.PendingPayouts = await db.Payouts.CountAsync(p => p.Status == "requested" || p.Status == "approved", ct); page.PendingTopUps = await db.WalletTopUps.CountAsync(t => t.Status == "requested", ct);
        page.PendingInvoices = await db.PaymentAttempts.CountAsync(p => p.Provider == "bank_transfer" && p.InvoiceId != null && p.Status == "pending", ct);
        if (query.Tab == "revenue") { var rows = Ledger(query); page.Total = await rows.CountAsync(ct); query.Page = Math.Clamp(query.Page, 1, page.Pages); page.Ledger = await rows.OrderByDescending(r => r.Date).ThenBy(r => r.Kind).ThenByDescending(r => r.Id).Skip((query.Page - 1) * page.RecordPageSize).Take(page.RecordPageSize).ToListAsync(ct); }
        else if (query.Tab == "jopacc")
        {
            page.JoPaccSucceededVolume = await db.JoPaccTransactions.Where(t => t.Status == "succeeded").SumAsync(t => (decimal?)t.Amount, ct) ?? 0m;
            page.JoPaccSucceededCount = await db.JoPaccTransactions.CountAsync(t => t.Status == "succeeded", ct);
            page.JoPaccPendingCount = await db.JoPaccTransactions.CountAsync(t => t.Status == "pending", ct);
            page.JoPaccFailedCount = await db.JoPaccTransactions.CountAsync(t => t.Status == "failed" || t.Status == "expired" || t.Status == "cancelled", ct);

            var jRows = from t in db.JoPaccTransactions.AsNoTracking()
                        join u in db.Users.AsNoTracking() on t.UserId equals u.Id
                        select new { t.Id, t.TransactionReference, UserName = u.Name, t.DebtorAlias, t.Amount, t.Currency, t.Status, t.Mode, t.MessageId, t.ConfirmationId, t.ErrorCode, t.ErrorMessage, t.CreatedAt, t.ConfirmedAt };
            if (query.State == "pending") jRows = jRows.Where(t => t.Status == "pending");
            else if (query.State == "resolved") jRows = jRows.Where(t => t.Status != "pending");
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var term = query.Search.Trim();
                jRows = jRows.Where(t => t.TransactionReference.Contains(term) || t.UserName.Contains(term) || t.DebtorAlias.Contains(term) || (t.MessageId != null && t.MessageId.Contains(term)) || (t.ConfirmationId != null && t.ConfirmationId.Contains(term)));
            }
            page.Total = await jRows.CountAsync(ct);
            query.Page = Math.Clamp(query.Page, 1, page.Pages);
            page.JoPaccTransactions = await jRows.OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id).Skip((query.Page - 1) * AdminFinancialPage.PageSize).Take(AdminFinancialPage.PageSize)
                .Select(t => new AdminJoPaccItem(t.Id, t.TransactionReference, t.UserName, t.DebtorAlias, t.Amount, t.Currency, t.Status, t.Mode, t.MessageId, t.ConfirmationId, t.ErrorCode, t.ErrorMessage, t.CreatedAt, t.ConfirmedAt)).ToListAsync(ct);
        }
        else { var rows = Filter(query); page.Total = await rows.CountAsync(ct); query.Page = Math.Clamp(query.Page, 1, page.Pages); page.Records = await rows.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).Skip((query.Page - 1) * AdminFinancialPage.PageSize).Take(AdminFinancialPage.PageSize).ToListAsync(ct); }
        if(query.Tab=="invoices")
        {
            var docs=from i in db.CompanyInvoices.AsNoTracking()
                     join c in db.Companies.AsNoTracking() on i.CompanyId equals c.Id
                     where i.Status!="draft"
                     select new { i.Id, Number = i.InvoiceNumber, Company = c.Name, i.Status, i.Total, i.Currency, i.IssuedAt };
            if(!string.IsNullOrWhiteSpace(query.Search)){var term=query.Search.Trim();docs=docs.Where(i=>i.Number.Contains(term)||i.Company.Contains(term));}
            if(query.State=="pending")docs=docs.Where(i=>i.Status=="issued"||i.Status=="overdue");
            else if(query.State=="resolved")docs=docs.Where(i=>i.Status=="paid"||i.Status=="cancelled");
            page.InvoiceDocumentCount=await docs.CountAsync(ct);
            query.InvoicePage=Math.Clamp(query.InvoicePage,1,page.InvoiceDocumentPages);
            page.InvoiceDocuments=await docs.OrderByDescending(i=>i.Id).Skip((query.InvoicePage-1)*AdminFinancialPage.PageSize).Take(AdminFinancialPage.PageSize).Select(i=>new AdminInvoiceDocumentItem(i.Id,i.Number,i.Company,i.Status,i.Total,i.Currency,i.IssuedAt)).ToListAsync(ct);
        }
        return page;
    }
    internal async Task<AdminInvoiceReviewResult> InvoiceReviewsForAssistantAsync(int actor, string stamp, string? target, CancellationToken ct)
    {
        await RequireAdmin(actor, stamp, ct);
        var queue = from p in db.PaymentAttempts.AsNoTracking()
                    join invoice in db.CompanyInvoices.AsNoTracking() on p.InvoiceId equals invoice.Id
                    where p.Provider == "bank_transfer"
                    select new { p.Id, p.Status, p.CreatedAt, invoice.InvoiceNumber };
        int count;
        List<int> ids;
        if (target is null)
        {
            var pending = queue.Where(p => p.Status == "pending");
            count = await pending.CountAsync(ct);
            ids = await pending.OrderBy(p => p.CreatedAt).ThenBy(p => p.Id).Select(p => p.Id).Take(3).ToListAsync(ct);
            if (count == 0)
                ids = await queue.Where(p => p.Status == "succeeded" || p.Status == "failed" || p.Status == "cancelled")
                    .OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id).Select(p => p.Id).Take(1).ToListAsync(ct);
        }
        else
        {
            if (target.StartsWith("INVREF-", StringComparison.Ordinal))
            {
                if (!int.TryParse(target.AsSpan(7), out var id) || id <= 0) return new(0, []);
                queue = queue.Where(p => p.Id == id);
            }
            else
                queue = queue.Where(p => p.InvoiceNumber == target);
            ids = await queue.OrderByDescending(p => p.Status == "pending").ThenByDescending(p => p.Status == "succeeded")
                .ThenByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id).Select(p => p.Id).Take(1).ToListAsync(ct);
            count = ids.Count;
        }

        var entries = new List<AdminInvoiceReviewEntry>();
        foreach (var id in ids)
        {
            var state = await State(actor, stamp, id, "invoices", ct, assistantOnly: true);
            if (state?.Page is { Record: { } record, InvoiceChecks: { } checks } page && (target is not null || count == 0 || record.Pending))
                entries.Add(new(id, record.Status, record.Amount, record.Currency, page.CanApprove, page.Issue, checks));
        }
        return new(count, entries);
    }

    public async Task<AdminFinancialPage?> DetailsAsync(int actor, string stamp, int id, string kind, CancellationToken ct)
    {
        var state = await State(actor, stamp, id, kind, ct); if (state is null) return null;
        if (state.Page.CanReview) state.Page.EditToken = Protect(actor, stamp, state, null, null); return state.Page;
    }
    // A protected review captures the source record, recipient and relevant funding state.

    public async Task<byte[]?> InvoicePdfAsync(int actor,string stamp,int id,CancellationToken ct)
    {
        await RequireAdmin(actor,stamp,ct);
        var invoice=await db.CompanyInvoices.AsNoTracking().SingleOrDefaultAsync(i=>i.Id==id&&i.Status!="draft",ct);
        if(invoice is null)return null;
        var company=await db.Companies.AsNoTracking().Where(c=>c.Id==invoice.CompanyId).Select(c=>c.Name).SingleOrDefaultAsync(ct);
        if(company is null)return null;
        var lines=await db.CompanyInvoiceLines.AsNoTracking().Where(l=>l.InvoiceId==invoice.Id).OrderBy(l=>l.Id).Select(l=>new {l.Description,l.Amount}).ToListAsync(ct);
        var facts=new List<(string Label,string Value)>{("Invoice number",invoice.InvoiceNumber),("Issued",NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.JordanDate(invoice.IssuedAt)),("Due",NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.JordanDate(invoice.DueAt)),("Billing period",invoice.PeriodStart.ToString("yyyy-MM-dd")+" to "+invoice.PeriodEnd.ToString("yyyy-MM-dd"))};
        if(invoice.PaidAt.HasValue)facts.Add(("Paid on",NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.JordanDate(invoice.PaidAt)));
        var status=invoice.Status=="paid"?"Paid":invoice.Status is "issued" or "overdue"?"Unpaid":invoice.Status;
        return NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.Create("Company invoice",invoice.InvoiceNumber,company,status,facts,lines.Select(l=>(l.Description,l.Amount)).ToList(),invoice.Total,invoice.Currency,"NEXUS company invoice from the authorised administration ledger.");
    }

    private async Task<Snapshot?> State(int actor, string stamp, int id, string kind, CancellationToken ct, bool assistantOnly = false)
    {
        var page = new AdminFinancialPage { Name = await RequireAdmin(actor, stamp, ct) };
        page.Record = await Records(kind).SingleOrDefaultAsync(r => r.Id == id, ct); if (page.Record is null) return null;
        var record = page.Record;
        var user = await db.Users.AsNoTracking().Where(u => u.Id == record.UserId).Select(u => new { u.Id, u.Name, u.Role, u.Status, u.CompanyId, u.SecurityStamp, u.RowVersion }).SingleAsync(ct);
        page.CanReview = record.Pending && actor != record.UserId;
        object? source = null, funding = null;
        if (kind == "payouts")
        {
            var payout = await db.Payouts.AsNoTracking().SingleAsync(p => p.Id == id, ct);
            source = payout;
            if (payout.Method == "PayPal payout")
            {
                page.IsPayPalPayout = true;
                page.Facts.Add(new("PayPal recipient", payout.PayPalRecipient));
                page.Facts.Add(new("PayPal amount USD", payout.PayPalAmountUsd?.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)));
                page.Facts.Add(new("PayPal status", payout.PayPalState));
                if (payout.PayPalBatchId is not null) page.Facts.Add(new("PayPal batch reference", payout.PayPalBatchId));
                if (payout.Status != "requested") { page.CanReview = false; page.Issue = "PayPal status is reconciled automatically; this request cannot be paid or declined again."; }
                else if (!paypal.Available(db) || payout.PayPalMerchantId != paypal.MerchantId) page.Issue = "PayPal payouts are unavailable; this request cannot be approved.";
            }
            if (user.Role is "owner" or "expert")
            {
                var earnings = await payouts.GetMineAsync(user.Id, user.Role, ct);
                var earned = earnings.Items.Where(i => i.Status == "completed").Sum(i => i.Net);
                var reserved = earnings.Payouts.Where(p => p.Id != id && p.Status is "requested" or "approved" or "paid").Sum(p => p.Amount);
                var available = Math.Max(0, earned - reserved);
                funding = new { Items = earnings.Items.OrderBy(i => i.Id), Reservations = earnings.Payouts.OrderBy(p => p.Id) };
                page.Facts.Add(new("Completed earnings JOD", AdminFinancialPage.Money(earned))); page.Facts.Add(new("Available for this request JOD", AdminFinancialPage.Money(available)));
                if (record.Amount > available) page.Issue = "Completed earnings no longer cover this payout. Review the provider ledger before recording it as paid.";
            }
            else page.Issue = "The recipient no longer has an eligible provider account.";
            if (user.Role == "expert" && !await db.Experts.AnyAsync(e => e.UserId == user.Id && e.Status == "approved", ct)) page.Issue = "The expert profile is not approved for payouts.";
        }
        else if (kind == "topups")
        {
            var topup = await db.WalletTopUps.AsNoTracking().SingleAsync(t => t.Id == id, ct); source = topup;
            var reference = topup.Reference.Trim().ToUpperInvariant();
            var credited = await db.WalletTransactions.AnyAsync(w => w.WalletTopUpId == id, ct);
            var duplicate = await db.WalletTopUps.AnyAsync(t => t.Id != id && t.Status == "approved" && t.Reference.Trim().ToUpper() == reference, ct);
            funding = new { Credited = credited, Duplicate = duplicate };
            if (user.Role == "company") page.Issue = "Company accounts use invoices and cannot receive personal wallet credit.";
            if (duplicate) page.Issue = "This transfer reference was already used for another approved wallet credit.";
            if (topup.Reference.Trim().Length < 3 || topup.Reference.Any(char.IsControl)) page.Issue = "The transfer reference needs manual reconciliation.";
            if (credited) { page.Issue = "A wallet credit already exists. Reconcile the ledger before changing this request."; page.CanReview = false; }
        }
        else
        {
            var invoice = await db.CompanyInvoices.AsNoTracking().SingleAsync(i => i.Id == record.InvoiceId, ct);
            var company = await db.Companies.AsNoTracking().SingleAsync(c => c.Id == invoice.CompanyId, ct);
            var attempt = await db.PaymentAttempts.AsNoTracking().SingleAsync(p => p.Id == id, ct);
            var lines = await db.CompanyInvoiceLines.AsNoTracking().Where(l => l.InvoiceId == invoice.Id).OrderBy(l => l.Id).ToListAsync(ct);
            var bookingsIds = lines.Where(l => l.BookingId != null).Select(l => l.BookingId!.Value).ToArray();
            var bookings = await db.Bookings.AsNoTracking().Where(b => bookingsIds.Contains(b.Id)).OrderBy(b => b.Id).ToListAsync(ct);
            var sessionsIds = lines.Where(l => l.ConsultationId != null).Select(l => l.ConsultationId!.Value).ToArray();
            var sessions = await db.Consultations.AsNoTracking().Where(c => sessionsIds.Contains(c.Id)).OrderBy(c => c.Id).ToListAsync(ct);
            var subscriptionsIds = lines.Where(l => l.SubscriptionId != null).Select(l => l.SubscriptionId!.Value).ToArray();
            var subscriptions = await db.Subscriptions.AsNoTracking().Where(s => subscriptionsIds.Contains(s.Id)).OrderBy(s => s.Id).ToListAsync(ct);
            var planCodes = subscriptions.Select(s => s.PlanCode).ToArray();
            var plans = await db.SubscriptionPlans.AsNoTracking().Where(p => planCodes.Contains(p.Code)).OrderBy(p => p.Code).ToListAsync(ct);
            var otherSubscription = await db.Subscriptions.AnyAsync(s => s.CompanyId == company.Id && s.Status == "active" && s.PeriodEnd > DateTime.UtcNow && !subscriptionsIds.Contains(s.Id), ct);
            funding = new { OtherActiveSubscription = otherSubscription };
            if (subscriptions.Count > 1 || subscriptions.Count > 0 && otherSubscription) page.Issue = "An active company subscription already exists. Reconcile the invoice before activating another plan.";
            source = new { Attempt = attempt, Invoice = invoice, Company = company, Lines = lines, Bookings = bookings, Sessions = sessions, Subscriptions = subscriptions, Plans = plans };
            page.Facts.Add(new("Invoice", invoice.InvoiceNumber)); page.Facts.Add(new("Invoice total JOD", AdminFinancialPage.Money(invoice.Total))); page.Facts.Add(new("Invoice status", invoice.Status));
            page.Lines = lines.Select(l => new FinanceFact(l.Description, AdminFinancialPage.Money(l.Amount) + " " + invoice.Currency)).ToList();
            if (user.Role != "company" || user.CompanyId != company.Id || company.Status != "approved") page.Issue = "The submitter is not an active representative of this approved company.";
            if (invoice.Status is not ("issued" or "overdue") || invoice.Currency != "JOD" || attempt.Currency != invoice.Currency || attempt.Amount != invoice.Total || invoice.Total <= 0 || lines.Count == 0 || lines.Sum(l => l.Amount) != invoice.Total)
                page.Issue = "The reference amount, currency or invoice lines do not match the payable invoice.";
            if (string.IsNullOrWhiteSpace(attempt.ExternalPaymentId)) page.Issue = "A payment reference is required before invoice settlement.";
            foreach (var line in lines)
            {
                if (line.BookingId is int bookingId)
                {
                    var b = bookings.SingleOrDefault(b => b.Id == bookingId);
                    if (b is null || b.CompanyId != company.Id || b.Payer != "company" || b.TotalFee != line.Amount || b.PaymentStatus != "invoiced" || b.Status is not ("approved" or "confirmed" or "completed") || b.Status == "completed" && !BookingTime.HasEnded(b) || b.Status == "approved" && !BookingTime.HasEnded(b) && (b.PayBy == null || b.PayBy <= DateTime.UtcNow))
                        page.Issue = "A workspace reservation changed, expired or is no longer eligible for this invoice. Reconcile it before settlement.";
                }
                else if (line.ConsultationId is int sessionId)
                {
                    var c = sessions.SingleOrDefault(c => c.Id == sessionId); var ended = c is not null && c.SessionDate.ToDateTime(c.SessionTime).AddHours(1) <= BookingTime.JordanNow;
                    if (c is null || c.CompanyId != company.Id || c.Payer != "company" || c.TotalFee != line.Amount || c.PaymentStatus != "invoiced" || c.Status is not ("approved" or "confirmed" or "completed") || c.Status == "completed" && !ended || c.Status == "approved" && !ended && (c.PayBy == null || c.PayBy <= DateTime.UtcNow))
                        page.Issue = "An expert session changed, expired or is no longer eligible for this invoice. Reconcile it before settlement.";
                }
                else if (line.SubscriptionId is int subscriptionId)
                {
                    var s = subscriptions.SingleOrDefault(s => s.Id == subscriptionId); var p = plans.SingleOrDefault(p => p.Code == s?.PlanCode);
                    if (s is null || s.CompanyId != company.Id || s.Provider != "invoice" || s.Status != "pending" || s.CancelAtPeriodEnd || s.PeriodEnd <= DateTime.UtcNow || p is null || !p.IsActive || p.Currency != "JOD" || line.Amount <= 0 || p.BillingInterval is not ("month" or "year") ||
                        (p.BillingInterval == "year" ? s.PeriodStart.AddYears(1) : s.PeriodStart.AddMonths(1)) != s.PeriodEnd)
                        page.Issue = "The subscription or plan changed and needs reconciliation before activation.";
                }
            }
            var priorSuccess = await db.PaymentAttempts.AnyAsync(p => p.InvoiceId == invoice.Id && p.Id != id && p.Status == "succeeded", ct);
            if (priorSuccess) page.Issue = "This invoice already has a successful payment record.";
            if (assistantOnly)
            {
                var reference = attempt.ExternalPaymentId?.Trim().ToUpperInvariant();
                var hasReference = !string.IsNullOrEmpty(reference);
                var reused = hasReference && await db.PaymentAttempts.AsNoTracking().AnyAsync(p =>
                    p.Id != id && p.Provider == "bank_transfer" && (p.Status == "pending" || p.Status == "succeeded") &&
                    p.ExternalPaymentId != null && p.ExternalPaymentId.Trim().ToUpper() == reference, ct);
                // Demo status is corroborated by the application-owned audit entry, not just a user-supplied prefix.
                var demo = false;
                if (reference is not null && System.Text.RegularExpressions.Regex.Match(reference, @"^DEMO-(CLIQ|CARD)-[0-9]+-[0-9A-F]{8}$") is { Success: true } demoMatch)
                {
                    var method = demoMatch.Groups[1].Value.ToLowerInvariant();
                    var auditText = $"Simulated {method} reference submitted for invoice {invoice.Id}.";
                    var from = attempt.CreatedAt.AddSeconds(-10);
                    var through = attempt.CreatedAt.AddSeconds(10);
                    demo = await db.AuditLog.AsNoTracking().AnyAsync(a => a.Action == "company_demo_reference_submitted" &&
                        a.ActorId == attempt.UserId && a.Detail == auditText && a.CreatedAt >= from && a.CreatedAt <= through, ct);
                }
                page.InvoiceChecks = new(invoice.InvoiceNumber, invoice.Status, invoice.Total, invoice.Currency,
                    lines.Count > 0 && lines.Sum(l => l.Amount) == invoice.Total, hasReference, reused, priorSuccess, demo);
            }
        }
        if (user.Status != "active") page.Issue = "The recipient account is inactive. Review its status before approving a financial change.";
        if (actor == record.UserId) page.Issue = "You cannot approve or decline your own financial request.";
        if (record.Amount <= 0 || record.Amount > 1_000_000 || decimal.Round(record.Amount, 2) != record.Amount || record.Currency != "JOD") page.Issue = "The amount or currency is not eligible for this financial action.";
        page.CanApprove = page.CanReview && page.Issue is null;
        if (assistantOnly) return new(page, "");
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { Record = source, User = user, Funding = funding })))); return new(page, hash);
    }
    private string Protect(int actor, string stamp, Snapshot state, string? decision, string? note) => tokens.Protect(JsonSerializer.Serialize(new Review(actor, stamp, state.Page.Record!.Id, state.Page.Record.Kind, state.Hash, decision, note, DateTime.UtcNow.AddMinutes(5))));
    private Review Read(int actor, string stamp, string token)
    {
        Review review; try { review = JsonSerializer.Deserialize<Review>(tokens.Unprotect(token)) ?? throw new CryptographicException(); } catch (Exception ex) when (ex is CryptographicException or JsonException or ArgumentException) { throw new AdminOperationException("The financial confirmation is invalid. Reopen the record."); }
        if (review.Actor != actor || review.Stamp != stamp || review.Expires <= DateTime.UtcNow || review.Kind is not ("payouts" or "topups" or "invoices")) throw new DbUpdateConcurrencyException(); return review;
    }
    public async Task<AdminFinancialPage> ReviewAsync(int actor, string stamp, ReviewAdminFinance form, CancellationToken ct)
    {
        System.ComponentModel.DataAnnotations.Validator.ValidateObject(form, new(form), true); var review = Read(actor, stamp, form.Token); if (review.Decision is not null) throw new DbUpdateConcurrencyException();
        var state = await State(actor, stamp, review.Id, review.Kind, ct) ?? throw new KeyNotFoundException(); if (state.Hash != review.Hash || !state.Page.CanReview) throw new DbUpdateConcurrencyException();
        if (form.Decision == "approved" && !state.Page.CanApprove) throw new AdminOperationException(state.Page.Issue!);
        state.Page.Decision = form.Decision; state.Page.Note = string.IsNullOrWhiteSpace(form.Note) ? null : form.Note.Trim(); state.Page.ConfirmToken = Protect(actor, stamp, state, form.Decision, state.Page.Note); return state.Page;
    }
    public async Task<string> ConfirmAsync(int actor, string stamp, string token, CancellationToken ct)
    {
        var review = Read(actor, stamp, token); if (review.Decision is not ("approved" or "rejected")) throw new AdminOperationException("Choose an approved or rejected financial decision.");
        await RequireAdmin(actor, stamp, ct); var hint = await Records(review.Kind).SingleOrDefaultAsync(r => r.Id == review.Id, ct) ?? throw new KeyNotFoundException();
        var lines = hint.InvoiceId is int invoiceId ? await db.CompanyInvoiceLines.AsNoTracking().Where(l => l.InvoiceId == invoiceId).OrderBy(l => l.Id).ToListAsync(ct) : [];
        // Serialize privilege changes and financial decisions; re-read all values under SQL locks.
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await db.Database.ExecuteSqlRawAsync("DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource=N'Nexus.Admin.AccountChanges', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000; IF @r<0 THROW 50001, 'Financial administration is busy.', 1;", ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK,HOLDLOCK) WHERE id={actor}", ct); await RequireAdmin(actor, stamp, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK,HOLDLOCK) WHERE id={hint.UserId}", ct);
        if (hint.InvoiceId is int invoice)
        {
            var company = await db.CompanyInvoices.Where(i => i.Id == invoice).Select(i => i.CompanyId).SingleAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.companies WITH (UPDLOCK,HOLDLOCK) WHERE id={company}", ct);
            foreach (var line in lines.OrderBy(l => l.BookingId ?? l.ConsultationId ?? l.SubscriptionId))
            {
                if (line.BookingId is int b) await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.bookings WITH (UPDLOCK,HOLDLOCK) WHERE id={b}", ct);
                if (line.ConsultationId is int c) await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.consultations WITH (UPDLOCK,HOLDLOCK) WHERE id={c}", ct);
                if (line.SubscriptionId is int s) await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.subscriptions WITH (UPDLOCK,HOLDLOCK) WHERE id={s}", ct);
            }
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.company_invoices WITH (UPDLOCK,HOLDLOCK) WHERE id={invoice}", ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.payment_attempts WITH (UPDLOCK,HOLDLOCK) WHERE id={review.Id}", ct);
        }
        else if (review.Kind == "payouts") await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.payouts WITH (UPDLOCK,HOLDLOCK) WHERE id={review.Id}", ct);
        else await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.wallet_top_ups WITH (UPDLOCK,HOLDLOCK) WHERE id={review.Id}", ct);
        var state = await State(actor, stamp, review.Id, review.Kind, ct) ?? throw new KeyNotFoundException(); if (state.Hash != review.Hash || review.Expires <= DateTime.UtcNow || !state.Page.CanReview) throw new DbUpdateConcurrencyException();
        if (review.Decision == "approved" && !state.Page.CanApprove) throw new AdminOperationException(state.Page.Issue!);
        if (review.Kind == "payouts")
        { if (!await payouts.DecideAsync(review.Id, actor, new() { Decision = review.Decision == "approved" ? "paid" : "rejected", Note = review.Note }, ct)) throw new DbUpdateConcurrencyException(); }
        else if (review.Kind == "topups")
        { if (!await topUps.DecideAsync(review.Id, actor, review.Decision!, ct)) throw new DbUpdateConcurrencyException(); }
        else await SettleInvoice(review, ct);
        db.AuditLog.Add(new AuditLog { ActorId = actor, Action = "admin_finance_" + review.Decision, Detail = $"{review.Kind} {review.Id}; note: {review.Note}" }); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return review.Kind;
    }
    // Called only after every line passes review inside the same transaction.
    private async Task SettleInvoice(Review review, CancellationToken ct)
    {
        var attempt = await db.PaymentAttempts.SingleAsync(p => p.Id == review.Id, ct); var now = DateTime.UtcNow;
        attempt.Status = review.Decision == "approved" ? "succeeded" : "failed"; attempt.UpdatedAt = now; attempt.CompletedAt = now;
        if (review.Decision == "approved")
        {
            var invoice = await db.CompanyInvoices.SingleAsync(i => i.Id == attempt.InvoiceId, ct); invoice.Status = "paid"; invoice.PaidAt = now;
            var lines = await db.CompanyInvoiceLines.Where(l => l.InvoiceId == invoice.Id).ToListAsync(ct); var users = new HashSet<int>();
            foreach (var line in lines)
            {
                if (line.BookingId is int b) { var booking = await db.Bookings.SingleAsync(x => x.Id == b, ct); booking.PaymentStatus = "paid"; booking.PaymentMethod = "invoice"; booking.PaidAt = now; booking.Status = BookingTime.HasEnded(booking) ? "completed" : "confirmed"; users.Add(booking.UserId); }
                else if (line.ConsultationId is int c) { var session = await db.Consultations.SingleAsync(x => x.Id == c, ct); session.PaymentStatus = "paid"; session.PaymentMethod = "invoice"; session.PaidAt = now; session.Status = session.SessionDate.ToDateTime(session.SessionTime).AddHours(1) <= BookingTime.JordanNow ? "completed" : "confirmed"; users.Add(session.UserId); }
                else if (line.SubscriptionId is int s) { var subscription = await db.Subscriptions.SingleAsync(x => x.Id == s, ct); var plan = await db.SubscriptionPlans.SingleAsync(p => p.Code == subscription.PlanCode, ct); subscription.Status = "active"; subscription.StartedAt = now; subscription.PeriodStart = now; subscription.PeriodEnd = plan.BillingInterval == "year" ? now.AddYears(1) : now.AddMonths(1); subscription.UpdatedAt = now; }
            }
            var others = await db.PaymentAttempts.Where(p => p.InvoiceId == invoice.Id && p.Id != attempt.Id && p.Status == "pending").ToListAsync(ct); foreach (var other in others) { other.Status = "cancelled"; other.UpdatedAt = now; other.CompletedAt = now; }
            await db.SaveChangesAsync(ct); foreach (var user in users) await loyalty.SyncPointsAsync(user, ct);
        }
        db.Notifications.Add(new Notification { UserId = attempt.UserId, Type = review.Decision == "approved" ? "paid" : "declined", Title = review.Decision == "approved" ? "Company invoice reference approved" : "Company invoice reference declined", Body = review.Note ?? "Your invoice payment reference was reviewed." });
    }
    public async Task<List<string[]>> ExportAsync(int actor, string stamp, AdminFinancialQuery query, CancellationToken ct)
    {
        await RequireAdmin(actor, stamp, ct);
        if (query.Tab == "revenue")
        {
            var rows = Ledger(query); if (await rows.CountAsync(ct) > 5000) throw new AdminOperationException("Narrow the filters to export at most 5,000 rows.");
            return (await rows.OrderByDescending(r => r.Date).ThenBy(r => r.Kind).ThenByDescending(r => r.Id).ToListAsync(ct)).Select(r => new[] { r.Reference, r.Kind, r.Name, r.Date.ToString("yyyy-MM-dd"), r.Status, AdminFinancialPage.Money(r.Gross), AdminFinancialPage.Money(r.Cut), AdminFinancialPage.Money(r.Net) }).ToList();
        }
        var records = Filter(query); if (await records.CountAsync(ct) > 5000) throw new AdminOperationException("Narrow the filters to export at most 5,000 rows.");
        return (await records.OrderByDescending(r => r.Id).ToListAsync(ct)).Select(r => new[] { r.DisplayReference, r.Kind, r.Name, r.Role, r.Status, AdminFinancialPage.Money(r.Amount), r.Currency, r.Reference ?? "", r.CreatedAt.ToString("yyyy-MM-dd"), r.Note ?? "" }).ToList();
    }
}
