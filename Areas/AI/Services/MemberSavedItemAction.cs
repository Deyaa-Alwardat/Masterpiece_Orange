using System.Data;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

// A member may change only their personal favorites, and only through SavedItemsService.
// A name search is never a write: exact/ambiguous targets must be reviewed by the member first.
internal static class MemberSavedItemAction
{
    private const string Kind = "member_saved_item";
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private const string ItemKindPattern = @"(?:the\s+)?(?<kind>workspaces?|spaces?|experts?|(?:ال)?مساح[هة]|(?:ال)?خبير)";
    private const string FavoriteWords = @"(?:my\s+)?(?:favou?rites|saved\s+items|shortlist)|(?:المفضل[هة]|مفضلتي|المحفوظات|قائم[هة]\s+المفضل[هة])";
    private const string SaveVerb = @"(?:save|bookmark|favou?rite|[ااأإ]حفظ(?:لي|ها|ه)?|حفظلي)";
    private const string AddVerb = @"(?:add|[اأإ]ضف(?:لي|ها|ه)?|ضيف(?:لي|ها|ه)?|ضف(?:لي|ها|ه)?|حط(?:لي|ها|ه)?|حطي(?:لي|ها|ه)?)";
    private const string RemoveVerb = @"(?:remove|delete|[اأإ]حذف(?:لي|ها|ه)?|حذفلي|شيل(?:لي|ها|ه)?|[اأإ]زل(?:لي|ها|ه)?)";
    private const string UnsaveVerb = @"(?:unsave|unbookmark|unfavou?rite)";
    private const string Polite = @"(?:(?:please|can you|could you|would you|i want to|i need to|ممكن|لو سمحت|من فضلك|بدي|بدّي|بدي منك|روح)\s+)*";

    private sealed record Command(string Operation, string ItemKind, string Target);
    private sealed class Choice
    {
        public int Id { get; init; }
        public string Name { get; init; } = "";
        public string Context { get; init; } = "";
        public string? City { get; init; }
        public bool Saved { get; init; }
    }
    private sealed record State(string Operation, string ItemKind, int? Id = null, string? Name = null, string? Context = null);

    private static string Clean(string q) => Regex.Replace(PlatformGuide.Clean(q).Replace('ة','ه').Replace('ى','ي'),
        @"[\u0660-\u0669\u06f0-\u06f9]", m => CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]).ToString(CultureInfo.InvariantCulture)).Trim();
    private static bool Has(string q, string pattern) => Regex.IsMatch(q, pattern, Options);
    private static bool SeparateTopic(string q) => Has(q, @"^(?:كيف|شو|وين|متي|كم|هل|لماذا|what|how|where|why|when|which|if|show|list|find|اخبرني|جيبلي|اعطيني|ورجيني|احجز|الغي|ادفع|cancel|book|pay)\b");
    private static bool IsExpert(string q) => Has(q, @"expert|خبير");
    private static string NormalizeKind(string q) => IsExpert(q) ? "experts" : "spaces";
    private static string Suffix(string direction) => @"\s+(?:" + direction + @")\s+(?:" + FavoriteWords + @")\s*[.!؟?]*$";
    private static Command? Parse(string prompt)
    {
        var q = prompt.Trim();
        if (SeparateTopic(Clean(q)) || Has(Clean(q), @"^(?:اذا|لو\s+(?:كان|بدي|فرضنا)|not|never|don.t|do not)\b")) return null;
        var m = Regex.Match(q, @"^" + Polite + @"(?<verb>" + SaveVerb + "|" + AddVerb + "|" + RemoveVerb + "|" + UnsaveVerb + @")\s+" + ItemKindPattern + @"(?:\s+(?<target>.*?))?\s*$", Options);
        if (!m.Success) return null;
        var verb = m.Groups["verb"].Value;
        var target = m.Groups["target"].Value.Trim();
        bool remove = Has(verb, @"^(?:" + RemoveVerb + "|" + UnsaveVerb + @")$");
        bool requireSuffix = Has(verb, @"^(?:" + AddVerb + "|" + RemoveVerb + @")$");
        var suffix = Suffix(remove ? @"from|من" : @"to|in|إلى|الى|ع|على|في|ل");
        // Joining ل directly to المفضلة is common in Arabic.
        var connected = remove ? @"(?!)" : @"\s+(?:ل(?:لمفضل[هة]|مفضلتي|لمحفوظات)|ب(?:ال|ل)?مفضل[هة]|بمفضلتي)\s*[.!؟?]*$";
        bool hasSuffix = Has(" " + target, suffix) || Has(" " + target, connected);
        if (requireSuffix && !hasSuffix) return null;
        if (hasSuffix)
        {
            target = Regex.Replace(" " + target, suffix, "", Options);
            target = Regex.Replace(target, connected, "", Options);
        }
        target = target.Trim(' ', '\t', '.', '!', '?', '؟', '"', '\'', '“', '”', '«', '»');
        target = Regex.Replace(target, @"^(?:اسمها|اسمه|الاسم|named|called)\s+", "", Options).Trim(' ', '"', '\'', '“', '”', '«', '»');
        // Jordanian users often join the preposition to the favorites noun ("بالمفضلة").
        // Remove only an explicit trailing favorites suffix, never part of the listing name.
        target = Regex.Replace(target, @"\s+(?:(?:\u0628\u0627\u0644|\u0641\u064a\s+\u0627\u0644|\u0627\u0644\u0649\s+\u0627\u0644|\u0625\u0644\u0649\s+\u0627\u0644|\u0645\u0646\s+\u0627\u0644|\u0639\u0644\u0649\s+\u0627\u0644)\u0645\u0641\u0636\u0644[\u0629\u0647]|\u0628\u0645\u0641\u0636\u0644\u0627\u062a\u064a)\s*$","",Options).Trim();
        if (target.Length > 120) return null;
        return new(remove ? "remove" : "save", NormalizeKind(m.Groups["kind"].Value), target);
    }
    internal static bool Matches(string prompt) => Parse(prompt) is not null;

    private static bool TryId(string target, out int id)
    {
        var m = Regex.Match(Clean(target), @"^(?:#\s*|id\s*[:#]?\s*|رقم\s*[:#]?\s*)?(?<id>\d{1,10})$", Options);
        return int.TryParse(m.Groups["id"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0;
    }
    private static string? Selection(string prompt, string kind)
    {
        // Context follow-up must explicitly name the object kind (or its numeric ID). Bare
        // greetings and other questions are not swallowed by a waiting favorites action.
        var q = prompt.Trim().TrimEnd('.', '!', '?', '؟');
        var m = Regex.Match(q, @"^(?:(?:select|choose|اختار|اختر)\s+)?" + ItemKindPattern + @"\s+(?<target>.+)$", Options);
        if (m.Success && NormalizeKind(m.Groups["kind"].Value) == kind && m.Groups["target"].Length <= 120)
            return m.Groups["target"].Value.Trim(' ', '"', '\'', '“', '”', '«', '»');
        if (TryId(q, out _)) return q;
        if(kind=="spaces" && q.Split(' ',StringSplitOptions.RemoveEmptyEntries).Length<=2 && MemberCostJourney.FindCity(q) is {} city) return city.Name;
        return null;
    }

    internal static async Task<AssistantActionResult?> HandleAsync(IServiceProvider services, User account, string stamp,
        AssistantRequest request, AssistantActionDraft? draft, bool confirmed, CancellationToken ct)
    {
        if (account.Role != "user") return null;
        var db = services.GetRequiredService<NexusDbContext>();
        var savedService = services.GetRequiredService<SavedItemsService>();
        bool ar = request.Language == "ar";
        string T(string en, string arabic) => ar ? arabic : en;
        AssistantReply Reply(string message, string kind = "clarification") => new()
        {
            Intent = Kind, Language = request.Language, Kind = kind, Message = message,
            Source = T("NEXUS published directory and your saved items", "دليل NEXUS المنشور ومفضلتك")
        };
        AssistantLink Favorites(string itemKind) => new(T("My saved items", "مفضلتي"), "/Users/Saved?kind=" + itemKind);
        AssistantLink Browse(string itemKind) => itemKind == "spaces"
            ? new(T("Browse workspaces", "تصفح المساحات"), "/Spaces/Spaces")
            : new(T("Browse experts", "تصفح الخبراء"), "/Home/Experts");
        AssistantLink Detail(string itemKind, int id) => itemKind == "spaces"
            ? new(T("Workspace details", "تفاصيل المساحة"), "/Spaces/Spaces/Details/" + id)
            : new(T("Expert profile", "ملف الخبير"), "/Home/Experts?expert=" + id);
        string Label(string itemKind, int id) => itemKind == "spaces"
            ? T("Workspace #", "مساحة رقم ") + id.ToString(CultureInfo.InvariantCulture)
            : T("Expert #", "خبير رقم ") + id.ToString(CultureInfo.InvariantCulture);
        AssistantActionResult Answer(string message, string itemKind, string kind = "clarification", State? keep = null)
        {
            var reply = Reply(message, kind);
            reply.Actions.Add(Favorites(itemKind));
            return new(reply, keep is null ? null : new AssistantActionDraft(Kind, JsonSerializer.Serialize(keep), Ready: false));
        }

        State? prior = null;
        if (draft?.Kind == Kind)
        {
            try { prior = JsonSerializer.Deserialize<State>(draft.Payload); }
            catch (JsonException) { /* Unreadable protected context cannot authorize a change. */ }
        }
        var command = Parse(request.Prompt);
        if (!confirmed && command is null && (prior is null || prior.ItemKind is not ("spaces" or "experts") ||
            Selection(request.Prompt, prior.ItemKind) is null))
            return null;
        if (confirmed && (draft?.Ready != true || prior is not { Id: > 0, Name: not null, Context: not null }
            || prior.Operation is not ("save" or "remove") || prior.ItemKind is not ("spaces" or "experts")))
            return Answer(T("There is no verified saved-item change to confirm.", "ما في تعديل مفضلة متحقق منه للتأكيد."), "spaces");

        // Fresh role/stamp checks. On confirm the same scoped SQL transaction holds these checks
        // through the existing member-only SavedItemsService mutation.
        var actor = account.Id;
        Task<bool> Authorized() => db.Users.AsNoTracking().AnyAsync(u => u.Id == actor &&
            u.Role == "user" && u.Status == "active" && u.SecurityStamp == stamp, ct);
        IQueryable<Choice> Directory(string itemKind) => itemKind == "spaces"
            ? new WorkspaceDirectoryService(db).Active.Select(s => new Choice
                { Id = s.Id, Name = s.Name, Context = s.Area + ", " + s.City, City=s.City,
                    Saved = db.FavoriteSpaces.Any(f => f.UserId == actor && f.SpaceId == s.Id) })
            : from e in db.Experts.AsNoTracking()
              join u in db.Users.AsNoTracking() on e.UserId equals u.Id
              where e.Status == "approved" && u.Role == "expert" && u.Status == "active"
              select new Choice { Id = e.Id, Name = u.Name, Context = e.Title, City=u.City,
                  Saved = db.FavoriteExperts.Any(f => f.UserId == actor && f.ExpertId == e.Id) };
        Task<bool> IsSaved(string itemKind, int id) => itemKind == "spaces"
            ? db.FavoriteSpaces.AsNoTracking().AnyAsync(f => f.UserId == actor && f.SpaceId == id, ct)
            : db.FavoriteExperts.AsNoTracking().AnyAsync(f => f.UserId == actor && f.ExpertId == id, ct);

        if (confirmed)
        {
            var state = prior!;
            int id = state.Id!.Value;
            bool desired = state.Operation == "save";
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            if (!await Authorized()) throw new UnauthorizedAccessException();
            var actual = await Directory(state.ItemKind).SingleOrDefaultAsync(c => c.Id == id, ct);
            if (actual is null || !string.Equals(actual.Name, state.Name, StringComparison.Ordinal) ||
                !string.Equals(actual.Context, state.Context, StringComparison.Ordinal))
                return Answer(T("The listing changed or is no longer published. Request a new preview; nothing was changed.",
                    "الصفحة تغيّرت أو لم تعد منشورة. اطلب معاينة جديدة؛ ما تم أي تعديل."), state.ItemKind);
            if (actual.Saved != desired)
            {
                bool ok = desired
                    ? await savedService.SaveAsync(actor, "user", state.ItemKind, id, ct, stamp)
                    : await savedService.RemoveAsync(actor, "user", state.ItemKind, id, ct, stamp);
                if (!ok || await IsSaved(state.ItemKind, id) != desired)
                    return Answer(T("The change could not be verified and was not committed. Please use your saved-items page.",
                        "ما قدرت أتحقق من التعديل وما تم اعتماده. افتح صفحة المفضلة."), state.ItemKind);
            }
            await tx.CommitAsync(ct);
            // The value was verified in the transaction, and committing succeeded. No account other
            // than the authenticated member was involved; the existing service is idempotent.
            var label = Label(state.ItemKind, id) + " · " + actual.Name;
            return Answer(desired
                ? T("Verified in your saved items: " + label + " is saved.", "تم التحقق من المفضلة: " + label + " محفوظة.")
                : T("Verified in your saved items: " + label + " is no longer saved.", "تم التحقق من المفضلة: " + label + " لم تعد محفوظة."),
                state.ItemKind, "account");
        }

        if (!await Authorized()) throw new UnauthorizedAccessException();
        var requested = command ?? new Command(prior!.Operation, prior.ItemKind, Selection(request.Prompt, prior.ItemKind)!);
        if (requested.Operation is not ("save" or "remove") || requested.ItemKind is not ("spaces" or "experts")) return null;
        State waiting = new(requested.Operation, requested.ItemKind);
        var cityFilter = requested.ItemKind=="spaces" && requested.Target.Split(' ',StringSplitOptions.RemoveEmptyEntries).Length<=2
            ? MemberCostJourney.FindCity(requested.Target)?.Name : null;
        if (string.IsNullOrWhiteSpace(requested.Target) || cityFilter is not null)
        {
            var query=Directory(requested.ItemKind);
            if(requested.Operation=="remove")query=query.Where(c=>c.Saved);
            if(cityFilter is not null)query=query.Where(c=>c.City==cityFilter);
            var available=await query.OrderBy(c=>c.Saved).ThenBy(c=>c.Name).ThenBy(c=>c.Id).Take(7).ToListAsync(ct);
            var reply = Reply(available.Count==0
                ? T("No matching items are available for this favorites change.", "ما في عناصر مناسبة لهذا التعديل بالمفضلة.")
                : T("Choose one of the published items below. You can also enter its exact name or city.", "اختاري من الخيارات المنشورة هون. وبتقدري تكتبي الاسم أو المحافظة لتضييق البحث."));
            foreach(var item in available.Take(6))
            {
                var label=Label(requested.ItemKind,item.Id);
                reply.Cards.Add(new(item.Name,item.Context,label,null){Facts=[new(T("Favorites","المفضلة"),item.Saved?T("Already saved","محفوظة مسبقاً"):T("Not saved yet","غير محفوظة"))]});
                reply.Suggestions.Add(label);
            }
            reply.Actions.Add(Browse(requested.ItemKind)); reply.Actions.Add(Favorites(requested.ItemKind));
            return new(reply,new AssistantActionDraft(Kind,JsonSerializer.Serialize(waiting),Ready:false));
        }

        var directory = Directory(requested.ItemKind);
        bool exact = true;
        List<Choice> choices;
        if (TryId(requested.Target, out var targetId))
            choices = await directory.Where(i => i.Id == targetId).Take(2).ToListAsync(ct);
        else
        {
            string name = requested.Target.Trim();
            choices = await directory.Where(i => i.Name == name).OrderBy(i => i.Id).Take(7).ToListAsync(ct);
            if (choices.Count == 0 && name.Length >= 2)
            {
                exact = false;
                choices = await directory.Where(i => i.Name.Contains(name)).OrderBy(i => i.Name).ThenBy(i => i.Id).Take(7).ToListAsync(ct);
            }
        }
        if (choices.Count == 0)
        {
            var reply = Reply(T("No published listing matches that name or ID. Check the directory or select an item from your saved-items page. Nothing was changed.",
                "ما لقيت صفحة منشورة تطابق الاسم أو الرقم. راجع الدليل أو اختار العنصر من صفحة المفضلة. ما تم تعديل أي شيء."));
            reply.Actions.Add(Browse(requested.ItemKind)); reply.Actions.Add(Favorites(requested.ItemKind));
            return new(reply, new AssistantActionDraft(Kind, JsonSerializer.Serialize(waiting), Ready: false));
        }
        if (!exact || choices.Count != 1)
        {
            var reply = Reply(T("Select the exact published item by its number. I will not guess from similar names. Nothing was changed.",
                "اختار العنصر المنشور بالضبط عن طريق رقمه. ما رح أخمّن من الأسماء المتشابهة. ما تم تعديل أي شيء."));
            foreach (var item in choices.Take(6))
            {
                var label = Label(requested.ItemKind, item.Id);
                reply.Cards.Add(new(item.Name, label + " · " + item.Context,
                    item.Saved ? T("Saved", "محفوظ بالمفضلة") : T("Not saved", "مش محفوظ بالمفضلة"),
                    Detail(requested.ItemKind, item.Id)));
                reply.Suggestions.Add(label);
            }
            if (choices.Count > 6) reply.Steps.Add(T("More matching listings exist; narrow the name or browse the directory.", "في نتائج إضافية؛ حدّد الاسم أكثر أو افتح الدليل."));
            reply.Actions.Add(Browse(requested.ItemKind)); reply.Actions.Add(Favorites(requested.ItemKind));
            return new(reply, new AssistantActionDraft(Kind, JsonSerializer.Serialize(waiting), Ready: false));
        }

        var selected = choices[0];
        bool shouldSave = requested.Operation == "save";
        var title = Label(requested.ItemKind, selected.Id) + " · " + selected.Name;
        if (selected.Saved == shouldSave)
            return Answer(shouldSave
                ? T(title + " is already in your saved items. No duplicate was added.", title + " موجود أصلاً بالمفضلة. ما ضفت نسخة مكررة.")
                : T(title + " is not in your saved items. No change was needed.", title + " مش موجود بالمفضلة. ما احتجنا تعديل."),
                requested.ItemKind, "account");

        var preview = Reply(shouldSave
            ? T("Review before saving: " + title + ". Add it to your personal favorites? Nothing has changed yet.",
                "راجع قبل الحفظ: " + title + ". أضيفه لمفضلتك الشخصية؟ لسه ما تم أي تعديل.")
            : T("Review before removing: " + title + ". Remove it from your personal favorites? This does not delete the listing or cancel a booking. Nothing has changed yet.",
                "راجع قبل الإزالة: " + title + ". أشيله من مفضلتك الشخصية؟ هذا لا يحذف الصفحة ولا يلغي حجز. لسه ما تم أي تعديل."));
        preview.Cards.Add(new(selected.Name, Label(requested.ItemKind, selected.Id) + " · " + selected.Context,
            shouldSave ? T("Add to favorites", "إضافة للمفضلة") : T("Remove from favorites", "إزالة من المفضلة"),
            Detail(requested.ItemKind, selected.Id)));
        preview.Suggestions.Add(T("Confirm action", "تأكيد التنفيذ"));
        preview.Suggestions.Add(T("Cancel action", "إلغاء التنفيذ"));
        preview.Actions.Add(Favorites(requested.ItemKind));
        var prepared = waiting with { Id = selected.Id, Name = selected.Name, Context = selected.Context };
        return new(preview, new AssistantActionDraft(Kind, JsonSerializer.Serialize(prepared)));
    }
}

