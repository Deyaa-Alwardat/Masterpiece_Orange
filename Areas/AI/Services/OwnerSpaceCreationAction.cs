using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Owners.Services;
using NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;
internal static class OwnerSpaceCreationAction
{
    const string Kind="owner_space_create", SubmitKind="owner_space_submit";
    private sealed record Draft(int Step,OwnerSpaceEdit Form,OwnerUnitBatch Units,int Hall=0);
    private sealed record Submission(int Id,string Version);
    static bool Has(string s,string pattern)=>Regex.IsMatch(s,pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));
    static string Q(string s)=>PlatformGuide.Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(s)).Replace('\u0629','\u0647').Trim(' ','?','\u061f','!','.');
    internal static bool Matches(string p)=>Has(Q(p),@"^(?:(?:\u0628\u062f\u064a|\u0628\u062f\u0646\u0627|\u0645\u0645\u0643\u0646|\u0644\u0648 \u0633\u0645\u062d\u062a|please|i want to|i want you to)\s+)?(?:(?:\u0627\u0646\u0634(?:\u0626|\u0621|\u0627|\u064a)|\u062a\u0646\u0634(?:\u0626|\u0621|\u064a)|\u0627\u0646\u0634\u0627\u0621|\u0627\u0639\u0645\u0644|\u062a\u0639\u0645\u0644|\u0633\u0648\u064a|\u062a\u0633\u0648\u064a|\u0636\u064a\u0641|\u0627\u0636\u064a\u0641|\u062a\u0636\u064a\u0641|\u062c\u0647\u0632|\u062a\u062c\u0647\u0632)(?:\s*\u0644\u064a|\u0644\u0646\u0627|\u064a)?|create|add|set up|draft|make)\s+(?:a\s+|new\s+)?(?:\u0645\u0633\u0627\u062d\u0647|\u0633\u0628\u064a\u0633|workspace|space)(?:\s+(?:\u062c\u062f\u064a\u062f\u0647|new))?$")||Has(Q(p),@"^(?:\u0628\u062f\u064a|\u0628\u062f\u0646\u0627)\s+(?:\u0645\u0633\u0627\u062d\u0647|\u0633\u0628\u064a\u0633)\s+\u062c\u062f\u064a\u062f\u0647$");
    internal static bool MatchesSubmit(string p)=>Has(Q(p),@"^(?:(?:\u0628\u062f\u064a|\u0645\u0645\u0643\u0646|please)\s+)?(?:\u0627\u0631\u0633\u0644|\u0627\u0628\u0639\u062b|\u0642\u062f\u0645|\u0627\u0631\u0633\u0644\u064a|\u0627\u0628\u0639\u062b\u0644\u064a|submit|send)\s+(?:\u0627\u0644\u0645\u0633\u0627\u062d\u0647|\u0645\u0633\u0627\u062d\u0647|workspace|space)\s+(?:#|w-)?\d+(?:\s+(?:\u0644+\u0645\u0631\u0627\u062c\u0639\u0647|\u0644+\u0627\u062f\u0645\u0646|for review))?$");
    static string Digits(string q)=>Regex.Replace(q.Replace('\u066b','.').Replace('\u060c',','),@"[\u0660-\u0669\u06f0-\u06f9]",m=>CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]).ToString(CultureInfo.InvariantCulture));
    static bool Int(string s,int min,int max,out int x)=>int.TryParse(Digits(s),NumberStyles.None,CultureInfo.InvariantCulture,out x)&&x>=min&&x<=max;
    static bool Price(string s,decimal min,out decimal x)=>decimal.TryParse(Digits(s),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out x)&&x>=min&&x<=100000&&decimal.Round(x,2)==x;
    static bool Text(string s,int min,int max)=>s.Length>=min&&s.Length<=max&&!s.Any(char.IsControl);
    static int Next(Draft d){int n=d.Step+1;if(n==12&&d.Units.PrivateRooms==0)n++;if(n==13&&d.Units.TeamRooms==0)n++;return n;}
    internal static async Task<AssistantActionResult> HandleAsync(IServiceProvider services,User account,string stamp,AssistantRequest request,AssistantActionDraft? prior,bool confirmed,CancellationToken ct,bool repeatStep=false)
    {
        bool ar=request.Language=="ar";string T(string e,string a)=>ar?a:e;
        AssistantReply R(string s,string k="clarification")=>new(){Intent="action",Kind=k,Language=request.Language,Source="NEXUS",Message=s};
        AssistantActionResult P(AssistantReply r,Draft d,bool ready=false)=>new(r,new AssistantActionDraft(Kind,JsonSerializer.Serialize(d),ready));
        var inventory=services.GetRequiredService<OwnerInventoryService>();
        if(account.Role!="owner")return new(R(T("Owner account required.","\u0644\u0627\u0632\u0645 \u062d\u0633\u0627\u0628 \u0635\u0627\u062d\u0628 \u0645\u0633\u0627\u062d\u0629.")));
        Draft d;try{d=prior?.Kind==Kind?JsonSerializer.Deserialize<Draft>(prior.Payload)??throw new JsonException():new(1,new(),new(){SpaceId=1,Version="draft",UseTotals=true});}catch(JsonException){return new(R(T("Draft expired. Start again.","\u0627\u0644\u0645\u0633\u0648\u062f\u0629 \u0627\u0646\u062a\u0647\u062a. \u0627\u0628\u062f\u0623 \u0645\u0646 \u062c\u062f\u064a\u062f.")));}
        bool bad=false;var raw=request.Prompt.Trim();var f=d.Form;var u=d.Units;
        if(!confirmed&&!repeatStep&&prior?.Kind==Kind&&!Matches(raw)&&d.Step<=16)
        {
            var q=Q(raw);
            if(raw.EndsWith('?')||raw.EndsWith('\u061f')||Has(q,@"^(?:\u0634\u0648|\u0643\u064a\u0641|\u0644\u064a\u0634|\u0648\u064a\u0646|what|how|why|where|show|list)\s+"))bad=true;
            else switch(d.Step){
                case 1:if(Text(raw,2,120))f.Name=raw;else bad=true;break;
                case 2:var city=MemberCostJourney.FindCity(raw);if(city!=null)f.City=city.Name;else bad=true;break;
                case 3:if(Text(raw,2,80))f.Area=raw;else bad=true;break;
                case 4:if(Text(raw,2,200))f.Address=raw;else bad=true;break;
                case 5:if(WorkspaceLocation.TryParse(raw,out var pin)&&pin!=null)f.MapLocation=pin.Value.Text;else bad=true;break;
                case 6:if(Text(raw,2,500))f.Description=raw;else bad=true;break;
                case 7:if(Price(raw,.5m,out var hour))f.HourlyPrice=hour;else bad=true;break;
                case 8:if(Price(raw,1m,out var day))f.DailyPrice=day;else bad=true;break;
                case 9:var h=Digits(raw).Split('-',StringSplitOptions.TrimEntries);
                    if(h.Length==2&&TimeOnly.TryParseExact(h[0],["H:mm","HH:mm"],CultureInfo.InvariantCulture,DateTimeStyles.None,out var op)&&TimeOnly.TryParseExact(h[1],["H:mm","HH:mm"],CultureInfo.InvariantCulture,DateTimeStyles.None,out var cl)&&op<cl){f.Opens=op;f.Closes=cl;}else bad=true;break;
                case 10:if(q is "instant" or "instant booking" or "\u0641\u0648\u0631\u064a" or "\u062d\u062c\u0632 \u0641\u0648\u0631\u064a")f.InstantApproval=true;else if(q is "manual" or "approval" or "\u0645\u0648\u0627\u0641\u0642\u0647" or "\u064a\u062f\u0648\u064a" or "\u0645\u0648\u0627\u0641\u0642\u0647 \u064a\u062f\u0648\u064a\u0647")f.InstantApproval=false;else bad=true;break;
                case 11:var a=Digits(raw).Split(',',StringSplitOptions.TrimEntries);
                    if(a.Length==3&&Int(a[0],0,200,out var ds)&&Int(a[1],0,200,out var pr)&&Int(a[2],0,200,out var tr)&&ds+pr+tr<=200){u.Desks=ds;u.PrivateRooms=pr;u.TeamRooms=tr;}else bad=true;break;
                case 12:if(Int(raw,1,8,out var pc))u.PrivateCapacity=pc;else bad=true;break;
                case 13:if(Int(raw,2,30,out var tc))u.TeamCapacity=tc;else bad=true;break;
                case 14:if(Int(raw,0,100,out var hall)&&(hall==0||hall>30)&&u.Desks+u.PrivateRooms+u.TeamRooms+(hall>0?1:0) is >=1 and <=200)d=d with{Hall=hall};else bad=true;break;
                case 15:if(q is "quiet" or "\u0647\u0627\u062f\u0626" or "\u0647\u0627\u062f\u064a" or "\u0647\u0627\u062f\u0626\u0647")u.Zone="quiet";else if(q is "social" or "\u0627\u062c\u062a\u0645\u0627\u0639\u064a" or "\u062a\u0639\u0627\u0648\u0646\u064a" or "\u0627\u062c\u062a\u0645\u0627\u0639\u064a\u0647")u.Zone="social";else bad=true;break;
                case 16:var options=(await inventory.LoadAsync(account.Id,stamp,null,null,1,null,ct)).Addons;var chosen=new List<OwnerAddonEdit>();if(q is not ("0" or "none" or "\u0628\u062f\u0648\u0646" or "\u0644\u0627")){
                    foreach(var entry in Digits(raw).Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries)){var pair=entry.Split(':',StringSplitOptions.TrimEntries);if(pair.Length!=2||!Int(pair[0],1,int.MaxValue,out var id)||!Price(pair[1],0,out var cost)||!options.Any(x=>x.Id==id)||chosen.Any(x=>x.Id==id)){bad=true;break;}chosen.Add(new(){Id=id,Name=options.Single(x=>x.Id==id).Name,Enabled=true,Price=cost});}if(chosen.Count==0)bad=true;}if(!bad)f.Addons=chosen;break;
            }
            if(!bad)d=d with{Step=Next(d)};
        }
        if(d.Step<=16){
            if(confirmed)return new(R(T("Incomplete draft. Nothing saved.","\u0627\u0644\u0645\u0633\u0648\u062f\u0629 \u0646\u0627\u0642\u0635\u0629. \u0645\u0627 \u0627\u0646\u062d\u0641\u0638 \u0634\u064a\u0621.")));
            var question=d.Step switch{
                1=>T("What is the new workspace name?","\u0634\u0648 \u0627\u0633\u0645 \u0627\u0644\u0645\u0633\u0627\u062d\u0629 \u0627\u0644\u062c\u062f\u064a\u062f\u0629\u061f"),
                2=>T("Which governorate in Jordan?","\u0628\u0623\u064a \u0645\u062d\u0627\u0641\u0638\u0629 \u0628\u0627\u0644\u0623\u0631\u062f\u0646\u061f"),
                3=>T("Which neighbourhood?","\u0634\u0648 \u0627\u0644\u062d\u064a \u0623\u0648 \u0627\u0644\u0645\u0646\u0637\u0642\u0629\u061f"),
                4=>T("What is the exact street address?","\u0634\u0648 \u0627\u0644\u0639\u0646\u0648\u0627\u0646 \u0628\u0627\u0644\u062a\u0641\u0635\u064a\u0644\u061f"),
                5=>T("Paste the exact latitude, longitude or a full pinned map link.","\u0627\u0628\u0639\u062b \u0625\u062d\u062f\u0627\u062b\u064a\u0627\u062a \u0627\u0644\u0645\u0648\u0642\u0639: \u062e\u0637 \u0627\u0644\u0639\u0631\u0636\u060c \u062e\u0637 \u0627\u0644\u0637\u0648\u0644\u060c \u0623\u0648 \u0631\u0627\u0628\u0637 \u0627\u0644\u062e\u0631\u064a\u0637\u0629 \u0627\u0644\u0643\u0627\u0645\u0644 \u0648\u0641\u064a\u0647 \u0627\u0644\u0645\u0648\u0642\u0639 \u0627\u0644\u0645\u062d\u062f\u062f."),
                6=>T("Write a short description (up to 500 characters).","\u0627\u0643\u062a\u0628 \u0648\u0635\u0641 \u0645\u062e\u062a\u0635\u0631 \u0644\u0644\u0645\u0633\u0627\u062d\u0629 (\u0644\u062d\u062f 500 \u062d\u0631\u0641)."),
                7=>T("Hourly price in JOD (minimum 0.50)?","\u0643\u0645 \u0633\u0639\u0631 \u0627\u0644\u0633\u0627\u0639\u0629 \u0628\u0627\u0644\u062f\u064a\u0646\u0627\u0631\u061f \u0627\u0644\u062d\u062f \u0627\u0644\u0623\u062f\u0646\u0649 0.50."),
                8=>T("Daily price in JOD (minimum 1)?","\u0643\u0645 \u0633\u0639\u0631 \u0627\u0644\u064a\u0648\u0645 \u0628\u0627\u0644\u062f\u064a\u0646\u0627\u0631\u061f \u0627\u0644\u062d\u062f \u0627\u0644\u0623\u062f\u0646\u0649 1."),
                9=>T("Opening-closing time, e.g. 09:00-18:00.","\u0645\u062a\u0649 \u0628\u062a\u0641\u062a\u062d \u0648\u0628\u062a\u0633\u0643\u0631\u061f \u0645\u062b\u0627\u0644 09:00-18:00 \u0628\u0646\u0641\u0633 \u0627\u0644\u064a\u0648\u0645."),
                10=>T("Instant booking or manual approval?","\u0628\u062f\u0643 \u0627\u0644\u062d\u062c\u0632 \u0641\u0648\u0631\u064a \u0648\u0644\u0627 \u0628\u0645\u0648\u0627\u0641\u0642\u062a\u0643\u061f"),
                11=>T("Numbers of desks, private rooms, meeting rooms, in order, e.g. 5, 1, 2. Use 0 for an absent type.","\u0643\u0645 \u0645\u0643\u062a\u0628 \u0641\u0631\u062f\u064a\u060c \u063a\u0631\u0641\u0629 \u062e\u0627\u0635\u0629\u060c \u0648\u063a\u0631\u0641\u0629 \u0627\u062c\u062a\u0645\u0627\u0639\u061f \u0628\u0627\u0644\u062a\u0631\u062a\u064a\u0628\u060c \u0645\u062b\u0627\u0644 5, 1, 2. \u0627\u0643\u062a\u0628 0 \u0644\u0644\u0646\u0648\u0639 \u0627\u0644\u0645\u0634 \u0645\u0648\u062c\u0648\u062f."),
                12=>T("Capacity per private room (1\u20138)?","\u0643\u0645 \u0634\u062e\u0635 \u0628\u062a\u0633\u0639 \u0643\u0644 \u063a\u0631\u0641\u0629 \u062e\u0627\u0635\u0629\u061f (1\u20138)"),
                13=>T("Capacity per meeting room (2\u201330)?","\u0643\u0645 \u0634\u062e\u0635 \u0628\u062a\u0633\u0639 \u0643\u0644 \u063a\u0631\u0641\u0629 \u0627\u062c\u062a\u0645\u0627\u0639\u061f (2\u201330)"),
                14=>T("Event hall capacity 31\u2013100, or 0. At least one unit required.","\u0643\u0645 \u0633\u0639\u0629 \u0642\u0627\u0639\u0629 \u0627\u0644\u0641\u0639\u0627\u0644\u064a\u0627\u062a\u061f (31\u2013100) \u0623\u0648 0 \u0625\u0630\u0627 \u0645\u0627 \u0641\u064a \u0642\u0627\u0639\u0629. \u0644\u0627\u0632\u0645 \u064a\u0643\u0648\u0646 \u0639\u0646\u062f\u0643 \u0648\u062d\u062f\u0629 \u0648\u0627\u062d\u062f\u0629 \u0639\u0644\u0649 \u0627\u0644\u0623\u0642\u0644."),
                15=>T("Standard room/desk zone: quiet or social?","\u0646\u0648\u0639 \u0645\u0646\u0637\u0642\u0629 \u0627\u0644\u0645\u0643\u0627\u062a\u0628 \u0648\u0627\u0644\u063a\u0631\u0641: \u0647\u0627\u062f\u0626\u0629 \u0648\u0644\u0627 \u0627\u062c\u062a\u0645\u0627\u0639\u064a\u0629\u061f"),
                _=>T("Optional extra services: type service ID:price pairs separated by commas, or 0 for none.","\u0627\u0644\u062e\u062f\u0645\u0627\u062a \u0627\u0644\u0625\u0636\u0627\u0641\u064a\u0629 \u0627\u062e\u062a\u064a\u0627\u0631\u064a\u0629. \u0627\u0643\u062a\u0628 \u0631\u0642\u0645 \u0627\u0644\u062e\u062f\u0645\u0629:\u0627\u0644\u0633\u0639\u0631\u060c \u0648\u0627\u0641\u0635\u0644 \u0628\u064a\u0646\u0647\u0645 \u0628\u0641\u0627\u0635\u0644\u0629\u060c \u0623\u0648 0 \u0628\u062f\u0648\u0646 \u062e\u062f\u0645\u0627\u062a.")
            };
            var r=R((bad?T("Invalid value. ","\u0627\u0644\u0642\u064a\u0645\u0629 \u063a\u064a\u0631 \u0635\u0627\u0644\u062d\u0629. "):"")+T($"Step {d.Step}: ","\u0627\u0644\u062e\u0637\u0648\u0629 "+d.Step+": ")+question+T(" Nothing created yet."," \u0644\u0633\u0647 \u0645\u0627 \u0627\u0646\u0634\u0623\u062a \u0627\u0644\u0645\u0633\u0627\u062d\u0629."));
            if(d.Step==2)r.Suggestions=ar?["\u0639\u0645\u0627\u0646","\u0625\u0631\u0628\u062f","\u0627\u0644\u0632\u0631\u0642\u0627\u0621"]:["Amman","Irbid","Zarqa"];
            if(d.Step==10)r.Suggestions=ar?["\u0641\u0648\u0631\u064a","\u0645\u0648\u0627\u0641\u0642\u0629 \u064a\u062f\u0648\u064a\u0629"]:["instant","manual"];
            if(d.Step==14)r.Suggestions=["0"];
            if(d.Step==15)r.Suggestions=ar?["\u0647\u0627\u062f\u0626\u0629","\u0627\u062c\u062a\u0645\u0627\u0639\u064a\u0629"]:["quiet","social"];
            if(d.Step==16){r.Suggestions=["0"];foreach(var x in (await inventory.LoadAsync(account.Id,stamp,null,null,1,null,ct)).Addons)r.Cards.Add(new(x.Name,T("Enter price in JOD","\u062d\u062f\u062f \u0627\u0644\u0633\u0639\u0631 \u0628\u0627\u0644\u062f\u064a\u0646\u0627\u0631"),x.Id.ToString(),null));}
            if(d.Step==2){r.InputKind="select";r.InputOptions=NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels.JordanGovernorates.All.Select(g=>new AssistantFact(MemberCostJourney.CityLabel(g,ar),g.Name)).ToList();}
            if(d.Step==5){r.InputKind="map";r.InputContext=f.City;}
            if(d.Step is 7 or 8){r.InputKind="decimal";r.InputContext=d.Step==8?"daily":"hourly";}
            if(d.Step==9)r.InputKind="hours";
            if(d.Step==10){r.InputKind="select";r.InputOptions=[new(T("Instant booking","\u062d\u062c\u0632 \u0641\u0648\u0631\u064a"),"instant"),new(T("Manual approval","\u0645\u0648\u0627\u0641\u0642\u0629 \u064a\u062f\u0648\u064a\u0629"),"manual")];}
            if(d.Step==11)r.InputKind="units";
            if(d.Step is 12 or 13 or 14){r.InputKind="select";var numbers=d.Step==12?Enumerable.Range(1,8):d.Step==13?Enumerable.Range(2,29):new[]{0}.Concat(Enumerable.Range(31,70));r.InputOptions=numbers.Select(x=>new AssistantFact(x==0?T("No hall","\u0628\u062f\u0648\u0646 \u0642\u0627\u0639\u0629"):x.ToString(),x.ToString())).ToList();}
            if(d.Step==15){r.InputKind="select";r.InputOptions=[new(T("Quiet","\u0647\u0627\u062f\u0626\u0629"),"quiet"),new(T("Social","\u0627\u062c\u062a\u0645\u0627\u0639\u064a\u0629"),"social")];}
            if(d.Step==16){r.InputKind="addons";r.InputOptions=(await inventory.LoadAsync(account.Id,stamp,null,null,1,null,ct)).Addons.Select(x=>new AssistantFact(x.Name,x.Id.ToString())).ToList();r.Cards.Clear();}
            return P(r,d);
        }
        try{
            Validator.ValidateObject(f,new(f),true);Validator.ValidateObject(u,new(u),true);
            if(!confirmed){
                f.CreateToken=(await inventory.LoadAsync(account.Id,stamp,null,null,1,null,ct)).Edit.CreateToken;
                var r=R(T("Confirm to create a real workspace draft and its units. Upload a cover photo before sending for admin review.","\u0631\u0627\u062c\u0639 \u0627\u0644\u0628\u064a\u0627\u0646\u0627\u062a. \u0628\u0627\u0644\u062a\u0623\u0643\u064a\u062f \u0631\u062d \u062a\u0646\u0634\u0626 \u0627\u0644\u0645\u0633\u0627\u062d\u0629 \u0648\u0648\u062d\u062f\u0627\u062a\u0647\u0627 \u0643\u0645\u0633\u0648\u062f\u0629 \u062d\u0642\u064a\u0642\u064a\u0629. \u0644\u0627\u0632\u0645 \u062a\u0631\u0641\u0639 \u0635\u0648\u0631\u0629 \u0627\u0644\u063a\u0644\u0627\u0641 \u0642\u0628\u0644 \u0625\u0631\u0633\u0627\u0644\u0647\u0627 \u0644\u0644\u0623\u062f\u0645\u0646."),"action-preview");
                r.Cards.Add(new(f.Name,f.Description??"",T("Workspace draft","\u0645\u0633\u0648\u062f\u0629 \u0645\u0633\u0627\u062d\u0629"),null){Facts=[
                    new(T("Location","\u0627\u0644\u0645\u0648\u0642\u0639"),$"{f.City} \u00b7 {f.Area} \u00b7 {f.Address}"),new(T("Map pin","\u0625\u062d\u062f\u0627\u062b\u064a\u0627\u062a"),f.MapLocation!),new(T("Hourly / daily","\u0627\u0644\u0633\u0627\u0639\u0629 / \u0627\u0644\u064a\u0648\u0645"),$"{f.HourlyPrice:0.00} / {f.DailyPrice:0.00} JOD"),new(T("Hours","\u0633\u0627\u0639\u0627\u062a \u0627\u0644\u0639\u0645\u0644"),$"{f.Opens:HH:mm}\u2013{f.Closes:HH:mm}"),new(T("Booking","\u0627\u0644\u062d\u062c\u0632"),f.InstantApproval?T("Instant","\u0641\u0648\u0631\u064a"):T("Manual","\u0645\u0648\u0627\u0641\u0642\u0629 \u064a\u062f\u0648\u064a\u0629")),new(T("Desks","\u0627\u0644\u0645\u0643\u0627\u062a\u0628"),u.Desks.ToString()),new(T("Private rooms / capacity","\u063a\u0631\u0641 \u062e\u0627\u0635\u0629 / \u0627\u0644\u0633\u0639\u0629"),$"{u.PrivateRooms} / {u.PrivateCapacity}"),new(T("Meeting rooms / capacity","\u063a\u0631\u0641 \u0627\u062c\u062a\u0645\u0627\u0639 / \u0627\u0644\u0633\u0639\u0629"),$"{u.TeamRooms} / {u.TeamCapacity}"),new(T("Event hall capacity","\u0633\u0639\u0629 \u0627\u0644\u0642\u0627\u0639\u0629"),d.Hall.ToString()),new(T("Zone","\u0627\u0644\u0645\u0646\u0637\u0642\u0629"),u.Zone),new(T("Services","\u0627\u0644\u062e\u062f\u0645\u0627\u062a"),f.Addons.Count==0?T("None","\u0628\u062f\u0648\u0646"):string.Join(", ",f.Addons.Select(x=>$"{x.Name}: {x.Price:0.00} JOD")))]});
                return P(r,d,true);
            }
            var id=await inventory.SaveSpaceAsync(account.Id,stamp,f,ct,u,d.Hall);
            var page=await inventory.LoadAsync(account.Id,stamp,null,null,1,id,ct);var count=u.Desks+u.PrivateRooms+u.TeamRooms+(d.Hall>0?1:0);
            if(page.Selected?.Status!="draft"||page.Units.Count!=count)return new(R(T($"Workspace #{id} saved, but not fully verified. Review inventory.",$"\u0627\u0646\u062d\u0641\u0638\u062a \u0627\u0644\u0645\u0633\u0627\u062d\u0629 #{id} \u0628\u0633 \u0645\u0627 \u0642\u062f\u0631\u062a \u0623\u062a\u0623\u0643\u062f \u0645\u0646 \u0643\u0644 \u0627\u0644\u0648\u062d\u062f\u0627\u062a. \u0631\u0627\u062c\u0639 \u0627\u0644\u0645\u0633\u0627\u062d\u0627\u062a.")));
            var done=R(T($"Workspace #{id} ({page.Selected.Name}) and {count} units created. Still a draft; upload the cover photo before admin review.",$"\u062a\u0645 \u0625\u0646\u0634\u0627\u0621 \u0627\u0644\u0645\u0633\u0627\u062d\u0629 #{id} ({page.Selected.Name}) \u0645\u0639 {count} \u0648\u062d\u062f\u0629. \u062d\u0627\u0644\u064a\u0627\u064b \u0645\u0633\u0648\u062f\u0629\u060c \u0645\u0634 \u0645\u0646\u0634\u0648\u0631\u0629. \u0627\u0631\u0641\u0639 \u0635\u0648\u0631\u0629 \u0627\u0644\u063a\u0644\u0627\u0641 \u0642\u0628\u0644 \u0645\u0631\u0627\u062c\u0639\u0629 \u0627\u0644\u0623\u062f\u0645\u0646."),"action-result");
            done.Actions.Add(new(T("Upload cover photo","\u0631\u0641\u0639 \u0635\u0648\u0631\u0629 \u0627\u0644\u063a\u0644\u0627\u0641"),$"/Owners/Inventory?space={id}&step=3"));
            done.Suggestions=[T($"Submit workspace {id}",$"\u0627\u0631\u0633\u0644 \u0627\u0644\u0645\u0633\u0627\u062d\u0629 {id} \u0644+\u0645\u0631\u0627\u062c\u0639\u0629")];return new(done);
        }catch(Exception ex)when(ex is ValidationException or DbUpdateException or KeyNotFoundException or SqlException){return new(R(T("Creation could not be verified. Check inventory before retrying.","\u0645\u0627 \u0642\u062f\u0631\u062a \u0623\u062a\u0623\u0643\u062f \u0645\u0646 \u0625\u0646\u0634\u0627\u0621 \u0627\u0644\u0645\u0633\u0627\u062d\u0629. \u0631\u0627\u062c\u0639 \u0627\u0644\u0645\u0633\u0627\u062d\u0627\u062a \u0642\u0628\u0644 \u0625\u0639\u0627\u062f\u0629 \u0627\u0644\u0637\u0644\u0628.")));}
    }
    internal static async Task<AssistantActionResult> SubmitAsync(IServiceProvider services,User account,string stamp,AssistantRequest request,AssistantActionDraft? prior,bool confirmed,CancellationToken ct)
    {
        bool ar=request.Language=="ar";string T(string e,string a)=>ar?a:e;
        AssistantReply R(string s,string k="clarification")=>new(){Intent="action",Kind=k,Language=request.Language,Message=s,Source="NEXUS"};
        if(account.Role!="owner")return new(R(T("Owner account required.","\u0644\u0627\u0632\u0645 \u062d\u0633\u0627\u0628 \u0635\u0627\u062d\u0628 \u0645\u0633\u0627\u062d\u0629.")));
        var inventory=services.GetRequiredService<OwnerInventoryService>();
        try{
            var draft=confirmed&&prior?.Kind==SubmitKind?JsonSerializer.Deserialize<Submission>(prior.Payload):null;
            var m=Regex.Match(Digits(request.Prompt),@"\d+");int id=draft?.Id??(m.Success&&int.TryParse(m.Value,out var n)?n:0);
            if(id<=0)return new(R(T("Enter workspace ID.","\u0627\u0643\u062a\u0628 \u0631\u0642\u0645 \u0627\u0644\u0645\u0633\u0627\u062d\u0629.")));
            var page=await inventory.LoadAsync(account.Id,stamp,null,null,1,id,ct);
            if(page.Selected is null||page.RemovalLocked||page.Selected.Status is not ("draft" or "rejected"))return new(R(T("Workspace cannot be submitted from current status.","\u0627\u0644\u0645\u0633\u0627\u062d\u0629 \u0645\u0634 \u0642\u0627\u0628\u0644\u0629 \u0644\u0644\u0625\u0631\u0633\u0627\u0644 \u0628\u062d\u0627\u0644\u062a\u0647\u0627 \u0627\u0644\u062d\u0627\u0644\u064a\u0629.")));
            if(page.SetupIssues.Count>0){var r=R(T("Complete setup before sending to admin.","\u0643\u0645\u0644 \u0645\u062a\u0637\u0644\u0628\u0627\u062a \u0627\u0644\u0645\u0633\u0627\u062d\u0629 \u0642\u0628\u0644 \u0625\u0631\u0633\u0627\u0644\u0647\u0627 \u0644\u0644\u0623\u062f\u0645\u0646."));
                foreach(var i in page.SetupIssues)r.Cards.Add(new(T(i,i switch{WorkspaceSetupRules.CoverIssue=>"\u0623\u0636\u0641 \u0635\u0648\u0631\u0629 \u0627\u0644\u063a\u0644\u0627\u0641",WorkspaceSetupRules.UnitsIssue=>"\u0623\u0636\u0641 \u0648\u062d\u062f\u0629 \u0642\u0627\u0628\u0644\u0629 \u0644\u0644\u062d\u062c\u0632",WorkspaceSetupRules.PinIssue=>"\u062d\u062f\u062f \u0627\u0644\u0645\u0648\u0642\u0639",WorkspaceSetupRules.AddressIssue=>"\u0623\u0636\u0641 \u0627\u0644\u0639\u0646\u0648\u0627\u0646",WorkspaceSetupRules.DescriptionIssue=>"\u0623\u0636\u0641 \u0627\u0644\u0648\u0635\u0641",_=>"\u0623\u0643\u0645\u0644 \u062a\u0648\u0632\u064a\u0639 \u0627\u0644\u0648\u062d\u062f\u0627\u062a \u0639\u0644\u0649 \u0627\u0644\u0645\u062e\u0637\u0637"}),"",null,null));r.Actions.Add(new(T("Complete setup","\u0623\u0643\u0645\u0644 \u0625\u0639\u062f\u0627\u062f \u0627\u0644\u0645\u0633\u0627\u062d\u0629"),$"/Owners/Inventory?space={id}&step={page.MaxSetupStep}"));return new(r);}
            if(!confirmed)return new(R(T($"Send workspace #{id} ({page.Selected.Name}) to admin review?",$"\u062a\u0631\u0633\u0644 \u0627\u0644\u0645\u0633\u0627\u062d\u0629 #{id} ({page.Selected.Name}) \u0644\u0645\u0631\u0627\u062c\u0639\u0629 \u0627\u0644\u0623\u062f\u0645\u0646\u061f"),"action-preview"),new AssistantActionDraft(SubmitKind,JsonSerializer.Serialize(new Submission(id,page.Edit.Version!)),true));
            if(draft is null||draft.Version!=page.Edit.Version)return new(R(T("Workspace changed. Request a new preview.","\u062a\u063a\u064a\u0631\u062a \u0627\u0644\u0628\u064a\u0627\u0646\u0627\u062a. \u0627\u0637\u0644\u0628 \u0645\u0639\u0627\u064a\u0646\u0629 \u062c\u062f\u064a\u062f\u0629.")));
            await inventory.ChangeStateAsync(account.Id,stamp,new(){SpaceId=id,Version=draft.Version,Action="submit"},ct);
            var after=await inventory.LoadAsync(account.Id,stamp,null,null,1,id,ct);
            return new(R(after.Selected?.Status=="pending"?T($"Workspace #{id} awaiting admin approval.",$"\u062a\u0645 \u0625\u0631\u0633\u0627\u0644 \u0627\u0644\u0645\u0633\u0627\u062d\u0629 #{id} \u0648\u0647\u064a \u0628\u0627\u0646\u062a\u0638\u0627\u0631 \u0645\u0648\u0627\u0641\u0642\u0629 \u0627\u0644\u0623\u062f\u0645\u0646."):T("Submission not verified.","\u0645\u0627 \u0642\u062f\u0631\u062a \u0623\u062a\u0623\u0643\u062f \u0645\u0646 \u0627\u0644\u0625\u0631\u0633\u0627\u0644."),after.Selected?.Status=="pending"?"action-result":"clarification"));
        }catch(Exception ex)when(ex is KeyNotFoundException or ValidationException or DbUpdateException or SqlException or JsonException){return new(R(T("Workspace unavailable or changed. Check inventory.","\u0627\u0644\u0645\u0633\u0627\u062d\u0629 \u063a\u064a\u0631 \u0645\u062a\u0627\u062d\u0629 \u0623\u0648 \u062a\u063a\u064a\u0631\u062a. \u0631\u0627\u062c\u0639 \u0627\u0644\u0645\u0633\u0627\u062d\u0627\u062a.")));}
    }
}