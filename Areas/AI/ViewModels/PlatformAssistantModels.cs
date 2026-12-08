using System.ComponentModel.DataAnnotations;
namespace NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
public sealed class AssistantRequest
{
    [Required,StringLength(1200,MinimumLength=4)] public string Prompt {get;set;}="";
    [RegularExpression("^(en|ar)$")] public string Language {get;set;}="en";
    [StringLength(40)] public string Page {get;set;}="general";
}
public sealed record AssistantIntent(string Intent,string Scope,DateOnly? Date);
public sealed record AssistantLink(string Label,string Url);
public sealed record AssistantCard(string Title,string Detail,string? Value,AssistantLink? Action);
public sealed class AssistantReply
{
    public string Title {get;set;}="";
    public string Message {get;set;}="";
    public string Source {get;set;}="NEXUS database";
    public string? Model {get;set;}
    public string Intent {get;set;}="help";
    public List<AssistantCard> Cards {get;set;}=[];
    public List<AssistantLink> Actions {get;set;}=[];
}
