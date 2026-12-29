using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations;
[DbContext(typeof(NexusDbContext))]
[Migration("20261230012000_AddExpertSpecificAvailability")]
public sealed class AddExpertSpecificAvailability : Migration
{
    protected override void Up(MigrationBuilder m) => m.AddColumn<DateOnly>("specific_date","expert_availability",type:"date",nullable:true);
    protected override void Down(MigrationBuilder m) => m.DropColumn("specific_date","expert_availability");
}