using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

public static class OwnerWorkspaceAssistant
{
    public static string Clean(string value) => Regex.Replace(Regex.Replace(value.Normalize(NormalizationForm.FormD), @"\p{Mn}", "")
        .Replace('أ','ا').Replace('إ','ا').Replace('آ','ا').Replace('ى','ي').ToLowerInvariant(), @"\s+", " ").Trim();
    public static bool IsStatusQuestion(string prompt) => Regex.IsMatch(Clean(prompt),
        @"حالة (?:المساحة|مساحتي)|حاله (?:المساحه|مساحتي)|هل.*(?:ظاهر|منشور)|(?:مساحتي|المساحة).*(?:ظاهر|منشور|ليش)|ظاهرة للناس|ظاهره للناس|my workspace status|(?:is|why).*(?:my |the )?(?:space|workspace).*(?:public|visible|listed|hidden)|visible to (?:people|public)", RegexOptions.IgnoreCase);
    public static bool IsNameFollowup(AssistantRequest request) => request.PreviousIntent == "inventory" &&
        Regex.IsMatch(request.Prompt, @"^[\p{L}\p{N} _\-.]{2,120}$");
    public static async Task<AssistantReply> BuildAsync(NexusDbContext db, User account, AssistantRequest request, CancellationToken ct)
    {
        if(account.Role != "owner")throw new UnauthorizedAccessException();
        var ar=request.Language=="ar";string T(string en,string arabic)=>ar?arabic:en;
        var reply=new AssistantReply{Intent="inventory",Kind="account",Title=T("Your workspace visibility","ظهور مساحتك"),
            Source=T("NEXUS saved listing status and public directory rules","حالة النشر المسجلة وقواعد دليل NEXUS")};
        var mine=await db.Spaces.AsNoTracking().Where(s=>s.OwnerId==account.Id).OrderBy(s=>s.Id)
            .Select(s=>new{s.Id,s.Name,s.Status}).ToListAsync(ct);
        if(mine.Count==0){reply.Message=T("There are no workspaces on your account yet.","لا توجد مساحات مسجلة بحسابك بعد.");return reply;}
        var prompt=Clean(request.Prompt);
        var matches=mine.Where(s=>prompt.Contains(Clean(s.Name),StringComparison.Ordinal)).ToList();
        if(mine.Count>1&&matches.Count!=1){
            reply.Kind="clarification";reply.Title=T("Which workspace?","أي مساحة تقصد؟");
            reply.Message=T("You have more than one workspace. Write the name so I can check the right listing: ","عندك أكثر من مساحة. اكتب اسم المساحة حتى أفحص حالتها بالتحديد: ")+string.Join("، ",mine.Take(5).Select(s=>s.Name))+
                (mine.Count>5?T(" (and more)."," (ومساحات أخرى)."):".");return reply;
        }
        var space=matches.Count==1?matches[0]:mine[0];
        var visible=await new WorkspaceDirectoryService(db).Active.AnyAsync(s=>s.Id==space.Id,ct);
        var label=space.Status switch{
            "active"=>T("Active","نشطة"),"pending"=>T("Under review","قيد المراجعة"),"draft"=>T("Draft","مسودة"),
            "paused"=>T("Paused","متوقفة"),"rejected"=>T("Rejected","مرفوضة"),_=>T("Unknown status","حالة غير معروفة")};
        var explanation=visible?T("Yes, this listing meets the public directory's publication rules and its public page is available. Search results for a particular date also depend on that search's filters and unit availability.",
                "نعم، المساحة تحقق قواعد النشر في الدليل وصفحتها العامة متاحة. الظهور في بحث بتاريخ محدد يعتمد أيضًا على فلاتر ذلك البحث وتوفر الوحدات.")
            :space.Status switch{
                "draft"=>T("It is a draft, so it has not been published.","المساحة مسودة، لذلك لم تُنشر بعد."),
                "pending"=>T("It is awaiting admin review, so it is not published yet.","المساحة قيد مراجعة الأدمن، لذلك لم تُنشر بعد."),
                "paused"=>T("The listing is paused and hidden from new public bookings.","نشر المساحة متوقف، وهي مخفية عن الحجوزات العامة الجديدة."),
                "rejected"=>T("The listing was rejected and is not published. I cannot confirm the detailed reason from its status alone.","طلب نشر المساحة مرفوض وهي غير منشورة. لا أقدر أحدد السبب التفصيلي من الحالة وحدها."),
                _=>T("It is not in the published directory. I cannot confirm a more specific reason from the saved information.","المساحة غير موجودة ضمن الدليل المنشور. لا أقدر أحدد سببًا أدق من المعلومات المحفوظة.")};
        reply.Message=space.Name+" — "+label+". "+explanation;
        reply.Cards.Add(new(space.Name,explanation,label,new(T("Manage this workspace","افتح إدارة المساحة"),"/Owners/Inventory?space="+space.Id)));
        if(visible)reply.Actions.Add(new(T("View public page","افتح الصفحة العامة"),"/Spaces/Spaces/Details/"+space.Id));
        return reply;
    }
}
