using System.ComponentModel.DataAnnotations;
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Common.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Users.Services;

public sealed class UserSettingsService(NexusDbContext db)
{
    public async Task<UserPreferencesResponse> GetPreferencesAsync(int userId, CancellationToken ct)
    {
        var item = await db.UserPreferences.AsNoTracking().SingleOrDefaultAsync(row => row.UserId == userId, ct);
        // Reading settings never inserts rows. Imported accounts receive defaults until their first save.
        if (item is null) return new(true, true, false, "Asia/Amman", "new");
        var zone = UpdatePreferencesRequest.TimeZones.ContainsKey(item.TimeZone) ? item.TimeZone : "Asia/Amman";
        return new(item.EmailNotifications, item.BookingAlerts, item.MarketingEmails, zone, Convert.ToBase64String(item.RowVersion));
    }

    public async Task<bool> SavePreferencesAsync(int userId, UpdatePreferencesRequest request, CancellationToken ct, string role = "user", string? expectedStamp = null)
    {
        Validator.ValidateObject(request, new ValidationContext(request), validateAllProperties: true);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK, HOLDLOCK) WHERE id = {userId}", ct);
        if (!await IsActiveAccountAsync(userId, role, ct, expectedStamp)) return false;
        var item = await db.UserPreferences.SingleOrDefaultAsync(row => row.UserId == userId, ct);
        if (item is null)
        {
            if (request.Version != "new") throw new DbUpdateConcurrencyException();
            item = new UserPreference { UserId = userId };
            db.UserPreferences.Add(item);
        }
        else if (request.Version == "new" || !item.RowVersion.SequenceEqual(Convert.FromBase64String(request.Version)))
            throw new DbUpdateConcurrencyException();

        item.EmailNotifications = request.EmailNotifications;
        item.BookingAlerts = request.BookingAlerts;
        item.MarketingEmails = request.MarketingEmails;
        item.TimeZone = request.TimeZone;
        // Browser subscriptions are managed separately; normal settings cannot enable or disable them.
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // Two tabs may try to create the first preference row at the same time.
            throw new DbUpdateConcurrencyException("Settings were saved in another tab.", exception);
        }
        await transaction.CommitAsync(ct);
        return true;
    }

    public Task<List<SupportTicketResponse>> GetTicketsAsync(int userId, CancellationToken ct) =>
        db.SupportTickets.AsNoTracking().Where(item => item.UserId == userId)
            .OrderByDescending(item => item.CreatedAt).ThenByDescending(item => item.Id).Take(10)
            .Select(item => new SupportTicketResponse(item.Id, item.Category, item.Subject, item.Message, item.Status, item.Reply, item.CreatedAt))
            .ToListAsync(ct);

    public async Task<int?> CreateSupportAsync(int userId, CreateMemberSupportRequest request, CancellationToken ct, string role = "user", string? expectedStamp = null)
    {
        Validator.ValidateObject(request, new ValidationContext(request), validateAllProperties: true);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK, HOLDLOCK) WHERE id = {userId}", ct);
        if (!await IsActiveAccountAsync(userId, role, ct, expectedStamp)) return null;
        var subject = request.Subject.Trim();
        var message = request.Message.Trim();
        var recent = DateTime.UtcNow.AddMinutes(-2);
        // A quick retry of the same request reuses its ticket instead of creating another one.
        var existing = await db.SupportTickets.AsNoTracking()
            .Where(item => item.UserId == userId && item.CreatedAt >= recent && item.Category == request.Category && item.Subject == subject && item.Message == message)
            .Select(item => (int?)item.Id).FirstOrDefaultAsync(ct);
        if (existing.HasValue) { await transaction.CommitAsync(ct); return existing; }

        var ticket = new SupportTicket { UserId = userId, Category = request.Category, Subject = subject, Message = message };
        db.SupportTickets.Add(ticket);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ticket.Id;
    }

    private Task<bool> IsActiveAccountAsync(int id, string role, CancellationToken ct, string? expectedStamp = null) =>
        db.Users.AnyAsync(user => user.Id == id && user.Role == role && (role == "user" || role == "expert" || role == "owner" || role == "company") && user.Status == "active" && (expectedStamp == null || user.SecurityStamp == expectedStamp), ct);
}
