using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Admin.Services;
using NEXUS_Masterpiece_Orange.Areas.AI.Services;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;
using NEXUS_Masterpiece_Orange.Areas.Companies.Services;
using NEXUS_Masterpiece_Orange.Areas.Consultations.Services;
using NEXUS_Masterpiece_Orange.Areas.Experts.Services;
using NEXUS_Masterpiece_Orange.Areas.Messaging.Services;
using NEXUS_Masterpiece_Orange.Areas.Owners.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
using NEXUS_Masterpiece_Orange.Infrastructure.Repositories;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Startup;

public static class ServiceRegistrationExtensions
{
    public static IServiceCollection AddNexusServices(this IServiceCollection services, WebApplicationBuilder builder, bool developmentData)
    {
        var workersEnabled = !builder.Environment.IsDevelopment() || !builder.Configuration.GetValue<bool>("LocalGuestPreview:DisableWorkers");

        // Core infrastructure
        services.AddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.AddSingleton<LoginThrottle>();
        services.AddSingleton<RegistrationCodes>();
        services.AddDbContext<NexusDbContext>(options =>
            options.UseSqlServer(builder.Configuration.GetConnectionString("NexusDatabase")));
        services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddDataProtection();
        if (developmentData) services.AddDataProtection().SetApplicationName("NEXUS.DevelopmentData");

        // Repositories & seeders
        services.AddScoped<ISpaceRepository, SpaceRepository>();
        services.AddScoped<BootstrapAdminSeeder>();
        services.AddScoped<LoyaltyCatalogSeeder>();

        // Companies area
        services.AddScoped<CompanyDashboardService>();
        services.AddScoped<CompanyProfileService>();
        services.AddScoped<CompanyBookingService>();
        services.AddScoped<CompanyVenueQuoteService>();
        services.AddScoped<CompanyBookingsService>();
        services.AddScoped<CompanyMeetingsPageService>();
        services.AddScoped<CompanyReportsService>();
        services.AddScoped<CompanyFeedbackService>();
        services.AddScoped<CompanySavedService>();
        services.AddScoped<CompanyOrganisationService>();
        services.AddScoped<CompanyManagementService>();

        // Users & Common
        services.AddScoped<IUserProfileService, UserProfileService>();
        services.AddScoped<UserSettingsService>();
        services.AddScoped<MemberBookingsService>();
        services.AddScoped<MemberReportsService>();
        services.AddScoped<MemberMessagesService>();
        services.AddScoped<SavedItemsService>();
        services.AddScoped<DayPlanService>();
        services.AddScoped<MessagingService>();
        services.AddScoped<ConsultationWorkflowService>();
        services.AddScoped<SupportTicketManagementService>();
        services.AddScoped<UserReviewService>();
        services.AddScoped<VerificationDocumentService>();
        services.AddScoped<IEmailSender, SmtpEmailSender>();

        // Spaces
        services.AddScoped<WorkspaceDirectoryService>();
        services.AddScoped<WorkspaceReservationService>();
        services.AddScoped<DeskServiceRequestService>();
        services.AddScoped<ISpaceManagementService, SpaceManagementService>();

        // Owners & Experts
        services.AddScoped<OwnerDashboardService>();
        services.AddScoped<OwnerReportService>();
        services.AddScoped<OwnerInventoryService>();
        services.AddScoped<OwnerFloorPlanService>();
        services.AddScoped<OwnerBookingsService>();
        services.AddScoped<OwnerFeedbackService>();
        services.AddScoped<ExpertDashboardService>();
        services.AddScoped<ExpertReportService>();
        services.AddScoped<ExpertProfileService>();
        services.AddScoped<ExpertCalendarService>();
        services.AddScoped<ExpertMeetingsService>();
        services.AddScoped<ExpertFeedbackService>();
        services.AddScoped<ExpertDirectoryService>();

        // AI & local Ollama clients (fixed loopback address keeps prompts on the app server)
        services.AddScoped<SessionAssistantService>();
        services.AddScoped<AssistantHandoff>();
        services.AddScoped<AssistantConversation>();
        services.AddScoped<PlatformAssistantService>();
        services.AddScoped<GuestAssistantService>();
        services.AddScoped<IAiMatchingService, AiMatchingService>();
        AddOllamaClient<OllamaPlatformAssistant>(services, 45);
        AddOllamaClient<OllamaSessionAssistant>(services, 65);
        AddOllamaClient<OllamaExpertMatcher>(services, 95);
        AddOllamaClient<OllamaDayPlanner>(services, 50);

        // Browser push notifications
        services.AddSingleton<BrowserPushOptions>();
        services.AddScoped<BrowserPushService>();
        services.AddScoped<IBrowserPushSender, BrowserPushSender>();
        services.AddHttpClient("browser-push", client => client.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        if (workersEnabled) services.AddHostedService<BrowserPushWorker>();

        // Payments, PayPal, loyalty & subscriptions
        services.AddScoped<ProviderFinancialService>();
        services.AddScoped<IBookingWorkflowService, BookingWorkflowService>();
        services.AddScoped<WalletTopUpService>();
        services.AddScoped<SimulatedPaymentService>();
        services.AddSingleton<PayPalOptions>();
        services.AddSingleton<PayPalPayoutSettings>();
        services.AddScoped<PayPalPayoutProcessor>();
        // The payout worker is independently gated to an explicit, named Sandbox QA database.
        services.AddHostedService<PayPalPayoutWorker>();
        services.AddHttpClient<PayPalGateway>(client => client.Timeout = TimeSpan.FromSeconds(30))
            .RedactLoggedHeaders(["Authorization"]);
        services.AddScoped<PayPalPaymentService>();
        services.AddScoped<CompanyPayPalSandboxService>();
        services.AddSingleton<JoPaccCliQOptions>();
        services.AddHttpClient<JoPaccCliQGateway>(client => client.Timeout = TimeSpan.FromSeconds(25))
            .RedactLoggedHeaders(["Authorization"]);
        services.AddScoped<JoPaccCliQService>();
        if (workersEnabled) services.AddHostedService<PayPalReconciliationWorker>();
        services.AddScoped<PaymentVerificationService>();
        services.AddScoped<CompanyInvoiceService>();
        services.AddScoped<SubscriptionService>();
        services.AddScoped<PayoutService>();
        services.AddScoped<LoyaltyService>();
        services.AddScoped<PromotionService>();
        services.AddScoped<BookingReviewExpiryService>();
        if (workersEnabled)
        {
            services.AddHostedService<CompletedBookingsWorker>();
            services.AddHostedService<BookingReviewDeadlineWorker>();
        }

        // Admin
        services.AddScoped<AdminSettingsService>();
        services.AddScoped<AdminManagementService>();
        services.AddScoped<AdminOverviewService>();
        services.AddScoped<AdminOperationsService>();
        services.AddScoped<AdminApprovalsService>();
        services.AddScoped<AdminReviewsService>();
        services.AddScoped<AdminFinancialService>();
        services.AddScoped<AdminProfileService>();
        services.AddScoped<PrivateApprovalDocuments>();

        return services;
    }

    private static void AddOllamaClient<TClient>(IServiceCollection services, int timeoutSeconds)
        where TClient : class
    {
        services.AddHttpClient<TClient>(client =>
        {
            client.BaseAddress = new Uri("http://127.0.0.1:11434/");
            client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
    }
}
