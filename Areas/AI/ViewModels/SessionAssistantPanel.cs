using System.ComponentModel.DataAnnotations;
namespace NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
public sealed record SessionPreparation(string[] Questions);
public sealed record SessionNoteDraft(string Summary, string[] Tasks, string[] FollowUps);
public sealed record PublishedSessionTask(Guid Id,string Text,bool Done,DateTime? CompletedAt);
public sealed record PublishedSessionNote(string Summary,List<PublishedSessionTask> Tasks,string[] FollowUps);
public sealed class SessionNoteForm
{
    [Range(1,int.MaxValue)] public int Id {get;set;}
    [DisplayFormat(ConvertEmptyStringToNull=false),StringLength(100)] public string Version {get;set;}="";
    [StringLength(6000)] public string? RawNotes {get;set;}
    [StringLength(2000)] public string? Summary {get;set;}
    public string[] Tasks {get;set;}=[];
    public string[] FollowUps {get;set;}=[];
    public Guid TaskId {get;set;}
    public bool Done {get;set;}
    [RegularExpression("^(en|ar)$")] public string Language {get;set;}="en";
}
public sealed class SessionAssistantPanel
{
    public int Id {get;set;}
    public string Version {get;set;}="";
    public int ExpertId {get;set;}
    public bool CanFollowUp {get;set;}
    public bool IsExpert {get;set;}
    public string ExpertName {get;set;}="";
    public string ViewerName {get;set;}="";
    public bool CanPrepare {get;set;}
    public bool CanEdit {get;set;}
    public bool CanDraft {get;set;}
    public bool CanSummarize {get;set;}
    public bool CanPublish {get;set;}
    public bool CanComplete {get;set;}
    public string RawNotes {get;set;}="";
    public SessionPreparation? Preparation {get;set;}
    public SessionNoteDraft? Draft {get;set;}
    public string? DraftOrigin {get;set;}
    public PublishedSessionNote? Published {get;set;}
    public int Revision {get;set;}
    public DateTime? PublishedAt {get;set;}
    public string? Message {get;set;}
    public string? Error {get;set;}
}
