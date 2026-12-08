using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Data;

public class BootstrapAdminSeeder(
    NexusDbContext dbContext,
    IPasswordHasher<User> passwordHasher,
    IConfiguration configuration)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var email = configuration["BootstrapAdmin:Email"]?.Trim().ToLowerInvariant();
        var password = configuration["BootstrapAdmin:Password"];
        var name = configuration["BootstrapAdmin:Name"]?.Trim();
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;
        if (email.Length > 150 || password.Length < 12)
            throw new InvalidOperationException("Bootstrap admin email must fit the users table and password must have at least 12 characters.");

        // Only seed an administrator on a fresh database; credentials stay in user-secrets or environment variables.
        if (await dbContext.Users.AnyAsync(user => user.Role == "admin", cancellationToken)) return;

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var user = new User
        {
            Name = string.IsNullOrWhiteSpace(name) ? "NEXUS Administrator" : name,
            Email = email,
            Role = "admin",
            Status = "active"
        };
        user.PasswordHash = passwordHasher.HashPassword(user, password);
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync(cancellationToken);
        dbContext.UserPreferences.Add(new UserPreference { UserId = user.Id });
        dbContext.AuditLog.Add(new AuditLog
        {
            ActorId = user.Id,
            Action = "bootstrap_admin",
            Detail = "Initial admin account created."
        });
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
