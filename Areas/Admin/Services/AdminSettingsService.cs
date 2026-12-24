using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Services;

public sealed class AdminSettingsService(NexusDbContext db, IDataProtectionProvider protection)
{
    private readonly IDataProtector tokens = protection.CreateProtector("Nexus.Admin.PlatformSettings.v1");
    private sealed record Review(int Actor, string Stamp, string Group, string Hash, List<PlatformSettingInput>? Values, DateTime Expires);
    private async Task<string> RequireAdmin(int actor, string stamp, CancellationToken ct) =>
        await db.Users.AsNoTracking().Where(u => u.Id == actor && u.Role == "admin" && u.Status == "active" && u.SecurityStamp == stamp).Select(u => u.Name).SingleOrDefaultAsync(ct) ?? throw new UnauthorizedAccessException();

    // Unknown settings (including any mistakenly stored credentials) never leave this service.
    public async Task<IReadOnlyList<SettingResponse>> GetAllAsync(CancellationToken ct)
    {
        var keys = PlatformSettingCatalog.Rules.Select(r => r.Key).ToArray();
        return await db.Settings.AsNoTracking().Where(s => keys.Contains(s.Name)).OrderBy(s => s.Name).Select(s => new SettingResponse(s.Name, s.Value, s.UpdatedAt)).ToListAsync(ct);
    }
    private async Task<List<Setting>> Rows(string group, CancellationToken ct)
    {
        var keys = PlatformSettingCatalog.Group(group).Select(r => r.Key).ToArray();
        return await db.Settings.AsNoTracking().Where(s => keys.Contains(s.Name)).OrderBy(s => s.Name).ToListAsync(ct);
    }
    private static string Hash(List<Setting> rows) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(rows))));
    private string Protect(int actor, string stamp, string group, List<Setting> rows, List<PlatformSettingInput>? values) =>
        tokens.Protect(JsonSerializer.Serialize(new Review(actor, stamp, group, Hash(rows), values, DateTime.UtcNow.AddMinutes(5))));
    private Review Read(int actor, string stamp, string token)
    {
        Review review;
        try { review = JsonSerializer.Deserialize<Review>(tokens.Unprotect(token)) ?? throw new CryptographicException(); }
        catch (Exception ex) when (ex is CryptographicException or JsonException or ArgumentException) { throw new AdminOperationException("This settings review is invalid. Reload the current settings."); }
        if (review.Actor != actor || review.Stamp != stamp || review.Expires <= DateTime.UtcNow || PlatformSettingCatalog.Group(review.Group).Length == 0) throw new DbUpdateConcurrencyException();
        return review;
    }
    public async Task<PlatformSettingsPage> LoadAsync(int actor, string stamp, string group, CancellationToken ct)
    {
        var page = new PlatformSettingsPage { Name = await RequireAdmin(actor, stamp, ct), Group = group };
        var rules = PlatformSettingCatalog.Group(group); if (rules.Length == 0) throw new ValidationException();
        var rows = await Rows(group, ct);
        foreach (var rule in rules)
        {
            var row = rows.SingleOrDefault(s => s.Name == rule.Key); var value = row?.Value ?? rule.Default; var invalid = false;
            try { rule.Normalize(value); } catch (ValidationException) { invalid = true; }
            page.Entries.Add(new(rule, value, row is null, row?.UpdatedAt, invalid));
        }
        page.EditToken = Protect(actor, stamp, group, rows, null);
        // Show action names and times only, never arbitrary audit details.
        page.History = await db.AuditLog.AsNoTracking().Where(a => a.Action == "platform_settings_updated").OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id).Take(6)
            .Select(a => new AdminAuditResponse(a.Id, a.Action,
                a.Detail != null && a.Detail.StartsWith("Updated fees:") ? "Fees & commissions" :
                a.Detail != null && a.Detail.StartsWith("Updated bookings:") ? "Booking rules" :
                a.Detail != null && a.Detail.StartsWith("Updated access:") ? "Platform access" :
                a.Detail != null && a.Detail.StartsWith("Updated loyalty:") ? "Loyalty rules" : "Settings updated", a.CreatedAt)).ToListAsync(ct);
        return page;
    }
    private static List<PlatformSettingInput> Normalize(string group, List<PlatformSettingInput> inputs)
    {
        var rules = PlatformSettingCatalog.Group(group);
        if (inputs.Count != rules.Length || inputs.Select(i => i.Key).Distinct(StringComparer.Ordinal).Count() != rules.Length || inputs.Any(i => !rules.Any(r => r.Key == i.Key)))
            throw new ValidationException("Submit exactly the settings shown in this section.");
        return rules.Select(r => new PlatformSettingInput { Key = r.Key, Value = r.Normalize(inputs.Single(i => i.Key == r.Key).Value) }).ToList();
    }
    public async Task<PlatformSettingsPage> ReviewAsync(int actor, string stamp, PlatformSettingsEdit form, CancellationToken ct)
    {
        Validator.ValidateObject(form, new(form), true);
        var review = Read(actor, stamp, form.Token);
        if (review.Values is not null || review.Group != form.Group) throw new DbUpdateConcurrencyException();
        var page = await LoadAsync(actor, stamp, review.Group, ct); var rows = await Rows(review.Group, ct);
        if (Hash(rows) != review.Hash) throw new DbUpdateConcurrencyException();
        var values = Normalize(form.Group, form.Entries);
        page.Changes = values.Where(v => page.Entries.Single(e => e.Rule.Key == v.Key).Value != v.Value)
            .Select(v => { var old = page.Entries.Single(e => e.Rule.Key == v.Key); return new PlatformSettingChange(v.Key, old.Rule.Label, old.Value, v.Value, old.Rule.Toggle); }).ToList();
        if (page.Changes.Count == 0) throw new AdminOperationException("No settings changed. Update a value before reviewing.");
        page.ConfirmToken = Protect(actor, stamp, form.Group, rows, values);
        return page;
    }
    public async Task<string> ConfirmAsync(int actor, string stamp, string token, CancellationToken ct)
    {
        var review = Read(actor, stamp, token);
        if (review.Values is null) throw new AdminOperationException("Review your settings before confirming.");
        var values = Normalize(review.Group, review.Values);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await db.Database.ExecuteSqlRawAsync("DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource=N'Nexus.Admin.AccountChanges', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000; IF @r<0 THROW 50001, 'Settings administration is busy.', 1;", ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK,HOLDLOCK) WHERE id={actor}", ct);
        await RequireAdmin(actor, stamp, ct);
        foreach (var value in values.OrderBy(v => v.Key)) await db.Database.ExecuteSqlInterpolatedAsync($"SELECT name FROM dbo.settings WITH (UPDLOCK,HOLDLOCK) WHERE name={value.Key}", ct);
        var rows = await Rows(review.Group, ct);
        if (Hash(rows) != review.Hash || review.Expires <= DateTime.UtcNow) throw new DbUpdateConcurrencyException();
        var changed = new List<string>();
        foreach (var value in values)
        {
            var row = rows.SingleOrDefault(s => s.Name == value.Key);
            var fallback = PlatformSettingCatalog.Rules.Single(r => r.Key == value.Key).Default;
            if ((row?.Value ?? fallback) == value.Value) continue;
            if (row is null) { row = new Setting { Name = value.Key }; db.Settings.Add(row); } else db.Settings.Attach(row);
            row.Value = value.Value; row.UpdatedAt = DateTime.UtcNow; changed.Add(value.Key);
        }
        if (changed.Count == 0) throw new DbUpdateConcurrencyException();
        db.AuditLog.Add(new AuditLog { ActorId = actor, Action = "platform_settings_updated", Detail = "Updated " + review.Group + ": " + string.Join(", ", changed) });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return review.Group;
    }
}
