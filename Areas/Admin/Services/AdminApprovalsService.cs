using System.Data;
using NEXUS_Masterpiece_Orange.Areas.Owners.Services;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Services;

public sealed class AdminApprovalsService(NexusDbContext db, IDataProtectionProvider protection, PrivateApprovalDocuments documents)
{
    private readonly IDataProtector tokens = protection.CreateProtector("Nexus.Admin.Approvals.v1");
    private sealed record Review(int Actor, string Stamp, int Id, string Hash, string? Decision, string? Note, DateTime Expires);
    private sealed record Applicant(int Id, string Name, string Email, string Role, string Status, int? CompanyId, string Stamp, byte[] Version);
    private sealed record Snapshot(ApprovalRequest Request, Applicant Applicant, object? Target, List<ApprovalDocument> Files, bool Newer, string Hash, AdminApprovalsPage Page);
    private async Task<string> RequireAdmin(int actor, string stamp, CancellationToken ct) =>
        await db.Users.AsNoTracking().Where(u => u.Id == actor && u.Role == "admin" && u.Status == "active" && u.SecurityStamp == stamp)
            .Select(u => u.Name).SingleOrDefaultAsync(ct) ?? throw new UnauthorizedAccessException();

    private IQueryable<ApprovalCard> Cards() => from request in db.ApprovalRequests.AsNoTracking()
                                                join user in db.Users on request.SubmittedBy equals user.Id
                                                select new ApprovalCard
                                                {
                                                    Id = request.Id,
                                                    Kind = request.Kind,
                                                    Status = request.Status,
                                                    Name = user.Name,
                                                    Email = user.Email,
                                                    Note = request.Note,
                                                    DocumentType = request.DocType,
                                                    Submitted = request.SubmittedAt,
                                                    Decided = request.DecidedAt,
                                                    Reviewer = db.Users.Where(u => u.Id == request.DecidedBy).Select(u => u.Name).FirstOrDefault(),
                                                    Title = request.Kind == "space" ? db.Spaces.Where(s => s.Id == request.SpaceId).Select(s => s.Name).FirstOrDefault() :
                                                        request.Kind == "expert" ? db.Experts.Where(e => e.Id == request.ExpertId).Select(e => e.Title).FirstOrDefault() :
                                                        request.Kind == "company" ? db.Companies.Where(c => c.Id == request.CompanyId).Select(c => c.Name).FirstOrDefault() : request.DocType
                                                };

    public async Task<AdminApprovalsPage> ListAsync(int actor, string stamp, AdminApprovalsQuery query, CancellationToken ct)
    {
        var page = new AdminApprovalsPage { Name = await RequireAdmin(actor, stamp, ct), Query = query };
        page.Pending = await db.ApprovalRequests.CountAsync(a => a.Status == "pending", ct);
        page.Reviewed = await db.ApprovalRequests.CountAsync(a => a.Status != "pending", ct);
        var rows = Cards().Where(a => query.Tab == "pending" ? a.Status == "pending" : a.Status != "pending");
        if (query.Kind == "removal") rows = rows.Where(a => a.Kind == "space" && a.DocumentType == WorkspaceRemovalRules.DocumentType);
        else if (!string.IsNullOrEmpty(query.Kind)) rows = rows.Where(a => a.Kind == query.Kind && a.DocumentType != WorkspaceRemovalRules.DocumentType);
        if (!string.IsNullOrWhiteSpace(query.Search)) { var term = query.Search.Trim(); int.TryParse(term, out var id); rows = rows.Where(a => a.Id == id || a.Name.Contains(term) || a.Email.Contains(term) || a.Title != null && a.Title.Contains(term)); }
        page.Total = await rows.CountAsync(ct); query.Page = Math.Clamp(query.Page, 1, page.Pages);
        page.Records = await rows.OrderByDescending(a => a.Submitted).ThenByDescending(a => a.Id).Skip((query.Page - 1) * 12).Take(12).ToListAsync(ct); return page;
    }

    public async Task<AdminApprovalsPage?> DetailsAsync(int actor, string stamp, int id, CancellationToken ct)
    {
        var state = await StateAsync(actor, stamp, id, ct); if (state is null) return null;
        if (state.Page.CanReview) state.Page.EditToken = Protect(actor, stamp, state, null, null);
        if (state.Request.Status != "pending")
        {
            var prefix = $"Approval {id};";
            var detail = await db.AuditLog.AsNoTracking().Where(a => (a.Action == "admin_approval_approved" || a.Action == "admin_approval_rejected") && a.Detail != null && a.Detail.StartsWith(prefix)).OrderByDescending(a => a.Id).Select(a => a.Detail).FirstOrDefaultAsync(ct);
            var index = detail?.IndexOf("; note: ", StringComparison.Ordinal) ?? -1;
            if (index >= 0) state.Page.Record!.DecisionNote = detail![(index + 8)..];
        }
        return state.Page;
    }

    private async Task<Snapshot?> StateAsync(int actor, string stamp, int id, CancellationToken ct)
    {
        var name = await RequireAdmin(actor, stamp, ct);
        var request = await db.ApprovalRequests.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id, ct); if (request is null) return null;
        var user = await db.Users.AsNoTracking().Where(u => u.Id == request.SubmittedBy).Select(u => new Applicant(u.Id, u.Name, u.Email, u.Role, u.Status, u.CompanyId, u.SecurityStamp, u.RowVersion)).SingleAsync(ct);
        object? target = request.Kind switch
        {
            "space" => await db.Spaces.AsNoTracking().SingleOrDefaultAsync(s => s.Id == request.SpaceId, ct),
            "expert" => await db.Experts.AsNoTracking().SingleOrDefaultAsync(e => e.Id == request.ExpertId, ct),
            "company" => await db.Companies.AsNoTracking().SingleOrDefaultAsync(c => c.Id == request.CompanyId, ct),
            _ => null
        };
        var isRemoval = request.Kind == "space" && request.DocType == WorkspaceRemovalRules.DocumentType;
        var removalLock = request.Kind == "space" && !isRemoval && await WorkspaceRemovalRules.Requests(db).AnyAsync(a => a.SpaceId == request.SpaceId && (a.Status == "pending" || a.Status == "approved"), ct);
        var newer = await db.ApprovalRequests.AnyAsync(a => a.Id > id && a.Kind == request.Kind && (request.Kind != "space" || (a.DocType == WorkspaceRemovalRules.DocumentType) == isRemoval) &&
            (request.Kind == "verification" ? a.SubmittedBy == request.SubmittedBy : request.Kind == "space" ? a.SpaceId == request.SpaceId : request.Kind == "expert" ? a.ExpertId == request.ExpertId : a.CompanyId == request.CompanyId), ct);
        var related = request.Kind == "verification" || isRemoval ? null : await db.ApprovalRequests.AsNoTracking().Where(a => a.Kind == "verification" && a.SubmittedBy == user.Id).OrderByDescending(a => a.Id).FirstOrDefaultAsync(ct);
        var files = await db.ApprovalDocuments.AsNoTracking().Where(d => d.ApprovalId == id || related != null && d.ApprovalId == related.Id).OrderBy(d => d.Id).ToListAsync(ct);
        var portfolioUrl = user.Role == "expert" ? VerificationDocumentRules.ReadPortfolioUrl((related ?? request).Note) : null;
        var proofCount = files.Count + (portfolioUrl is null ? 0 : 1);
        var fileHashes = new List<string>(); bool available = proofCount is >= 1 and <= 3;
        foreach (var file in files.Take(6))
        {
            var opened = await documents.OpenAsync(actor, stamp, file.Id, ct);
            if (opened is null) { available = false; fileHashes.Add($"{file.Id}:unavailable"); continue; }
            await using var content = opened.Value.Content;
            fileHashes.Add(file.Id + ":" + Convert.ToHexString(await SHA256.HashDataAsync(content, ct)));
        }
        var page = new AdminApprovalsPage
        {
            Name = name,
            Record = await Cards().SingleAsync(a => a.Id == id, ct),
            RelatedVerification = related?.Id,
            VerificationStatus = related?.Status,
            PortfolioUrl = portfolioUrl,
            Files = files.Select(d => new ApprovalFileCard(d.Id, d.FileName, d.MimeType, d.SizeBytes, d.DocumentType ?? request.DocType)).ToList(),
            CanReview = request.Status == "pending" && actor != user.Id && !removalLock
        };
        if (!isRemoval && target is Space workspace && workspace.OwnerId == user.Id)
            page.Workspace = await AdminApplicationDetails.WorkspaceAsync(db, workspace, request.Id, ct);
        else if (target is Expert profile && profile.UserId == user.Id)
            page.Expert = await AdminApplicationDetails.ExpertAsync(db, profile, ct);
        else page.Facts = Facts(target);
        page.ApprovalIssue = actor == user.Id ? "You cannot review your own application." : user.Status != "active" ? "The applicant account is not active." : newer ? "A newer application exists. Review the latest request instead." :
            request.Kind == "verification" ? (!available || user.Role is not ("owner" or "expert" or "company") ? "Valid verification evidence from an eligible provider account is required before approval." : null) :
            target switch
            {
                Space s when s.OwnerId == user.Id && s.Status == "pending" && user.Role is "user" or "owner" or "admin" => null,
                Expert e when e.UserId == user.Id && e.Status == "pending" && user.Role is "user" or "expert" => null,
                Company c when c.Id == user.CompanyId && c.Status == "pending" && user.Role is "user" or "company" => null,
                _ => "The target is missing, no longer pending or does not belong to this applicant. You may decline this request without changing unrelated records."
            };
        if (isRemoval)
        {
            page.ApprovalIssue = actor == user.Id || newer || user.Status != "active" || user.Role != "owner" || target is not Space removed || removed.OwnerId != user.Id
                ? "The request no longer matches an eligible workspace owner." : 
                await WorkspaceRemovalRules.Requests(db).AnyAsync(a => a.SpaceId == request.SpaceId && a.Status == "approved", ct)
                    ? "This workspace was already archived." : await WorkspaceRemovalRules.BlockingIssueAsync(db, removed.Id, user.Id, ct);
        }
        else if (removalLock) page.ApprovalIssue = "A removal request is pending or this workspace is archived. Review the removal request separately.";
        else if (page.ApprovalIssue is null && target is Space listing)
        {
            var issues = await NEXUS_Masterpiece_Orange.Areas.Spaces.Services.WorkspaceSetupRules.IssuesAsync(db, listing, ct);
            if (issues.Count > 0) page.ApprovalIssue = "The owner must finish the workspace setup before approval. " + string.Join(" ", issues);
        }
        page.CanApprove = page.CanReview && page.ApprovalIssue is null;
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { Request = request, Applicant = user, Target = target, Workspace = page.Workspace, Expert = page.Expert, Files = files, FileHashes = fileHashes, Newer = newer, Related = related, RemovalLock = removalLock, Issue = page.ApprovalIssue }))));
        return new(request, user, target, files, newer, hash, page);
    }

    public async Task<byte[]?> WorkspaceImageAsync(int actor, string stamp, int approvalId, int imageId, CancellationToken ct)
    {
        await RequireAdmin(actor, stamp, ct);
        return await (from request in db.ApprovalRequests.AsNoTracking()
                      join space in db.Spaces on request.SpaceId equals space.Id
                      join image in db.SpaceImages on space.Id equals image.SpaceId
                      where request.Id == approvalId && request.Kind == "space" && space.OwnerId == request.SubmittedBy && image.Id == imageId
                      select image.Content).SingleOrDefaultAsync(ct);
    }

    public async Task<byte[]?> AvatarAsync(int actor, string stamp, int approvalId, CancellationToken ct)
    {
        await RequireAdmin(actor, stamp, ct);
        return await (from request in db.ApprovalRequests.AsNoTracking()
                      join expert in db.Experts on request.ExpertId equals expert.Id
                      join user in db.Users on expert.UserId equals user.Id
                      where request.Id == approvalId && request.Kind == "expert" && expert.UserId == request.SubmittedBy
                      select user.AvatarImage).SingleOrDefaultAsync(ct);
    }

    private static List<ApprovalFact> Facts(object? target) => target switch
    {
        Space s => [new("Workspace", s.Name), new("City", s.City), new("Area", s.Area), new("Address", s.Address), new("Description", s.Description), new("Daily rate JOD", s.DailyPrice.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))],
        Expert e => [new("Professional title", e.Title), new("Biography", e.Bio), new("Hourly rate JOD", e.HourlyRate.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture))],
        Company c => [new("Company name", c.Name), new("Industry", c.Industry), new("City", c.City), new("Contact email", c.ContactEmail), new("Tax ID", c.TaxId), new("Website", c.Website)],
        _ => []
    };
    private string Protect(int actor, string stamp, Snapshot state, string? decision, string? note) => tokens.Protect(JsonSerializer.Serialize(new Review(actor, stamp, state.Request.Id, state.Hash, decision, note, DateTime.UtcNow.AddMinutes(5))));
    private Review Read(int actor, string stamp, string token)
    {
        Review value;
        try { value = JsonSerializer.Deserialize<Review>(tokens.Unprotect(token)) ?? throw new CryptographicException(); }
        catch (Exception ex) when (ex is CryptographicException or JsonException or ArgumentException) { throw new AdminOperationException("The confirmation is invalid. Reopen the record before trying again."); }
        if (value.Actor != actor || value.Stamp != stamp || value.Expires <= DateTime.UtcNow) throw new DbUpdateConcurrencyException(); return value;
    }
    public async Task<AdminApprovalsPage> ReviewAsync(int actor, string stamp, ReviewAdminApproval form, CancellationToken ct)
    {
        System.ComponentModel.DataAnnotations.Validator.ValidateObject(form, new(form), true);
        var review = Read(actor, stamp, form.Token); if (review.Decision is not null) throw new DbUpdateConcurrencyException();
        var state = await StateAsync(actor, stamp, review.Id, ct) ?? throw new KeyNotFoundException();
        if (review.Hash != state.Hash || !state.Page.CanReview) throw new DbUpdateConcurrencyException();
        if (form.Decision == "approved" && !state.Page.CanApprove) throw new AdminOperationException(state.Page.ApprovalIssue!);
        state.Page.Decision = form.Decision; state.Page.Note = string.IsNullOrWhiteSpace(form.Note) ? null : form.Note.Trim();
        state.Page.ConfirmToken = Protect(actor, stamp, state, form.Decision, state.Page.Note); return state.Page;
    }
    public async Task ConfirmAsync(int actor, string stamp, string token, CancellationToken ct)
    {
        var review = Read(actor, stamp, token); if (review.Decision is not ("approved" or "rejected")) throw new AdminOperationException("Choose a valid approval decision.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await db.Database.ExecuteSqlRawAsync("DECLARE @result int; EXEC @result=sys.sp_getapplock @Resource=N'Nexus.Admin.AccountChanges', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000; IF @result<0 THROW 50001, 'Account changes are busy. Retry shortly.', 1;", ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK,HOLDLOCK) WHERE id={actor}", ct);
        await RequireAdmin(actor, stamp, ct);
        var applicant = await db.ApprovalRequests.AsNoTracking().Where(a => a.Id == review.Id).Select(a => (int?)a.SubmittedBy).SingleOrDefaultAsync(ct) ?? throw new KeyNotFoundException();
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK,HOLDLOCK) WHERE id={applicant}", ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.approval_requests WITH (UPDLOCK,HOLDLOCK) WHERE id={review.Id}", ct);
        var state = await StateAsync(actor, stamp, review.Id, ct) ?? throw new KeyNotFoundException();
        if (review.Hash != state.Hash || review.Expires <= DateTime.UtcNow || !state.Page.CanReview) throw new DbUpdateConcurrencyException();
        var approve = review.Decision == "approved"; if (approve && !state.Page.CanApprove) throw new AdminOperationException(state.Page.ApprovalIssue!);
        // Declining an obsolete/mismatched request closes only the request; it must not suspend an unrelated/current provider.
        var targetChanged = false;
        var isRemoval = state.Request.Kind == "space" && state.Request.DocType == WorkspaceRemovalRules.DocumentType;
        if (isRemoval && approve && state.Target is Space removed)
        {
            db.Attach(removed);
            removed.Status = "paused";
            db.Entry(removed).Property(s => s.Name).IsModified = true;
            foreach (var pending in await db.ApprovalRequests.Where(a => a.SpaceId == removed.Id && a.Kind == "space" && a.DocType != WorkspaceRemovalRules.DocumentType && a.Status == "pending").ToListAsync(ct))
            {
                pending.Status = "withdrawn";
                pending.DecidedAt = DateTime.UtcNow;
                pending.Note = "Workspace removal approved; publication request closed.";
            }
        }
        else if (!isRemoval && !state.Newer)
        {
            if (state.Target is Space space && space.OwnerId == applicant && space.Status == "pending")
            { db.Attach(space); space.Status = approve ? "active" : "rejected"; targetChanged = true; }
            if (state.Target is Expert expert && expert.UserId == applicant && expert.Status == "pending")
            { db.Attach(expert); expert.Status = approve ? "approved" : "suspended"; targetChanged = true; }
            if (state.Target is Company company && company.Id == state.Applicant.CompanyId && company.Status == "pending")
            { db.Attach(company); company.Status = approve ? "approved" : "suspended"; targetChanged = true; }
        }
        if (approve && targetChanged)
        {
            var user = await db.Users.SingleAsync(u => u.Id == applicant, ct);
            if (user.Role == "user") user.Role = state.Request.Kind switch { "space" => "owner", "expert" => "expert", _ => "company" };
            // Publishing a listing does not change an existing owner's identity or permissions.
            // Keep their live session while still invalidating credentials after a role/eligibility change.
            if (state.Request.Kind != "space" || state.Applicant.Role != "owner")
                user.SecurityStamp = Guid.NewGuid().ToString("N");
        }
        var request = await db.ApprovalRequests.SingleAsync(a => a.Id == review.Id, ct);
        request.Status = review.Decision; request.DecidedBy = actor; request.DecidedAt = DateTime.UtcNow;
        db.AuditLog.Add(new AuditLog { ActorId = actor, Action = "admin_approval_" + review.Decision, Detail = $"Approval {review.Id}; decision {review.Decision}; note: {review.Note}" });
        db.Notifications.Add(new Notification { UserId = applicant, Type = approve ? "approved" : "declined", Title = isRemoval ? (approve ? "Workspace removal approved" : "Workspace removal declined") : $"Application #{review.Id} reviewed", Href = isRemoval ? "/Owners/Inventory" : $"/Common/Notifications/Approval/{review.Id}", Body = isRemoval ? (approve ? "Your workspace was archived. Historical reservations and payments were retained." : "Your workspace remains unchanged. " + review.Note) : review.Note ?? (approve ? "Your application was approved. Sign in again if your access has changed." : "Your application was declined. Review your submission and contact support if needed.") });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
}
