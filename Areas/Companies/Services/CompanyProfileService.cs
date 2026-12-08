using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.Services;

public sealed class CompanyProfileService(NexusDbContext db, IUserProfileService profiles, IDataProtectionProvider protection)
{
    private readonly IDataProtector versions = protection.CreateProtector("Nexus.CompanyProfile.Version.v1");
    private sealed record Snapshot(int UserId, int CompanyId, string Stamp, string Hash, DateTime ExpiresAt);
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static string Hash(Company company) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
    {
        company.Name,
        company.ContactEmail,
        company.Industry,
        company.SizeRange,
        company.City,
        company.TaxId,
        company.Website,
        company.MonthlyBudget,
        company.Status
    })));
    public async Task<CompanyProfilePage?> LoadAsync(int userId, string stamp, CancellationToken ct)
    {
        var account = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId && u.Role == "company" && u.Status == "active" && u.SecurityStamp == stamp, ct);
        if (account is null) return null;
        var profile = await profiles.GetProfileAsync(userId, ct);
        if (profile is null) return null;
        var page = new CompanyProfilePage { Profile = profile, Personal = new() { Name = profile.Name, Phone = profile.Phone, City = profile.City, Bio = profile.Bio, RowVersion = Convert.ToBase64String(profile.RowVersion) } };
        var company = await db.Companies.AsNoTracking().SingleOrDefaultAsync(c => c.Id == account.CompanyId, ct);
        if (company is null) return page;
        page.CompanyStatus = company.Status; page.CompanyName = company.Name;
        page.CompanyEdit = new()
        {
            Name = company.Name,
            ContactEmail = company.ContactEmail,
            Industry = company.Industry,
            SizeRange = company.SizeRange,
            City = company.City,
            TaxId = company.TaxId,
            Website = company.Website,
            MonthlyBudget = company.MonthlyBudget,
            Token = versions.Protect(JsonSerializer.Serialize(new Snapshot(userId, company.Id, stamp, Hash(company), DateTime.UtcNow.AddHours(2))))
        };
        return page;
    }
    public async Task<bool> UpdatePersonalAsync(int userId, string stamp, UpdateProfileRequest form, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await LockAccountAsync(userId, ct);
        if (!await profiles.UpdateProfileAsync(userId, form, ct, "company", stamp)) return false;
        var companyId = await db.Users.Where(u => u.Id == userId).Select(u => u.CompanyId).SingleAsync(ct);
        // Keep the representative's team card in sync without editing any colleague or invitation.
        await db.CompanyMembers.Where(m => m.UserId == userId && m.CompanyId == companyId)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.Name, form.Name.Trim()), ct);
        await tx.CommitAsync(ct);
        return true;
    }
    public async Task<bool?> UpdateCompanyAsync(int userId, string stamp, CompanyProfileEdit form, CancellationToken ct)
    {
        Validator.ValidateObject(form, new ValidationContext(form), true);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await LockAccountAsync(userId, ct);
        var account = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId && u.Role == "company" && u.Status == "active" && u.SecurityStamp == stamp, ct);
        if (account?.CompanyId is not int companyId) return null;
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.companies WITH (UPDLOCK, HOLDLOCK) WHERE id = {companyId}", ct);
        var company = await db.Companies.SingleOrDefaultAsync(c => c.Id == companyId && (c.Status == "approved" || c.Status == "pending"), ct);
        if (company is null) return null;
        Snapshot? snapshot;
        try { snapshot = JsonSerializer.Deserialize<Snapshot>(versions.Unprotect(form.Token)); }
        catch (Exception ex) when (ex is CryptographicException or JsonException or ArgumentException) { throw new CompanyProfileConflictException(); }
        if (snapshot is null || snapshot.UserId != userId || snapshot.CompanyId != company.Id || snapshot.Stamp != stamp || snapshot.ExpiresAt <= DateTime.UtcNow || snapshot.Hash != Hash(company)) throw new CompanyProfileConflictException();
        var name = form.Name.Trim(); var tax = Clean(form.TaxId)?.ToUpperInvariant();
        var identityChanged = !string.Equals(company.Name, name, StringComparison.Ordinal) || !string.Equals(Clean(company.TaxId)?.ToUpperInvariant(), tax, StringComparison.Ordinal);
        company.Name = name; company.ContactEmail = Clean(form.ContactEmail)?.ToLowerInvariant();
        company.Industry = Clean(form.Industry); company.SizeRange = Clean(form.SizeRange);
        company.City = UpdateProfileRequest.Governorates.FirstOrDefault(c => c.Equals(form.City?.Trim(), StringComparison.OrdinalIgnoreCase));
        company.TaxId = tax; company.Website = Clean(form.Website); company.MonthlyBudget = form.MonthlyBudget;
        var reviewRequired = identityChanged && company.Status == "approved";
        if (reviewRequired) company.Status = "pending";
        if (company.Status == "pending" && !await db.ApprovalRequests.AnyAsync(r => r.CompanyId == company.Id && r.Kind == "company" && r.Status == "pending", ct))
            db.ApprovalRequests.Add(new ApprovalRequest { SubmittedBy = userId, CompanyId = company.Id, Kind = "company", Status = "pending", Note = "Company identity updated; review required.", SubmittedAt = DateTime.UtcNow });
        db.AuditLog.Add(new AuditLog { ActorId = userId, Action = "company_profile_updated", Detail = $"Company {company.Id}; identity review required: {reviewRequired}." });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return reviewRequired;
    }
    private Task<int> LockAccountAsync(int userId, CancellationToken ct) => db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK, HOLDLOCK) WHERE id = {userId}", ct);
}
public sealed class CompanyProfileConflictException : InvalidOperationException
{
    public CompanyProfileConflictException() : base("Your company profile changed or this form expired. Reload the latest company profile before saving again.") { }
}
