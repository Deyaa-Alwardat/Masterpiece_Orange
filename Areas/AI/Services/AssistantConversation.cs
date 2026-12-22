using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

// Short-lived conversation state is protected and bound to the signed-in account.
public sealed class AssistantConversation(IDataProtectionProvider protection)
{
    private readonly IDataProtector protector = protection.CreateProtector("NEXUS.Assistant.Conversation.v1");
    public sealed record State(int User, string Stamp, string Role, string[] Questions, string Intent,
        int[] Experts, DateTime? After, string? Kind, int? Id, DateTime Expires,string? PublicAnswer=null, string? Topic=null, string Language="en", string[]? RecordReferences=null, string? PendingRecordField=null, ExpertSearchDraft? ExpertSearch=null, MemberPlanDraft? Plan=null, string? PublicJourney=null, CompanyRoomDraft? CompanyRoom=null);
    public State? Read(int user, string stamp, string role, string? token)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 18000) return null;
        try
        {
            var state = JsonSerializer.Deserialize<State>(protector.Unprotect(token));
            return state is not null && state.User == user && state.Stamp == stamp && state.Role == role &&
                state.Expires > DateTime.UtcNow && state.Expires < DateTime.UtcNow.AddMinutes(21) &&
                state.Questions.Length <= 6 && state.Questions.All(q => q.Length <= 600) && state.Experts.Length <= 3 && (state.RecordReferences?.Length ?? 0) <= 8 ? state : null;
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or ArgumentException) { return null; }
    }
    public string Create(int user, string stamp, string role, State? prior, string question, string intent,
        int[] experts, DateTime? after, string? kind, int? id,string? publicAnswer=null, string? topic=null, string language="en", string[]? recordReferences=null, string? pendingRecordField=null, ExpertSearchDraft? expertSearch=null, MemberPlanDraft? plan=null, string? publicJourney=null, CompanyRoomDraft? companyRoom=null)
    {
        var questions = (prior?.Questions ?? []).Append(question[..Math.Min(question.Length, 600)]).TakeLast(6).ToArray();
        return protector.Protect(JsonSerializer.Serialize(new State(user, stamp, role, questions, intent,
            experts.Take(3).ToArray(), after, kind, id, DateTime.UtcNow.AddMinutes(20),publicAnswer is null?null:publicAnswer[..Math.Min(publicAnswer.Length,1200)], PlatformGuide.Topics.Contains(topic) ? topic : null, language == "ar" ? "ar" : "en", recordReferences, pendingRecordField, expertSearch, plan, publicJourney, companyRoom), new JsonSerializerOptions { Encoder=System.Text.Encodings.Web.JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All) }));
    }
}
