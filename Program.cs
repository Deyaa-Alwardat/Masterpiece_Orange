using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
using NEXUS_Masterpiece_Orange.Infrastructure.Startup;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();

var developmentData = DevelopmentDatabase.Configure(builder);
builder.Configuration["ConnectionStrings:NexusDatabase"] = LocalSqlConnection.PreferSharedMemory(
    builder.Configuration.GetConnectionString("NexusDatabase"),
    builder.Environment.IsDevelopment(),
    OperatingSystem.IsWindows());

if (builder.Configuration["TestData:Action"] is not null)
{
    if (!developmentData) throw new InvalidOperationException("Data preparation requires TestData:Enabled=true in Development.");
    await DevelopmentDatabase.PrepareAsync(builder.Configuration);
    return;
}
if (developmentData) await DevelopmentDatabase.EnsureReadyAsync(builder.Configuration);

builder.Services.AddControllersWithViews(options => options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddNexusServices(builder, developmentData);
builder.Services.AddNexusAuthentication(builder, developmentData);
builder.Services.AddNexusRateLimiting();

var app = builder.Build();

// Apply pending Code First migrations when a local SQL Server is available.
await using (var scope = app.Services.CreateAsyncScope())
{
    try
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<NexusDbContext>();
        await dbContext.Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<BootstrapAdminSeeder>().SeedAsync();
        await scope.ServiceProvider.GetRequiredService<LoyaltyCatalogSeeder>().SeedAsync();
    }
    catch (Exception exception)
    {
        app.Logger.LogWarning(exception, "Database migration failed. Check that the configured SQL Server is installed and available.");
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseNexusSecurityHeaders();
app.UseNexusLegacyRedirects();

string[] alwaysRevalidateScripts = ["paths.js", "ui.js", "portal-shell.js", "i18n-boot.js", "i18n-ar.js"];
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = context =>
    {
        // HTML and core shared scripts must revalidate so a previous navbar/script URL cannot survive a release.
        var ext = Path.GetExtension(context.File.Name);
        if ((app.Environment.IsDevelopment() && (string.Equals(ext, ".css", StringComparison.OrdinalIgnoreCase) || string.Equals(ext, ".js", StringComparison.OrdinalIgnoreCase)))
            || string.Equals(ext, ".html", StringComparison.OrdinalIgnoreCase)
            || alwaysRevalidateScripts.Contains(context.File.Name, StringComparer.OrdinalIgnoreCase))
        {
            context.Context.Response.Headers["Cache-Control"] = "no-cache";
        }
    }
});

app.UseRouting();
app.UseAuthentication();
app.UseNexusSessionOutageHandler();
app.UseNexusPortalAuthorization();
app.UseRateLimiter(); // Account-specific limits need the authenticated user id.
app.UseAuthorization();

app.MapControllers();
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
