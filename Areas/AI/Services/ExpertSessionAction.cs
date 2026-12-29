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
    private const string Summarize = @"(?:summarize|summarise|generate(?: a)? summary|create(?: a)? summary|لخص(?:لي)?|تلخص(?:لي)?|الخص(?:لي)?|ملخص|خلصلي ملخص|اعمل(?:لي)? (?:مسود[هة] )?ملخص|اعملي (?:مسود[هة] )?ملخص|جهز(?:لي)? (?:مسود[هة] )?ملخص|generate(?: a)? (?:private )?draft summary)";
    private const string PublishSummary = @"(?:publish|share|send|انشر(?:لي)?|شارك(?:لي)?|ابعث(?:لي)?|ارسل(?:لي)?)\s+(?:the\s+)?(?:ملخص|summary|draft)";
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
        var publish=Has(q,prefix+PublishSummary+@"(?:\s|$)");
        return (a?1:0)+(b?1:0)+(s?1:0)+(publish?1:0)!=1?null:a?"approve":b?"decline":publish?"publish-summary":"summary";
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
        void AddDraftCards(AssistantReply reply,SessionNoteDraft draft,int id){
            reply.Cards.Add(new(T("Session summary","ملخص الجلسة"),draft.Summary,$"S-{id}",null));
            reply.Cards.Add(new(T("Agreed tasks","المهام المتفق عليها"),draft.Tasks.Length==0?T("No explicit tasks in the notes.","ما في مهام صريحة بالملاحظات."):string.Join("\n",draft.Tasks.Select((x,i)=>$"{i+1}. {x}")),null,null));
            reply.Cards.Add(new(T("Follow-up points","نقاط المتابعة"),draft.FollowUps.Length==0?T("No explicit follow-up points.","ما في نقاط متابعة صريحة."):string.Join("\n",draft.FollowUps.Select((x,i)=>$"{i+1}. {x}")),null,null));
        }
        try
        {
            await VerifyActor();
            if(!confirmed)
            {
                var action=command??Read(prior!.Payload)?.Action;
                if(action is not ("approve" or "decline" or "summary" or "publish-summary"))return null;
                var refs=Ids(q);
                if(refs.Length!=1)
                {
                    var isSummary=action is "summary" or "publish-summary";
                    if(isSummary){
                        var cutoff=NEXUS_Masterpiece_Orange.Areas.Payments.Services.BookingTime.JordanNow.AddHours(-1);var day=DateOnly.FromDateTime(cutoff);var time=TimeOnly.FromDateTime(cutoff);
                        var available=await (from c in db.Consultations.AsNoTracking() join e in db.Experts.AsNoTracking() on c.ExpertId equals e.Id where e.UserId==account.Id&&e.Status=="approved"&&(c.Status=="confirmed"||c.Status=="completed")&&(c.PaymentStatus=="paid"||c.Payer=="company"&&c.PaymentStatus=="invoiced")&&(c.SessionDate<day||c.SessionDate==day&&c.SessionTime<=time) orderby c.SessionDate descending,c.SessionTime descending select new{c.Id,c.Topic,c.SessionDate,c.SessionTime}).Take(12).ToListAsync(ct);
                        var choose=Reply(available.Count==0?T("There are no eligible ended sessions to summarize yet.","ما عندك جلسات منتهية ومؤهلة للملخص حالياً."):T("Choose an ended session to continue. I only use real expert notes.","اختار جلسة منتهية عشان نكمل. بستخدم ملاحظات الخبير الحقيقية فقط."));
                        foreach(var session in available){var panel=await notes.LoadAsync(account.Id,stamp,session.Id,ct);if(!panel.CanDraft||action=="publish-summary"&&panel.Draft is null)continue;choose.InputOptions.Add(new($"S-{session.Id} · {session.Topic} · {session.SessionDate:dd/MM/yyyy} {session.SessionTime:HH:mm}",$"S-{session.Id}"));}
                        if(choose.InputOptions.Count==0){choose.Message=T("No eligible session or unpublished draft is available. Nothing was changed.","ما في جلسة مؤهلة أو مسودة غير منشورة متاحة. ما تغير شيء.");choose.Actions.Add(Queue("completed"));return new(choose);}
                        choose.InputKind="select";choose.InputContext="session";return new(choose,new AssistantActionDraft(Kind,JsonSerializer.Serialize(new Review(0,action,"",DateTime.UtcNow.AddMinutes(10))),Ready:false));
                    }
                    var tab="requests";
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
                var page=await pages.DetailsAsync(account.Id,stamp,id,action is "summary" or "publish-summary"?null:action,null,ct);
                if(page?.Selected is not {} item)return new(Reply(T("I cannot find this session in your account.","ما لقيت هاي الجلسة بحسابك.")));
                string token;
                if(action is "summary" or "publish-summary")
                {
                    var panel=await notes.LoadAsync(account.Id,stamp,id,ct);
                    if(!panel.IsExpert||!panel.CanDraft){var unavailable=Reply(T("The session must be eligible and have ended before a summary can be created or shared.","لازم تكون الجلسة مؤهلة وخلص وقتها قبل إنشاء الملخص أو نشره."));unavailable.Actions.Add(Link(id));return new(unavailable);}
                    if(action=="publish-summary"){
                        if(panel.Draft is null||!panel.CanPublish){var unavailable=Reply(T("No private draft is ready to share. Generate it first.","ما في مسودة جاهزة للنشر. أنشئ الملخص أول."));unavailable.Suggestions.Add(T($"Summarize session S-{id}",$"لخصلي الجلسة S-{id}"));return new(unavailable);}
                        var publish=Reply(T("Review these exact points. Confirm only if they accurately reflect the session. The booking member will see the reviewed version; raw notes remain private.","راجع هالنقاط بالضبط. أكّد بس إذا بتطابق الجلسة. الملخص راح يظهر لصاحب الحجز وملاحظاتك الخام بتضل خاصة."),"action-preview");
                        AddDraftCards(publish,panel.Draft,id);return new(publish,new AssistantActionDraft(Kind,JsonSerializer.Serialize(new Review(id,action,panel.Version,DateTime.UtcNow.AddMinutes(5)))));
                    }
                    if(!panel.CanSummarize){
                        var missing=Reply(T("Write your real notes from this session. Save them privately first; I will then prepare a draft for review.","اكتب شو حكيتم واتفقتم عليه بالجلسة. احفظ الملاحظات بشكل خاص أول، بعدها بجهزلك مسودة للمراجعة."));
                        missing.InputKind="session-notes";missing.InputContext=id.ToString(CultureInfo.InvariantCulture)+"|"+panel.Version;missing.Actions.Add(Link(id));return new(missing,new AssistantActionDraft(Kind,JsonSerializer.Serialize(new Review(id,"summary",panel.Version,DateTime.UtcNow.AddMinutes(10))),Ready:false));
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
            if(saved is null||saved.Id<1||saved.Expiry<=DateTime.UtcNow||saved.Action is not ("approve" or "decline" or "summary" or "publish-summary"))return new(Reply(T("Review expired. Start again.","انتهت صلاحية المراجعة. ابدأ من جديد.")));
            if(saved.Action=="publish-summary"){
                var panel=await notes.LoadAsync(account.Id,stamp,saved.Id,ct);
                if(!panel.IsExpert||!panel.CanPublish||panel.Version!=saved.Token||panel.Draft is not {} draftToPublish)throw new DbUpdateConcurrencyException();
                await notes.PublishAsync(account.Id,stamp,new SessionNoteForm{Id=saved.Id,Version=saved.Token,Summary=draftToPublish.Summary,Tasks=draftToPublish.Tasks,FollowUps=draftToPublish.FollowUps,Language=request.Language},ct);
                var after=await notes.LoadAsync(account.Id,stamp,saved.Id,ct);
                if(after.Published is null||after.Revision!=panel.Revision+1||after.Published.Summary!=draftToPublish.Summary)throw new DbUpdateConcurrencyException();
                var published=Reply(T("The reviewed summary was shared with the booking member. They can view it and track tasks in their session details.","تم نشر الملخص المُراجع لصاحب الحجز. بقدر يشوفه ويتابع المهام بتفاصيل جلسته."),"action-result");published.Actions.Add(Link(saved.Id));return new(published);
            }
            if(saved.Action=="summary")
            {
                var panel=await notes.LoadAsync(account.Id,stamp,saved.Id,ct);
                if(!panel.IsExpert||!panel.CanSummarize||panel.Version!=saved.Token)throw new DbUpdateConcurrencyException();
                await notes.SummarizeAsync(account.Id,stamp,new SessionNoteForm{Id=saved.Id,Version=saved.Token,Language=request.Language},ct);
                var after=await notes.LoadAsync(account.Id,stamp,saved.Id,ct);
                if(after.Draft is null||after.Revision!=panel.Revision)throw new DbUpdateConcurrencyException();
                var r=Reply(after.DraftOrigin=="source"?T("Local AI could not verify its selection, so I prepared a draft from exact note excerpts. Review every point; nothing was shared.","تعذر التحقق من اختيار النموذج، فجهزت مسودة من نص ملاحظاتك الأصلي. راجعها قبل النشر؛ ما اننشر إشي."):T("Private draft saved. Review every point before publishing. Nothing was shared.","حفظت مسودة خاصة. راجع كل نقطة قبل النشر. ما اننشر إشي."),"action-result");
                AddDraftCards(r,after.Draft,saved.Id);r.Suggestions.Add(T($"Publish summary S-{saved.Id}",$"انشر ملخص الجلسة S-{saved.Id}"));
                r.Actions.Add(new(T("Edit draft","تعديل المسودة"),$"/Experts/Meetings/Details/{saved.Id}#session-assistant-{saved.Id}"));return new(r);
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
