using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations;
[DbContext(typeof(NexusDbContext))]
[Migration("20261223205800_ProviderPromotions")]
public sealed class ProviderPromotions : Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.AddColumn<string>("recipient_role","offers",type:"nvarchar(10)",maxLength:10,nullable:false,defaultValue:"user");
        m.AddColumn<int>("created_by_provider_user_id","offers",type:"int",nullable:true);
        m.AddColumn<int>("company_id","offer_uses",type:"int",nullable:true);
        m.AddCheckConstraint("CK_offers_recipient","offers","recipient_role IN ('user', 'company', 'both')");
        m.CreateIndex("IX_offer_uses_company_id_offer_id_status","offer_uses",new[]{"company_id","offer_id","status"});
    }
    protected override void Down(MigrationBuilder m)
    {
        m.DropIndex("IX_offer_uses_company_id_offer_id_status","offer_uses");
        m.DropCheckConstraint("CK_offers_recipient","offers");
        m.DropColumn("company_id","offer_uses");
        m.DropColumn("created_by_provider_user_id","offers");
        m.DropColumn("recipient_role","offers");
    }
}
