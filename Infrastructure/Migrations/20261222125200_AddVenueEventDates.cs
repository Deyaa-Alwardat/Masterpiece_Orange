using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations;

[DbContext(typeof(NexusDbContext))]
[Migration("20261222125200_AddVenueEventDates")]
public sealed class AddVenueEventDates:Migration
{
    protected override void Up(MigrationBuilder b)
    {
        b.AddColumn<DateOnly>("EndDate","company_venue_requests",type:"date",nullable:true);
        b.AddColumn<string>("BookingIds","company_venue_requests",type:"nvarchar(100)",maxLength:100,nullable:true);
    }
    protected override void Down(MigrationBuilder b)
    {
        b.DropColumn("BookingIds","company_venue_requests");
        b.DropColumn("EndDate","company_venue_requests");
    }
}