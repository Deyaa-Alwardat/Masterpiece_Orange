using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations;

[DbContext(typeof(NexusDbContext))]
[Migration("20261222080100_AddWorkspaceMapPins")]
public sealed class AddWorkspaceMapPins : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>("map_latitude", "spaces", "decimal(9,6)", precision: 9, scale: 6, nullable: true);
        migrationBuilder.AddColumn<decimal>("map_longitude", "spaces", "decimal(9,6)", precision: 9, scale: 6, nullable: true);
        migrationBuilder.AddCheckConstraint("CK_spaces_map_pin", "spaces",
            "(map_latitude IS NULL AND map_longitude IS NULL) OR (map_latitude IS NOT NULL AND map_longitude IS NOT NULL AND map_latitude BETWEEN -85 AND 85 AND map_longitude BETWEEN -180 AND 180 AND (map_latitude <> 0 OR map_longitude <> 0))");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint("CK_spaces_map_pin", "spaces");
        migrationBuilder.DropColumn("map_longitude", "spaces");
        migrationBuilder.DropColumn("map_latitude", "spaces");
    }
}
