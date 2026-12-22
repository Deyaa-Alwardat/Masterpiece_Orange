using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations;

[DbContext(typeof(NexusDbContext))]
[Migration("20261222212600_RecordVenueOfferServiceFeeRate")]
public sealed class RecordVenueOfferServiceFeeRate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<decimal>("ServiceFeeRate", "company_venue_offers",
            type: "decimal(5,2)", precision: 5, scale: 2, nullable: true);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn("ServiceFeeRate", "company_venue_offers");
}
