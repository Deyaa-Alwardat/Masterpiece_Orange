using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations;

[DbContext(typeof(NexusDbContext))]
[Migration("20261222122000_AddCompanyVenueQuotes")]
public sealed class AddCompanyVenueQuotes : Migration
{
    protected override void Up(MigrationBuilder b) => b.Sql("""
        CREATE TABLE dbo.company_venue_requests (
            Id int IDENTITY NOT NULL CONSTRAINT PK_company_venue_requests PRIMARY KEY,
            CompanyId int NOT NULL, Title nvarchar(100) NOT NULL, City nvarchar(60) NOT NULL,
            VisitDate date NOT NULL, Starts time NULL, Ends time NULL, People int NOT NULL, SingleRoom bit NOT NULL,
            Needs nvarchar(650) NOT NULL, CreatedAt datetime2 NOT NULL, AcceptedOfferId int NULL, BookingId int NULL,
            CONSTRAINT FK_venue_requests_company FOREIGN KEY(CompanyId) REFERENCES dbo.companies(id),
            CONSTRAINT FK_venue_requests_booking FOREIGN KEY(BookingId) REFERENCES dbo.bookings(id),
            CONSTRAINT CK_company_venue_request_people CHECK(People BETWEEN 1 AND 100),
            CONSTRAINT CK_company_venue_request_schedule CHECK((Starts IS NULL AND Ends IS NULL) OR (Starts IS NOT NULL AND Ends IS NOT NULL AND Ends>Starts))
        );
        CREATE INDEX IX_company_venue_requests_CompanyId_VisitDate ON dbo.company_venue_requests(CompanyId,VisitDate);
        CREATE INDEX IX_company_venue_requests_City_VisitDate ON dbo.company_venue_requests(City,VisitDate);
        CREATE INDEX IX_company_venue_requests_BookingId ON dbo.company_venue_requests(BookingId);
        CREATE TABLE dbo.company_venue_offers (
            Id int IDENTITY NOT NULL CONSTRAINT PK_company_venue_offers PRIMARY KEY,
            RequestId int NOT NULL, SpaceId int NOT NULL, OwnerId int NOT NULL,
            UnitIds nvarchar(240) NOT NULL, ServiceIds nvarchar(240) NOT NULL,
            Rooms nvarchar(1200) NOT NULL, Addons nvarchar(1200) NOT NULL, Included nvarchar(650) NOT NULL,
            Capacity int NOT NULL, Hours nvarchar(250) NOT NULL,
            BasePrice decimal(10,2) NOT NULL, Fee decimal(10,2) NOT NULL, AddonPrice decimal(10,2) NOT NULL,
            Commission decimal(10,2) NOT NULL, Total decimal(10,2) NOT NULL, ExpiresAt datetime2 NOT NULL, CreatedAt datetime2 NOT NULL,
            CONSTRAINT FK_venue_offers_request FOREIGN KEY(RequestId) REFERENCES dbo.company_venue_requests(Id),
            CONSTRAINT FK_venue_offers_space FOREIGN KEY(SpaceId) REFERENCES dbo.spaces(id),
            CONSTRAINT FK_venue_offers_owner FOREIGN KEY(OwnerId) REFERENCES dbo.users(id)
        );
        CREATE UNIQUE INDEX IX_company_venue_offers_RequestId_SpaceId ON dbo.company_venue_offers(RequestId,SpaceId);
        CREATE INDEX IX_company_venue_offers_OwnerId ON dbo.company_venue_offers(OwnerId);
        CREATE INDEX IX_company_venue_offers_SpaceId ON dbo.company_venue_offers(SpaceId);
        """);
    protected override void Down(MigrationBuilder b)=>b.Sql("DROP TABLE dbo.company_venue_offers; DROP TABLE dbo.company_venue_requests;");
}
