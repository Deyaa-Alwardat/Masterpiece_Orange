using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Consultations.Services;
using NEXUS_Masterpiece_Orange.Areas.Experts.Services;
using NEXUS_Masterpiece_Orange.Areas.Experts.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

internal static class ExpertSessionAction
{
    private const string Kind = "expert_session_action";
    private const RegexOptions O = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private const string Ref = @"(?<![\p{L}\d])s\s*[-#–—]\s*(?<id>\d{1,10})(?![\p{L}\d])";
    private const string Approve = @"(?:approve|accept|وافق(?:لي)?|اقبل(?:لي)?|أقبل(?:لي)?|اعتمد(?:لي)?|ابروف|اوافق)";
    private const string Decline = @"(?:decline|reject|ارفض(?:لي)?|أرفض(?:لي)?|رفض|ريجكت)";
    private const string Summarize = @"(?:summarize|summarise|generate(?: a)? summary|create(?: a)? summary|لخص(?:لي)?|الخص(?:لي)?|خلصلي ملخص|اعمل(?:لي)? (?:مسود[هة] )?ملخص|اعملي (?:مسود[هة] )?ملخص|جهز(?:لي)? (?:مسود[هة] )?ملخص|generate(?: a)? (?:private )?draft summary)";
    private sealed record Review(int Id, string Action, string Token, DateTime Expiry);
    private static string Clean(string q)
    {
        q = PlatformGuide.Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(q));
        return Regex.Replace(q, @"[\u0660-\u0669\u06f0-\u06f9]", m => CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]).ToString(CultureInfo.InvariantCulture));
    }
    private static bool Has(string q,string p) => Regex.IsMatch(q,p,O);
    private static string? Command(string q)
    {
        if (Has(q, @"(?:^|\s)(?:not|never|if|unless|how|لا|اذا|إذا|كيف|لو)(?:\s|$)|don't|do not|بدون")) return null;
        var prefix = @"^(?:(?:please|can you|could you|i want to|بدي|بدك|ممكن|لو سمحت|روح)\s+)*";
        if (!Has(q, @"session|consultation|جلس|استشار|طلب|" + Ref)) return null;
        var a=Has(q,prefix+Approve+@"(?:\s|$)");
        var b=Has(q,prefix+Decline+@"(?:\s|$)");
        var s=Has(q,prefix+Summarize+@"(?:\s|$)");
        return (a?1:0)+(b?1:0)+(s?1:0)!=1?null:a?"approve":b?"decline":"summary";
    }
    private static bool IsRefOnly(string q) => Has(q, @"^\s*"+Ref+@"\s*[.?!؟]?$");
    private static int[] Ids(string q) => Regex.Matches(q,Ref,O).Select(m=>int.TryParse(m.Groups["id"].Value,out var id)?id:0).Where(i=>i>0).Distinct().ToArray();
    internal static bool Matches(string prompt) => Command(Clean(prompt)) is not null;
    internal static async Task<AssistantActionResult?> HandleAsync(IServiceProvider services,User account,string stamp,AssistantRequest request,AssistantActionDraft? draft,bool confirmed,CancellationToken ct)
    {
        if(account.Role!="expert") return null;
        var q=Clean(request.Prompt);
        var command=Command(q);
        var prior=draft?.Kind==Kind?draft:null;
        if(!confirmed && command is null && !(prior is {Ready:false}&&IsRefOnly(q))) return null;
        if(confirmed && prior is not {Ready:true}) return null;
        var ar=request.Language=="ar";
        string T(string a,string b)=>ar?b:a;
        AssistantReply Reply(string message,string type="clarification") => new(){Intent=Kind,Kind=type,Language=request.Language,Source="NEXUS",Message=message};
        AssistantLink Link(int id)=>new(T("Session details","تفاصيل الجلسة"),$"/Experts/Meetings/Details/{id}");
        AssistantLink Queue(string tab)=>new(T("My sessions","جلساتي"),$"/Experts/Meetings?tab={tab}");
        string Name(string action)=>action switch{"approve"=>T("Approve","الموافقة"),"decline"=>T("Decline","الرفض"),_=>T("Create private draft","إنشاء مسودة خاصة")};
        var db=services.GetRequiredService<NexusDbContext>();
        var pages=services.GetRequiredService<ExpertMeetingsService>();
        var notes=services.GetRequiredService<SessionAssistantService>();
        async Task VerifyActor()
        {
            if(!await db.Users.AsNoTracking().AnyAsync(u=>u.Id==account.Id&&u.Role=="expert"&&u.Status=="active"&&u.SecurityStamp==stamp,ct)) throw new UnauthorizedAccessException();
        }
        Review? Read(string payload){try{return JsonSerializer.Deserialize<Review>(payload);}catch(JsonException){return null;}}
        try
        {
            await VerifyActor();
            if(!confirmed)
            {
                var action=command??Read(prior!.Payload)?.Action;
                if(action is not ("approve" or "decline" or "summary"))return null;
                var refs=Ids(q);
                if(refs.Length!=1)
                {
                    var tab=action=="summary"?"completed":"requests";
                    var list=await pages.ListAsync(account.Id,new ExpertMeetingsQuery{Tab=tab},ct);
                    var r=Reply(T("Which session? Send its exact S- reference. Nothing was changed.","أي جلسة قصدك؟ ابعث رقمها بالضبط S-. ما تغير إشي."));
                    foreach(var i in list.Items.Where(i=>action=="summary"||i.Allows(action))){
                        r.Cards.Add(new($"S-{i.Id}",$"{i.Topic} · {i.Date:dd/MM/yyyy} · {i.Time:HH:mm}",i.StatusLabel,Link(i.Id)));
                        r.Suggestions.Add($"S-{i.Id}");
                        r.InputOptions.Add(new($"S-{i.Id} · {i.Topic}",$"S-{i.Id}"));
                    }
                    if(r.InputOptions.Count>0)r.InputKind="select";
                    r.Actions.Add(Queue(tab));
                    return new(r,new AssistantActionDraft(Kind,JsonSerializer.Serialize(new Review(0,action,"",DateTime.UtcNow.AddMinutes(5))),Ready:false));
                }
                var id=refs[0];
                var page=await pages.DetailsAsync(account.Id,stamp,id,action=="summary"?null:action,null,ct);
                if(page?.Selected is not {} item)return new(Reply(T("I cannot find this session in your account.","ما لقيت هاي الجلسة بحسابك.")));
                string token;
                if(action=="summary")
                {
                    var panel=await notes.LoadAsync(account.Id,stamp,id,ct);
                    if(!panel.IsExpert||!panel.CanSummarize){
                        var missing=Reply(T("A private draft requires an ended, eligible session and the expert's saved notes (at least 20 characters). Open the session details and save the real notes first. I cannot invent a transcript.","المسودة الخاصة بدها جلسة منتهية ومؤهلة وملاحظاتك المحفوظة (٢٠ حرف على الأقل). افتح التفاصيل واحفظ ملاحظاتك الحقيقية أول. ما بقدر أخترع محضر جلسة."));
                        missing.Actions.Add(Link(id));return new(missing);
                    }
                    token=panel.Version;
                }
                else
                {
                    if(!item.Allows(action)||string.IsNullOrEmpty(page.ReviewToken)){
                        var unavailable=Reply(T("This request is not eligible for that decision now.","هذا الطلب ما بقبل هالقرار حالياً."));
                        unavailable.Actions.Add(Link(id));return new(unavailable);
                    }
                    token=page.ReviewToken;
                }
                var message=action=="summary"?T("Generate a draft from your saved private notes only? It will not be shared.","أعمل مسودة من ملاحظاتك الخاصة المحفوظة فقط؟ ما رح أنشرها.")
                    :T($"Review {Name(action)} for S-{id}. No change yet. Approval is not payment.",$"راجع {Name(action)} على S-{id}. ما تغير إشي لسا. الموافقة مش دفع.");
                var r2=Reply(message,"action-preview");
                r2.Cards.Add(new($"S-{id}",$"{item.Topic} · {item.Date:dd/MM/yyyy} · {item.Time:HH:mm}",Name(action),Link(id)));
                return new(r2,new AssistantActionDraft(Kind,JsonSerializer.Serialize(new Review(id,action,token,DateTime.UtcNow.AddMinutes(5)))));
            }
            var saved=Read(prior!.Payload);
            if(saved is null||saved.Id<1||saved.Expiry<=DateTime.UtcNow||saved.Action is not ("approve" or "decline" or "summary"))return new(Reply(T("Review expired. Start again.","انتهت صلاحية المراجعة. ابدأ من جديد.")));
            if(saved.Action=="summary")
            {
                var panel=await notes.LoadAsync(account.Id,stamp,saved.Id,ct);
                if(!panel.IsExpert||!panel.CanSummarize||panel.Version!=saved.Token)throw new DbUpdateConcurrencyException();
                await notes.SummarizeAsync(account.Id,stamp,new SessionNoteForm{Id=saved.Id,Version=saved.Token,Language=request.Language},ct);
                var after=await notes.LoadAsync(account.Id,stamp,saved.Id,ct);
                if(after.Draft is null||after.Revision!=panel.Revision)throw new DbUpdateConcurrencyException();
                var r=Reply(T("Private draft saved. Review it in session details before sharing. Nothing was published.", "حفظت مسودة خاصة. راجعها بتفاصيل الجلسة قبل المشاركة. ما نشرنا أي إشي."),"action-result");
                r.Cards.Add(new(T("Private summary draft","مسودة الملخص الخاصة"),after.Draft.Summary,null,Link(saved.Id)));
                foreach(var task in after.Draft.Tasks)r.Cards.Add(new(T("Agreed task","مهمة متفق عليها"),task,null,null));
                foreach(var follow in after.Draft.FollowUps)r.Cards.Add(new(T("Follow-up","متابعة"),follow,null,null));
                r.Actions.Add(Link(saved.Id));return new(r);
            }
            await using var transaction=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            await VerifyActor();
            var current=await pages.DetailsAsync(account.Id,stamp,saved.Id,null,null,ct);
            if(current?.Selected is not {} before||!before.Allows(saved.Action))throw new DbUpdateConcurrencyException();
            var review=pages.ReadReview(account.Id,stamp,new ConfirmExpertMeeting{Id=saved.Id,Action=saved.Action,ReviewToken=saved.Token});
            var workflow=services.GetRequiredService<ConsultationWorkflowService>();
            var approve=saved.Action=="approve";
            if(await workflow.DecideAsync(saved.Id,account.Id,false,approve,ct,review.RowVersion) is null)throw new DbUpdateConcurrencyException();
            var afterPage=await pages.DetailsAsync(account.Id,stamp,saved.Id,null,null,ct);
            if(afterPage?.Selected is not {} recorded||recorded.Status!=(approve?"approved":"declined")||recorded.Total!=before.Total||
                recorded.PaymentStatus!=(approve&&before.CompanyBooking?"invoiced":"unpaid")||!await db.Notifications.AsNoTracking().AnyAsync(n=>n.ConsultationId==saved.Id&&n.Type==(approve?"approved":"declined"),ct))throw new DbUpdateConcurrencyException();
            await transaction.CommitAsync(ct);
            var result=Reply(approve?T($"S-{saved.Id} approved. Awaiting payment; not paid. Notification recorded.",$"تمت الموافقة على S-{saved.Id}. بانتظار الدفع، مش مدفوع. تم تسجيل الإشعار.")
                :T($"S-{saved.Id} declined. Notification recorded.",$"تم رفض S-{saved.Id} وتسجيل الإشعار."),"action-result");
            result.Actions.Add(Link(saved.Id));return new(result);
        }
        catch(PlannerAiException)
        {
            var r=Reply(T("Local AI could not generate a verified draft. Your notes are safe. Open session details to retry or write it manually.","الذكاء الاصطناعي ما قدر ينشئ مسودة موثوقة. ملاحظاتك محفوظة. افتح تفاصيل الجلسة للمحاولة أو اكتبها بنفسك."));
            if(prior is not null&&Read(prior.Payload) is {Id:>0} saved)r.Actions.Add(Link(saved.Id));return new(r);
        }
        catch(Exception ex) when(ex is DbUpdateConcurrencyException or ConsultationRuleException or ValidationException or KeyNotFoundException)
        {
            return new(Reply(T("The session or review may have changed. Check the session details and try again. The requested action could not be verified.","ممكن تكون الجلسة أو المراجعة تغيرت. راجع التفاصيل وحاول من جديد. ما قدرنا نتحقق من تنفيذ الطلب.")));
        }
    }
}
