using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Consultations.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

// Deliberately separate from the signed-in assistant. No account, payment or management
// services are available here. Guest state stores only public search selections, never messages.
public sealed class GuestAssistantService(NexusDbContext db, WorkspaceDirectoryService spaces,
    ExpertDirectoryService experts, AssistantConversation conversations)
{
    private const string GuestStamp = "nexus-public-search-v1";
    private static bool Has(string text, string pattern) => Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture) + " JOD";

    public static bool IsOfferingsQuestion(string text)
    {
        var q = PlatformGuide.Clean(text).Replace('ة', 'ه').Replace('ى', 'ي');
        return Has(q, @"\b(?:what (?:does|can) (?:nexus|this (?:platform|site)) (?:offer|do|provide)|what (?:is nexus|can i do here|are your services)|what do you offer|platform services|tell me about nexus)\b|(?:شو|ايش|ماذا|ما الذي).{0,15}(?:بتقدم|بتقدّم|تقدم|بتوفر|بتعمل|بقدر اعمل|فيها).{0,20}(?:منصه|نيكسس|nexus|الموقع)|(?:شو|ايش).{0,8}(?:هالمنصه|هاي المنصه).{0,18}(?:بتقدم|بتوفر|بتعمل)|شو (?:هو |هي )?(?:نيكسس|nexus)|شو بتقدم(?:وا)?[؟?!. ]*$|احكيلي عن المنصه|شو خدمات المنصه");
    }

    public static bool IsPublicContinuation(string text)
    {
        if (IsPublicFaq(text)) return true;
        if (IsAccountQuestion(text)) return false;
        var q = PlatformGuide.Clean(text).Replace('ة', 'ه').Replace('ى', 'ي').Trim(' ', '.', '!', '?', '؟');
        return IsOfferingsQuestion(text) || (RegistrationRole(q) is not null && q.Length <= 35) || MemberCostJourney.FindCity(text) is not null ||
            MemberExpertJourney.KnownSpecialty(text) is not null || MemberPlanChat.MentionedDate(text).HasValue ||
            Has(q, @"^(?:[123١٢٣]|الاول|الاولي|الثاني|الثانيه|الثالث|الثالثه|first|second|third)$|\b(?:workspace|rooms?|desks?|expert|services?|price|cost|availability|when|address|how to book)\b|مساح|غرف|مكتب|خبير|خبراء|خدمات|اسعار|السعر|كم حق|قديش|بكم|وين|موقع|مواعيد|متاح|كيف احجز|كيف الحجز");
    }

    private static bool IsAccountQuestion(string text) => Has(PlatformGuide.Clean(text), @"\b(?:my (?:account|wallet|payment|payments|bookings?|sessions?|balance|invoice|report|profile|messages)|delete account|password|payment history|payouts?|earnings|platform revenue)\b|حجوزاتي|حجزي|جلساتي|محفظتي|رصيدي|دفعاتي|فاتورتي|فواتيري|تقريري|حسابي|رسائلي|دفعت|ارباح|ادمن|باسورد|كلمه السر");
 
    private static string? FaqTopic(string text)
    {
        var s = PlatformGuide.Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(text)).Replace('ة','ه').Replace('ى','ي');
        s = Regex.Replace(s, @"\s+", " ").Trim();
        if (Has(s, @"\b(?:contact support|contact (?:the )?(?:team|admin|administration|nexus)|support email|how (?:do|can) i reach (?:you|support))\b|كيف.{0,16}(?:اتواصل|اتصل|اوصل).{0,15}(?:الاداره|الدعم|نيكسس|معكم)|(?:تواصل|اتواصل) مع (?:الاداره|الدعم)|ايميل (?:الاداره|الدعم)|كيف اتواصل")) return "contact";
        var online = Has(s, @"اون\s*لاين|عن بعد|\bonline\b");
        var inPerson = Has(s, @"اون\s*سايت|وجها لوجه|حضوري|بالموقع|بالمكان|لازم اروح|\bon[ -]?site\b|\bin[ -]?person\b");
        if ((online || inPerson) && !Has(s,@"^(?:بدي|اريد|حاب|حابه|دور|ابحث|رشح|اقترح|احجز|جهز|find|recommend|book|i want|i need)\b") && (online && inPerson ||
            Has(s, @"\b(?:book|booking|reserve|session|consultation|workspace|expert|desk|room)\b|احجز|الحجز|حجز|جلسه|استشار|خبير|مكتب|مساح|غرف")))
            return "booking_mode";
        if (Has(s, @"(?:[اب]?سجل(?:ت)?|تسجيل|اعمل)\s*(?:تسجيل\s*)?(?:ال)?دخول|\b(?:sign[\s-]?in|log[\s-]?in|login)\b"))
            return "login";
        // Treat login and account creation as distinct intents, with common colloquial modifiers,
        // spelling variants and platform references. Avoid interpreting session/booking requests as account creation.
        if (Has(s, @"(?:كيف|شلون|وين|بدي|ممكن|اريد|طريقة|خطوات).{0,22}(?:افوت|ادخل|الدخول|فوتني).{0,12}(?:(?:ع|عال|على|ل|الى|علي)?\s*(?:ال)?حسابي|حساب موجود)|\b(?:access my account|sign into my account|how (?:do|can) i log in)\b"))
            return "login";
        var registerVerb = Has(s, @"(?:^|[^\p{L}])(?:[ابن]?سجل(?:ني)?|التسجيل|تسجيل|انضم|انشاء|انشئ|افتح|اعمل|اسوي|انش. لي)(?!\p{L})|\b(?:register|sign[ -]?up)\b");
        var accountScope = Has(s, @"(?:حساب(?: جديد)?|اكاونت|اكونت|اكونت جديد|(?:ب(?:ال|ل)?|في\s+|ع(?:ال|لى)?\s*|بال|بل|بالـ)?منصه|(?:ب|في\s+|ع|على\s+)?الموقع|نيكسس|nexus)|\b(?:account|platform|website)\b");
        var howToRegister = Has(s, @"^(?:(?:شو|ايش|ما هي|ما|كيف|شلون|وين|طريقة|طريقه|خطوات|بدي|ممكن|حاب|حابه|اريد|حابب)\s+)*(?:(?:بقدر|بقدرش|بامكاني|اقدر|ممكن|فيني|بدي|بقدر اعمل|اقدر اعمل)\s+)*(?:[ابن]?سجل(?:ني)?|التسجيل|تسجيل|انضم)(?:\s+(?:جديد|من جديد))?[؟?!.\s]*$|\b(?:how (?:do|can) i register|how (?:do|can) i sign up)\b");
        var nonAccountObject = Has(s, @"(?:[ابن]?سجل(?:ني)?|التسجيل|تسجيل)\s+(?:في\s+)?(?:جلسه|موعد|حجز|فعاليه|ايفنت|حضور|دوره|ورشه)|\bregister\s+(?:for\s+)?(?:an?\s+)?(?:event|session|workshop|booking)\b");
        if (registerVerb && !nonAccountObject && (accountScope || howToRegister))
            return "requirements";
        if (RegistrationRole(s) is not null && Has(s, @"(?:اسجل|سجلني|تسجيل|انضم|اعمل حساب|افتح حساب|انش. حساب|register|sign up|create an account)")) return "requirements";
        if (Has(s, @"^(?:كيف|شلون|how)\s*(?:بقدر|بدي|ممكن|فيني|do i|can i)?\s*(?:احجز|أحجز|الحجز|book|reserve)\s*(?:مساحه|مكتب|غرفه|خبير|جلسه(?: مع خبير)?|a workspace|a room|a desk|an expert|a session)?[؟?!\.\s]*$")) return "booking_steps";
        if ((Has(s, @"(?:مطلوب|معلومات|بيانات|اوراق|لازم اعبي|وثائق)") &&
             Has(s, @"(?:اعمل حساب|افتح حساب|انش. حساب|اسجل حساب|حساب جديد|التسجيل|ريجستر|register|sign up)")) ||
            Has(s, @"^(?:شو|ايش|ما)\s+(?:هي\s+)?(?:ال)?(?:بيانات|معلومات)\s+(?:ال)?مطلوب"))
            return "requirements";
        if (Has(s, @"\b(?:how.*(?:sign in|log in)|login requirements|sign.in details|forgot my password)\b|كيف (?:اسجل|اعمل) دخول|كيف (?:افوت|ادخل) (?:عال|على )?حساب|مطلوب.{0,22}(?:لتسجيل الدخول|للدخول)|نسيت (?:كلمه السر|كلمه المرور|الباسورد)")) return "login";
        if (Has(s, @"\b(?:registration requirements|what (?:information|details|documents) (?:do i need|are required)|what do i need to (?:register|sign up)|how.*register (?:as|a))\b|شو (?:مطلوب|لازم|الاوراق|المعلومات|البيانات)|شو (?:بحتاج|بحتاج).{0,16}(?:اسجل|التسجيل)|متطلبات (?:فتح حساب|التسجيل|الخبير|الشركه|صاحب المساحه|العضو|اليوزر)|كيف اسجل (?:كخبير|كشركه|كصاحب مساحه)")) return "requirements";
        if (Has(s, @"\b(?:create an account|sign up|open an account|register for nexus)\b|اعمل حساب|انش. حساب|افتح حساب|حساب جديد")) return "requirements";
        return null;
    }

    public static bool IsPublicFaq(string text) => FaqTopic(text) is not null;

    private static string? RegistrationRole(string q)
    {
        var expert = Has(q, @"\b(?:expert|consultant)\b|خبير");
        var owner = Has(q, @"\b(?:space owner|owner)\b|صاحب المساح|صاحب مساح|مالك المساح|مالك مساح");
        var company = Has(q, @"\b(?:company|business)\b|شركه");
        var user = Has(q, @"\b(?:user|member|customer)\b|يوزر|عضو|\bمستخدم\b");
        if ((expert ? 1 : 0) + (owner ? 1 : 0) + (company ? 1 : 0) + (user ? 1 : 0) != 1) return null;
        return expert ? "expert" : owner ? "owner" : company ? "company" : "user";
    }

    private static string? RequestedFeature(string text)
    {
        var found=new List<string>();
        if (Has(text, @"\b(?:printing|printer|print)\b|طباع|برنتر")) found.Add("printing");
        if (Has(text, @"\b(?:coffee|espresso|cappuccino)\b|قهو|كابتشينو|اسبرسو")) found.Add("coffee");
        if (Has(text, @"\b(?:wi[ -]?fi|internet)\b|واي فاي|انترنت|نت سريع")) found.Add("wifi");
        if (Has(text, @"\b(?:parking|car park)\b|مواقف|مصف سيارات|باركنج|باركينج")) found.Add("parking");
        if (Has(text, @"\bprojector\b|بروجكتر|بروجيكتر|جهاز عرض")) found.Add("projector");
        if (Has(text, @"\b(?:water|mineral water)\b|مياه|مي مجاني|مي مجانيه|المي|المياه")) found.Add("water");
        return found.Count==0?null:string.Join(",",found);
    }

    private static bool MatchesFeature(string code, string label, string feature)
    {
        var s = PlatformGuide.Clean(code + " " + label).Replace('ة','ه');
        return feature switch
        {
            "printing" => Has(s, @"print|طباع"),
            "coffee" => Has(s, @"coffee|espresso|cappuccino|قهو"),
            "wifi" => Has(s, @"wi[ -]?fi|internet|واي فاي|انترنت"),
            "parking" => Has(s, @"parking|مواقف|باركنج"),
            "projector" => Has(s, @"projector|بروجكتر|جهاز عرض"),
            "water" => Has(s, @"bottled.water|water|مياه|مي مجاني"),
            _ => false
        };
    }

    public async Task<AssistantReply> AskAsync(AssistantRequest request, CancellationToken ct,bool honorSuppliedLanguage=false)
    {
        var prompt = request.Prompt.Trim();
        var q = PlatformGuide.Clean(prompt).Replace('ة', 'ه').Replace('ى', 'ي');
        var prior = conversations.Read(0, GuestStamp, "guest", request.Conversation);

        var requestedLanguage=AssistantConversation.RequestedLanguage(prompt);
        if(requestedLanguage is not null)
        {
            var languageReply=new AssistantReply {Intent=prior?.Intent??"guest_help",Kind="guidance",Source="NEXUS",Language=requestedLanguage,Message=requestedLanguage=="ar"?"\u062a\u0645\u0627\u0645\u060c \u0631\u062d \u0623\u0643\u0645\u0644 \u0645\u0639\u0643 \u0628\u0627\u0644\u0639\u0631\u0628\u064a.":"Sure, I will continue in English."};
            languageReply.Conversation=prior is not null?conversations.WithLanguage(prior,requestedLanguage):conversations.Create(0,GuestStamp,"guest",null,"",languageReply.Intent,[],null,null,null,language:requestedLanguage);
            return languageReply;
        }

        var ar=honorSuppliedLanguage?request.Language=="ar":Has(prompt,@"[\u0600-\u06ff]{2}") || (prior is not null?prior.Language=="ar":!Has(prompt,@"[A-Za-z]")&&request.Language=="ar");
        string T(string en, string arabic) => ar ? arabic : en;
        var r = new AssistantReply { Intent = "guest_help", Kind = "guidance", Language = ar ? "ar" : "en",
            Source = T("Published NEXUS information", "معلومات NEXUS المنشورة") };
        var city = MemberCostJourney.FindCity(prompt);
        var date = MemberPlanChat.MentionedDate(prompt);
        var known = MemberExpertJourney.KnownSpecialty(prompt);
        var specialty = known;
        var rememberedPeople = 0;
        var unitType = "any";
        var feature = RequestedFeature(q); var maxBudget=MemberWorkspaceRecommendation.Budget(prompt,false);
        int? spaceId = null;
        AssistantReply Done()
        {
            r.Conversation = conversations.Create(0, GuestStamp, "guest", null, "", r.Intent,
                [], date?.ToDateTime(TimeOnly.MinValue), city?.Name, spaceId, language: r.Language,
                recordReferences: [unitType, rememberedPeople.ToString(CultureInfo.InvariantCulture), specialty ?? "", feature ?? "",maxBudget?.ToString(CultureInfo.InvariantCulture)??""]);
            return r;
        }
        AssistantLink BrowseSpaces() => new(T("Browse spaces", "تصفح المساحات"), "/Spaces/Spaces");
        AssistantLink BrowseExperts() => new(T("Browse experts", "تصفح الخبراء"), "/Home/Experts");
        AssistantLink SignIn() => new(T("Sign in", "سجّل دخولك"), "/Users/Account/Login");

        if ((FaqTopic(prompt) ?? (prior?.Intent == "guest_registration" && RegistrationRole(q) is not null ? "requirements" : null)) is { } faq)
        {
            r.Intent = "guest_faq";
            if (faq == "booking_mode")
            {
                r.Message = T(
                    "You can make the reservation online through NEXUS. A desk or room is used in person at the workspace. Expert sessions can be online or in person, depending on which options the expert has available. Sign in to submit the booking.",
                    "بتقدري تحجزي من موقع NEXUS أونلاين. إذا حجزتي مكتب أو غرفة، بتروحي عالمساحة بالموعد. أما جلسة الخبير فممكن تكون أونلاين أو حضوري، حسب المواعيد والخيارات اللي مفعّلها الخبير. لتأكيد طلب الحجز لازم تسجّلي دخولك.");
                r.Suggestions = ar ? ["كيف أحجز مساحة؟", "بدي خبير", "كيف أسجّل دخول؟"]
                    : ["How do I book a workspace?", "Find an expert", "How do I sign in?"];
            }
            else if (faq == "booking_steps")
            {
                r.Message = T("Browse workspaces or experts, choose a suitable date, time and available option, then review price and details. Sign in to send the request; some reservations require provider approval before payment. You can explore as a guest, but the chat does not book or pay for you.",
                    "تصفحي المساحات أو الخبراء، اختاري الموعد والوقت والخيار المتاح، وبعدين راجعي السعر والتفاصيل. سجلي دخولك حتى ترسلي الطلب؛ بعض الحجوزات بدها موافقة مقدم الخدمة قبل الدفع. كزائر بتقدري تتصفحي، بس الشات ما بحجز أو بدفع عنك.");
                r.Actions = [new(T("Browse workspaces","تصفحي المساحات"),"/Spaces/Spaces"),new(T("Find an expert","ابحثي عن خبير"),"/Home/Experts"),SignIn()];
            }
            else if (faq == "contact")
            {
                r.Message = T("Open Contact us to reach the NEXUS team. Fill in your name, email, subject and message. The page opens a Gmail draft for you to review and send; the chat doesn't send it.",
                    "من صفحة تواصل معنا بتقدري توصلي لفريق NEXUS. اكتبي الاسم والإيميل والموضوع ورسالتك. الصفحة بتفتح مسودة على Gmail لتراجعيها وتبعتيها بنفسك؛ الشات ما ببعت الرسالة.");
                r.Actions = [new(T("Contact NEXUS", "تواصلي مع NEXUS"), "/Home/Contact")];
            }
            else if (faq == "login")
            {
                r.Message = T("Choose your account role on Sign in, then enter your registered email and password. Use Forgot password if needed. Never post your password or verification code in chat.",
                    "من صفحة تسجيل الدخول اختاري نوع حسابك، واكتبي الإيميل اللي سجلتي فيه وكلمة السر. إذا نسيتيها استخدمي «نسيت كلمة السر». لا تبعتي كلمة السر ولا كود التحقق بالشات.");
                r.Actions = [SignIn()];
                r.Suggestions = ar ? ["شو مطلوب لعمل حساب؟", "كيف أتواصل مع الإدارة؟"] : ["What information do I need?", "How do I contact support?"];
            }
            else
            {
                r.Intent = "guest_registration";
                string? role = RegistrationRole(q);
                var common = T(
                    "For all four account types: full name, an email you verify, and a password you enter twice. Use at least 8 characters with an English letter and a number. Do not send any of those details in chat.",
                    "مشترك بين الأربع أدوار: الاسم الكامل، إيميل بتأكديه بكود التحقق، وكلمة سر وتأكيدها. كلمة السر ٨ خانات على الأقل وفيها حرف إنجليزي ورقم. اكتبي البيانات بصفحة التسجيل، مش بالشات.");
                (string Title, string Details) Describe(string key) => key switch
                {
                    "expert" => (T("Expert","الخبير"), T("Professional title + one proof of expertise: a CV, a professional certificate or an HTTPS portfolio link. The expert application is reviewed.",
                        "المسمّى المهني + إثبات خبرة واحد على الأقل: CV أو شهادة مهنية أو رابط بورتفوليو HTTPS. طلب الخبير بروح للمراجعة.")),
                    "owner" => (T("Space owner","صاحب المساحة"), T("Upload your property deed or lease contract, plus a business licence. The owner application is reviewed.",
                        "ارفع سند ملكية أو عقد إيجار، ومعه رخصة مزاولة. طلب صاحب المساحة بروح للمراجعة.")),
                    "company" => (T("Company","الشركة"), T("Enter the company name as well as the representative's full name. Attach at least one verification document, such as commercial registration, a tax certificate or a chamber of commerce card. The company application is reviewed.",
                        "اسم الشركة غير الاسم الكامل للممثّل. ارفق وثيقة تحقق واحدة على الأقل، مثل سجل تجاري أو شهادة ضريبية أو بطاقة غرفة تجارة. طلب الشركة بروح للمراجعة.")),
                    _ => (T("Member","مستخدم"), T("No extra documents for a regular member. City is optional.",
                        "ما في وثائق إضافية للعضو العادي، والمدينة اختيارية."))
                };
                AssistantLink Register(string key) => new(T("Open registration", "افتحي التسجيل"), "/Users/Account/Register?role=" + key);
                r.Message = role is null
                    ? T("Which account do you want to create? Choose a role and I'll show its fields and documents here in chat.",
                        "أي نوع حساب بدك تعملي؟ اختاري الدور، وبفرجيكي هون بالشات شو لازم تعبي وشو لازم ترفقي.")
                    : common;
                if (role is null) r.Suggestions = ar ? ["مستخدم", "الخبير", "صاحب المساحة", "الشركة"]
                    : ["Member", "Expert", "Space owner", "Company"];
                if (role is not null)
                {
                    var info = Describe(role);
                    r.Cards.Add(new(info.Title, info.Details, null, Register(role)));
                }
            }
            return Done();
        }
        if (Has(q, @"\b(?:my (?:account|wallet|payment|payments|bookings?|sessions?|balance|invoice|report|profile|messages)|password|credit card number|all users|admin dashboard|private notes|another account|customer email|delete account|platform revenue|payouts?|earnings|payment history)\b|حجوزاتي|حجزي|جلساتي|محفظتي|رصيدي|دفعاتي|فاتورتي|فواتيري|حسابي|رسائلي|كلمه السر|كلمه مرور|باسورد|رقم بطاقه|قائمه المستخدمين|ارباح|لوحه الادمن|بيانات خاصه|حساب شخص|دفعتي|كم دفعت") ||
            Has(q, @"\b(?:b|s|ex)-\d+\b"))
        {
            r.Message = T("I only show public information here. Sign in to see your own bookings, payments or account details.",
                "هون بقدر أعرض المعلومات العامة بس. سجّل دخولك عشان تشوف حجوزاتك أو دفعاتك أو بيانات حسابك إنت.");
            r.Actions = [SignIn()];
            return Done();
        }
        if (IsOfferingsQuestion(prompt))
        {
            r.Intent = "guest_overview";
            r.Message = T(
                "NEXUS helps you with three things:\n\n1. **Workspaces** — browse desks, private offices and meeting rooms.\n2. **Experts** — find an expert and book a consultation.\n3. **Desk services** — explore services offered by workspaces during a booking.\n\nYou can explore without an account. Sign in when you are ready to book. Which one interests you?",
                "منصة NEXUS بتساعدك بثلاث شغلات:\n\n١. **مساحات العمل**: تصفّح المكاتب والغرف الخاصة وغرف الاجتماعات.\n٢. **الخبراء**: تلاقي خبير مناسب وتحجز جلسة استشارة.\n٣. **خدمات المساحات**: تتعرّف على الخدمات المتوفرة أثناء الحجز.\n\nبتقدر تستكشف بدون حساب، ولما تحب تحجز سجّل دخولك. شو بتحب نبدأ فيه؟");
            r.Suggestions = ar ? ["حجز مساحة", "جلسة مع خبير", "خدمات أثناء الحجز"] : ["Book a workspace", "Meet an expert", "Services during a booking"];
            return Done();
        }

        var branch = prior?.Intent == "guest_overview" ? q.Trim(' ', '.', '!', '?', '؟') switch
        {
            "1" or "١" or "الاول" or "الاولي" or "first" => "space",
            "2" or "٢" or "الثاني" or "الثانيه" or "second" => "expert",
            "3" or "٣" or "الثالث" or "الثالثه" or "third" => "services",
            _ => null
        } : null;
        var serviceIntent = feature is not null || branch == "services" || Has(q, @"\b(?:desk services|services during a booking|add.?ons|drinks|coffee)\b|خدمات (?:اثناء|الحجز|المكتب|اضافيه)|شو الخدمات|اضافات|مشروبات|قهوه")
            || prior?.Intent == "guest_services" && (city is not null || Has(q, @"\b(?:price|cost|how much|water|available)\b|السعر|اسعار|كم|قديش|مي|مياه|متاح"));
        if (serviceIntent)
        {
            r.Intent = "guest_services";
            feature ??= prior?.Intent == "guest_services" ? prior.RecordReferences?.ElementAtOrDefault(3) : null;
            city ??= JordanGovernorates.Find(prior?.Kind);
            var active = spaces.Active;
            if (city is not null) active = active.Where(s => s.City == city.Name);
            if (feature is not null)
            {
                var published = await active.OrderBy(s => s.Id).Take(80).Select(s=>new {s.Id,s.Name}).ToListAsync(ct);
                var named = published.FirstOrDefault(s=>Has(q,@"(?<![\p{L}\d])"+Regex.Escape(PlatformGuide.Clean(s.Name))+@"(?![\p{L}\d])"));
                spaceId = named?.Id ?? (MemberCostJourney.FindCity(prompt) is null ? prior?.Id : null);
                if (spaceId is not null) active = active.Where(s=>s.Id==spaceId);
            }
            var catalog = from link in db.SpaceServices.AsNoTracking()
                          join service in db.Services.AsNoTracking() on link.ServiceId equals service.Id
                          join space in active on link.SpaceId equals space.Id
                          where service.Kind == "addon"
                          select new { service.Name, service.Code, link.Price, Workspace = space.Name, SpaceId = space.Id };
            if (feature is not null)
            {
                var needed=feature.Split(',',StringSplitOptions.RemoveEmptyEntries);
                var paid = (await catalog.OrderBy(x=>x.Price).Take(350).ToListAsync(ct))
                    .SelectMany(x=>needed.Where(f=>MatchesFeature(x.Code,x.Name,f)).Select(f=>new {x.SpaceId,x.Workspace,Feature=f,Detail=x.Name+" · "+Money(x.Price)})).ToList();
                var amenities = (await (from link in db.SpaceAmenities.AsNoTracking()
                    join amenity in db.Amenities.AsNoTracking() on link.AmenityId equals amenity.Id
                    join space in active on link.SpaceId equals space.Id
                    select new {amenity.Code,amenity.Label,SpaceId=space.Id,Workspace=space.Name}).Take(350).ToListAsync(ct))
                    .SelectMany(x=>needed.Where(f=>MatchesFeature(x.Code,x.Label,f)).Select(f=>new {x.SpaceId,x.Workspace,Feature=f,Detail=x.Label+T(" · Listed amenity"," · من مرافق المساحة")}));
                foreach (var s in paid.Concat(amenities).GroupBy(x=>new {x.SpaceId,x.Workspace}).Where(g=>needed.All(f=>g.Any(x=>x.Feature==f))).Take(3))
                    r.Cards.Add(new(s.Key.Workspace,string.Join("\n",s.Select(x=>x.Detail).Distinct()),null,
                        new(T("See the workspace","شوفي المساحة"),"/Spaces/Spaces/Details/"+s.Key.SpaceId)));
                r.Message = r.Cards.Count > 0
                    ? T("These public listings mention all requested features. Any shown price is for the named workspace.",
                        "هاي المساحات مذكور عندها كل الخدمات أو المرافق اللي طلبتيها. إذا مبين سعر، فهو خاص بالمساحة المذكورة.")
                    : T("I couldn't verify all requested features together in any matching public listing. I can't confirm it without a published listing.",
                        "ما قدرت أتأكد من وجود كل الخدمات المطلوبة مع بعض بالمساحات المنشورة. ما بقدر أأكد وجودها بدون دليل من الموقع.");
                r.Suggestions = ar ? ["خدمات أثناء الحجز","حجز مساحة","كيف أتواصل مع الإدارة؟"] : ["Services during a booking","Book a workspace","How do I contact support?"];
                return Done();
            }
            var matches = await catalog.OrderBy(s => s.Name).ThenBy(s => s.Price).Take(18).ToListAsync(ct);
            var askedForPrice = Has(q, @"\b(?:price|cost|how much)\b|سعر|اسعار|كم|قديش");
            if (city is null)
            {
                r.Message = T("You can request extras offered by your workspace once your booking qualifies. Options and prices vary by location. Which city should I check?",
                    "في خدمات إضافية بتطلبيها من المساحة بعد ما يتأكّد حجزك. الخدمات وأسعارها بتختلف حسب المساحة. بأي مدينة بدك أشيّك؟");
                r.Suggestions = ar ? ["إربد", "عمّان", "كيف أحجز؟"] : ["Irbid", "Amman", "How do I book?"];
            }
            else if (matches.Count == 0)
            {
                r.Message = T("I couldn't verify any published add-ons in that city. Want to check a different city?",
                    "ما لقيت خدمات إضافية منشورة بهالمدينة. بدك أشيّك بمدينة ثانية؟");
                r.Suggestions = ar ? ["إربد", "عمّان"] : ["Irbid", "Amman"];
            }
            else
            {
                r.Message = T("These extras are published by workspaces in ", "هاي إضافات منشورة عند مساحات في ")
                    + MemberCostJourney.CityLabel(city, ar) + ". " +
                    T("Prices apply to the named listing, not every workspace.", "الأسعار خاصة بالمساحة المذكورة، مش بكل المساحات.");
                foreach (var listing in matches.GroupBy(x => new { x.SpaceId, x.Workspace }).Take(3))
                    r.Cards.Add(new(listing.Key.Workspace, string.Join("\n", listing.Take(5).Select(s => s.Name + " · " + Money(s.Price))), null,
                        new(T("See the workspace", "شوف المساحة"), "/Spaces/Spaces/Details/" + listing.Key.SpaceId)));
                if (!askedForPrice) r.Suggestions = ar ? ["كيف أحجز؟", "حجز مساحة"] : ["How do I book?", "Book a workspace"];
            }
            return Done();
        }

        if (AssistantActionRouter.IsGreeting(prompt))
        {
            r.Message = T("Hi! You can ask me about spaces, prices, opening hours or experts without creating an account.",
                "أهلًا! بتقدر تسألني عن المساحات، الأسعار، الدوام أو الخبراء بدون ما تعمل حساب.");
            r.Suggestions = ar ? ["شو بتقدّم المنصة؟", "بدي مساحة بإربد", "خبير SQL"] : ["What does NEXUS offer?", "Find a space in Irbid", "Find an SQL expert"];
            return Done();
        }
        if (Has(q, @"\b(?:sign up|register|create an account|registration)\b|انشاء حساب|اعمل حساب|حساب جديد|كيف اسجل|كيف التسجيل"))
        {
            r.Message = T("You can browse without an account. When you want to book, register as a member or choose the role that fits you.",
                "التصفح ما بده حساب. وقت بدك تحجز، اعمل حساب عضو أو اختار الدور اللي بناسبك.");
            r.Actions = [new(T("Create an account", "اعمل حساب"), "/Users/Account/Register"), SignIn()];
            return Done();
        }
        if (Has(q, @"\b(?:book it|book for me|reserve it|pay now|checkout)\b|احجزلي|احجز لي|احجزها|احجزه|ادفع الان|ادفعلي") && !Has(q, @"\bhow\b|كيف"))
        {
            r.Message = T("You can browse and compare as a visitor. Sign in to review and submit a booking or payment.",
                "بتقدر تتصفح وتقارن كزائر. عشان تراجع وتثبت الحجز أو تدفع، لازم تسجّل دخولك.");
            r.Actions = [SignIn(), BrowseSpaces()];
            return Done();
        }
        if (Has(q, @"\b(?:how (?:do|can|to).*book|booking process|how.*pay|payment options|what is nexus)\b|كيف (?:احجز|الحجز|ادفع)|كيفيه الحجز|شو (?:هو )?نيكسس|شو هو nexus|طرق الدفع|طريقه الحجز"))
        {
            r.Message = T("Browse a workspace or expert, choose a date and an available option, then sign in to review your request. Before submitting, NEXUS shows the total and whether approval is needed.",
                "تصفّح المساحات أو الخبراء، اختار التاريخ والخيار المتاح، وبعدها سجّل دخولك عشان تراجع طلبك. قبل ما تبعته، NEXUS بفرجيك المجموع وإذا الطلب بده موافقة.");
            r.Actions = [BrowseSpaces(), BrowseExperts()];
            return Done();
        }

        var asksHours = OllamaPlatformAssistant.IsHoursQuestion(prompt);
        var asksLocation = Has(q, @"\b(?:location|address|directions|where is|map)\b|وين|العنوان|الموقع|لوكيشن|خريطه");
        var asksPrice = Has(q, @"\b(?:price|cost|rate|how much|expensive)\b|سعر|اسعار|تكلف|كم حق|بكم|قديش");
        var asksAvailability = date.HasValue || Has(q, @"\b(?:available|availability|free slots?)\b|متاح|متوفر|مواعيد|فاضي");
        var wantsExpert = branch == "expert" || known is not null || Has(q, @"\b(?:expert|consultant|consultation|specialist)\b|خبير|خبراء|استشار");
        var wantsSpace = branch == "space" || Has(q, @"\b(?:spaces?|workspace|rooms?|desk|office|coworking)\b|مساح|غرف|مكتب|مكاتب") ||
            MemberCostJourney.WantsNearbySpaces(prompt);
        var resumed = !wantsExpert && !wantsSpace && (city is not null || asksHours || asksPrice || asksLocation || asksAvailability ||
             Has(q, @"^[\p{L}\d][\p{L}\d .#+/&-]{1,38}$") && prior?.Intent == "guest_expert");
        if(resumed && maxBudget is null && decimal.TryParse(prior?.RecordReferences?.ElementAtOrDefault(4),NumberStyles.Number,CultureInfo.InvariantCulture,out var storedBudget))maxBudget=storedBudget;
        if (resumed && city is null) city = JordanGovernorates.Find(prior?.Kind);
        if (resumed && date is null && prior?.After is { } d) date = DateOnly.FromDateTime(d);
        if (resumed && prior?.Intent == "guest_expert") wantsExpert = true;
        if (resumed && prior?.Intent is ("guest_space" or "guest_space_price")) wantsSpace = true;
        if (prior?.Intent == "guest_expert" && (known is not null || resumed) && !wantsSpace)
        {
            city ??= JordanGovernorates.Find(prior.Kind);
            if (date is null && prior.After is { } old) date = DateOnly.FromDateTime(old);
            if (specialty is null && (date.HasValue || asksPrice || asksAvailability || MemberCostJourney.FindCity(prompt) is not null))
                specialty = prior.RecordReferences?.ElementAtOrDefault(2);
        }

        if (date == DateOnly.MinValue || date is { } wanted && (wanted < DateOnly.FromDateTime(BookingTime.JordanNow) || wanted > DateOnly.FromDateTime(BookingTime.JordanNow).AddDays(30)))
        {
            date = null;
            r.Intent = wantsExpert ? "guest_expert" : "guest_space";
            r.Message = T("That date isn't in the next 30 days. Which future date should I check?",
                "هالتاريخ مش ضمن الثلاثين يوم الجايين. لأي تاريخ بدك أشيّك؟");
            return Done();
        }
        if (wantsExpert && !wantsSpace)
        {
            r.Intent = "guest_expert";
            bool any = Has(q, @"\b(?:any expert|all experts|browse experts)\b|اي خبير|كل الخبراء|تصفح الخبراء");
            if (string.IsNullOrWhiteSpace(specialty) && !any)
            {
                var directTopic = Regex.Match(q, @"(?:خبير\s+(?:في\s+)?|expert\s+(?:in\s+|for\s+))(?<topic>[\p{L}][\p{L}\p{N}#+ /-]{1,38})");
                var rawTopic = directTopic.Success ? Regex.Split(directTopic.Groups["topic"].Value.Trim(), @"\s+(?:يوم|بكره|بكرا|اليوم|الساعه|(?:on|at|today|tomorrow)\b)")[0].Trim() : "";
                if (Has(rawTopic, @"^(?:متاح|متوفر|اليوم|بكرا|بكره|بكره|الساعه|هسا|اي|بمجال|today|tomorrow|available)$")) rawTopic = "";
                var custom = rawTopic.Length >= 2 ? rawTopic : resumed && !asksPrice && !asksAvailability && !asksHours && !asksLocation && MemberCostJourney.FindCity(prompt) is null
                    && Has(prompt, @"^[\p{L}\d][\p{L}\d .#+/&-]{1,38}$") ? prompt : null;
                if (custom is not null)
                {
                    // Match literal evidence in the published directory. Unmatched text isn't written into search state.
                    var found = await experts.GetPublicAsync(custom, city?.Name, null, ct);
                    if (found.SelectMany(e=>e.Skills).FirstOrDefault(s=>Has(PlatformGuide.Clean(s),Regex.Escape(PlatformGuide.Clean(custom)))) is {Length: <= 80} skill) specialty = skill;
                    else
                    {
                        r.Message = T("I couldn't verify a published expert for that specialty. You can try another specialty or browse the directory.",
                            "ما قدرت أتحقق من خبير منشور بهالتخصص. جرّب تخصص ثاني أو تصفّح دليل الخبراء.");
                        r.Actions = [BrowseExperts()]; return Done();
                    }
                }
                else
                {
                    r.Kind = "clarification";
                    r.Message = T("What specialty do you need? For example SQL, .NET or UI/UX.", "بتقدر تدور على خبير حسب تخصصه وتشوف سعر الجلسة ومواعيده. خبير بأي تخصص؟ مثل SQL أو .NET أو UI/UX.");
                    r.Suggestions = ["SQL", ".NET", "UI/UX"];
                    return Done();
                }
            }
            var published = await experts.GetPublicAsync(null, city?.Name, null, ct);
            var guestFee=await ConsultationWorkflowService.ReadRateAsync(db,"consultation_user_fee",6m,ct);
            decimal GuestTotal(decimal rate)=>rate+Math.Round(rate*guestFee/100m,2);
            var rows = published.Where(e => (!maxBudget.HasValue||GuestTotal(e.HourlyRate)<=maxBudget.Value)).Where(e=>any ||
                (MemberExpertJourney.KnownSpecialty(specialty ?? "") is not null
                    ? MemberExpertJourney.SupportsKnownTopic(e, specialty!)
                    : e.Skills.Any(s => PlatformGuide.Clean(s).Contains(PlatformGuide.Clean(specialty ?? ""))))).Take(12);
            var windowStart = date ?? DateOnly.FromDateTime(BookingTime.JordanNow);
            foreach (var e in rows)
            {
                string detail = e.Title;
                if (date is null && asksAvailability)
                {
                    var next = (await experts.GetSlotsAsync(e.Id, windowStart, 8, "online", null, false, ct))
                        .OrderBy(s=>s.Date).ThenBy(s=>s.Time).FirstOrDefault();
                    if (next is null) continue;
                    detail += T(" · Next verified online time: ", " · أقرب موعد أونلاين متاح: ") + $"{next.Date:dd/MM/yyyy} · {next.Time:HH:mm}";
                }
                if (date is { } day)
                {
                    var slots = await experts.GetSlotsAsync(e.Id, day, 1, "online", null, false, ct);
                    if (slots.Count == 0) continue;
                    detail += T(" · Available online: ", " · مواعيد أونلاين متاحة: ") + string.Join(", ", slots.Take(3).Select(s => s.Time.ToString("HH:mm")));
                }
                r.Cards.Add(new(e.Name, detail, T("1 hour incl. fee: ", "ساعة شاملة الرسوم: ") + Money(GuestTotal(e.HourlyRate)),
                    new(T("Open expert profile", "شوف صفحة الخبير"), "/Home/Experts?expert=" + e.Id)));
                if (r.Cards.Count == 3) break;
            }
            r.Message = r.Cards.Count > 0
                ? date is { } slotDate ? T($"Here are published experts with online times on {slotDate:dd/MM/yyyy}.", $"هاي خيارات خبراء منشورين عندهم مواعيد أونلاين يوم {slotDate:dd/MM/yyyy}.")
                    : asksAvailability ? T("These experts have verified online times over the next week. Tell me a specific date if you prefer.",
                                                "هالخبراء عندهم مواعيد أونلاين متاحة بالأسبوع الجاي. احكيلي إذا بدك تاريخ معيّن.")
                    : T("Here are published experts and their base rates. Tell me a date to check online times.", "هاي خبراء منشورين وأسعار جلساتهم الأساسية. احكيلي التاريخ إذا بدك أشيّك على المواعيد الأونلاين.")
                : date is not null ? T("I couldn't verify an online slot with the same filters on that date.", "ما لقيت موعد أونلاين مؤكد بهالتاريخ لنفس الشروط.")
                    : asksAvailability ? T("I couldn't verify an online time over the next week for that specialty and location.",
                                                "ما قدرت أأكد موعد أونلاين بالأسبوع الجاي لهالتخصص وبهالمدينة.")
                    : T("I couldn't verify an expert who matches those filters in the public directory.", "ما لقيت خبير مطابق لهالشروط في الدليل العام.");
            if(maxBudget.HasValue) r.Message+=T($" Maximum one-hour total: {Money(maxBudget.Value)} including booking fee.",$" الحد الأعلى لجلسة ساعة: {Money(maxBudget.Value)} شاملة رسوم الحجز.");
            if (r.Cards.Count == 0) r.Actions = [BrowseExperts()];
            return Done();
        }

        if (wantsSpace || asksHours || asksLocation || asksPrice || city is not null)
        {
            var active = spaces.Active;
            var names = await active.OrderBy(x => x.Id).Take(150).Select(x => new { x.Id, x.Name }).ToListAsync(ct);
            var named = names.FirstOrDefault(x => Has(q, @"(?<![\p{L}\d])" + Regex.Escape(PlatformGuide.Clean(x.Name)) + @"(?![\p{L}\d])"));
            spaceId = named?.Id ?? (resumed && MemberCostJourney.FindCity(prompt) is null ? prior?.Id : null);
            unitType = Has(q, @"\b(?:meeting room|team room)\b|غرف. اجتماع") ? "team" :
                Has(q, @"\b(?:room|private room)\b|غرف") ? "room" : Has(q, @"\bdesk\b|مكتب فردي") ? "desk" :
                resumed ? prior?.RecordReferences?.ElementAtOrDefault(0) ?? "any" : "any";
            rememberedPeople = MemberPlanChat.People(prompt) ?? (resumed && int.TryParse(prior?.RecordReferences?.ElementAtOrDefault(1), out var size) ? size : 0);
            if (remembersPrice()) asksPrice = true;
            r.Intent = asksPrice ? "guest_space_price" : "guest_space";
            if (spaceId is null && city is null && !Has(q, @"\b(?:all spaces|browse spaces)\b|كل المساحات|تصفح المساحات"))
            {
                r.Kind = "clarification";
                r.Message = T("Which city or workspace should I check? I don't know your current location.",
                    "بتقدر تختار مكتب أو غرفة حسب العدد والموعد. بأي مدينة أو بأي مساحة بدك أشيّك؟ ما بعرف موقعك الحالي.");
                r.Suggestions = ar ? ["إربد", "عمّان", "الزرقاء"] : ["Irbid", "Amman", "Zarqa"];
                return Done();
            }
            if (spaceId.HasValue) active = active.Where(s => s.Id == spaceId);
            else if (city is not null) active = active.Where(s => s.City == city.Name);
            var listed = await active.OrderBy(s => s.DailyPrice).ThenBy(s => s.Id).Take(12)
                .Select(s => new { s.Id, s.Name, s.Area, s.City, s.Address, s.OpeningHours, s.HourlyPrice, s.DailyPrice,
                    HasPin = s.MapLatitude != null && s.MapLongitude != null }).ToListAsync(ct);
            foreach (var s in listed)
            {
                var units = await db.Units.AsNoTracking().Where(u => u.SpaceId == s.Id && !u.IsBlocked)
                    .Select(u => new { u.Id, u.UnitType, u.Capacity, u.HourlyPrice, u.DailyPrice }).ToListAsync(ct);
                var matches = units.Where(u => (unitType == "any" || u.UnitType == unitType || unitType == "room" && u.UnitType is ("team" or "private"))
                    && (rememberedPeople <= 1 || u.UnitType != "desk" && u.Capacity >= rememberedPeople)).ToList();
                if (matches.Count == 0) continue;
                if (date is { } day)
                {
                    var workspace = await spaces.DetailsAsync(s.Id, new WorkspaceSchedule { Date = day, DurationType = "daily" }, ct);
                    if (workspace?.ScheduleValid != true) continue;
                    var available = workspace.Units.Where(u => u.Available).Select(u => u.Id).ToHashSet();
                    matches = matches.Where(u => available.Contains(u.Id)).ToList();
                    if (matches.Count == 0) continue;
                }
                var detail = string.Join(" · ", new[] { s.City, s.Area }.Where(x => !string.IsNullOrWhiteSpace(x)));
                if (asksHours)
                    detail += "\n" + (WorkspaceHours.TryRead(s.OpeningHours, out var hours)
                        ? T("Published hours: ", "الدوام المنشور: ") + $"{hours.Opens:HH:mm}–{hours.DailyEnd:HH:mm}"
                        : T("Opening hours are not published.", "ساعات الدوام مش منشورة."));
                if (asksLocation)
                    detail += "\n" + (string.IsNullOrWhiteSpace(s.Address) ? T("No street address published.", "ما في عنوان شارع منشور.") : s.Address)
                        + " · " + (s.HasPin ? T("Exact map pin is on the listing.", "الدبوس الدقيق موجود بصفحة المساحة.") : T("No exact map pin published.", "ما في دبوس دقيق منشور."));
                if (rememberedPeople > 1) detail += T($" · Room capacity: {matches.Max(u => u.Capacity)}", $" · سعة الغرفة: {matches.Max(u => u.Capacity)}");
                var value = date is not null
                    ? T("Daily base from ", "سعر اليوم الأساسي من ") + Money(matches.Min(u => u.DailyPrice ?? s.DailyPrice))
                    : T("Hourly base from ", "سعر الساعة الأساسي من ") + Money(matches.Min(u => u.HourlyPrice ?? s.HourlyPrice));
                var path = "/Spaces/Spaces/Details/" + s.Id + (date is { } dayLink ? "?date=" + dayLink.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "") + (asksLocation ? "#workspaceLocation" : "");
                r.Cards.Add(new(s.Name, detail, value, new(T("Open workspace", "شوف المساحة"), path)));
                if (r.Cards.Count == 3) break;
            }
            if (r.Cards.Count == 0)
            {
                var where = city is null ? "" : T(" in ", " في ") + MemberCostJourney.CityLabel(city, ar);
                r.Message = T($"I couldn't verify a matching published space{where}. Try a different city, capacity or date.",
                    $"ما لقيت مساحة منشورة تطابق هالشروط{where}. جرّب مدينة أو عدد أو تاريخ ثاني.");
                r.Actions = [BrowseSpaces()];
            }
            else
            {
                if (r.Cards.Count == 1 && !spaceId.HasValue)
                    spaceId = listed.FirstOrDefault(s => s.Name == r.Cards[0].Title)?.Id;
                r.Suggestions = ar ? ["قديش سعرها؟", "وين موقعها؟", "متى بتفتح؟"] : ["How much does it cost?", "Where is it?", "What are the opening hours?"];
                r.Message = date is { } matchDate
                    ? T($"These listings show daily availability for {matchDate:dd/MM/yyyy} now. Prices are before fees and extras.",
                        $"هاي المساحات مبين فيها توفّر للحجز اليومي يوم {matchDate:dd/MM/yyyy}. السعر قبل الرسوم والإضافات.")
                    : T("Here are matching public listings. Prices are before fees and extras; send a date to check daily availability.",
                        "هاي المساحات المطابقة المنشورة. الأسعار قبل الرسوم والإضافات؛ ابعت تاريخ إذا بدك أشيّك توفّر الحجز اليومي.");
            }
            return Done();

            bool remembersPrice() => resumed && prior?.Intent == "guest_space_price" && !asksHours && !asksLocation;
        }

        r.Message = T("I don't have a verified NEXUS answer for that. I can help you find a workspace, check published prices, or look for an expert.",
            "ما عندي جواب مؤكد من NEXUS عن هالسؤال. بقدر أساعدك تلاقي مساحة، تشوف الأسعار المنشورة، أو تدور على خبير.");
        r.Actions = [BrowseSpaces(), BrowseExperts()];
        return Done();
    }
}

