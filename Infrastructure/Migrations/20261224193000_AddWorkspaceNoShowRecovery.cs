using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations;

[DbContext(typeof(NexusDbContext))]
[Migration("20261224193000_AddWorkspaceNoShowRecovery")]
public sealed class AddWorkspaceNoShowRecovery : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.AddColumn<bool>("no_show_recovery_eligible", "bookings", type: "bit", nullable: false, defaultValue: false);
        m.AddColumn<DateTime>("no_show_deadline", "bookings", type: "datetime2", nullable: true);
        m.AddColumn<DateTime>("no_show_recovered_at", "bookings", type: "datetime2", nullable: true);
        m.DropCheckConstraint("CK_bookings_status", "bookings");
        m.AddCheckConstraint("CK_bookings_status", "bookings", "status IN ('pending', 'approved', 'confirmed', 'completed', 'cancelled', 'no_show_grace')");
        m.CreateIndex("IX_bookings_no_show_deadline", "bookings", "no_show_deadline", filter: "[status] = 'no_show_grace'");
        // Opt in only future personal reservations; never reopen already-ended/payout-eligible history.
        m.Sql("""
            DECLARE @local datetime2 = CAST(SYSUTCDATETIME() AT TIME ZONE 'UTC' AT TIME ZONE 'Jordan Standard Time' AS datetime2);
            EXEC sp_executesql N'UPDATE dbo.bookings SET no_show_recovery_eligible = 1
            WHERE company_id IS NULL AND payer = ''user'' AND status IN (''pending'',''approved'',''confirmed'')
              AND (booking_date > CAST(@local AS date) OR
                   (booking_date = CAST(@local AS date) AND COALESCE(start_time,CAST(''09:00'' AS time)) > CAST(@local AS time)))', N'@local datetime2', @local;
            """);
    }

    protected override void Down(MigrationBuilder m)
    {
        // A live grace window must be resolved deliberately; rollback may not silently forfeit it.
        m.Sql("IF EXISTS (SELECT 1 FROM dbo.bookings WHERE status='no_show_grace') THROW 51000, 'Resolve active no-show recovery windows before rollback.', 1;");
        m.DropIndex("IX_bookings_no_show_deadline", "bookings");
        m.DropCheckConstraint("CK_bookings_status", "bookings");
        m.AddCheckConstraint("CK_bookings_status", "bookings", "status IN ('pending', 'approved', 'confirmed', 'completed', 'cancelled')");
        m.DropColumn("no_show_recovered_at", "bookings");
        m.DropColumn("no_show_deadline", "bookings");
        m.DropColumn("no_show_recovery_eligible", "bookings");
    }
}
