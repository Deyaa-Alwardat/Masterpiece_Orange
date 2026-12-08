using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Data;

// This opt-in mode never uses the normal application's database name.
public static class DevelopmentDatabase
{
    public const string DatabaseName = "NexusWorkspace_TestData";
    private const string Marker = "nexus_development_dataset";
    private const string Version = "nexus-development-data-v1";
    public static string AccountsFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NEXUS", "DevelopmentData", "accounts.json");

    public static async Task EnsureReadyAsync(IConfiguration configuration)
    {
        var options = new DbContextOptionsBuilder<NexusDbContext>().UseSqlServer(configuration.GetConnectionString("NexusDatabase")).Options;
        await using var db = new NexusDbContext(options);
        if (!await db.Database.CanConnectAsync() || !await db.Settings.AnyAsync(s => s.Name == Marker && s.Value == Version) ||
            !await db.Settings.AnyAsync(s => s.Name == "development_dataset_ready" && s.Value == Version))
            throw new InvalidOperationException("Prepare the development dataset before running this profile: ./scripts/development-data.ps1 -Action Seed");
    }

    public static bool Configure(WebApplicationBuilder builder)
    {
        if (!builder.Configuration.GetValue<bool>("TestData:Enabled")) return false;
        if (!builder.Environment.IsDevelopment())
            throw new InvalidOperationException("Development data is available only in Development.");

        var connection = new SqlConnectionStringBuilder(builder.Configuration.GetConnectionString("NexusDatabase"));
        var host = connection.DataSource.Split('\\')[0].Split(',')[0];
        if (!new[] { ".", "localhost", "127.0.0.1", "(local)", "(localdb)", Environment.MachineName }
            .Contains(host, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Development data requires a local SQL Server.");
        connection.InitialCatalog = DatabaseName;
        connection.AttachDBFilename = "";
        builder.Configuration["ConnectionStrings:NexusDatabase"] = connection.ConnectionString;
        builder.Configuration["WebPush:AutomaticDelivery"] = "false";
        // Existing SMTP secrets are left untouched. Sending is opt-in for a deliberate mailbox test.
        if (!builder.Configuration.GetValue<bool>("TestData:AllowEmail")) builder.Configuration["Smtp:Mode"] = "Disabled";
        return true;
    }

    public static async Task PrepareAsync(IConfiguration configuration, CancellationToken ct = default)
    {
        var action = configuration["TestData:Action"]?.ToLowerInvariant() ?? "status";
        if (action is not ("seed" or "reset" or "status")) throw new InvalidOperationException("Use seed, reset or status.");
        var connectionString = configuration.GetConnectionString("NexusDatabase")!;
        var connection = new SqlConnectionStringBuilder(connectionString);
        if (connection.InitialCatalog != DatabaseName) throw new InvalidOperationException("Unexpected database. No changes made.");
        connection.InitialCatalog = "master";
        await using var master = new SqlConnection(connection.ConnectionString);
        await master.OpenAsync(ct);
        // Serialize seed/reset commands, including two accidental clicks on the seed command.
        await using (var gate = master.CreateCommand())
        {
            gate.CommandText = "DECLARE @r int; EXEC @r = sys.sp_getapplock @Resource=N'NEXUS.DevelopmentData', @LockMode='Exclusive', @LockOwner='Session', @LockTimeout=10000; SELECT @r;";
            if (Convert.ToInt32(await gate.ExecuteScalarAsync(ct)) < 0) throw new InvalidOperationException("Another seed command is running.");
        }
        await using var existsCommand = master.CreateCommand();
        existsCommand.CommandText = "SELECT DB_ID(@name)";
        existsCommand.Parameters.AddWithValue("@name", DatabaseName);
        var exists = await existsCommand.ExecuteScalarAsync(ct) is not (null or DBNull);
        var options = new DbContextOptionsBuilder<NexusDbContext>().UseSqlServer(connectionString).Options;
        await using var db = new NexusDbContext(options);
        var owned = false;
        if (exists)
        {
            await db.Database.OpenConnectionAsync(ct);
            await using var marker = db.Database.GetDbConnection().CreateCommand();
            marker.CommandText = "IF OBJECT_ID(N'dbo.settings', N'U') IS NULL SELECT NULL; ELSE SELECT [value] FROM dbo.settings WHERE [name]='nexus_development_dataset';";
            owned = Convert.ToString(await marker.ExecuteScalarAsync(ct)) == Version;
            await db.Database.CloseConnectionAsync();
            if (!owned) throw new InvalidOperationException("A database with this name already exists but is not owned by this seeder. No changes made.");
        }
        if (action == "status")
        {
            Console.WriteLine(exists ? $"{DatabaseName}: {await db.Users.CountAsync(ct)} accounts, {await db.Bookings.CountAsync(ct)} bookings, {await db.Consultations.CountAsync(ct)} sessions." : $"{DatabaseName}: not prepared yet.");
            return;
        }
        if (action == "reset")
        {
            if (configuration["TestData:ConfirmReset"] != DatabaseName)
                throw new InvalidOperationException($"Reset requires TestData:ConfirmReset={DatabaseName}. Stop the test website first.");
            if (owned) await db.Database.EnsureDeletedAsync(ct);
            exists = false;
        }
        if (exists && await db.Settings.AnyAsync(s => s.Name == "development_dataset_ready" && s.Value == Version, ct))
        {
            await using var floorTransaction = await db.Database.BeginTransactionAsync(ct);
            await new DevelopmentFloorSeeder(db).CompleteAsync(ct);
            await floorTransaction.CommitAsync(ct);
            Console.WriteLine($"{DatabaseName} is already prepared. No accounts or passwords were changed.");
            Console.WriteLine($"Local login details: {AccountsFile}");
            return;
        }

        await db.Database.MigrateAsync(ct);
        if (!await db.Settings.AnyAsync(s => s.Name == Marker, ct))
        {
            db.Settings.Add(new() { Name = Marker, Value = Version, UpdatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync(ct);
        }
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var accounts = await new DevelopmentDataSeeder(db).SeedAsync(ct);
        await new DevelopmentFloorSeeder(db).CompleteAsync(ct);
        db.Settings.Add(new() { Name = "development_dataset_ready", Value = Version, UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync(ct);
        var folder = Path.GetDirectoryName(AccountsFile)!;
        Directory.CreateDirectory(folder);
        var temporaryFile = Path.Combine(folder, "accounts-" + RandomNumberGenerator.GetHexString(8) + ".tmp");
        await File.WriteAllTextAsync(temporaryFile, JsonSerializer.Serialize(new { Database = DatabaseName, CreatedAtUtc = DateTime.UtcNow, Accounts = accounts }, new JsonSerializerOptions { WriteIndented = true }), ct);
        try
        {
            await transaction.CommitAsync(ct);
            File.Move(temporaryFile, AccountsFile, overwrite: true);
        }
        finally { if (File.Exists(temporaryFile)) File.Delete(temporaryFile); }
        Console.WriteLine($"Prepared {DatabaseName}. The normal database was not changed.");
        Console.WriteLine($"Local login details (keep private): {AccountsFile}");
    }
}
