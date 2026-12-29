using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Services;

public class AdminManagementService(NexusDbContext dbContext)
{
    public async Task<IReadOnlyList<AdminApprovalResponse>> GetApprovalsAsync(CancellationToken cancellationToken)
    {
        // Join the queue to submitter names while returning only the fields the admin needs.
        var requests = await dbContext.ApprovalRequests.AsNoTracking()
            .Where(item => item.Status == "pending")
            .OrderByDescending(item => item.SubmittedAt).ThenByDescending(item => item.Id)
            .ToListAsync(cancellationToken);
        var userIds = requests.Select(item => item.SubmittedBy).Distinct().ToArray();
        var users = await dbContext.Users.AsNoTracking().Where(item => userIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
        var names = await GetTargetNamesAsync(requests, cancellationToken);
        var requestIds = requests.Select(item => item.Id).ToArray();
        var documents = await dbContext.ApprovalDocuments.AsNoTracking().Where(item => requestIds.Contains(item.ApprovalId))
            .OrderBy(item => item.Id).Select(item => new { item.ApprovalId, Response = new AdminApprovalDocumentResponse(item.Id, item.FileName, item.MimeType, item.SizeBytes, item.DocumentType) })
            .ToListAsync(cancellationToken);
        var documentsByRequest = documents.GroupBy(item => item.ApprovalId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<AdminApprovalDocumentResponse>)group.Select(item => item.Response).ToArray());

        return requests.Select(item => new AdminApprovalResponse(
            item.Id, item.SubmittedBy, users.GetValueOrDefault(item.SubmittedBy, "Member"), item.Kind,
            item.SpaceId, item.ExpertId, item.CompanyId, names.GetValueOrDefault(item.Id),
            item.Status, item.SubmittedAt, item.Note, item.DocType,
            documentsByRequest.GetValueOrDefault(item.Id, Array.Empty<AdminApprovalDocumentResponse>()))).ToArray();
    }

    public async Task<IReadOnlyList<AdminUserResponse>> SearchUsersAsync(string? search, CancellationToken cancellationToken)
    {
        // Exclude password hashes and cap each admin page to a manageable number of accounts.
        var query = dbContext.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(user => user.Name.Contains(term) || user.Email.Contains(term));
        }
        return await query.OrderBy(user => user.Name).Take(200)
            .Select(user => new AdminUserResponse(user.Id, user.Name, user.Email, user.Role, user.Status, user.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    private async Task<Dictionary<int, string?>> GetTargetNamesAsync(
        IReadOnlyList<Core.Entities.Shared.ApprovalRequest> requests, CancellationToken cancellationToken)
    {
        var names = new Dictionary<int, string?>();
        var spaceIds = requests.Where(item => item.SpaceId.HasValue).Select(item => item.SpaceId!.Value).ToArray();
        var expertIds = requests.Where(item => item.ExpertId.HasValue).Select(item => item.ExpertId!.Value).ToArray();
        var companyIds = requests.Where(item => item.CompanyId.HasValue).Select(item => item.CompanyId!.Value).ToArray();
        var spaces = await dbContext.Spaces.AsNoTracking().Where(item => spaceIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
        var experts = await dbContext.Experts.AsNoTracking().Where(item => expertIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, item => item.Title, cancellationToken);
        var companies = await dbContext.Companies.AsNoTracking().Where(item => companyIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
        foreach (var item in requests)
        {
            if (item.SpaceId.HasValue) names[item.Id] = spaces.GetValueOrDefault(item.SpaceId.Value);
            else if (item.ExpertId.HasValue) names[item.Id] = experts.GetValueOrDefault(item.ExpertId.Value);
            else if (item.CompanyId.HasValue) names[item.Id] = companies.GetValueOrDefault(item.CompanyId.Value);
            else names[item.Id] = item.DocType ?? "Verification";
        }
        return names;
    }

}
