using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Owners.Services;
using NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;
internal static class OwnerUnitCreationAction
{
    const string Kind="owner_unit_create";
    private sealed record Draft(int SpaceId=0,string Type="",int Capacity=0,string Code="",string Zone="",string? Version=null,int Count=0);
    static string Clean(string q)=>PlatformGuide.Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(q)).Replace('\u0629','\u0647').Trim(' ','?','\u061f','!','.');
    static bool Has(string q,string pattern)=>Regex.IsMatch(q,pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));
    internal static bool Matches(string p)=>Has(Clean(p),@"^(?:(?:\u0628\u062f\u064a|\u0628\u062f\u0646\u0627|\u0645\u0645\u0643\u0646|\u0644\u0648 \u0633\u0645\u062d\u062a|please|i want to|i want you to)\s+)?(?:\u0636\u064a\u0641|\u0627\u0636\u064a\u0641|\u062a\u0636\u064a\u0641|\u0627\u0636\u0627\u0641\u0647|\u0627\u0639\u0645\u0644|\u062a\u0639\u0645\u0644|\u0627\u0646\u0634\u0626|\u0627\u0646\u0634\u0627\u0621|create|add|make)(?:\s*\u0644\u064a|\u0644\u0646\u0627)?\s+(?:a\s+|an\s+|new\s+)?(?:\u0645\u0643\u062a\u0628|\u063a\u0631\u0641\u0647(?: \u062e\u0627\u0635\u0647| \u0627\u062c\u062a\u0645\u0627\u0639)?|\u0642\u0627\u0639\u0647(?: \u0641\u0639\u0627\u0644\u064a\u0627\u062a)?|\u0648\u062d\u062f\u0647|desk|private room|meeting room|event hall|hall|room|unit)(?:\s+(?:\u062c\u062f\u064a\u062f\u0647?|new))?(?:\s+(?:\u0641\u064a|\u0628|\u0639|\u0639\u0644\u0649|\u0644\u0645\u0633\u0627\u062d\u0647|to|in|at)\s+.+)?$");
    static string Digits(string q)=>Regex.Replace(q,@"[\u0660-\u0669\u06f0-\u06f9]",m=>CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]).ToString(CultureInfo.InvariantCulture));
    static bool Number(string q,int min,int max,out int n)=>int.TryParse(Digits(q),NumberStyles.None,CultureInfo.InvariantCulture,out n)&&n>=min&&n<=max;
    static string UnitType(string raw) {var q=Clean(raw);return q switch {"desk" or "\u0645\u0643\u062a\u0628"=>"desk","private" or "private room" or "\u063a\u0631\u0641\u0647 \u062e\u0627\u0635\u0647"=>"private","team" or "meeting room" or "\u063a\u0631\u0641\u0647 \u0627\u062c\u062a\u0645\u0627\u0639"=>"team","hall" or "event hall" or "\u0642\u0627\u0639\u0647" or "\u0642\u0627\u0639\u0647 \u0641\u0639\u0627\u0644\u064a\u0627\u062a"=>"hall",_=>""};}
    static string InitialType(string q)=>Has(q,@"(?:event hall|\bhall\b|\u0642\u0627\u0639\u0647)")?"hall":Has(q,@"(?:meeting room|\u063a\u0631\u0641\u0647 \u0627\u062c\u062a\u0645\u0627\u0639)")?"team":Has(q,@"(?:private room|\u063a\u0631\u0641\u0647 \u062e\u0627\u0635\u0647)")?"private":Has(q,@"(?:\bdesk\b|\u0645\u0643\u062a\u0628)")?"desk":"";
    internal static async Task<AssistantActionResult> HandleAsync(IServiceProvider services,User account,string stamp,AssistantRequest request,AssistantActionDraft? prior,bool confirmed,CancellationToken ct,bool repeatStep=false)
    {
        bool ar=request.Language=="ar";string T(string en,string a)=>ar?a:en;
        AssistantReply R(string m,string k="clarification")=>new(){Intent=Kind,Kind=k,Language=request.Language,Source="NEXUS",Message=m};
        AssistantActionResult P(AssistantReply r,Draft d,bool ready=false)=>new(r,new AssistantActionDraft(Kind,JsonSerializer.Serialize(d),ready));
        string Label(string type)=>type switch{"desk"=>T("Desk","\u0645\u0643\u062a\u0628"),"private"=>T("Private room","\u063a\u0631\u0641\u0629 \u062e\u0627\u0635\u0629"),"team"=>T("Meeting room","\u063a\u0631\u0641\u0629 \u0627\u062c\u062a\u0645\u0627\u0639"),"hall"=>T("Event hall","\u0642\u0627\u0639\u0629 \u0641\u0639\u0627\u0644\u064a\u0627\u062a"),_=>type};
        if(account.Role!="owner")return new(R(T("Owner account required.","\u0644\u0627\u0632\u0645 \u062d\u0633\u0627\u0628 \u0635\u0627\u062d\u0628 \u0645\u0633\u0627\u062d\u0629.")));
        var inventory=services.GetRequiredService<OwnerInventoryService>();
        Draft d;try{d=prior?.Kind==Kind?JsonSerializer.Deserialize<Draft>(prior.Payload)??throw new JsonException():new(Type:InitialType(Clean(request.Prompt)));}catch(JsonException){return new(R(T("Draft expired. Start again.","\u0627\u0644\u0645\u0633\u0648\u062f\u0629 \u0627\u0646\u062a\u0647\u062a. \u0627\u0628\u062f\u0623 \u0645\u0646 \u062c\u062f\u064a\u062f.")));}
        var raw=request.Prompt.Trim();var q=Clean(raw);
        bool bad=false;
        if(!confirmed&&!repeatStep&&prior?.Kind==Kind&&!Matches(raw))
        {
            if(d.SpaceId==0){var id=Regex.Replace(Digits(q),@"^(?:w[-#]?|#)\s*","",RegexOptions.IgnoreCase);if(Number(id,1,int.MaxValue,out var x))d=d with{SpaceId=x};else bad=true;}
            else if(d.Type==""){var type=UnitType(q);if(type=="")bad=true;else d=d with{Type=type};}
            else if(d.Capacity==0){var min=d.Type=="hall"?31:d.Type=="team"?2:1;var max=d.Type=="hall"?100:d.Type=="team"?30:8;if(Number(q,min,max,out var cap))d=d with{Capacity=cap};else bad=true;}
            else if(d.Code==""){if(Has(raw,@"^[A-Za-z0-9-]{1,10}$"))d=d with{Code=raw.ToUpperInvariant()};else bad=true;}
            else if(d.Zone==""){if(q is "quiet" or "\u0647\u0627\u062f\u0626" or "\u0647\u0627\u062f\u0626\u0647" or "\u0647\u0627\u062f\u064a")d=d with{Zone="quiet"};else if(q is "social" or "\u0627\u062c\u062a\u0645\u0627\u0639\u064a\u0647" or "\u0627\u062c\u062a\u0645\u0627\u0639\u064a")d=d with{Zone="social"};else bad=true;}
        }
        if(d.Type=="desk"&&d.Capacity==0)d=d with{Capacity=1};
        string Invalid()=>bad?T("Invalid selection. ","\u0627\u0644\u062e\u064a\u0627\u0631 \u063a\u064a\u0631 \u0635\u0627\u0644\u062d. "):"";
        try{
            if(d.SpaceId==0){
                var page=await inventory.LoadAsync(account.Id,stamp,null,null,1,null,ct);
                var list=page.Items.ToList();for(int i=2;i<=page.Pages&&i<=70;i++)list.AddRange((await inventory.LoadAsync(account.Id,stamp,null,null,i,null,ct)).Items);
                list=list.Where(s=>!s.Archived&&!s.RemovalPending&&s.Units<200).ToList();
                if(list.Count==0)return new(R(T("No editable workspace with room for more units.","\u0645\u0627 \u0641\u064a \u0645\u0633\u0627\u062d\u0629 \u0642\u0627\u0628\u0644\u0629 \u0644\u0644\u062a\u0639\u062f\u064a\u0644 \u0648\u0625\u0636\u0627\u0641\u0629 \u0648\u062d\u062f\u0627\u062a.")));
                var r=R(Invalid()+T("Choose your existing workspace. Nothing saved yet.","\u0627\u062e\u062a\u0627\u0631 \u0645\u0633\u0627\u062d\u062a\u0643 \u0627\u0644\u0645\u0648\u062c\u0648\u062f\u0629. \u0644\u0633\u0647 \u0645\u0627 \u0627\u0646\u062d\u0641\u0638 \u0634\u064a\u0621."));
                r.InputKind="select";r.InputOptions=list.Select(i=>new AssistantFact(i.Name+" \u00b7 "+i.City+" \u00b7 W-"+i.Id,"W-"+i.Id)).ToList();return P(r,d);
            }
            var p=await inventory.LoadAsync(account.Id,stamp,null,null,1,d.SpaceId,ct);
            if(p.Selected?.Id!=d.SpaceId||p.RemovalLocked||p.Units.Count>=200)return new(R(T("That workspace is unavailable for adding units.","\u0627\u0644\u0645\u0633\u0627\u062d\u0629 \u063a\u064a\u0631 \u0645\u062a\u0627\u062d\u0629 \u0644\u0625\u0636\u0627\u0641\u0629 \u0648\u062d\u062f\u0627\u062a.")));
            if(d.Type==""){var r=R(Invalid()+T("What would you like to add?","\u0634\u0648 \u0646\u0648\u0639 \u0627\u0644\u0648\u062d\u062f\u0629 \u0627\u0644\u0644\u064a \u0628\u062f\u0643 \u062a\u0636\u064a\u0641\u0647\u0627\u061f"));r.InputKind="select";r.InputOptions=new[]{"desk","private","team","hall"}.Select(t=>new AssistantFact(Label(t),t)).ToList();return P(r,d);}
            if(d.Capacity==0){var min=d.Type=="hall"?31:d.Type=="team"?2:1;var max=d.Type=="hall"?100:d.Type=="team"?30:8;var r=R(Invalid()+T($"Capacity ({min}\u2013{max})?",$"\u0643\u0645 \u0627\u0644\u0633\u0639\u0629\u061f ({min}\u2013{max})"));r.InputKind="select";r.InputOptions=Enumerable.Range(min,max-min+1).Select(n=>new AssistantFact(n.ToString(),n.ToString())).ToList();return P(r,d);}
            if(d.Code!=""&&p.Units.Any(u=>string.Equals(u.Unit.Code,d.Code,StringComparison.OrdinalIgnoreCase))){if(confirmed)return new(R(T("Unit code already exists. Nothing added.","\u0631\u0645\u0632 \u0627\u0644\u0648\u062d\u062f\u0629 \u0645\u0633\u062a\u062e\u062f\u0645. \u0645\u0627 \u0627\u0646\u0636\u0627\u0641 \u0634\u064a\u0621.")));d=d with{Code=""};bad=true;}
            if(d.Code==""){var r=R(Invalid()+T("Enter a unique unit code (1\u201310 English letters, digits or hyphens), e.g. M-05.","\u0627\u0643\u062a\u0628 \u0631\u0645\u0632 \u0641\u0631\u064a\u062f \u0644\u0644\u0648\u062d\u062f\u0629 (1\u201310 \u062d\u0631\u0648\u0641 \u0625\u0646\u062c\u0644\u064a\u0632\u064a\u0629 \u0623\u0648 \u0623\u0631\u0642\u0627\u0645 \u0623\u0648 \u0634\u0631\u0637\u0629)\u060c \u0645\u062b\u0627\u0644 M-05."));return P(r,d);}
            if(d.Zone==""){var r=R(Invalid()+T("Choose quiet or social zone.","\u0627\u062e\u062a\u0627\u0631 \u0627\u0644\u0645\u0646\u0637\u0642\u0629 \u0647\u0627\u062f\u0626\u0629 \u0623\u0648 \u0627\u062c\u062a\u0645\u0627\u0639\u064a\u0629."));r.InputKind="select";r.InputOptions=[new(T("Quiet","\u0647\u0627\u062f\u0626\u0629"),"quiet"),new(T("Social","\u0627\u062c\u062a\u0645\u0627\u0639\u064a\u0629"),"social")];return P(r,d);}
            var form=new OwnerUnitEdit{SpaceId=d.SpaceId,Version=p.Edit.Version!,Code=d.Code,Name=d.Code,Type=d.Type=="hall"?"team":d.Type,CreateEventHall=d.Type=="hall",Capacity=d.Capacity,Zone=d.Zone};
            Validator.ValidateObject(form,new(form),true);
            if(!confirmed){var r=R(T("Confirm to add this real unit. Editing the workspace returns it to draft; submit for admin review again. Unit prices inherit workspace prices.","\u0631\u0627\u062c\u0639 \u0627\u0644\u0628\u064a\u0627\u0646\u0627\u062a. \u0628\u0627\u0644\u062a\u0623\u0643\u064a\u062f \u0631\u062d \u062a\u0646\u0636\u0627\u0641 \u0627\u0644\u0648\u062d\u062f\u0629 \u0641\u0639\u0644\u064a\u0627\u064b\u060c \u0648\u0627\u0644\u0645\u0633\u0627\u062d\u0629 \u062a\u0631\u062c\u0639 \u0645\u0633\u0648\u062f\u0629 \u0644\u0625\u0639\u0627\u062f\u0629 \u0645\u0631\u0627\u062c\u0639\u0629 \u0627\u0644\u0623\u062f\u0645\u0646. \u0623\u0633\u0639\u0627\u0631 \u0627\u0644\u0648\u062d\u062f\u0629 \u062d\u0633\u0628 \u0623\u0633\u0639\u0627\u0631 \u0627\u0644\u0645\u0633\u0627\u062d\u0629."),"action-preview");
                r.Cards.Add(new(Label(d.Type)+" \u00b7 "+d.Code,p.Selected.Name,T("New unit","\u0648\u062d\u062f\u0629 \u062c\u062f\u064a\u062f\u0629"),null){Facts=[new(T("Capacity","\u0627\u0644\u0633\u0639\u0629"),d.Capacity.ToString()),new(T("Zone","\u0627\u0644\u0645\u0646\u0637\u0642\u0629"),d.Zone=="quiet"?T("Quiet","\u0647\u0627\u062f\u0626\u0629"):T("Social","\u0627\u062c\u062a\u0645\u0627\u0639\u064a\u0629")),new(T("Hourly / daily","\u0627\u0644\u0633\u0627\u0639\u0629 / \u0627\u0644\u064a\u0648\u0645"),$"{p.Edit.HourlyPrice:0.00} / {p.Edit.DailyPrice:0.00} JOD"),new(T("Units after","\u0627\u0644\u0648\u062d\u062f\u0627\u062a \u0628\u0639\u062f \u0627\u0644\u0625\u0636\u0627\u0641\u0629"),(p.Units.Count+1).ToString())]});return P(r,d with{Version=p.Edit.Version,Count=p.Units.Count},true);}
            if(d.Version!=p.Edit.Version||d.Count!=p.Units.Count)return new(R(T("Inventory changed. Start again. Nothing added.","\u0627\u0644\u0645\u0633\u0627\u062d\u0629 \u062a\u063a\u064a\u0631\u062a. \u0627\u0628\u062f\u0623 \u0645\u0646 \u062c\u062f\u064a\u062f\u060c \u0645\u0627 \u0627\u0646\u0636\u0627\u0641 \u0634\u064a\u0621.")));
            form.Version=d.Version!;
            await inventory.SaveUnitAsync(account.Id,stamp,form,ct);
            var after=await inventory.LoadAsync(account.Id,stamp,null,null,1,d.SpaceId,ct);
            var unit=after.Units.SingleOrDefault(x=>x.Unit.Code==d.Code);
            if(unit is null||after.Selected?.Status!="draft"||unit.Unit.Capacity!=d.Capacity)return new(R(T("Save cannot be verified. Inspect inventory before retrying.","\u0645\u0627 \u062a\u0623\u0643\u062f \u0627\u0644\u062d\u0641\u0638. \u0631\u0627\u062c\u0639 \u0627\u0644\u0645\u062e\u0632\u0648\u0646 \u0642\u0628\u0644 \u0625\u0639\u0627\u062f\u0629 \u0627\u0644\u0637\u0644\u0628.")));
            var done=R(T($"Unit {d.Code} added successfully to {p.Selected.Name}. Workspace is a draft awaiting resubmission.",$"\u062a\u0645\u062a \u0625\u0636\u0627\u0641\u0629 {d.Code} \u0625\u0644\u0649 {p.Selected.Name}. \u0627\u0644\u0645\u0633\u0627\u062d\u0629 \u0645\u0633\u0648\u062f\u0629\u060c \u0644\u0627\u0632\u0645 \u062a\u0639\u064a\u062f \u0625\u0631\u0633\u0627\u0644\u0647\u0627 \u0644\u0644\u0645\u0631\u0627\u062c\u0639\u0629."),"action-result");done.Actions.Add(new(T("Open inventory","\u0641\u062a\u062d \u0627\u0644\u0645\u0633\u0627\u062d\u0629"),$"/Owners/Inventory?space={d.SpaceId}&step=2"));return new(done);
        }catch(Exception ex)when(ex is KeyNotFoundException or ValidationException or DbUpdateException or SqlException){return new(R(T("Workspace unavailable or changed. Review inventory. Nothing was confirmed by this message.","\u0627\u0644\u0645\u0633\u0627\u062d\u0629 \u063a\u064a\u0631 \u0645\u062a\u0627\u062d\u0629 \u0623\u0648 \u062a\u063a\u064a\u0631\u062a. \u0631\u0627\u062c\u0639 \u0627\u0644\u0645\u062e\u0632\u0648\u0646. \u0645\u0627 \u062a\u0623\u0643\u062f\u062a \u0627\u0644\u0639\u0645\u0644\u064a\u0629.")));}
    }
}
