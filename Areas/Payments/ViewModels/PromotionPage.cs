using System.ComponentModel.DataAnnotations;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
namespace NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;

public sealed class PromotionForm
{
    [Required, StringLength(100, MinimumLength=3)] public string Title {get;set;} = "";
    [StringLength(300)] public string? Description {get;set;}
    [Required, StringLength(30, MinimumLength=3), RegularExpression("^[A-Za-z0-9-]+$")] public string Code {get;set;} = "";
    [Required, RegularExpression("^(user|company|both)$")] public string RecipientRole {get;set;} = "both";
    [Required, RegularExpression("^(percent|fixed)$")] public string DiscountType {get;set;} = "percent";
    [Range(typeof(decimal),"0.01","999999.99")] public decimal DiscountValue {get;set;} = 10;
    [Range(typeof(decimal),"0","999999.99")] public decimal MinSpend {get;set;}
    [Range(typeof(decimal),"0","999999.99")] public decimal MaxDiscount {get;set;}
    [Range(1,1000)] public int PerUserLimit {get;set;} = 1;
    [Range(0,1000000)] public int TotalLimit {get;set;}
    [Required] public DateOnly? ExpiresAt {get;set;}
    public int? SpaceId {get;set;}
}
public sealed record PromotionProvider(int Id,string Name);
public sealed record PromotionCard(Offer Offer,string Provider,int Used,int PersonalUses,string State);
public sealed class PromotionPage
{
    public string Role {get;set;} = "user";
    public PromotionForm Form {get;set;} = new();
    public List<PromotionProvider> Providers {get;set;} = [];
    public List<PromotionCard> Cards {get;set;} = [];
    public string? Error {get;set;}
    public bool IsProvider => Role is "owner" or "expert";
}
