namespace NEXUS_Masterpiece_Orange.Areas.Consultations.Services;
public sealed record CompanySessionAuthorization(int CompanyId,string Stamp,int ExpertId,DateOnly Date,TimeOnly Time,decimal Total,DateTime Expires,string? OfferCode=null,decimal Discount=0);
