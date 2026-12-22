using Microsoft.EntityFrameworkCore;
namespace NEXUS_Masterpiece_Orange.Core.Entities.Spaces;

public sealed class CompanyVenueRequest
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public string Title { get; set; } = "";
    public string City { get; set; } = "";
    public DateOnly VisitDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string? BookingIds { get; set; }
    public int DayCount => (EndDate ?? VisitDate).DayNumber - VisitDate.DayNumber + 1;
    public TimeOnly? Starts { get; set; }
    public TimeOnly? Ends { get; set; }
    public int People { get; set; }
    public bool SingleRoom { get; set; }
    public string Needs { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime? WithdrawnAt { get; set; }
    public int? AcceptedOfferId { get; set; }
    public int? BookingId { get; set; }
}
public sealed class CompanyVenueOffer
{
    public int Id { get; set; }
    public int RequestId { get; set; }
    public int SpaceId { get; set; }
    public int OwnerId { get; set; }
    public string UnitIds { get; set; } = "";
    public string ServiceIds { get; set; } = "";
    public string Rooms { get; set; } = "";
    public string Addons { get; set; } = "";
    public string Included { get; set; } = "";
    public int Capacity { get; set; }
    public string Hours { get; set; } = "";
    public decimal BasePrice { get; set; }
    public decimal Fee { get; set; }
    public decimal? ServiceFeeRate { get; set; }
    public decimal AddonPrice { get; set; }
    public decimal Commission { get; set; }
    public decimal Total { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

// Frozen schema used by the first migration and its snapshot.
public static class CompanyVenueQuoteSchemaV1
{
    public static void Apply(ModelBuilder model)
    {
        model.Entity<CompanyVenueRequest>(b=>{
            b.ToTable("company_venue_requests",t=>{
                t.HasCheckConstraint("CK_company_venue_request_people","[People] BETWEEN 1 AND 100");
                t.HasCheckConstraint("CK_company_venue_request_schedule","([Starts] IS NULL AND [Ends] IS NULL) OR ([Starts] IS NOT NULL AND [Ends] IS NOT NULL AND [Ends] > [Starts])");
            });
            b.HasKey(x=>x.Id);
            b.Property(x=>x.BookingIds).HasMaxLength(100);
            b.Property(x=>x.Title).HasMaxLength(100);b.Property(x=>x.City).HasMaxLength(60);b.Property(x=>x.Needs).HasMaxLength(650);
            b.HasIndex(x=>new{x.CompanyId,x.VisitDate});b.HasIndex(x=>new{x.City,x.VisitDate});
            b.HasOne<NEXUS_Masterpiece_Orange.Core.Entities.Users.Company>().WithMany().HasForeignKey(x=>x.CompanyId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<NEXUS_Masterpiece_Orange.Core.Entities.Payments.Booking>().WithMany().HasForeignKey(x=>x.BookingId).OnDelete(DeleteBehavior.NoAction);
        });
        model.Entity<CompanyVenueOffer>(b=>{
            b.ToTable("company_venue_offers");
            b.HasKey(x=>x.Id);
            b.Property(x=>x.UnitIds).HasMaxLength(240);b.Property(x=>x.ServiceIds).HasMaxLength(240);
            b.Property(x=>x.Rooms).HasMaxLength(1200);b.Property(x=>x.Addons).HasMaxLength(1200);
            b.Property(x=>x.Included).HasMaxLength(650);b.Property(x=>x.Hours).HasMaxLength(250);
            b.Property(x=>x.BasePrice).HasPrecision(10,2);b.Property(x=>x.Fee).HasPrecision(10,2);b.Property(x=>x.AddonPrice).HasPrecision(10,2);
            b.Property(x=>x.Commission).HasPrecision(10,2);b.Property(x=>x.Total).HasPrecision(10,2);
            b.HasIndex(x=>new{x.RequestId,x.SpaceId}).IsUnique();b.HasIndex(x=>x.OwnerId);
            b.HasOne<CompanyVenueRequest>().WithMany().HasForeignKey(x=>x.RequestId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<Space>().WithMany().HasForeignKey(x=>x.SpaceId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne<NEXUS_Masterpiece_Orange.Core.Entities.Users.User>().WithMany().HasForeignKey(x=>x.OwnerId).OnDelete(DeleteBehavior.NoAction);
        });
    }
}
