using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;
public sealed class PlatformAssistantService(NexusDbContext db,OllamaPlatformAssistant ai,AssistantHandoff handoff)
{
    public async Task<User> AuthorizeAsync(int id,string stamp,CancellationToken ct)
    {
        var user=await db.Users.AsNoTracking().SingleOrDefaultAsync(u=>u.Id==id&&u.Status=="active"&&u.SecurityStamp==stamp,ct);
        if(user is null||!new[]{"user","expert","owner","company","admin"}.Contains(user.Role))throw new UnauthorizedAccessException();
        // A company account must be attached to its own approved organization.
        if(user.Role=="company"&&(!user.CompanyId.HasValue||!await db.Companies.AnyAsync(c=>c.Id==user.CompanyId&&c.Status=="approved",ct)))throw new UnauthorizedAccessException();
        if(user.Role=="expert"&&!await db.Experts.AnyAsync(e=>e.UserId==id&&e.Status=="approved",ct))throw new UnauthorizedAccessException();
        return user;
    }
    public static List<AssistantLink> Shortcuts(string role)=>role switch{
        "user"=>[new("Plan my day","/Users/Planner"),new("My bookings","/Users/Bookings"),new("Find an expert","/pages/experts.html")],
        "expert"=>[new("Session requests","/Experts/Meetings"),new("My calendar","/Experts/Calendar"),new("My profile","/Experts/Profile")],
        "owner"=>[new("My workspaces","/Owners/Inventory"),new("Reservations","/Owners/Bookings"),new("My profile","/Owners/Profile")],
        "company"=>[new("Team bookings","/Companies/Bookings"),new("Company reports","/Companies/Reports"),new("Find an expert","/Companies/Experts")],
        "admin"=>[new("Review applications","/Admin/Approvals"),new("Platform dashboard","/Admin/Dashboard"),new("Financial reports","/Admin/Financials")],
        _=>[new("Sign in","/Users/Account/Login"),new("Browse workspaces","/Spaces/Spaces"),new("Find an expert","/pages/experts.html")]};
    public async Task<AssistantReply> AskAsync(int actor,string stamp,AssistantRequest request,CancellationToken ct)
    {
        var account=await AuthorizeAsync(actor,stamp,ct);
        var intent=await ai.UnderstandAsync(account.Role,request,ct);
        // No account data is sent to the model. Revalidate identity after inference.
        await using var transaction=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        account=await AuthorizeAsync(actor,stamp,ct);
        var reply=await BuildAsync(account,stamp,request,intent,ct);reply.Model=ai.Model;
        await transaction.CommitAsync(ct);return reply;
    }
    public async Task<AssistantReply> BuildAsync(User account,string stamp,AssistantRequest request,AssistantIntent intent,CancellationToken ct)
    {
        // This method accepts only an account resolved by AuthorizeAsync; HTTP callers supply no account or target IDs.
        if(!OllamaPlatformAssistant.Allowed(account.Role).Contains(intent.Intent))throw new UnauthorizedAccessException();
        var ar=request.Language=="ar";string T(string en,string arabic)=>ar?arabic:en;
        var reply=new AssistantReply{Intent=intent.Intent,Title=T("A clear next step","خطوتك التالية، بوضوح"),Message=T("These shortcuts stay within your account permissions.","هذه الإجراءات ضمن صلاحيات حسابك."),Actions=Shortcuts(account.Role),Source=T("NEXUS · verified account data","NEXUS · بيانات حساب موثوقة")};
        var id=account.Id;var role=account.Role;var today=DateOnly.FromDateTime(BookingTime.JordanNow);
        if(intent.Intent is "plan" or "match"){
            reply.Title=intent.Intent=="plan"?T("Build your workday","خطّط ليوم عملك"):T("Find the right expertise","اعثر على الخبرة المناسبة");
            reply.Message=T("Your request is ready to carry into the comparison page. Review the options there; nothing has been booked or charged.","طلبك جاهز لصفحة المقارنة. راجع الخيارات هناك؛ لم يُنشأ حجز ولم يُخصم أي مبلغ.");
            var target=intent.Intent=="plan"?"plan":"match";
            var url=role=="user"?(target=="plan"?"/Users/Planner":"/pages/experts.html")+"?handoff="+Uri.EscapeDataString(handoff.Create(id,stamp,target,request.Prompt)):"/Companies/Experts";
            reply.Actions=[new(T("Compare my options","قارن الخيارات"),url)];reply.Source=T("AI request handoff · review required","نقل طلب AI · يتطلب المراجعة");return reply;
        }
        if(intent.Intent=="profile"){
            var area=role switch{"user"=>"Users","expert"=>"Experts","owner"=>"Owners","company"=>"Companies",_=>"Admin"};
            reply.Message=T("Your profile is where you review and update your details. Changes are saved only through its own form.","راجع معلوماتك وعدّلها من ملفك الشخصي. لا تُحفظ التعديلات إلا عبر النموذج المخصص.");reply.Actions=[new(T("Open my profile","افتح ملفي الشخصي"),"/"+area+"/Profile")];return reply;
        }
        if(intent.Intent=="wallet"){
            if(role=="user"){
                var balance=await db.WalletTransactions.AsNoTracking().Where(w=>w.UserId==id).SumAsync(w=>(decimal?)w.Amount,ct)??0;
                reply.Title=T("Your NEXUS wallet","محفظتك في NEXUS");reply.Cards.Add(new(T("Current balance","الرصيد الحالي"),T("Recorded wallet balance; this is not a payment.","الرصيد المسجّل في المحفظة؛ هذه ليست عملية دفع."),Money(balance),null));
            }else reply.Message=T("Open your earnings breakdown to review completed sessions, deductions and available payout amounts.","افتح تفاصيل الأرباح لمراجعة الجلسات المكتملة والاقتطاعات والمبالغ المتاحة للسحب.");
            reply.Actions=[new(T("Open wallet","افتح المحفظة"),role=="expert"?"/Experts/Wallet":"/Users/Wallet")];return reply;
        }
        if(intent.Intent=="inventory"){
            var spaces=await db.Spaces.AsNoTracking().Where(s=>s.OwnerId==id).OrderByDescending(s=>s.Id).Take(3).Select(s=>new{s.Id,s.Name,s.City,s.Status,s.DailyPrice}).ToListAsync(ct);
            foreach(var s in spaces)reply.Cards.Add(new(s.Name,s.City+" · "+s.Status,Money(s.DailyPrice)+T(" / day"," / يوم"),new(T("Manage workspace","إدارة المساحة"),"/Owners/Inventory?space="+s.Id)));
            reply.Title=T("Your latest workspaces","أحدث مساحاتك");reply.Message=spaces.Count==0?T("No workspaces are listed on your account yet.","لم تُضف مساحات لحسابك بعد."):T("Up to three latest listings. Open a workspace to review setup and approval status.","حتى ثلاث مساحات من أحدث إضافاتك. افتح المساحة لمراجعة الإعداد وحالة الموافقة.");return reply;
        }
        if(intent.Intent=="approvals"){
            var pending=await db.ApprovalRequests.AsNoTracking().Where(a=>a.Status=="pending").OrderBy(a=>a.SubmittedAt).Take(3).Select(a=>new{a.Id,a.Kind,a.SubmittedAt}).ToListAsync(ct);
            reply.Title=T("Applications awaiting review","طلبات تنتظر المراجعة");reply.Message=T("Oldest pending applications, up to three. Review their full evidence before deciding; AI cannot approve or decline.","أقدم الطلبات المعلقة، حتى ثلاثة. راجع التفاصيل والمرفقات قبل القرار؛ لا يوافق AI ولا يرفض.");
            foreach(var a in pending)reply.Cards.Add(new(a.Kind+" · APP-"+a.Id,a.SubmittedAt.ToString("yyyy-MM-dd"),T("Pending","قيد المراجعة"),new(T("Review application","مراجعة الطلب"),"/Admin/Approvals/Details/"+a.Id)));return reply;
        }
        if(intent.Intent=="notes"){
            var notes=await (from n in db.ConsultationNotes.AsNoTracking() join c in db.Consultations on n.ConsultationId equals c.Id
                where n.PublishedJson!=null&&(role=="user"&&c.UserId==id&&c.Payer=="user"||role=="company"&&c.CompanyId==account.CompanyId&&c.Payer=="company"||role=="expert"&&db.Experts.Any(e=>e.Id==c.ExpertId&&e.UserId==id))
                orderby n.PublishedAt descending select new{n.ConsultationId,n.PublishedJson,n.PublishedRevision}).Take(3).ToListAsync(ct);
            foreach(var n in notes){var published=JsonSerializer.Deserialize<PublishedSessionNote>(n.PublishedJson!);if(published is null)continue;
                var url=SessionUrl(role,n.ConsultationId)+"#session-assistant-"+n.ConsultationId;
                reply.Cards.Add(new(T("Session notes","ملاحظات الجلسة")+" · S-"+n.ConsultationId,(published.Summary.Length>260?published.Summary[..260]+"…":published.Summary)+string.Concat(published.Tasks.Where(t=>!t.Done).Take(2).Select(t=>"\n• "+(t.Text.Length>120?t.Text[..120]+"…":t.Text))),published.Tasks.Count(t=>t.Done)+" / "+published.Tasks.Count+T(" tasks complete"," مهام مكتملة"),new(T("Open notes & tasks","افتح الملاحظات والمهام"),url)));
            }
            reply.Title=T("Your reviewed session notes","ملاحظات جلساتك المُراجعة");reply.Message=notes.Count==0?T("No expert-reviewed notes have been shared yet. Open a session to prepare questions before its start, or review notes after it ends.","لم تتم مشاركة ملاحظات مُراجعة بعد. افتح جلسة لتحضير الأسئلة قبل موعدها، أو لمراجعة الملاحظات بعد انتهائها."):T("Up to three shared summaries. Private expert notes and unpublished drafts are excluded.","حتى ثلاثة ملخصات مشتركة. لا تُعرض الملاحظات الخاصة أو المسودات غير المنشورة.");
            reply.Actions=[new(T("Open sessions","افتح الجلسات"),role=="expert"?"/Experts/Meetings":role=="company"?"/Companies/Bookings?kind=sessions":"/Users/Bookings?tab=sessions")];return reply;
        }
        if(intent.Intent=="spending"){
            var first=new DateOnly(today.Year,today.Month,1);var next=first.AddMonths(1);
            var bookings=db.Bookings.AsNoTracking().Where(b=>b.CompanyId==account.CompanyId&&b.Payer=="company"&&b.BookingDate>=first&&b.BookingDate<next&&b.Status!="cancelled"&&b.Status!="declined"&&b.Status!="expired"&&b.PaymentStatus!="refunded"&&!(b.Status=="approved"&&b.PaymentStatus!="paid"&&b.PayBy<=DateTime.UtcNow));
            var sessions=db.Consultations.AsNoTracking().Where(c=>c.CompanyId==account.CompanyId&&c.Payer=="company"&&c.SessionDate>=first&&c.SessionDate<next&&c.Status!="cancelled"&&c.Status!="declined"&&c.PaymentStatus!="refunded"&&!(c.Status=="approved"&&c.PaymentStatus!="paid"&&c.PayBy<=DateTime.UtcNow));
            var paid=(await bookings.Where(b=>b.PaymentStatus=="paid").SumAsync(b=>(decimal?)b.TotalFee,ct)??0)+(await sessions.Where(c=>c.PaymentStatus=="paid").SumAsync(c=>(decimal?)c.TotalFee,ct)??0);
            var committed=(await bookings.SumAsync(b=>(decimal?)b.TotalFee,ct)??0)+(await sessions.SumAsync(c=>(decimal?)c.TotalFee,ct)??0);
            reply.Title=T("This month's reservations","حجوزات هذا الشهر");reply.Message=T("Reservation totals by visit date this month, excluding cancellations and expired approvals. Invoices can use a different accounting period.","إجمالي الحجوزات حسب تاريخ الزيارة هذا الشهر، باستثناء الملغى والموافقات المنتهية. قد تختلف الفترة المحاسبية للفواتير.");
            reply.Cards=[new(T("Paid reservations","حجوزات مدفوعة"),first.ToString("yyyy-MM"),Money(paid),null),new(T("Committed reservation total","إجمالي قيمة الحجوزات"),T("Includes unpaid reservations; not a settled invoice total.","يشمل الحجوزات غير المدفوعة؛ ليس إجمالي فواتير مسددة."),Money(committed),null)];reply.Actions=[new(T("Review company reports","مراجعة تقارير الشركة"),"/Companies/Reports")];return reply;
        }
        if(intent.Intent=="bookings"){
            var sessions=db.Consultations.AsNoTracking().Where(c=>role=="user"&&c.UserId==id&&c.Payer=="user"||role=="expert"&&db.Experts.Any(e=>e.Id==c.ExpertId&&e.UserId==id)||role=="company"&&c.CompanyId==account.CompanyId&&c.Payer=="company");
            var bookings=db.Bookings.AsNoTracking().Where(b=>role=="user"&&b.UserId==id&&b.Payer=="user"||role=="owner"&&db.Spaces.Any(s=>s.Id==b.SpaceId&&s.OwnerId==id)||role=="company"&&b.CompanyId==account.CompanyId&&b.Payer=="company");
            if(intent.Date is {} date){sessions=sessions.Where(c=>c.SessionDate==date);bookings=bookings.Where(b=>b.BookingDate==date);}
            else if(intent.Scope=="upcoming"){sessions=sessions.Where(c=>c.SessionDate>=today&&c.Status!="cancelled"&&c.Status!="declined");bookings=bookings.Where(b=>b.BookingDate>=today&&b.Status!="cancelled"&&b.Status!="declined"&&b.Status!="expired");}
            if(intent.Scope=="pending"){sessions=sessions.Where(c=>c.Status=="requested"||c.Status=="approved");bookings=bookings.Where(b=>b.Status=="pending"||b.Status=="approved");}
            sessions=intent.Scope=="recent"?sessions.OrderByDescending(c=>c.SessionDate).ThenBy(c=>c.Id).Take(3):sessions.OrderBy(c=>c.SessionDate).ThenBy(c=>c.Id).Take(3);
            bookings=intent.Scope=="recent"?bookings.OrderByDescending(b=>b.BookingDate).ThenBy(b=>b.Id).Take(3):bookings.OrderBy(b=>b.BookingDate).ThenBy(b=>b.Id).Take(3);
            var records=(await sessions.Select(c=>new Row(c.Id,"session",c.Topic,c.SessionDate,c.Status,c.PaymentStatus,c.SessionTime)).ToListAsync(ct))
                .Concat(await bookings.Join(db.Spaces,b=>b.SpaceId,s=>s.Id,(b,s)=>new Row(b.Id,"space",s.Name,b.BookingDate,b.Status,b.PaymentStatus,b.StartTime)).ToListAsync(ct));
            var selected=(intent.Scope=="recent"?records.OrderByDescending(r=>r.Date):records.OrderBy(r=>r.Date)).ThenBy(r=>r.Id).Take(3);
            foreach(var r in selected){var url=r.Kind=="session"?SessionUrl(role,r.Id):role=="owner"?"/Owners/Bookings/Details/"+r.Id:role=="company"?"/Companies/Bookings/Details/"+r.Id+"?kind=spaces":"/Users/Bookings/Details/"+r.Id+"?kind=spaces";
                reply.Cards.Add(new((r.Kind=="session"?"S-":"B-")+r.Id+" · "+r.Title,r.Date.ToString("yyyy-MM-dd")+(r.Time.HasValue?" · "+r.Time.Value.ToString("HH:mm")+" (Amman)":"")+" · "+r.Status,r.Payment,new(T("Review details","مراجعة التفاصيل"),url)));
            }
            reply.Title=intent.Date.HasValue?T("Reservations on ","حجوزات يوم ")+intent.Date.Value.ToString("yyyy-MM-dd"):intent.Scope=="recent"?T("Latest reservations","أحدث الحجوزات"):T("Your reservation shortlist","حجوزاتك باختصار");
            reply.Message=reply.Cards.Count==0?T("No reservations match this view. Try another date or open your full booking list.","لا توجد حجوزات مطابقة لهذا العرض. جرّب تاريخاً آخر أو افتح القائمة الكاملة."):T("Up to three matching records. Open details to review payment, cancellation or session access; no action has been executed.","حتى ثلاثة سجلات مطابقة. افتح التفاصيل لمراجعة الدفع أو الإلغاء أو دخول الجلسة؛ لم يُنفّذ أي إجراء.");return reply;
        }
        reply.Source=T("NEXUS page guidance","إرشادات صفحات NEXUS");
        reply.Message=T("I can help with the options shown below. For workday comparisons use Plan my day; for payments, approvals or cancellation, review the original page before confirming. Human support is a separate option.","أساعدك بالخيارات أدناه. استخدم خطّط يومي للمقارنة، وراجع الصفحة الأصلية قبل تأكيد الدفع أو الموافقة أو الإلغاء. الدعم البشري خيار منفصل.");return reply;
    }
    private sealed record Row(int Id,string Kind,string Title,DateOnly Date,string Status,string Payment,TimeOnly? Time);
    private static string SessionUrl(string role,int id)=>role=="expert"?"/Experts/Meetings/Details/"+id:role=="company"?"/Companies/Bookings/Details/"+id+"?kind=sessions":"/Users/Bookings/Details/"+id+"?kind=sessions";
    private static string Money(decimal amount)=>amount.ToString("0.00",CultureInfo.InvariantCulture)+" JOD";
}
