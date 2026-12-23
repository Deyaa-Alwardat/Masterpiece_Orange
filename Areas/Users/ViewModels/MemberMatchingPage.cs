using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
namespace NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
public sealed class MemberMatchingPage : MemberBookingsPage
{
 public MemberMatchingPage(){Title="Expert matching";Subtitle="Tell us what you need. Find an expert to move forward.";}
 public AiMatchRequest Form {get;set;}=new(){Kind="expert"};
 public AiMatchResponse? Results {get;set;}
 public bool IsAi {get;set;}
 public string? RankingPolicy {get;set;}
 public string? MatchOutcome {get;set;}
 public IReadOnlyDictionary<int,ExpertResponse> Profiles {get;set;}=new Dictionary<int,ExpertResponse>();
 public string? Error {get;set;}
 public List<MemberMatchHistory> History {get;set;}=[];
}
public sealed record MemberMatchHistory(int Id,string Prompt,DateTime CreatedAt);
public sealed class MemberExpertPreview
{
 public ExpertResponse Expert {get;set;}=null!;
 public decimal Fee {get;set;}
 public decimal Total {get;set;}
 public decimal PromotionDiscount {get;set;}
 public string? PromotionCode {get;set;}
 public string? PromotionError {get;set;}
 public List<MemberExpertSlot> Slots {get;set;}=[];
}
public sealed record MemberExpertSlot(DateOnly Date,TimeOnly Time,string Token);
public sealed record MemberSessionReview(int UserId,string Stamp,int ExpertId,DateOnly Date,TimeOnly Time,decimal Total,DateTime ExpiresAt);
