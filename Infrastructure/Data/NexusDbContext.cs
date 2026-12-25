using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Data;

public class NexusDbContext(DbContextOptions<NexusDbContext> options) : DbContext(options)
{
    public DbSet<CompanyVenueRequest> CompanyVenueRequests => Set<CompanyVenueRequest>();
    public DbSet<CompanyVenueOffer> CompanyVenueOffers => Set<CompanyVenueOffer>();
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<Amenity> Amenities => Set<Amenity>();
    public DbSet<Service> Services => Set<Service>();
    public DbSet<Skill> Skills => Set<Skill>();
    public DbSet<Setting> Settings => Set<Setting>();
    public DbSet<User> Users => Set<User>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<CompanyMember> CompanyMembers => Set<CompanyMember>();
    public DbSet<UserPreference> UserPreferences => Set<UserPreference>();
    public DbSet<BrowserPushDevice> BrowserPushDevices => Set<BrowserPushDevice>();
    public DbSet<BrowserPushDelivery> BrowserPushDeliveries => Set<BrowserPushDelivery>();
    public DbSet<SpaceImage> SpaceImages => Set<SpaceImage>();
    public DbSet<SpaceFloorPlan> SpaceFloorPlans => Set<SpaceFloorPlan>();
    public DbSet<Space> Spaces => Set<Space>();
    public DbSet<Payout> Payouts => Set<Payout>();
    public DbSet<Meeting> Meetings => Set<Meeting>();
    public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();
    public DbSet<AuditLog> AuditLog => Set<AuditLog>();
    public DbSet<SpaceAmenity> SpaceAmenities => Set<SpaceAmenity>();
    public DbSet<Unit> Units => Set<Unit>();
    public DbSet<SpaceService> SpaceServices => Set<SpaceService>();
    public DbSet<Expert> Experts => Set<Expert>();
    public DbSet<Offer> Offers => Set<Offer>();
    public DbSet<OfferUse> OfferUses => Set<OfferUse>();
    public DbSet<Conversation> Threads => Set<Conversation>();
    public DbSet<FavoriteSpace> FavoriteSpaces => Set<FavoriteSpace>();
    public DbSet<MeetingAttendee> MeetingAttendees => Set<MeetingAttendee>();
    public DbSet<ExpertSkill> ExpertSkills => Set<ExpertSkill>();
    public DbSet<ExpertAvailability> ExpertAvailability => Set<ExpertAvailability>();
    public DbSet<Coupon> Coupons => Set<Coupon>();
    public DbSet<ThreadParticipant> ThreadParticipants => Set<ThreadParticipant>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<FavoriteExpert> FavoriteExperts => Set<FavoriteExpert>();
    public DbSet<ApprovalRequest> ApprovalRequests => Set<ApprovalRequest>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<Consultation> Consultations => Set<Consultation>();
    public DbSet<ConsultationNote> ConsultationNotes => Set<ConsultationNote>();
    public DbSet<AiQuery> AiQueries => Set<AiQuery>();
    public DbSet<AiRecommendation> AiRecommendations => Set<AiRecommendation>();
    public DbSet<ApprovalDocument> ApprovalDocuments => Set<ApprovalDocument>();
    public DbSet<BookingUnit> BookingUnits => Set<BookingUnit>();
    public DbSet<BookingService> BookingServices => Set<BookingService>();
    public DbSet<WalletTransaction> WalletTransactions => Set<WalletTransaction>();
    public DbSet<WalletTopUp> WalletTopUps => Set<WalletTopUp>();
    public DbSet<PointsLedger> PointsLedger => Set<PointsLedger>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<ServiceRequest> ServiceRequests => Set<ServiceRequest>();
    public DbSet<SubscriptionPlan> SubscriptionPlans => Set<SubscriptionPlan>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<CompanyInvoice> CompanyInvoices => Set<CompanyInvoice>();
    public DbSet<CompanyInvoiceLine> CompanyInvoiceLines => Set<CompanyInvoiceLine>();
    public DbSet<PaymentAttempt> PaymentAttempts => Set<PaymentAttempt>();
    public DbSet<SimulatedPaymentVerification> SimulatedPaymentVerifications => Set<SimulatedPaymentVerification>();
    public DbSet<SimulatedPayment> SimulatedPayments => Set<SimulatedPayment>();
    public DbSet<JoPaccTransaction> JoPaccTransactions => Set<JoPaccTransaction>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Load feature mappings from their configuration classes.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NexusDbContext).Assembly);
        CompanyVenueQuoteSchemaV1.Apply(modelBuilder);
        modelBuilder.Entity<CompanyVenueOffer>().Property(x => x.ServiceFeeRate).HasPrecision(5, 2);
    }
}
