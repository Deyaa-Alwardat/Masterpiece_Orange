using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
using NEXUS_Masterpiece_Orange.Infrastructure.Repositories;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Areas.Users.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.AI.Services;
using NEXUS_Masterpiece_Orange.Areas.Admin.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Areas.Messaging.Services;
using NEXUS_Masterpiece_Orange.Areas.Consultations.Services;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();

var developmentData = DevelopmentDatabase.Configure(builder);
builder.Configuration["ConnectionStrings:NexusDatabase"] = LocalSqlConnection.PreferSharedMemory(
    builder.Configuration.GetConnectionString("NexusDatabase"), builder.Environment.IsDevelopment(), OperatingSystem.IsWindows());
var authenticationDatabaseUnavailable = new object();
if (builder.Configuration["TestData:Action"] is not null)
{
    if (!developmentData) throw new InvalidOperationException("Data preparation requires TestData:Enabled=true in Development.");
    await DevelopmentDatabase.PrepareAsync(builder.Configuration);
    return;
}
if (developmentData) await DevelopmentDatabase.EnsureReadyAsync(builder.Configuration);

builder.Services.AddControllersWithViews(options => options.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<LoginThrottle>();
builder.Services.AddSingleton<RegistrationCodes>();
builder.Services.AddScoped<NEXUS_Masterpiece_Orange.Areas.Companies.Services.CompanyDashboardService>();
builder.Services.AddScoped<NEXUS_Masterpiece_Orange.Areas.Companies.Services.CompanyProfileService>();
builder.Services.AddScoped<NEXUS_Masterpiece_Orange.Areas.Companies.Services.CompanyBookingService>();
builder.Services.AddScoped<NEXUS_Masterpiece_Orange.Areas.Companies.Services.CompanyVenueQuoteService>();
builder.Services.AddScoped<NEXUS_Masterpiece_Orange.Areas.Companies.Services.CompanyBookingsService>();
builder.Services.AddScoped<NEXUS_Masterpiece_Orange.Areas.Companies.Services.CompanyMeetingsPageService>();
builder.Services.AddScoped<NEXUS_Masterpiece_Orange.Areas.Companies.Services.CompanyReportsService>();
builder.Services.AddScoped<NEXUS_Masterpiece_Orange.Areas.Companies.Services.CompanyFeedbackService>();
builder.Services.AddScoped<NEXUS_Masterpiece_Orange.Areas.Companies.Services.CompanySavedService>();
builder.Services.AddScoped<NEXUS_Masterpiece_Orange.Areas.Companies.Services.CompanyOrganisationService>();
builder.Services.AddDbContext<NexusDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("NexusDatabase")));
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<ISpaceRepository, SpaceRepository>();
builder.Services.AddScoped<IUserProfileService, UserProfileService>();
builder.Services.AddScoped<UserSettingsService>();
builder.Services.AddScoped<MemberBookingsService>();
builder.Services.AddScoped<MemberReportsService>();
builder.Services.AddScoped<DayPlanService>();
builder.Services.AddScoped<SessionAssistantService>();
builder.Services.AddScoped<AssistantHandoff>();
builder.Services.AddScoped<AssistantConversation>();
builder.Services.AddScoped<PlatformAssistantService>();
builder.Services.AddScoped<GuestAssistantService>();
builder.Services.AddHttpClient<OllamaPlatformAssistant>(client =>
{
    client.BaseAddress = new Uri("http://127.0.0.1:11434/");
    client.Timeout = TimeSpan.FromSeconds(45);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddHttpClient<OllamaSessionAssistant>(client =>
{
    client.BaseAddress = new Uri("http://127.0.0.1:11434/");
    client.Timeout = TimeSpan.FromSeconds(65);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddHttpClient<OllamaExpertMatcher>(client =>
{
    client.BaseAddress = new Uri("http://127.0.0.1:11434/");
    client.Timeout = TimeSpan.FromSeconds(95);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddHttpClient<OllamaDayPlanner>(client =>
{
    // Fixed loopback address: prompts and model access stay on the application server.
    client.BaseAddress = new Uri("http://127.0.0.1:11434/");
    client.Timeout = TimeSpan.FromSeconds(50);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddScoped<NEXUS_Masterpiece_Orange.Areas.Experts.Services.ExpertDashboardService>();
builder.Services.AddScoped<NEXUS_Masterpiece_Orange.Areas.Experts.Services.ExpertReportService>();
builder.Services.AddScoped<NEXUS_Masterpiece_Orange.Areas.Owners.Services.OwnerDashboardService>();
builder.Services.AddScoped<NEXUS_Masterpiece_Orange.Areas.Owners.Services.OwnerReportService>();
builder.Services.AddScoped<NEXUS_Masterpiece_Orange.Areas.Owners.Services.OwnerInventoryService>();
builder.Services.AddScoped<NEXUS_Masterpiece_Orange.Areas.Owners.Services.OwnerFloorPlanService>();
builder.Services.AddScoped<NEXUS_Masterpiece_Orange.Areas.Owners.Services.OwnerBookingsService>();
builder.Services.AddScoped<NEXUS_Masterpiece_Orange.Areas.Owners.Services.OwnerFeedbackService>();
builder.Services.AddScoped<NEXUS_Masterpiece_Orange.Areas.Experts.Services.ExpertProfileService>();
builder.Services.AddScoped<NEXUS_Masterpiece_Orange.Areas.Experts.Services.ExpertCalendarService>();
builder.Services.AddScoped<NEXUS_Masterpiece_Orange.Areas.Experts.Services.ExpertMeetingsService>();
builder.Services.AddScoped<NEXUS_Masterpiece_Orange.Areas.Experts.Services.ExpertFeedbackService>();
builder.Services.AddScoped<NEXUS_Masterpiece_Orange.Areas.Payments.Services.ProviderFinancialService>();
builder.Services.AddScoped<MemberMessagesService>();
builder.Services.AddScoped<SavedItemsService>();
builder.Services.AddScoped<WorkspaceDirectoryService>();
builder.Services.AddScoped<WorkspaceReservationService>();
builder.Services.AddDataProtection();
if (developmentData) builder.Services.AddDataProtection().SetApplicationName("NEXUS.DevelopmentData");
builder.Services.AddSingleton<BrowserPushOptions>();
builder.Services.AddScoped<BrowserPushService>();
builder.Services.AddScoped<IBrowserPushSender, BrowserPushSender>();
builder.Services.AddHttpClient("browser-push", client => client.Timeout = TimeSpan.FromSeconds(10))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
if (!builder.Environment.IsDevelopment() || !builder.Configuration.GetValue<bool>("LocalGuestPreview:DisableWorkers")) builder.Services.AddHostedService<BrowserPushWorker>();
builder.Services.AddScoped<IBookingWorkflowService, BookingWorkflowService>();
builder.Services.AddScoped<WalletTopUpService>();
builder.Services.AddScoped<SimulatedPaymentService>();
builder.Services.AddSingleton<PayPalOptions>();
builder.Services.AddSingleton<PayPalPayoutSettings>();
builder.Services.AddScoped<PayPalPayoutProcessor>();
// The payout worker is independently gated to an explicit, named Sandbox QA database.
builder.Services.AddHostedService<PayPalPayoutWorker>();
builder.Services.AddHttpClient<PayPalGateway>(client => client.Timeout = TimeSpan.FromSeconds(30)).RedactLoggedHeaders(["Authorization"]);
builder.Services.AddScoped<PayPalPaymentService>();
builder.Services.AddScoped<CompanyPayPalSandboxService>();
if (!builder.Environment.IsDevelopment() || !builder.Configuration.GetValue<bool>("LocalGuestPreview:DisableWorkers")) builder.Services.AddHostedService<PayPalReconciliationWorker>();
builder.Services.AddScoped<PaymentVerificationService>();
builder.Services.AddScoped<CompanyInvoiceService>();
builder.Services.AddScoped<MessagingService>();
builder.Services.AddScoped<ConsultationWorkflowService>();
builder.Services.AddScoped<SupportTicketManagementService>();
builder.Services.AddScoped<UserReviewService>();
builder.Services.AddScoped<VerificationDocumentService>();
builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
builder.Services.AddScoped<SubscriptionService>();
builder.Services.AddScoped<DeskServiceRequestService>();
builder.Services.AddScoped<AdminSettingsService>();
builder.Services.AddScoped<CompanyManagementService>();
builder.Services.AddScoped<PayoutService>();
builder.Services.AddScoped<LoyaltyService>();
builder.Services.AddScoped<PromotionService>();
if (!builder.Environment.IsDevelopment() || !builder.Configuration.GetValue<bool>("LocalGuestPreview:DisableWorkers")) builder.Services.AddHostedService<CompletedBookingsWorker>();
builder.Services.AddScoped<BookingReviewExpiryService>();
if (!builder.Environment.IsDevelopment() || !builder.Configuration.GetValue<bool>("LocalGuestPreview:DisableWorkers")) builder.Services.AddHostedService<BookingReviewDeadlineWorker>();
builder.Services.AddScoped<IAiMatchingService, AiMatchingService>();
builder.Services.AddScoped<ExpertDirectoryService>();
builder.Services.AddScoped<BootstrapAdminSeeder>();
builder.Services.AddScoped<LoyaltyCatalogSeeder>();
builder.Services.AddScoped<AdminManagementService>();
builder.Services.AddScoped<AdminOverviewService>();
builder.Services.AddScoped<AdminOperationsService>();
builder.Services.AddScoped<AdminApprovalsService>();
builder.Services.AddScoped<AdminReviewsService>();
builder.Services.AddScoped<AdminFinancialService>();
builder.Services.AddScoped<AdminProfileService>();
builder.Services.AddScoped<PrivateApprovalDocuments>();
builder.Services.AddScoped<ISpaceManagementService, SpaceManagementService>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Users/Account/Login";
        options.AccessDeniedPath = "/Users/Account/Denied";
        options.Cookie.Name = builder.Environment.IsDevelopment() && builder.Configuration.GetValue("CompanyCycle:Enabled", false) ? "Nexus.CompanyCycle.Auth" : developmentData ? "Nexus.DevelopmentData.Auth" : "Nexus.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Events.OnRedirectToLogin = context =>
        {
            if ((context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/Companies/BrowserPush") || context.Request.Path.StartsWithSegments("/Common/Notifications") || context.Request.Path.StartsWithSegments("/AI/Assistant") || context.Request.Path.StartsWithSegments("/Users/BrowserPush") || context.Request.Path.StartsWithSegments("/Experts/BrowserPush") || context.Request.Path.StartsWithSegments("/Owners/BrowserPush"))) context.Response.StatusCode = 401;
            else context.Response.Redirect(context.RedirectUri);
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            if ((context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/Companies/BrowserPush") || context.Request.Path.StartsWithSegments("/Common/Notifications") || context.Request.Path.StartsWithSegments("/AI/Assistant") || context.Request.Path.StartsWithSegments("/Users/BrowserPush") || context.Request.Path.StartsWithSegments("/Experts/BrowserPush") || context.Request.Path.StartsWithSegments("/Owners/BrowserPush"))) context.Response.StatusCode = 403;
            else context.Response.Redirect(context.RedirectUri);
            return Task.CompletedTask;
        };
        options.Events.OnValidatePrincipal = async context =>
        {
            // Recheck role and account status so admin changes take effect without stale access.
            var idValue = context.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(idValue, out var userId))
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return;
            }

            var db = context.HttpContext.RequestServices.GetRequiredService<NexusDbContext>();
            (string Status, string Role, string? SecurityStamp)? current;
            try
            {
                var user = await db.Users.AsNoTracking().Where(u => u.Id == userId)
                    .Select(u => new { u.Status, u.Role, u.SecurityStamp })
                    .SingleOrDefaultAsync(context.HttpContext.RequestAborted);
                current = user is null ? null : (user.Status, user.Role, user.SecurityStamp);
            }
            catch (Exception ex) when (ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException)
            {
                // Fail closed without deleting a still-valid cookie on a transient database outage.
                var sql = (Microsoft.Data.SqlClient.SqlException)ex.GetBaseException();
                context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Nexus.Session")
                    .LogWarning("Could not revalidate a session in SQL Server. SQL error {SqlError}.", sql.Number);
                context.HttpContext.Items[authenticationDatabaseUnavailable] = true;
                context.RejectPrincipal();
                return;
            }
            var oldRole = context.Principal!.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            var oldStamp = context.Principal.FindFirst("nexus_security_stamp")?.Value;
            if (current is null || current.Value.Status != "active" || current.Value.Role != oldRole || current.Value.SecurityStamp != oldStamp)
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("platform-assistant-ai", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 12, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("guest-assistant-public", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 12, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("assistant-context", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("session-assistant-ai", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 3, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("session-notes", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("expert-match-ai", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 3, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("day-planner-ai", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 3, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("member-match", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 8, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("provider-payout", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 12, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("member-saved", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("member-message-send", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("member-message-start", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 8, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("member-message-read", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("payment-code", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("payment-issue", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 6, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("member-payments", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 15, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("workspace-reservations", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 12, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("member-booking-actions", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 12, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("owner-booking-actions", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("expert-report-export", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 4, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("owner-booking-export", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 4, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("owner-inventory", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("owner-inventory-media", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 8, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("company-password", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("company-booking", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 12, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("company-profile", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 12, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("owner-profile", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("owner-password", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("owner-decisions", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("expert-decisions", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("expert-meeting-actions", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("expert-calendar", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("expert-profile", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("company-meetings", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 12, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("admin-settings", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("admin-profile", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 12, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("admin-password", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("admin-financials", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("admin-finance-export", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 6, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("admin-approvals", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("admin-management", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("company-settings", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 12, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("company-saved", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("company-feedback", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 12, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("company-reports", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("member-booking-export", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 4, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("browser-push", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("expert-password", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("settings", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("member-support", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 8, Window = TimeSpan.FromMinutes(10), QueueLimit = 0 }));
    options.OnRejected = async (context, ct) =>
    {
        if (context.HttpContext.Request.Path.StartsWithSegments("/AI/ExpertBooking/Match"))
        {
            context.HttpContext.Response.Headers.RetryAfter = "60";
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            await context.HttpContext.Response.WriteAsJsonAsync(new { error = "Please wait a minute before asking AI again." }, ct);
            return;
        }
        if (context.HttpContext.Request.Path.StartsWithSegments("/Users/Matching"))
        {
            context.HttpContext.Response.Headers.RetryAfter = "60";
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            context.HttpContext.Response.ContentType = "text/html; charset=utf-8";
            await context.HttpContext.Response.WriteAsync("<main><h1>Please wait a moment</h1><p>Local AI has received several requests. Try again in a minute.</p><a href='/Users/Matching'>Back to expert matching</a></main>", ct);
            return;
        }
        if (context.HttpContext.Request.Path.StartsWithSegments("/Users/Planner"))
        {
            context.HttpContext.Response.Headers.RetryAfter = "60";
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            context.HttpContext.Response.ContentType = "text/html; charset=utf-8";
            await context.HttpContext.Response.WriteAsync("<main><h1>Please wait a moment</h1><p>Local AI has received several requests. Wait a minute, or use the planning fields.</p><a href='/Users/Planner'>Back to Plan my day</a></main>", ct);
            return;
        }
        if ((context.HttpContext.Request.Path.StartsWithSegments("/Companies/Booking") || context.HttpContext.Request.Path.StartsWithSegments("/Companies/Bookings")))
        {
            context.HttpContext.Response.Headers.RetryAfter = "60";
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            context.HttpContext.Response.ContentType = "text/html; charset=utf-8";
            await context.HttpContext.Response.WriteAsync("<main><h1>Please wait a moment</h1><p>You have made several reservation requests. Wait a minute, then check your latest requests before trying again.</p><a href='/Companies/Booking'>Back to company booking</a></main>", ct);
            return;
        }
        if (context.HttpContext.Request.Path.StartsWithSegments("/Companies/Profile"))
        {
            context.HttpContext.Response.Headers.RetryAfter = "60";
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            context.HttpContext.Response.ContentType = "text/html; charset=utf-8";
            await context.HttpContext.Response.WriteAsync("<main><h1>Please wait a moment</h1><p>You have made several profile requests. Wait a minute before trying again.</p><a href='/Companies/Profile'>Back to company profile</a></main>", ct);
            return;
        }
        if (context.HttpContext.Request.Path.StartsWithSegments("/Owners") && !context.HttpContext.Request.Path.StartsWithSegments("/Owners/BrowserPush"))
        {
            var wait = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var ownerRetry) ? Math.Max(1, (int)Math.Ceiling(ownerRetry.TotalSeconds)) : 60;
            context.HttpContext.Response.Headers.RetryAfter = wait.ToString(System.Globalization.CultureInfo.InvariantCulture);
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            context.HttpContext.Response.ContentType = "text/html; charset=utf-8";
            await context.HttpContext.Response.WriteAsync("""
                <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Please wait | NEXUS</title><link rel="stylesheet" href="/shared/css/base.css"></head><body><main class="wrap" style="padding-block:80px"><h1>Please wait a moment</h1><p>You've made several requests. Refresh your dashboard before trying again.</p><a class="btn btn-primary" href="/Owners/Dashboard">Back to owner dashboard</a></main></body></html>
                """, ct);
            return;
        }
        if (context.HttpContext.Request.Path.StartsWithSegments("/Experts") && !context.HttpContext.Request.Path.StartsWithSegments("/Experts/BrowserPush"))
        {
            var waitSeconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var expertRetry) ? Math.Max(1, (int)Math.Ceiling(expertRetry.TotalSeconds)) : 60;
            context.HttpContext.Response.Headers.RetryAfter = waitSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            context.HttpContext.Response.ContentType = "text/html; charset=utf-8";
            await context.HttpContext.Response.WriteAsync("""
                <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Please wait | NEXUS</title><link rel="stylesheet" href="/shared/css/base.css?v=20261203-type1"></head><body><main class="wrap" style="padding-block:80px"><h1>Please wait a moment</h1><p>You've made several requests. Please try again later.</p><a class="btn btn-primary" href="/Experts/Dashboard">Back to expert dashboard</a></main></body></html>
                """, ct);
            return;
        }
        if (context.HttpContext.Request.Path.StartsWithSegments("/Spaces/Spaces"))
        {
            context.HttpContext.Response.Headers.RetryAfter = "60";
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            context.HttpContext.Response.ContentType = "text/html; charset=utf-8";
            await context.HttpContext.Response.WriteAsync("""
                <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Please wait | NEXUS</title><script src="/shared/js/i18n-boot.js?v=workspaces-sql-1"></script><link rel="stylesheet" href="/shared/css/base.css?v=20261203-type1"></head><body><main class="wrap" style="padding-block:80px"><h1>Please wait a moment</h1><p>You've made several requests in a short time. Check My bookings before sending another request.</p><a class="btn btn-primary" href="/Users/Bookings">My bookings</a></main></body></html>
                """, ct);
            return;
        }
        if (context.HttpContext.Request.Path.StartsWithSegments("/Users/BrowserPush") || context.HttpContext.Request.Path.StartsWithSegments("/Experts/BrowserPush") || context.HttpContext.Request.Path.StartsWithSegments("/Owners/BrowserPush"))
        {
            context.HttpContext.Response.Headers.RetryAfter = "60";
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            await context.HttpContext.Response.WriteAsJsonAsync(new { message = "Please wait a minute before trying browser notifications again." }, ct);
            return;
        }
        if (context.HttpContext.Request.Path.StartsWithSegments("/Users/Bookings"))
        {
            context.HttpContext.Response.Headers.RetryAfter = "60";
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            context.HttpContext.Response.ContentType = "text/html; charset=utf-8";
            await context.HttpContext.Response.WriteAsync("""
                <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Please wait | NEXUS</title><script src="/shared/js/i18n-boot.js?v=bookings-sql-1"></script><link rel="stylesheet" href="/shared/css/base.css?v=20261203-type1"></head><body><main class="wrap" style="padding-block:80px"><h1>Please wait a moment</h1><p>You've made several requests in a short time. Please try again in a minute.</p><a class="btn btn-primary" href="/Users/Bookings">Back to My bookings</a></main></body></html>
                """, ct);
            return;
        }
        if (!context.HttpContext.Request.Path.StartsWithSegments("/Users/Settings")) return;
        var seconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry) ? Math.Max(1, (int)Math.Ceiling(retry.TotalSeconds)) : 60;
        context.HttpContext.Response.Headers.RetryAfter = seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        context.HttpContext.Response.ContentType = "text/html; charset=utf-8";
        await context.HttpContext.Response.WriteAsync("""
            <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Please wait | NEXUS</title><script src="/shared/js/i18n-boot.js?v=settings-sql-1"></script><link rel="stylesheet" href="/shared/css/base.css?v=20261203-type1"></head>
            <body><main class="wrap" style="padding-block:80px"><h1>Please wait a moment</h1><p>You've made several requests in a short time. Please try again in a few minutes.</p><a class="btn btn-primary" href="/Users/Settings">Back to settings</a></main></body></html>
            """, ct);
    };
    foreach (var notificationPolicy in new[] { (Name: "notification-feed", Limit: 120), (Name: "notification-read", Limit: 40) })
        options.AddPolicy(notificationPolicy.Name, context => RateLimitPartition.GetFixedWindowLimiter(
            context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = notificationPolicy.Limit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 8,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
});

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

app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value ?? string.Empty;
    if (new[] { "/pages/booking-summary.html", "/pages/checkout.html" }.Contains(path, StringComparer.OrdinalIgnoreCase)) { context.Response.Redirect("/Home/LegacyReservation"); return; }
    if (string.Equals(path, "/index.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/" + context.Request.QueryString); return; }
    if (new[] { "/pages/about.html", "/pages/contact.html", "/pages/legal.html", "/pages/experts.html", "/pages/services.html" }.Contains(path, StringComparer.OrdinalIgnoreCase))
    {
        var page = Path.GetFileNameWithoutExtension(path);
        context.Response.Redirect("/Home/" + char.ToUpperInvariant(page[0]) + page[1..] + context.Request.QueryString); return;
    }
    if (string.Equals(path, "/pages/expert-settings.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Experts/Settings" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/expert-wallet.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Experts/Wallet" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/expert-feedback.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Experts/Feedback" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/expert-saved.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Experts/Saved" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/expert-messages.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Experts/Messages" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/expert-meetings.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Experts/Meetings" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/expert-calendar.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Experts/Calendar" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/expert-profile.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Experts/Profile" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/owner-messages.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Owners/Messages" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/company-bookings.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Companies/Bookings" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/company-meetings.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Companies/Meetings" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/company-reports.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Companies/Reports" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/company-feedback.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Companies/Feedback" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/company-saved.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Companies/Saved" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/company-messages.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Companies/Messages" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/company-settings.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Companies/Settings" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/admin-feedback.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Admin/Feedback" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/admin-settings.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Admin/Settings" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/admin-profile.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Admin/Profile" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/admin-financials.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Admin/Financials" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/admin-approvals.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Admin/Approvals" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/admin-management.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Admin/Management" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/admin-dashboard.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Admin/Dashboard" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/company-experts.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Companies/Experts" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/company-booking.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Companies/Booking" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/company-profile.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Companies/Profile" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/company-dashboard.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Companies/Dashboard" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/owner-settings.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Owners/Settings" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/owner-feedback.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Owners/Feedback" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/owner-financials.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Owners/Financials" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/owner-bookings.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Owners/Bookings" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/owner-inventory.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Owners/Inventory" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/owner-profile.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Owners/Profile" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/owner-dashboard.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Owners/Dashboard" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/expert-dashboard.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Experts/Dashboard" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/spaces.html", StringComparison.OrdinalIgnoreCase) || string.Equals(path, "/pages/space.html", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.Redirect((path.EndsWith("/space.html", StringComparison.OrdinalIgnoreCase) ? "/Spaces/Spaces/Details" : "/Spaces/Spaces") + context.Request.QueryString);
        return;
    }
    if (string.Equals(path, "/pages/user-hub.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Users/Hub" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/user-matchmaking.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Users/Matching" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/user-pass.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Users/Pass" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/user-dashboard.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Users/Dashboard" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/user-feedback.html", StringComparison.OrdinalIgnoreCase)) { context.Response.Redirect("/Users/Reviews" + context.Request.QueryString); return; }
    if (string.Equals(path, "/pages/user-saved.html", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.Redirect("/Users/Saved" + context.Request.QueryString);
        return;
    }
    if (string.Equals(path, "/pages/user-messages.html", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.Redirect("/Users/Messages" + context.Request.QueryString);
        return;
    }
    if (string.Equals(path, "/pages/user-wallet.html", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.Redirect("/Users/Wallet" + context.Request.QueryString);
        return;
    }
    if (string.Equals(path, "/pages/user-bookings.html", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.Redirect("/Users/Bookings" + context.Request.QueryString);
        return;
    }
    if (string.Equals(path, "/pages/user-settings.html", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.Redirect("/Users/Settings" + context.Request.QueryString);
        return;
    }
    if (string.Equals(path, "/pages/user-profile.html", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.Redirect("/Users/Profile" + context.Request.QueryString);
        return;
    }
    if (string.Equals(path, "/pages/login.html", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, "/pages/register.html", StringComparison.OrdinalIgnoreCase))
    {
        var action = path.EndsWith("register.html", StringComparison.OrdinalIgnoreCase) ? "Register" : "Login";
        context.Response.Redirect($"/Users/Account/{action}{context.Request.QueryString}");
        return;
    }
    await next();
});
// Known legacy pages redirect above; fail closed for any unmapped protected static HTML.
app.Use(async (context, next) =>
{
    var path = System.Text.RegularExpressions.Regex.Replace((context.Request.Path.Value ?? "").Replace('\\', '/'), "/+", "/");
    if (System.Text.RegularExpressions.Regex.IsMatch(path, @"^/pages/(?:user|expert|owner|company|admin)-.*\.html?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        context.Response.Headers.CacheControl = "no-store";
        return;
    }
    await next();
});
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = context =>
    {
        // HTML must revalidate so a previous navbar/script URL cannot survive a release.
        if ((app.Environment.IsDevelopment() && (string.Equals(Path.GetExtension(context.File.Name), ".css", StringComparison.OrdinalIgnoreCase) || string.Equals(Path.GetExtension(context.File.Name), ".js", StringComparison.OrdinalIgnoreCase))) || string.Equals(Path.GetExtension(context.File.Name), ".html", StringComparison.OrdinalIgnoreCase) || new[]{"paths.js","ui.js","portal-shell.js","i18n-boot.js","i18n-ar.js"}.Contains(context.File.Name,StringComparer.OrdinalIgnoreCase))
            context.Context.Response.Headers["Cache-Control"] = "no-cache";
    }
});
app.UseRouting();
app.UseAuthentication();
app.Use(async (context, next) =>
{
    if (!context.Items.ContainsKey(authenticationDatabaseUnavailable))
    {
        await next();
        return;
    }
    context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
    context.Response.Headers["Retry-After"] = "5";
    context.Response.Headers["Cache-Control"] = "no-store";
    if (HttpMethods.IsHead(context.Request.Method)) return;
    var html = context.Request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase);
    if (!html)
    {
        await context.Response.WriteAsJsonAsync(new { error = "NEXUS could not verify your session because its database is temporarily unavailable. Try again shortly." }, context.RequestAborted);
        return;
    }
    context.Response.ContentType = "text/html; charset=utf-8";
    await context.Response.WriteAsync("""
        <!doctype html><html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
        <title>NEXUS temporarily unavailable</title><main style="max-width:42rem;margin:12vh auto;padding:1rem;font-family:system-ui,sans-serif">
        <h1>NEXUS temporarily unavailable</h1><p>We couldn't verify your session because the database connection is temporarily unavailable.
        Refresh this page in a moment. You don't need to sign in again.</p>
        <p lang="ar" dir="rtl">الاتصال بقاعدة البيانات منقطع مؤقتًا. حدّث الصفحة بعد شوي. ما في داعي تسجّل دخول من جديد.</p></main></html>
        """, context.RequestAborted);
});
// Defense in depth for all current and future private portal MVC actions.
app.Use(async (context, next) =>
{
    var action = context.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>();
    if (action != null && action.RouteValues.TryGetValue("area", out var area))
    {
        var requiredRole = area?.ToLowerInvariant() switch
        {
            "users" when action.ControllerName is not ("Account" or "CompaniesApi") => "user",
            "experts" => "expert", "owners" => "owner", "companies" => "company", "admin" => "admin",
            _ => null
        };
        if (requiredRole != null)
        {
            if (context.User.Identity?.IsAuthenticated != true) { await context.ChallengeAsync(); return; }
            if (!context.User.IsInRole(requiredRole)) { await context.ForbidAsync(); return; }
        }
    }
    await next();
});
app.UseRateLimiter(); // Account-specific settings limits need the authenticated user id.
app.UseAuthorization();
app.MapControllers();
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

