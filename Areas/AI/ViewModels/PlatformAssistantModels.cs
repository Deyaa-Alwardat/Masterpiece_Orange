using System.ComponentModel.DataAnnotations;
namespace NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;

public sealed class AssistantRequest
{
    [Required, StringLength(1200, MinimumLength = 1)] public string Prompt { get; set; } = "";
    [RegularExpression("^(en|ar)$")] public string Language { get; set; } = "en";
    [StringLength(18000)] public string? Conversation { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public string[] PreviousQuestions { get; set; } = [];
    [System.Text.Json.Serialization.JsonIgnore] public string? PreviousIntent { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public string? PreviousAnswer {get;set;}
    [System.Text.Json.Serialization.JsonIgnore] public bool UsedDeterministicFallback { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public bool CountDates { get; set; }
    [StringLength(40)] public string Page { get; set; } = "general";
}
public sealed record ExpertSearchDraft(DateOnly? Date, TimeOnly? Time, string? Specialty, string Missing, string? City = null);
public sealed record AssistantIntent(string Intent, string Scope, DateOnly? Date, string? Query = null);
public sealed record AssistantLink(string Label, string Url);
public sealed record AssistantFact(string Label, string Value);
public sealed record AssistantCard(string Title, string Detail, string? Value, AssistantLink? Action)
{
    public IReadOnlyList<AssistantFact>? Facts { get; init; }
}
public sealed class AssistantReply
{
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string Source { get; set; } = "NEXUS database";
    public string? Model { get; set; }
    public string? Conversation { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public ExpertSearchDraft? ExpertSearch { get; set; }
    public string Kind { get; set; } = "account";
    public string Language { get; set; } = "en";
    [System.Text.Json.Serialization.JsonIgnore] public int[] ExpertIds { get; set; } = [];
    [System.Text.Json.Serialization.JsonIgnore] public string[]? RecordReferences { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public string? PendingRecordField { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public DateTime? CursorDate { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public string? CursorKind { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public int? CursorId { get; set; }
    public string Intent { get; set; } = "help";
    public List<string> Steps { get; set; } = [];
    public List<string> Suggestions {get;set;}=[];
    public string? InputKind { get; set; }
    public string? InputContext { get; set; }
    public List<AssistantFact> InputOptions { get; set; } = [];
    public List<AssistantCard> Cards { get; set; } = [];
    public List<AssistantLink> Actions { get; set; } = [];
}
