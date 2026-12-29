using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

internal static class AdminDirectoryCount
{
    internal static string? Match(string question)
    {
        var text = PlatformGuide.Clean(question);
        bool Has(string pattern) => Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (!Has(@"(?<![\p{L}\p{N}])(?:ك+م+|كمي[ةه]|عدد|عددلي|قديش|قدش|اديش|اديش قد|شقد)(?![\p{L}\p{N}])|how many|number of|count of|\bcount\b") ||
            Has(@"رسوم|عمول|ارباح|ايراد|دينار|سعر|تكلف[ةه]|حجز|جلس|استشار|commission|fees?|revenue|price|bookings?|sessions?|(?:^|\s)موافق[ةه]"))
            return null;
        if (Has(@"خبير|خبراء|خبرا|اكسبيرت|\bexperts?\b")) return "experts";
        if (Has(@"مساح|سبيس|وركسبيس|\b(?:workspace|space)s?\b") && !Has(@"صاحب|اصحاب|اونر|\bowners?\b")) return "spaces";
        if (Has(@"شرك[ةهات]|كمبون|\bcompan(?:y|ies)\b")) return "companies";
        if (Has(@"يوزر|مستخدم|حساب|عضو|اعضاء|\b(?:member|users?|accounts?)\b")) return "members";
        return null;
    }

    internal static async Task<AssistantReply> BuildAsync(NexusDbContext db, User account, AssistantRequest request, CancellationToken ct)
    {
        if (account.Role != "admin") throw new UnauthorizedAccessException();
        var ar = request.Language == "ar";
        string T(string en, string arabic) => ar ? arabic : en;
        var reply = new AssistantReply { Intent = "admin_directory_count", Kind = "account",
            Source = T("Current NEXUS account records", "السجلات الحالية في NEXUS") };
        var kind = Match(request.Prompt);
        var pendingOnly = Regex.IsMatch(PlatformGuide.Clean(request.Prompt), @"معلق|مراجع|بانتظار|pending|awaiting review", RegexOptions.IgnoreCase);
        int count, pending;
        switch (kind)
        {
            case "experts":
                count = await new ExpertDirectoryService(db).VisibleProfiles().CountAsync(ct);
                pending = await db.ApprovalRequests.AsNoTracking().Where(a=>a.Kind=="expert" && a.Status=="pending" && a.ExpertId!=null)
                    .Select(a=>a.ExpertId).Distinct().CountAsync(ct);
                reply.Message = pendingOnly
                    ? T($"Expert profiles awaiting review: {pending}.", $"ملفات الخبراء بانتظار المراجعة: {pending}.")
                    : T($"Experts visible on the site: {count}.", $"الخبراء الظاهرين بالموقع: {count}.") +
                        (pending > 0 ? T($" Another {pending} awaiting review are not included.", $" وفي {pending} بانتظار المراجعة، مش ضمن العدد.") : "");
                return reply;
            case "spaces":
                count = await new WorkspaceDirectoryService(db).Active.CountAsync(ct);
                pending = await db.ApprovalRequests.AsNoTracking().CountAsync(a => a.Kind == "space" && a.Status=="pending", ct);
                reply.Message = pendingOnly ? T($"Workspace requests awaiting review: {pending}.", $"طلبات المساحات بانتظار المراجعة: {pending}.")
                    : T($"Published workspaces: {count}.", $"المساحات الظاهرة بالموقع: {count}.");
                return reply;
            case "companies":
                count = await db.Companies.AsNoTracking().CountAsync(c=>c.Status=="approved",ct);
                pending = await db.Companies.AsNoTracking().CountAsync(c=>c.Status=="pending",ct);
                reply.Message = pendingOnly ? T($"Companies awaiting approval: {pending}.", $"الشركات بانتظار الموافقة: {pending}.")
                    : T($"Approved companies: {count}.", $"الشركات المعتمدة: {count}.");
                return reply;
            case "members":
                var text = PlatformGuide.Clean(request.Prompt);
                var roleBreakdown=Regex.IsMatch(text,@"(?:كل|جميع)\s*(?:الرولز|الرولات|الادوار|الأدوار)|all roles|by role|each role",RegexOptions.IgnoreCase);
                if(roleBreakdown)
                {
                    var groups=await db.Users.AsNoTracking().GroupBy(u=>new{u.Role,u.Status}).Select(g=>new{g.Key.Role,g.Key.Status,Count=g.Count()}).ToListAsync(ct);
                    string RoleName(string r)=>r switch{"user"=>T("Members","المستخدمون"),"owner"=>T("Space owners","أصحاب المساحات"),"expert"=>T("Experts","الخبراء"),"company"=>T("Company accounts","حسابات الشركات"),"admin"=>T("Admins","الإدارة"),_=>r};
                    var active=groups.Where(g=>g.Status=="active").Sum(g=>g.Count);
                    reply.Message=T($"All account roles: {groups.Sum(g=>g.Count)} accounts, of which {active} are active.",$"عندك {groups.Sum(g=>g.Count)} حساب بكل الأدوار، منهم {active} نشط.");
                    foreach(var g in groups.GroupBy(x=>x.Role).OrderBy(x=>x.Key))reply.Cards.Add(new AssistantCard(RoleName(g.Key),T("Account count by status","عدد الحسابات حسب الحالة"),g.Sum(x=>x.Count).ToString(),null){Facts=g.Select(x=>new AssistantFact(x.Status switch{"active"=>T("Active","نشط"),"pending"=>T("Pending","معلق"),"suspended"=>T("Suspended","موقوف"),_=>x.Status},x.Count.ToString())).ToList()});
                    return reply;
                }
                var includeRoles = Regex.IsMatch(text, @"اجمالي|كل الحسابات|كل المستخدمين|all accounts|all users|total accounts", RegexOptions.IgnoreCase);
                count = await db.Users.AsNoTracking().CountAsync(u=>u.Status=="active" && (includeRoles || u.Role=="user"),ct);
                reply.Message = includeRoles ? T($"Active accounts, all roles: {count}.", $"الحسابات النشطة بكل الأدوار: {count}.")
                    : T($"Active member accounts: {count}.", $"حسابات اليوزر العادي النشطة: {count}.");
                return reply;
            default:
                reply.Message = T("Do you want the count of experts, workspaces, companies or members?", "بدك عدد الخبراء، المساحات، الشركات، ولا اليوزر؟");
                reply.Kind = "clarification";
                return reply;
        }
    }
}
