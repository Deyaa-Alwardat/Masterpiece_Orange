using System.Data;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Users.Services;

public class CompanyManagementService(NexusDbContext db)
{
    public async Task<CompanyApplicationResponse> ApplyAsync(int userId, ApplyCompanyRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var user = await db.Users.SingleOrDefaultAsync(item => item.Id == userId && item.Status == "active", ct)
            ?? throw new InvalidOperationException("An active account is required.");
        if (user.Role != "user") throw new InvalidOperationException("Only member accounts can apply for a company profile.");
        if (user.CompanyId.HasValue || await db.CompanyMembers.AnyAsync(item => item.UserId == userId, ct))
            throw new InvalidOperationException("This account is already linked to a company.");
        if (await db.ApprovalRequests.AnyAsync(item => item.SubmittedBy == userId && item.Kind == "company" && item.Status == "pending", ct))
            throw new InvalidOperationException("A company application is already awaiting review.");

        var company = new Company
        {
            Name = request.Name.Trim(),
            ContactEmail = user.Email,
            Industry = Clean(request.Industry),
            SizeRange = Clean(request.SizeRange),
            City = Clean(request.City),
            TaxId = Clean(request.TaxId),
            Website = Clean(request.Website),
            MonthlyBudget = request.MonthlyBudget,
            Status = "pending",
            CreatedAt = DateTime.UtcNow
        };
        db.Companies.Add(company);
        await db.SaveChangesAsync(ct);
        db.CompanyMembers.Add(new CompanyMember
        {
            CompanyId = company.Id,
            UserId = user.Id,
            Name = user.Name,
            Email = user.Email,
            JobTitle = "Company administrator",
            IsAdmin = true
        });
        db.ApprovalRequests.Add(new ApprovalRequest
        {
            SubmittedBy = user.Id,
            CompanyId = company.Id,
            Kind = "company",
            Status = "pending",
            SubmittedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new CompanyApplicationResponse(company.Id, company.Name, company.Status);
    }

    public async Task<CompanyProfileResponse?> GetMineAsync(int userId, CancellationToken ct)
    {
        var companyId = await FindCompanyIdAsync(userId, requireAdmin: false, ct);
        if (!companyId.HasValue) return null;
        var company = await db.Companies.AsNoTracking().SingleOrDefaultAsync(item => item.Id == companyId && item.Status == "approved", ct);
        if (company is null) return null;
        var team = await db.CompanyMembers.AsNoTracking().Where(item => item.CompanyId == company.Id)
            .OrderBy(item => item.IsAdmin ? 0 : 1).ThenBy(item => item.Name)
            .Select(item => new CompanyMemberResponse(item.Id, item.UserId, item.Name, item.Email, item.JobTitle, item.IsAdmin))
            .ToListAsync(ct);
        return new CompanyProfileResponse(company.Id, company.Name, company.ContactEmail, company.Industry,
            company.SizeRange, company.City, company.TaxId, company.Website, company.MonthlyBudget, company.Status, team);
    }

    public async Task<bool> UpdateAsync(int userId, UpdateCompanyRequest request, CancellationToken ct)
    {
        var companyId = await FindCompanyIdAsync(userId, requireAdmin: true, ct);
        if (!companyId.HasValue) return false;
        var company = await db.Companies.SingleOrDefaultAsync(item => item.Id == companyId && item.Status == "approved", ct);
        if (company is null) return false;
        company.Name = request.Name.Trim();
        company.Industry = Clean(request.Industry);
        company.SizeRange = Clean(request.SizeRange);
        company.City = Clean(request.City);
        company.TaxId = Clean(request.TaxId);
        company.Website = Clean(request.Website);
        company.MonthlyBudget = request.MonthlyBudget;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<CompanyMemberResponse> AddMemberAsync(int userId, AddCompanyMemberRequest request, CancellationToken ct)
    {
        var companyId = await FindCompanyIdAsync(userId, requireAdmin: true, ct)
            ?? throw new InvalidOperationException("An approved company administrator account is required.");
        var email = request.Email.Trim().ToLowerInvariant();
        if (await db.CompanyMembers.AnyAsync(item => item.CompanyId == companyId && item.Email == email, ct))
            throw new InvalidOperationException("This email is already on the company team.");
        var linkedUser = await db.Users.SingleOrDefaultAsync(item => item.Email == email, ct);
        if (linkedUser is not null && linkedUser.Status != "active")
            throw new InvalidOperationException("This account is not active.");
        var member = new CompanyMember
        {
            CompanyId = companyId,
            UserId = linkedUser?.Id,
            Name = request.Name.Trim(),
            Email = email,
            JobTitle = Clean(request.JobTitle),
            IsAdmin = false
        };
        db.CompanyMembers.Add(member);
        await db.SaveChangesAsync(ct);
        return new CompanyMemberResponse(member.Id, member.UserId, member.Name, member.Email, member.JobTitle, member.IsAdmin);
    }

    public async Task<bool> RemoveMemberAsync(int userId, int memberId, CancellationToken ct)
    {
        var companyId = await FindCompanyIdAsync(userId, requireAdmin: true, ct);
        if (!companyId.HasValue) return false;
        var member = await db.CompanyMembers.SingleOrDefaultAsync(item => item.Id == memberId && item.CompanyId == companyId, ct);
        if (member is null) return false;
        if (member.IsAdmin) throw new InvalidOperationException("The company administrator cannot be removed from the team.");
        if (member.UserId.HasValue)
        {
            var linkedUser = await db.Users.SingleOrDefaultAsync(item => item.Id == member.UserId, ct);
            if (linkedUser?.CompanyId == companyId.Value) linkedUser.CompanyId = null;
        }
        db.CompanyMembers.Remove(member);
        await db.SaveChangesAsync(ct);
        return true;
    }

    private async Task<int?> FindCompanyIdAsync(int userId, bool requireAdmin, CancellationToken ct)
    {
        var account = await db.Users.Where(item => item.Id == userId)
            .Select(item => new { item.CompanyId, item.Role }).SingleOrDefaultAsync(ct);
        if (account?.CompanyId is int linkedId && (!requireAdmin || account.Role == "company") &&
            await db.Companies.AnyAsync(item => item.Id == linkedId && item.Status == "approved", ct))
            return linkedId;
        return await (from member in db.CompanyMembers
                      join company in db.Companies on member.CompanyId equals company.Id
                      where member.UserId == userId && company.Status == "approved" && (!requireAdmin || member.IsAdmin)
                      select (int?)company.Id).FirstOrDefaultAsync(ct);
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
