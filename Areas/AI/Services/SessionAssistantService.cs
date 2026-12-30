using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

public sealed class SessionAssistantService(NexusDbContext db,OllamaSessionAssistant ai)
{
    private sealed record Access(User Actor,Consultation Session,bool Expert,bool Eligible,DateTime Start)
    {
        public bool Before=>DateTime.UtcNow<Start;
        public bool Ended=>DateTime.UtcNow>=Start.AddHours(1);
    }
    private async Task<Access> AuthorizeAsync(int actorId,string stamp,int id,CancellationToken ct)
    {
        var actor=await db.Users.AsNoTracking().SingleOrDefaultAsync(u=>u.Id==actorId&&u.Status=="active"&&u.SecurityStamp==stamp,ct);
        if(actor is null)throw new UnauthorizedAccessException();
        var session=await db.Consultations.AsNoTracking().SingleOrDefaultAsync(c=>c.Id==id,ct);
        if(session is null)throw new KeyNotFoundException();
        var expert=actor.Role=="expert"&&await db.Experts.AnyAsync(e=>e.Id==session.ExpertId&&e.UserId==actorId&&e.Status=="approved",ct);
        var member=actor.Role=="user"&&session.UserId==actorId;
        var company=actor.Role=="company"&&actor.CompanyId.HasValue&&session.CompanyId==actor.CompanyId&&session.Payer=="company"&&await db.Companies.AnyAsync(c=>c.Id==actor.CompanyId&&c.Status=="approved",ct);
        if(!expert&&!member&&!company)throw new KeyNotFoundException();
        var providerActive=await db.Experts.AnyAsync(e=>e.Id==session.ExpertId&&e.Status=="approved"&&db.Users.Any(u=>u.Id==e.UserId&&u.Status=="active"&&u.Role=="expert"),ct);
        var eligible=providerActive&&(session.Status is "confirmed" or "completed")&&(session.PaymentStatus=="paid"||session.Payer=="company"&&session.PaymentStatus=="invoiced");
        return new(actor,session,expert,eligible,BookingTime.StartUtc(session.SessionDate,session.SessionTime));
    }
    private Task<ConsultationNote?> ReadAsync(int id,CancellationToken ct)=>db.ConsultationNotes.AsNoTracking().SingleOrDefaultAsync(n=>n.ConsultationId==id,ct);
    public async Task<SessionAssistantPanel> LoadAsync(int actor,string stamp,int id,CancellationToken ct)
    {
        var access=await AuthorizeAsync(actor,stamp,id,ct);var note=await ReadAsync(id,ct);
        var expertName=note?.PublishedJson is null?"":await db.Experts.AsNoTracking().Where(e=>e.Id==access.Session.ExpertId).Join(db.Users.AsNoTracking(),e=>e.UserId,u=>u.Id,(e,u)=>u.Name).SingleAsync(ct);
        return new(){Id=id,Version=note is null?"":Convert.ToBase64String(note.RowVersion),IsExpert=access.Expert,ExpertId=access.Session.ExpertId,CanFollowUp=!access.Expert&&access.Eligible&&access.Ended&&note?.PublishedJson is not null,ExpertName=expertName,ViewerName=access.Actor.Name,
            CanPrepare=access.Eligible&&access.Before,CanEdit=access.Expert&&access.Eligible&&!access.Before,
            CanDraft=access.Expert&&access.Eligible&&access.Ended,
            CanSummarize=access.Expert&&access.Eligible&&access.Ended&&note?.RawNotes.Trim().Length>=20,
            CanPublish=access.Expert&&access.Eligible&&access.Ended&&note?.RawNotes.Trim().Length>=20,
            CanComplete=!access.Expert&&access.Eligible&&access.Ended&&note?.PublishedJson is not null,
            RawNotes=access.Expert?note?.RawNotes??"":"",
            Preparation=note?.PreparationJson is not null&&note.PreparationSource==PreparationKey(access.Session.Topic)?JsonSerializer.Deserialize<SessionPreparation>(note.PreparationJson):null,
            DraftOrigin=access.Expert?note?.DraftModel?.StartsWith("source-extract:",StringComparison.Ordinal)==true?"source":note?.DraftModel?.StartsWith("provider-labeled:",StringComparison.Ordinal)==true?"labeled":"ai":null,
            Draft=access.Expert&&note?.DraftJson is not null&&note.DraftModel?.EndsWith(":extractive-v1",StringComparison.Ordinal)==true?JsonSerializer.Deserialize<SessionNoteDraft>(note.DraftJson):null,
            Published=note?.PublishedJson is null?null:JsonSerializer.Deserialize<PublishedSessionNote>(note.PublishedJson),
            Revision=note?.PublishedRevision??0,PublishedAt=note?.PublishedAt};
    }
    public async Task PrepareAsync(int actor,string stamp,SessionNoteForm form,CancellationToken ct)
    {
        var a=await AuthorizeAsync(actor,stamp,form.Id,ct);if(!a.Eligible||!a.Before)throw new ValidationException("Preparation questions are available before a confirmed session starts.");
        CheckVersion(await ReadAsync(form.Id,ct),form.Version);var source=PreparationKey(a.Session.Topic);
        var result=await ai.PrepareAsync(a.Session.Topic,form.Language,ct);
        a=await AuthorizeAsync(actor,stamp,form.Id,ct);if(!a.Eligible||!a.Before||source!=PreparationKey(a.Session.Topic))throw new DbUpdateConcurrencyException();
        var note=await ReadAsync(form.Id,ct);CheckVersion(note,form.Version);note??=new(){ConsultationId=form.Id};
        note.PreparationJson=JsonSerializer.Serialize(result);note.PreparationSource=source;await SaveAsync(note,a,ct);
    }
    public async Task SaveNotesAsync(int actor,string stamp,SessionNoteForm form,CancellationToken ct)
    {
        var a=await AuthorizeAsync(actor,stamp,form.Id,ct);if(!a.Expert||!a.Eligible||a.Before)throw new ValidationException("Only the assigned expert can save notes after the session starts.");
        var raw=(form.RawNotes??"").Trim();if(raw.Length>6000)throw new ValidationException("Keep session notes within 6,000 characters.");
        var note=await ReadAsync(form.Id,ct);CheckVersion(note,form.Version);note??=new(){ConsultationId=form.Id};
        if(note.RawNotes!=raw){note.RawNotes=raw;note.DraftJson=null;note.DraftModel=null;}
        await SaveAsync(note,a,ct);
    }
    public async Task SummarizeAsync(int actor,string stamp,SessionNoteForm form,CancellationToken ct)
    {
        var a=await AuthorizeAsync(actor,stamp,form.Id,ct);var note=await ReadAsync(form.Id,ct);CheckVersion(note,form.Version);
        if(!a.Expert||!a.Eligible||!a.Ended||note?.RawNotes.Trim().Length is not >=20)throw new ValidationException("Save the expert's notes first. AI summaries are available after the session ends.");
        var source=Hash(note.RawNotes);var topic=Hash(a.Session.Topic);
        var labeled=ExplicitNoteDraft(note.RawNotes);
        var selected=labeled is null?await ai.SummarizeAsync(a.Session.Topic,note.RawNotes,form.Language,ct):(labeled,false);
        var draft=labeled??ReconcileExplicitNotes(selected.Item1,note.RawNotes);
        OllamaSessionAssistant.ValidateSource(draft,note.RawNotes);
        a=await AuthorizeAsync(actor,stamp,form.Id,ct);note=await ReadAsync(form.Id,ct);CheckVersion(note,form.Version);
        if(!a.Expert||!a.Eligible||!a.Ended||note is null||Hash(note.RawNotes)!=source||Hash(a.Session.Topic)!=topic)throw new DbUpdateConcurrencyException();
        note.DraftJson=JsonSerializer.Serialize(draft);note.DraftModel=labeled is not null?"provider-labeled:extractive-v1":selected.Item2?ai.Model+":extractive-v1":"source-extract:extractive-v1";await SaveAsync(note,a,ct);
    }
    // Honor explicit task and follow-up markers in freeform notes. This keeps a model from
    // misclassifying an explicitly labeled follow-up as an agreed task, without inventing text.
    private static SessionNoteDraft ReconcileExplicitNotes(SessionNoteDraft draft,string raw)
    {
        var statements=Regex.Split(raw,@"(?<=[.!؟؛])\s+|\r?\n").Select(x=>x.Trim()).Where(x=>x.Length is >=5 and <=240).ToArray();
        var tasks=statements.Where(x=>Regex.IsMatch(x,@"^(?:agreed (?:task|action)|task\s*[:：]|we agreed (?:that|to)|اتفقنا\s+(?:أن|ان|على)|مهم[هة]\s*[:：]|المهم[هة]\s*[:：])",RegexOptions.IgnoreCase)).ToArray();
        var follow=statements.Where(x=>Regex.IsMatch(x,@"^(?:follow[- ]?up|next session|متابعة|المتابعة|الجلسة القادمة|الجلسه القادمه)\s*(?:[:：]|\s)",RegexOptions.IgnoreCase)).ToArray();
        bool HasSource(string value,string[] parts)=>parts.Any(p=>p.Contains(value,StringComparison.Ordinal)||value.Contains(p,StringComparison.Ordinal));
        var verifiedTasks=(tasks.Length>0?tasks:draft.Tasks.Where(t=>!HasSource(t,follow))).Distinct(StringComparer.Ordinal).Take(8).ToArray();
        var verifiedFollow=(follow.Length>0?follow:draft.FollowUps.Where(t=>!HasSource(t,tasks))).Distinct(StringComparer.Ordinal).Take(5).ToArray();
        return draft with{Tasks=verifiedTasks,FollowUps=verifiedFollow};
    }
    // Explicit labels authored by the provider, never inferred recommendations.
    private static SessionNoteDraft? ExplicitNoteDraft(string raw)
    {
        var summary=new List<string>(); var tasks=new List<string>(); var follow=new List<string>();
        foreach(var line in raw.Split('\n'))
        {
            var m=Regex.Match(line.Trim(),@"^(?<label>summary|task|agreed task|follow[- ]?up|recommendation|ملخص|الملخص|مهمة|المهمة|متابعة|توصية|التوصية)\s*[:：]\s*(?<value>.+)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
            if(!m.Success)continue;
            var label=m.Groups["label"].Value.ToLowerInvariant();
            var value=m.Groups["value"].Value.Trim();
            if(label is "summary" or "ملخص" or "الملخص")summary.Add(value);
            else if(label is "task" or "agreed task" or "مهمة" or "المهمة")tasks.Add(value);
            else follow.Add(value);
        }
        if(summary.Count!=1||summary[0].Length is <10 or >2000||tasks.Count>8||follow.Count>5||tasks.Concat(follow).Any(x=>x.Length>240))return null;
        return new(summary[0],tasks.Distinct(StringComparer.Ordinal).ToArray(),follow.Distinct(StringComparer.Ordinal).ToArray());
    }
    public async Task PublishAsync(int actor,string stamp,SessionNoteForm form,CancellationToken ct)
    {
        var a=await AuthorizeAsync(actor,stamp,form.Id,ct);var note=await ReadAsync(form.Id,ct);CheckVersion(note,form.Version);
        if(!a.Expert||!a.Eligible||!a.Ended||note?.RawNotes.Trim().Length is not >=20)throw new ValidationException("Only the assigned expert can review and share notes after the session ends.");
        var summary=(form.Summary??"").Trim();if(summary.Length is <10 or >2000)throw new ValidationException("Write a reviewed summary between 10 and 2,000 characters.");
        var tasks=CleanList(form.Tasks,8);var followUps=CleanList(form.FollowUps,5);
        var previous=note.PublishedJson is null?null:JsonSerializer.Deserialize<PublishedSessionNote>(note.PublishedJson);
        var publishedTasks=tasks.Select(text=>{
            var id=TaskKey(form.Id,text);var prior=previous?.Tasks.FirstOrDefault(t=>t.Id==id);
            return new PublishedSessionTask(id,text,prior?.Done??false,prior?.CompletedAt);
        }).ToList();
        note.PublishedJson=JsonSerializer.Serialize(new PublishedSessionNote(summary,publishedTasks,followUps));
        note.DraftJson=null;note.DraftModel=null;
        note.PublishedAt=DateTime.UtcNow;note.PublishedRevision++;await SaveAsync(note,a,ct);
    }
    public async Task CompleteAsync(int actor,string stamp,SessionNoteForm form,CancellationToken ct)
    {
        var a=await AuthorizeAsync(actor,stamp,form.Id,ct);var note=await ReadAsync(form.Id,ct);CheckVersion(note,form.Version);
        if(a.Expert||!a.Eligible||!a.Ended||note?.PublishedJson is null)throw new ValidationException("Only the booking member can update shared task progress.");
        var shared=JsonSerializer.Deserialize<PublishedSessionNote>(note.PublishedJson)!;var task=shared.Tasks.FindIndex(t=>t.Id==form.TaskId);
        if(task<0)throw new DbUpdateConcurrencyException();
        shared.Tasks[task]=shared.Tasks[task] with{Done=form.Done,CompletedAt=form.Done?DateTime.UtcNow:null};
        note.PublishedJson=JsonSerializer.Serialize(shared);await SaveAsync(note,a,ct);
    }
    public async Task<byte[]> ExportDocumentAsync(int actor,string stamp,int id,CancellationToken ct)
    {
        var panel=await LoadAsync(actor,stamp,id,ct);if(panel.Preparation is null&&panel.Published is null)throw new KeyNotFoundException();
        var access=await AuthorizeAsync(actor,stamp,id,ct);
        var expertName=await db.Experts.Where(e=>e.Id==access.Session.ExpertId).Join(db.Users,e=>e.UserId,u=>u.Id,(e,u)=>u.Name).SingleAsync(ct);
        return SessionSummaryDocument.Render(panel,expertName,access.Session.SessionDate.ToString("yyyy-MM-dd")+" "+access.Session.SessionTime.ToString("HH:mm")+" (Amman)",access.Session.Topic);
    }
    public async Task<byte[]> ExportAsync(int actor,string stamp,int id,CancellationToken ct)
    {
        var panel=await LoadAsync(actor,stamp,id,ct);if(panel.Preparation is null&&panel.Published is null)throw new KeyNotFoundException();
        var access=await AuthorizeAsync(actor,stamp,id,ct);
        var expertName=await db.Experts.Where(e=>e.Id==access.Session.ExpertId).Join(db.Users,e=>e.UserId,u=>u.Id,(e,u)=>u.Name).SingleAsync(ct);
        var b=new StringBuilder().AppendLine("NEXUS | Session S-"+id)
            .AppendLine("Expert: "+expertName)
            .AppendLine("Session: "+access.Session.SessionDate.ToString("yyyy-MM-dd")+" "+access.Session.SessionTime.ToString("HH:mm")+" (Amman)")
            .AppendLine("Topic: "+access.Session.Topic).AppendLine();
        if(panel.Preparation is {} prep){b.AppendLine("PREPARATION QUESTIONS / أسئلة التحضير");foreach(var question in prep.Questions)b.AppendLine("• "+question);b.AppendLine();}
        if(panel.Published is {} notes){b.AppendLine("EXPERT-REVIEWED NOTES / ملاحظات راجعها الخبير").AppendLine("Revision: "+panel.Revision).AppendLine(panel.PublishedAt?.ToString("yyyy-MM-dd HH:mm 'UTC'")).AppendLine().AppendLine(notes.Summary).AppendLine().AppendLine("TASKS / المهام");foreach(var task in notes.Tasks)b.AppendLine((task.Done?"[x] ":"[ ] ")+task.Text);b.AppendLine().AppendLine("FOLLOW-UP / المتابعة");foreach(var item in notes.FollowUps)b.AppendLine("• "+item);}
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(b.ToString())).ToArray();
    }
    private async Task SaveAsync(ConsultationNote note,Access expected,CancellationToken ct)
    {
        // Inference runs outside this short transaction. Recheck access and session state
        // under SQL locks before writing; a cancellation or reschedule cannot slip through.
        await using var transaction=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var current=await AuthorizeAsync(expected.Actor.Id,expected.Actor.SecurityStamp,note.ConsultationId,ct);
        if(!current.Eligible||current.Expert!=expected.Expert||
            !current.Session.RowVersion.SequenceEqual(expected.Session.RowVersion)||
            current.Before!=expected.Before||current.Ended!=expected.Ended)
            throw new DbUpdateConcurrencyException();
        note.UpdatedAt=DateTime.UtcNow;
        if(note.RowVersion.Length==0)db.ConsultationNotes.Add(note);else db.ConsultationNotes.Update(note);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
    private static void CheckVersion(ConsultationNote? note,string version)
    {
        if((note is null?"":Convert.ToBase64String(note.RowVersion))!=version)throw new DbUpdateConcurrencyException();
    }
    private static string[] CleanList(string[] list,int max)
    {
        if(list.Length>max)throw new ValidationException("Too many tasks or follow-up points.");
        var items=list.Select(t=>(t??"").Trim()).Where(t=>t.Length>0).ToArray();
        if(items.Any(t=>t.Length>240)||items.Select(NormalizeTask).Distinct().Count()!=items.Length)throw new ValidationException("Use distinct tasks and follow-up points, up to 240 characters each.");
        return items;
    }
    public static Guid TaskKey(int session,string text)=>new(SHA256.HashData(Encoding.UTF8.GetBytes(session+"|"+NormalizeTask(text)))[..16]);
    private static string NormalizeTask(string text)=>Regex.Replace(text.Normalize().Trim().ToLowerInvariant(),@"\s+"," ");
    private static string PreparationKey(string topic)=>Hash("bounded-topic-checklist-v1|"+topic);
    private static string Hash(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
