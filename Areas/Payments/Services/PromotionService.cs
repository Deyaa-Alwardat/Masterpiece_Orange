using System.Data;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
namespace NEXUS_Masterpiece_Orange.Areas.Payments.Services;

public sealed class PromotionService(NexusDbContext db)
{
    private static DateOnly Today => DateOnly.FromDateTime(BookingTime.JordanNow);
    public async Task<PromotionPage> LoadAsync(int id, string role, string stamp, CancellationToken ct)
    {
        var actor = await db.Users.AsNoTracking().SingleOrDefaultAsync(u=>u.Id==id && u.Role==role && u.Status=="active" && u.SecurityStamp==stamp,ct)
          ?? throw new LoyaltyRuleException("Sign in with an active account.");
        if(role=="company" && (!actor.CompanyId.HasValue || !await db.Companies.AnyAsync(c=>c.Id==actor.CompanyId && c.Status=="approved",ct)))
            throw new LoyaltyRuleException("An approved company is required.");
        var page = new PromotionPage {Role=role};
        if(role=="owner") page.Providers=await db.Spaces.AsNoTracking().Where(s=>s.OwnerId==id && s.Status=="active").Select(s=>new PromotionProvider(s.Id,s.Name)).ToListAsync(ct);
        if(role=="expert") page.Providers=await db.Experts.AsNoTracking().Where(e=>e.UserId==id && e.Status=="approved").Select(e=>new PromotionProvider(e.Id,e.Title)).ToListAsync(ct);
        var eligible = db.Offers.AsNoTracking().Where(o=>o.Audience!="reward");
        if(page.IsProvider) eligible=eligible.Where(o=>o.CreatedByProviderUserId==id);
        else
        {
            eligible=eligible.Where(o=>o.IsActive && (!o.ExpiresAt.HasValue || o.ExpiresAt>=Today)
                && (role=="company"?o.RecipientRole!="user"&&o.Audience=="public":o.RecipientRole!="company") && o.Code!=null
                && (!o.SpaceId.HasValue || db.Spaces.Any(s=>s.Id==o.SpaceId && s.Status=="active" && db.Users.Any(u=>u.Id==s.OwnerId&&u.Status=="active")))
                && (!o.ExpertId.HasValue || db.Experts.Any(e=>e.Id==o.ExpertId && e.Status=="approved" && db.Users.Any(u=>u.Id==e.UserId&&u.Status=="active"))));
        }
        var offers=await eligible.OrderByDescending(o=>o.IsActive).ThenByDescending(o=>o.Id).ToListAsync(ct);
        var ids=offers.Select(o=>o.Id).ToArray();
        var uses=await db.OfferUses.AsNoTracking().Where(u=>ids.Contains(u.OfferId)&&u.Status=="used").Select(u=>new {u.OfferId,u.UserId,u.CompanyId}).ToListAsync(ct);
        var spaceIds=offers.Select(o=>o.SpaceId).ToArray();
        var spaceNames=await db.Spaces.AsNoTracking().Where(s=>spaceIds.Contains(s.Id)).ToDictionaryAsync(s=>s.Id,s=>s.Name,ct);
        var expertIds=offers.Select(o=>o.ExpertId).ToArray();
        var expertNames=await (from e in db.Experts.AsNoTracking() join u in db.Users.AsNoTracking() on e.UserId equals u.Id where expertIds.Contains(e.Id) select new {e.Id,u.Name}).ToDictionaryAsync(e=>e.Id,e=>e.Name,ct);
        var completed = role=="user" ? await db.Bookings.CountAsync(b=>b.UserId==id&&b.CompanyId==null&&b.Status=="completed"&&b.PaymentStatus=="paid",ct)+await db.Consultations.CountAsync(c=>c.UserId==id&&c.CompanyId==null&&c.Status=="completed"&&c.PaymentStatus=="paid",ct):0;
        foreach(var o in offers)
        {
            var used=uses.Count(u=>u.OfferId==o.Id);
            var personal=uses.Count(u=>u.OfferId==o.Id && (role=="company"?u.CompanyId==actor.CompanyId:u.CompanyId==null&&u.UserId==id));
            var provider=o.SpaceId.HasValue?spaceNames.GetValueOrDefault(o.SpaceId.Value,"Workspace"):o.ExpertId.HasValue?expertNames.GetValueOrDefault(o.ExpertId.Value,"Expert"):"NEXUS";
            var state=!o.IsActive?"Paused":o.ExpiresAt<Today?"Expired":o.TotalLimit>0&&used>=o.TotalLimit?"Fully claimed":!page.IsProvider&&o.PerUserLimit>0&&personal>=o.PerUserLimit?"Used":!page.IsProvider&&o.Audience=="member"&&o.MinCompletedBookings>completed?"Locked":"Available";
            page.Cards.Add(new(o,provider,used,personal,state));
        }
        return page;
    }
    public async Task CreateAsync(int id,string role,string stamp,PromotionForm f,CancellationToken ct)
    {
        System.ComponentModel.DataAnnotations.Validator.ValidateObject(f,new(f),true);
        if(role is not ("owner" or "expert"))throw new LoyaltyRuleException("Only providers may publish offers.");
        if(f.ExpiresAt < Today || f.ExpiresAt > Today.AddYears(1))throw new LoyaltyRuleException("Choose an expiry from today through the next year.");
        if(f.DiscountType=="percent" && f.DiscountValue>80)throw new LoyaltyRuleException("Use a percentage of 80% or less to keep enough room for platform fees.");
        if(f.DiscountType=="fixed" && (f.MinSpend<=0 || f.DiscountValue>f.MinSpend*0.8m))throw new LoyaltyRuleException("For a fixed discount, set a minimum spend so the discount is at most 80% of it.");
        if(f.TotalLimit>0 && f.TotalLimit<f.PerUserLimit)throw new LoyaltyRuleException("Total uses cannot be lower than the per-account limit.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var page=await LoadAsync(id,role,stamp,ct);
        var target=role=="owner"?page.Providers.SingleOrDefault(p=>p.Id==f.SpaceId):page.Providers.SingleOrDefault();
        if(target is null)throw new LoyaltyRuleException("Choose your own active workspace or approved expert profile.");
        var code=f.Code.Trim().ToUpperInvariant();
        if(await db.Offers.AnyAsync(o=>o.Code==code,ct)||await db.Coupons.AnyAsync(c=>c.Code==code,ct))throw new LoyaltyRuleException("This code is already in use. Choose another.");
        db.Offers.Add(new Offer {Title=f.Title.Trim(),Description=f.Description?.Trim(),Code=code,Audience="public",
            RecipientRole=f.RecipientRole,CreatedByProviderUserId=id,ProviderType="owner",DiscountType=f.DiscountType,
            DiscountValue=f.DiscountValue,MinSpend=f.MinSpend,MaxDiscount=f.DiscountType=="percent"?f.MaxDiscount:0,
            SpaceId=role=="owner"?target.Id:null,ExpertId=role=="expert"?target.Id:null,AppliesTo=role=="owner"?"space":"consultation",
            PerUserLimit=f.PerUserLimit,TotalLimit=f.TotalLimit,ExpiresAt=f.ExpiresAt,IsActive=true});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task SetActiveAsync(int id,string role,string stamp,int offerId,bool active,CancellationToken ct)
    {
        if(role is not ("owner" or "expert"))throw new LoyaltyRuleException("Only providers can manage offers.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var page=await LoadAsync(id,role,stamp,ct);
        var offer=await db.Offers.SingleOrDefaultAsync(o=>o.Id==offerId&&o.CreatedByProviderUserId==id,ct)??throw new LoyaltyRuleException("Offer not found.");
        if(active&&(offer.ExpiresAt<Today||!page.Providers.Any(p=>p.Id==(offer.SpaceId??offer.ExpertId))))throw new LoyaltyRuleException("Expired offers or unavailable providers cannot be reactivated.");
        offer.IsActive=active;
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
}
