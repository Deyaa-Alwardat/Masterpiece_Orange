using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations;
[DbContext(typeof(NexusDbContext))]
[Migration("20261223223800_SeedDeskServiceCatalog")]
public sealed class SeedDeskServiceCatalog : Migration
{
    protected override void Up(MigrationBuilder m) => m.Sql("""
        INSERT INTO dbo.services(code,name,kind)
        SELECT v.code,v.name,N'desk_service'
        FROM (VALUES ('desk_wifi',N'Wi-Fi assistance'),('desk_display',N'Display support'),('desk_maintenance',N'Maintenance'),('desk_hospitality',N'Hospitality assistance'),('desk_printing',N'Printing assistance')) v(code,name)
        WHERE NOT EXISTS (SELECT 1 FROM dbo.services s WHERE s.code=v.code);
        """);
    protected override void Down(MigrationBuilder m) { /* Preserve service definitions referenced by requests. */ }
}
