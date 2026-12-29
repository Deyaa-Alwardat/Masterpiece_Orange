using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Consultations.Services;
using NEXUS_Masterpiece_Orange.Areas.Consultations.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Users.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

internal static class MemberPlanBookingAction
{
    private const string Kind = "member_plan_booking";
    private sealed record Choice(int SpaceId, string Name, int[] Units, string UnitNames, decimal Price, bool Instant, DayPlanExpert? Expert);
    private sealed record State(int PlanId, Choice[] Options, int? Selected = null, string? Quote = null);
    internal static AssistantActionDraft Prepare(int planId, DayPlanOption[] choices) =>
        new(Kind, JsonSerializer.Serialize(new State(planId, choices.Select(c => new Choice(c.SpaceId,c.Name,c.UnitIds.ToArray(),string.Join(", ",c.Units),c.Price.Total,c.Instant,c.Expert)).ToArray())), false);
    internal static async Task<AssistantActionResult?> HandleAsync(IServiceProvider services, User account, string stamp, AssistantRequest request, AssistantActionDraft? prior, bool confirmed, CancellationToken ct)
    {
        if (prior?.Kind != Kind) return null;
        State? state;
        try { state = JsonSerializer.Deserialize<State>(prior.Payload); } catch (JsonException) { return null; }
        if (state is null) return null;
        var ar=request.Language=="ar";
        string T(string en,string arabic)=> ar?arabic:en;
        AssistantReply Reply(string message)=>new(){ Intent=Kind, Kind="clarification",Source="NEXUS",Message=message };
        string Money(decimal value)=>value.ToString("0.00",CultureInfo.InvariantCulture)+" JOD";
        AssistantActionResult Fail()=>new(Reply(T("Availability or price changed. No booking was created. Ask me to find fresh options.","تغيّر التوفر أو السعر. ما انحجز إشي. اطلب مني أعرض خيارات جديدة.")));
        var db=services.GetRequiredService<NexusDbContext>();
        var planner=services.GetRequiredService<DayPlanService>();
        var reservation=services.GetRequiredService<WorkspaceReservationService>();
        if (!confirmed)
        {
            var q=PlatformGuide.Clean(request.Prompt).Trim(' ','?','؟','.');
            var match=Regex.Match(q,@"^(?:(?:option|الخيار|اختر|اختار|بدي الخيار)\s*)?([1-3١-٣])$",RegexOptions.IgnoreCase);
            if(!match.Success) return null;
            var index=CharUnicodeInfo.GetDecimalDigitValue(match.Groups[1].Value[0])-1;
            if(index<0||index>=state.Options.Length) return new(Reply(T("Select one of the displayed options.","اختاري رقم من الخيارات المعروضة.")),prior);
            var option=state.Options[index];
            var form=await planner.ReadAsync(account.Id,stamp,state.PlanId,ct);
            if(form is null || form.NeedExpert && option.Expert is null) return Fail();
            try
            {
                var review=await reservation.ReviewAsync(account.Id,stamp,new WorkspaceSelection{
                    SpaceId=option.SpaceId,BookingDate=form.Date,DurationType=form.DurationType,StartTime=form.StartTime,EndTime=form.EndTime,People=form.People,UnitIds=option.Units.ToList()},ct);
                if(review.Price.Total!=option.Price||review.Instant!=option.Instant) return Fail();
                var total=option.Price+(option.Expert?.Total??0);
                var result=Reply(T("Confirm to submit these reservation requests from chat. No payment will be made. Each provider's approval rules apply.","راجعي التفاصيل وأكدي التنفيذ لإرسال طلبات الحجز من هون. ما رح يتم الدفع، وكل طلب حسب آلية موافقة مقدم الخدمة."));
                result.Cards.Add(new(option.Name,T("Workspace reservation","حجز المساحة"),Money(option.Price),null){
                    Facts=[new(T("Date","التاريخ"),form.Date.ToString("dd/MM/yyyy")),new(T("People","الأشخاص"),form.People.ToString()),new(T("Units","الوحدات"),option.UnitNames),new(T("Approval","الموافقة"),option.Instant?T("Instant","فورية"):T("Owner review","موافقة المالك"))]});
                if(option.Expert is {} expert)
                    result.Cards.Add(new(expert.Name,T("Online expert session","جلسة خبير أونلاين"),Money(expert.Total),null){Facts=[new(T("Date","التاريخ"),expert.Date.ToString("dd/MM/yyyy")),new(T("Time","الوقت"),expert.Time.ToString("HH:mm")),new(T("Approval","الموافقة"),T("Expert review","موافقة الخبير"))]});
                result.Message+="\n"+T("Total: ","المجموع: ")+Money(total);
                return new(result,new AssistantActionDraft(Kind,JsonSerializer.Serialize(new State(state.PlanId,[option],0,review.Token)),true));
            }
            catch(Exception e) when(e is BookingRuleException or ValidationException or DbUpdateConcurrencyException){return Fail();}
        }
        if(state.Selected!=0||state.Options.Length!=1||string.IsNullOrWhiteSpace(state.Quote))return Fail();
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK,HOLDLOCK) WHERE id={account.Id}",ct);
            var form=await planner.ReadAsync(account.Id,stamp,state.PlanId,ct);
            if(form is null) return Fail();
            var key=state.PlanId.ToString(CultureInfo.InvariantCulture);
            if(await db.AiQueries.AnyAsync(q=>q.UserId==account.Id&&q.Purpose=="day_plan_booking"&&q.Prompt==key,ct))
            {
                var duplicate=Reply(T("This plan already has submitted requests. No duplicate was created.","هاي الخطة إلها طلبات حجز محفوظة. ما كررت الحجز."));
                duplicate.Actions.Add(new(T("My Plan","خطتي"),$"/Users/Planner/Details/{state.PlanId}?spaceId={state.Options[0].SpaceId}"));
                return new(duplicate);
            }
            var chosen=state.Options[0];
            var quote=reservation.Read(state.Quote,account.Id,stamp);
            var booking=await services.GetRequiredService<IBookingWorkflowService>().CreateAsync(account.Id,quote.Request,ct,quote.Review);
            int? sessionId=null;
            if(chosen.Expert is {} expert)
            {
                if(!form.NeedExpert||string.IsNullOrWhiteSpace(form.ExpertTopic))throw new ValidationException("Expert topic is missing.");
                var session=await services.GetRequiredService<ConsultationWorkflowService>().CreateAsync(account.Id,new CreateConsultationRequest{
                    ExpertId=expert.Id,SessionDate=expert.Date,SessionTime=expert.Time,Mode="online",Topic=form.ExpertTopic},ct,expert.Total,true,actorStamp:stamp);
                sessionId=session.Id;
            }
            db.AiQueries.Add(new AiQuery{UserId=account.Id,Purpose="day_plan_booking",Prompt=key,InputJson=JsonSerializer.Serialize(new DayPlanBookingRecord(chosen.SpaceId,booking.Id,sessionId)),Status="completed",Provider="nexus-rules",Model="day-plan-booking",CreatedAt=DateTime.UtcNow,CompletedAt=DateTime.UtcNow});
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            var answer=Reply(sessionId.HasValue?T("Both reservation requests were submitted. Neither has been paid.","تم إرسال طلب حجز المساحة وجلسة الخبير. لسه ما تم الدفع."):T("Workspace reservation request was submitted. No payment was made.","تم إرسال طلب حجز المساحة. لسه ما تم الدفع."));
            answer.Kind="account";
            answer.Cards.Add(new("B-"+booking.Id,chosen.Name,Money(chosen.Price),null){Facts=[new(T("Status","الحالة"),booking.Status=="approved"?T("Approved","تمت الموافقة"):T("Awaiting owner approval","بانتظار موافقة المالك")),new(T("Payment","الدفع"),T("Unpaid","غير مدفوع"))]});
            if(sessionId.HasValue)answer.Cards.Add(new("S-"+sessionId,chosen.Expert!.Name,Money(chosen.Expert.Total),null){Facts=[new(T("Status","الحالة"),T("Awaiting expert approval","بانتظار موافقة الخبير")),new(T("Payment","الدفع"),T("Unpaid","غير مدفوع"))]});
            answer.Actions.Add(new(T("View booking details in My Plan","عرض تفاصيل الحجز في My Plan"),$"/Users/Planner/Details/{state.PlanId}?spaceId={chosen.SpaceId}"));
            return new(answer);
        }
        catch(Exception e) when(e is BookingRuleException or ConsultationRuleException or ValidationException or DbUpdateException)
        {
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            return Fail();
        }
    }
}