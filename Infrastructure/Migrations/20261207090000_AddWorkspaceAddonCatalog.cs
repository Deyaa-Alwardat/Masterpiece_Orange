using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations;

[DbContext(typeof(NexusDbContext))]
[Migration("20261207090000_AddWorkspaceAddonCatalog")]
public sealed class AddWorkspaceAddonCatalog : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Add choices only. Owners decide which services they offer and their prices.
        // Existing catalog entries, prices and booking records remain untouched.
        migrationBuilder.Sql("""
            INSERT INTO dbo.services (code, name, kind)
            SELECT choices.code, choices.name, N'addon'
            FROM (VALUES
                ('coffee', N'Coffee'),
                ('tea', N'Tea'),
                ('bottled_water', N'Bottled water'),
                ('snacks', N'Snacks'),
                ('projector', N'Projector')
            ) AS choices(code, name)
            WHERE NOT EXISTS (
                SELECT 1 FROM dbo.services AS existing WHERE existing.code = choices.code
            );
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Keep catalog data on rollback: a service may already belong to a booking.
    }
}
