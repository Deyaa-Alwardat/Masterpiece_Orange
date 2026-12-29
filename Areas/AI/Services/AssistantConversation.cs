using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

// Conversation state lasts for the authenticated session. Action confirmation deadlines stay independent.
public sealed class AssistantConversation(IDataProtectionProvider protection, IHttpContextAccessor http)
{
    private readonly IDataProtector protector = protection.CreateProtector("NEXUS.Assistant.Conversation.v1");
    public sealed record State(int User, string Stamp, string Role, string[] Questions, string Intent,
        int[] Experts, DateTime? After, string? Kind, int? Id, DateTime Expires,string? PublicAnswer=null, string? Topic=null, string Language="en", string[]? RecordReferences=null, string? PendingRecordField=null, ExpertSearchDraft? ExpertSearch=null, MemberPlanDraft? Plan=null, string? PublicJourney=null, CompanyRoomDraft? CompanyRoom=null, AssistantActionDraft? Action=null, string? Session=null);

    // The conversation language is selected once, by the first message or an explicit
    // language request. English names, codes, dates and numbers do not change it.
    internal static string? RequestedLanguage(string prompt)
    {
        var q=PlatformGuide.Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(prompt)).Replace('\u0629','\u0647').Trim(' ','\u061f','?','!','.');
        if(System.Text.RegularExpressions.Regex.IsMatch(q,@"^(?:(?:\u0645\u0645\u0643\u0646|\u0628\u062f\u064a|\u0628\u062f\u0646\u0627|\u0644\u0648 \u0633\u0645\u062d\u062a)\s+)?(?:(?:\u0627\u062d\u0643\u064a|\u062a\u062d\u0643\u064a|\u062c\u0627\u0648\u0628(?:\u0646\u064a)?|\u062a\u062c\u0627\u0648\u0628\u0646\u064a|\u0631\u062f(?:\u0644\u064a)?|\u062e\u0644\u064a\u0643|\u0643\u0645\u0644|\u062a\u0643\u062a\u0628|\u0627\u0643\u062a\u0628|\u0627\u062d\u0643\u064a\u0646\u0627|\u0627\u062d\u0643\u064a\u0644\u0646\u0627)\s+(?:\u0645\u0639\u064a\s+|\u0645\u0639\u0646\u0627\s+)?)?(?:\u0628\u0627\u0644\u0644\u063a\u0647\s+|\u0628\u0627\u0644\u0644\u063a\u0647\s+\u0627\u0644)?(?:\u0628\u0627\u0644\u0639\u0631\u0628\u064a\u0647|\u0628\u0627\u0644\u0639\u0631\u0628\u064a|\u0639\u0631\u0628\u064a\u0647|\u0639\u0631\u0628\u064a|\u0627\u0644\u0644\u063a\u0647 \u0627\u0644\u0639\u0631\u0628\u064a\u0647)$"))return "ar";
        if(System.Text.RegularExpressions.Regex.IsMatch(q,@"^(?:(?:please\s+)?(?:speak|answer|reply|respond|continue|write|switch)\s+(?:to me\s+)?(?:in\s+|to\s+)?)(?:arabic|english)$",System.Text.RegularExpressions.RegexOptions.IgnoreCase))return q.EndsWith("arabic",StringComparison.OrdinalIgnoreCase)?"ar":"en";
        if(System.Text.RegularExpressions.Regex.IsMatch(q,@"^(?:(?:\u0645\u0645\u0643\u0646|\u0628\u062f\u064a|\u0628\u062f\u0646\u0627|\u0644\u0648 \u0633\u0645\u062d\u062a)\s+)?(?:(?:\u0627\u062d\u0643\u064a|\u062a\u062d\u0643\u064a|\u062c\u0627\u0648\u0628(?:\u0646\u064a)?|\u062a\u062c\u0627\u0648\u0628\u0646\u064a|\u0631\u062f(?:\u0644\u064a)?|\u062e\u0644\u064a\u0643|\u0643\u0645\u0644|\u062a\u0643\u062a\u0628|\u0627\u0643\u062a\u0628)\s+(?:\u0645\u0639\u064a\s+|\u0645\u0639\u0646\u0627\s+)?)?(?:\u0628\u0627\u0644\u0627\u0646\u062c\u0644\u064a\u0632\u064a|\u0627\u0646\u062c\u0644\u064a\u0632\u064a|\u0628\u0627\u0644\u0627\u0646\u062c\u0644\u064a\u0632\u064a\u0647|\u0627\u0646\u062c\u0644\u064a\u0632\u064a\u0647|\u0628\u0627\u0644\u0644\u063a\u0647 \u0627\u0644\u0627\u0646\u062c\u0644\u064a\u0632\u064a\u0647)$"))return "en";
        return null;
    }

    internal string WithLanguage(State state,string language) => protector.Protect(JsonSerializer.Serialize(state with {Language=language=="ar"?"ar":"en"},
        new JsonSerializerOptions { Encoder=System.Text.Encodings.Web.JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All) }));

    public State? Read(int user, string stamp, string role, string? token)
    {
        if (string.IsNullOrEmpty(token) || token.Length > 18000) return null;
        try
        {
            var state = JsonSerializer.Deserialize<State>(protector.Unprotect(token));
            return state is not null && state.User == user && state.Stamp == stamp && state.Role == role &&
                state.Session is not null && state.Session == AssistantSessionScope.Get(http.HttpContext) &&
                state.Questions.Length <= 6 && state.Questions.All(q => q.Length <= 600) && state.Experts.Length <= 3 && (state.RecordReferences?.Length ?? 0) <= 8 ? state : null;
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or ArgumentException) { return null; }
    }
    public string Create(int user, string stamp, string role, State? prior, string question, string intent,
        int[] experts, DateTime? after, string? kind, int? id,string? publicAnswer=null, string? topic=null, string language="en", string[]? recordReferences=null, string? pendingRecordField=null, ExpertSearchDraft? expertSearch=null, MemberPlanDraft? plan=null, string? publicJourney=null, CompanyRoomDraft? companyRoom=null, AssistantActionDraft? action=null)
    {
        var questions = (prior?.Questions ?? []).Append(question[..Math.Min(question.Length, 600)]).TakeLast(6).ToArray();
        return protector.Protect(JsonSerializer.Serialize(new State(user, stamp, role, questions, intent,
            experts.Take(3).ToArray(), after, kind, id, DateTime.MaxValue,publicAnswer is null?null:publicAnswer[..Math.Min(publicAnswer.Length,1200)], PlatformGuide.Topics.Contains(topic) ? topic : null, language == "ar" ? "ar" : "en", recordReferences, pendingRecordField, expertSearch, plan, publicJourney, companyRoom, action, AssistantSessionScope.Get(http.HttpContext)), new JsonSerializerOptions { Encoder=System.Text.Encodings.Web.JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All) }));
    }
}
