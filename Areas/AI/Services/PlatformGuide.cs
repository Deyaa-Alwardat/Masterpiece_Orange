using System.Text;
using System.Text.RegularExpressions;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

// Public product knowledge. No credentials, account records or executable actions enter this catalog.
public static class PlatformGuide
{
    public static readonly string[] Topics = ["payments", "profile", "contact", "booking", "cancellation", "notifications", "session", "inventory", "approvals", "features", "security"];
    public static string Clean(string text) => Regex.Replace(text.Normalize(NormalizationForm.FormD), @"\p{Mn}", "").ToLowerInvariant().Replace('أ','ا').Replace('إ','ا').Replace('آ','ا');
    public static string? Detect(string text)
    {
        text = Clean(text);
        bool Has(string pattern) => Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase);
        if (Has(@"كيف|خطوات|طريقة|بوابات|طرق|وسائل|how|steps|methods|gateways|accepted") && Has(@"دفع|ادفع|فيزا|محفظ|payment|pay|visa|wallet|cliq|اورنج")) return "payments";
        if (Has(@"كيف|وين|اوصل|افتح|how|where|open|edit") && Has(@"بروفايل|ملفي|ملف شخصي|profile")) return "profile";
        if (Has(@"تواصل|احكي مع|اراسل|راسل|contact|message|chat with")) return "contact";
        if (Has(@"الغاء|الغي|استرجاع|استرداد|cancel|refund")) return "cancellation";
        if (Has(@"اشعار|notification")) return "notifications";
        if (Has(@"كيف|خطوات|طريقة|how|steps") && Has(@"احجز|حجز|book|reserv")) return "booking";
        if (Has(@"كيف|وين|شو|how|where|what") && Has(@"ملاحظات|مهام|الجلسة|session|notes|tasks")) return "session";
        if (Has(@"كيف|خطوات|طريقة|how|steps") && Has(@"مساحتي|اضيف مساحة|اضافة مساحة|مخطط|ديسك|listing|floor plan|add.*space|inventory")) return "inventory";
        if (Has(@"كيف|وين|شو|how|where|what") && Has(@"موافقة|وافق|طلبات|approv|application|review")) return "approvals";
        if (Has(@"خدمات|شو بتقدم|شو بقدم|شو في بالموقع|ميزات|what.*(offer|do|feature)|services|features")) return "features";
        if (Has(@"امان|امن|خصوصية|باسورد|كلمة السر|password|privacy|security|secure")) return "security";
        return null;
    }
    public const string Facts = """
        Only supported payment choices are the NEXUS balance and educational checkout with Visa/Mastercard, Orange Money or CliQ (JoPACC). They are simulations, not accredited live integrations. Checkout uses supplied demo details and a verification code shown by the simulation, never real bank details or SMS. Approval alone does not pay. Member: My bookings > Details > eligible payment > review total > method/details > verification > result/receipt. Methods may be unavailable outside development; never invent a gateway. Company-funded bookings are managed by the company; experts/owners receive earnings, not the member's card checkout.
        Profile pages: Users/Profile, Experts/Profile, Owners/Profile, Companies/Profile, Admin/Profile. Open your account avatar or the profile link. Save updates on that page.
        Messages are role-scoped. Members/company users can message the owner from workspace details using Message the owner when available. Expert contact is through the expert profile/session and permitted Messages contacts. Never invent an email/phone; if the contact is unavailable use the session details or support. Reading a chat is not sending a message.
        Workspaces: browse published spaces, details, date and duration, available 3D desk/room, extras, review total, submit. Owner instant approval or manual review controls when payment becomes eligible. 3D is based on configured desks/private/meeting rooms. Photos show real space; optional floor plan is a reference, not automatic image recognition.
        Experts: describe the problem, compare up to three eligible profiles based on specialty evidence and reliable reviews, choose expert and slot, review, submit, pay when eligible. Fewer than three matches is valid. Session questions can be prepared; expert drafts stay private until reviewed and shared. AI drafts are suggestions, never final advice or automatic publication.
        Owner: My workspaces, draft listing details, units, cover/additional photos and optional plan, review then submit for admin. Existing booked prices are preserved. Review bookings before approving/declining. Earnings/withdrawals in financials.
        Admin: Approvals > inspect full application/evidence then approve or decline with reason through confirmation. Manage platform/reporting in admin portal. Chat cannot approve or change users.
        Bell shows personal notifications; Settings controls preferences; browser permission is required for push. Cancellation eligibility, deadline, refund/penalty and payment expiry are authoritative on the reservation review page. Never invent universal numeric limits.
        Opening hours vary by workspace and are read from its published record. Ask which space if unspecified. Missing hours are unknown, never assume 9-6 or 24/7. Opening hours are not proof of slot availability or a guarantee it is open right now.
        Platform AI: Plan my day compares real workspace choices; Find an expert recommends from public evidence; session assistant drafts questions/summaries/tasks subject to expert review. AI does not charge, send messages, cancel, book, approve or publish. No secrets in chat. Each role sees only allowed data.
        """;
    public static AssistantReply Answer(string topic, string role, bool ar)
    {
        string T(string en, string arabic) => ar ? arabic : en;
        var area = role switch { "user" => "Users", "expert" => "Experts", "owner" => "Owners", "company" => "Companies", _ => "Admin" };
        var reply = new AssistantReply { Intent = "guide", Kind = "guidance" };
        void Link(string en, string arabic, string path) => reply.Actions.Add(new(T(en, arabic), path));
        switch (topic)
        {
            case "payments":
                reply.Message = role == "user"
                    ? T("Payment starts after a reservation becomes eligible; approval alone does not pay.\n1. Open My bookings, then Details.\n2. Review the total and payment deadline.\n3. Pay from your NEXUS balance, or choose the card/Orange Money/CliQ checkout if shown.\n4. In checkout, use the supplied demo details, enter the verification code from that screen, then confirm.\n5. Check the result and receipt.\nVisa/Mastercard, Orange Money and CliQ (JoPACC) are educational simulations here; no real money or bank/SMS verification. Never send real card details, PINs or verification codes in chat.", "الموافقة على الحجز ما بتعني إنه اندفع. الخطوات لما يصير الحجز متاح للدفع:\n1. افتح حجوزاتي، ثم تفاصيل الحجز.\n2. راجع الإجمالي والمهلة.\n3. اختار الدفع من رصيد NEXUS، أو خيار البطاقة/Orange Money/CliQ إذا ظاهر.\n4. بصفحة الدفع استخدم البيانات التجريبية المعروضة، وأدخل رمز التحقق الموجود بنفس تجربة الدفع، ثم أكّد.\n5. راجع النتيجة والإيصال.\nVisa/Mastercard وOrange Money وCliQ التابعة لـJoPACC هون محاكاة تعليمية؛ ما في خصم حقيقي أو تحقق بنكي/SMS. لا تبعث بيانات بطاقة حقيقية أو PIN أو رمز تحقق بالشات.")
                    : role == "company" ? T("Company-funded reservations are managed from Team bookings. Open the reservation and review its payment status and available company actions. The member card checkout is not the company payment flow.", "الحجوزات الممولة من الشركة بتندار من حجوزات الفريق. افتح الحجز وراجع حالة الدفع والإجراءات المتاحة للشركة. دفع العضو بالبطاقة مش هو مسار دفع الشركة.")
                    : T("Your role manages provider earnings or platform financial records. Member checkout is on the member's eligible reservation. Review your financial portal; chat cannot collect payment or transfer funds.", "دورك بيدير الأرباح أو السجلات المالية، أما دفع العضو فبكون من حجزه المؤهل للدفع. راجع بوابتك المالية؛ الشات ما بخصم ولا بحوّل مصاري.");
                Link(role == "user" ? "My bookings" : role == "company" ? "Team bookings" : "Financials", role is "user" or "company" ? "افتح الحجوزات" : "السجلات المالية", role is "user" or "company" ? "/"+area+"/Bookings" : role == "expert" ? "/Experts/Wallet" : "/"+area+"/Financials");
                reply.Suggestions = ar ? ["كيف أتواصل مع صاحب المساحة؟", "كيف ألغي حجز؟"] : ["How do I contact the owner?", "How do I cancel a booking?"]; break;
            case "profile":
                reply.Message = T("Open your account avatar, then Profile. You can also use the button below to go directly to your own profile. Edit the available fields and press Save; changing text in chat does not update your account.", "من صورة أو أحرف حسابك افتح الملف الشخصي، أو اضغط الزر هون لتوصل مباشرة لبروفايلك. عدّل الحقول المتاحة واضغط حفظ؛ الكتابة بالشات ما بتغيّر بيانات حسابك.");
                Link("My profile", "افتح بروفايلي", "/"+area+"/Profile"); break;
            case "contact":
                reply.Message = role is "user" or "company" ? T("To contact a workspace, open its details and choose Message the owner when available. To contact an expert, open the expert profile or your session details and use the available messaging option/allowed contact. Conversations continue in Messages. If a contact option is missing, tell me which workspace or expert; don't post private contact details here.", "للتواصل مع مساحة: افتح تفاصيلها واضغط Message the owner إذا متاح. وللخبير: افتح ملفه أو تفاصيل جلستك واستخدم خيار المراسلة أو جهة الاتصال المسموحة. بتكمل المحادثة من الرسائل. إذا خيار التواصل مش ظاهر، احكيلي اسم المساحة أو الخبير؛ ما تبعث معلومات تواصل خاصة هون.") : T("Open Messages to see contacts and conversations allowed for your role. For a reservation question, start from its details so you can identify the relevant customer. Chat does not send messages for you or expose private contacts.", "افتح الرسائل لتشوف جهات الاتصال والمحادثات المسموحة لدورك. لو السؤال عن حجز، ابدأ من تفاصيله لتعرف العميل المعني. الشات ما ببعت رسائل عنك ولا بكشف جهات اتصال خاصة.");
                if(role=="admin") { reply.Message = T("Your admin portal has no general Messages page. Use Management to inspect the relevant account, or Feedback for support records. Private conversations between other users are not exposed through this assistant.", "بوابة الأدمن ما فيها صفحة رسائل عامة. من إدارة المستخدمين بتراجع الحساب المعني، ومن الملاحظات والدعم بتتابع سجلات الدعم. الشات ما بكشف محادثات المستخدمين الخاصة."); Link("Management", "إدارة المستخدمين", "/Admin/Management"); Link("Feedback", "الملاحظات والدعم", "/Admin/Feedback"); } else Link("Messages", "افتح الرسائل", "/"+area+"/Messages"); if(role is "user" or "company")Link("Browse spaces", "تصفح المساحات", "/Spaces/Spaces"); break;
            case "booking":
                reply.Message = T("For a workspace: open Spaces > details, select date/duration, choose an available desk or room in 3D, add optional services, then review the full price and submit. Instant approval depends on the owner; otherwise wait for review, then pay when eligible. For an expert: describe your problem in Find an expert, compare profiles, choose a slot, review and submit. A recommendation is not a reservation.", "لحجز مساحة: افتح المساحات ثم تفاصيل المساحة، حدّد اليوم والمدة، اختار ديسك أو غرفة متاحة من 3D، ضيف الخدمات إذا بدك، وراجع الإجمالي قبل الإرسال. الموافقة فورية حسب إعداد المالك أو بتستنى مراجعته، وبعدها بتدفع لما يتاح. وللخبير: اكتب مشكلتك في البحث عن خبير، قارن الملفات، اختار موعد، راجع وأرسل. الترشيح لحاله مش حجز.");
                Link("Spaces", "المساحات", "/Spaces/Spaces"); Link("Find an expert", "اختار خبير", role=="company"?"/Companies/Experts":"/pages/experts.html"); break;
            case "cancellation":
                reply.Message = T("Open your reservation's Details and review the cancellation option. The review screen shows eligibility, any fee and the refund before you confirm. Rules depend on timing and payment status; use that screen's current amounts. Company reservations are managed by the company. Nothing is cancelled through chat.", "افتح تفاصيل الحجز وراجع خيار الإلغاء. شاشة المراجعة بتوضح إذا الإلغاء مسموح، والرسوم والمبلغ المسترجع قبل التأكيد. الحكم حسب الوقت وحالة الدفع؛ اعتمد المبالغ الحالية بصفحة الحجز. حجز الشركة بتديره الشركة. ما بنلغي إشي من الشات.");
                Link("Reservations", "الحجوزات", "/"+area+(role=="expert"?"/Meetings":role=="admin"?"/Dashboard":"/Bookings")); break;
            case "notifications":
                reply.Message = T("Use the bell for updates sent to your account, such as reservation changes and review results. Settings controls preferences. Browser push also needs browser permission; messages remain available in the notification center if push is unavailable.", "الجرس بعرض التحديثات المرسلة لحسابك، مثل تغيير حالة حجز أو نتيجة المراجعة. من الإعدادات بتحدد التفضيلات. إشعارات المتصفح كمان بدها إذن من المتصفح؛ إذا مش متاحة بتقدر تشوف التحديثات بمركز الإشعارات.");
                Link("Settings", "الإعدادات", "/"+area+"/Settings"); break;
            case "session":
                reply.Message = role=="expert" ? T("Open Session requests and the session's details to see the permitted customer and booking information. The session assistant helps draft questions, summaries and tasks. Review and edit a draft before sharing; private notes and unpublished drafts stay private. Meeting access appears when eligible.", "من طلبات الجلسات افتح التفاصيل لتشوف معلومات العميل والحجز المسموحة. مساعد الجلسة بجهز مسودة أسئلة وملخص ومهام. راجع وعدّل قبل المشاركة؛ الملاحظات الخاصة والمسودات غير المنشورة بتضل خاصة. دخول الاجتماع بيظهر لما يصير متاح.") : T("Open the expert session in your bookings. The session assistant can help prepare questions; reviewed summaries and tasks appear after the expert shares them. Private expert drafts are not visible. Join the meeting from its session page when access becomes available.", "افتح جلسة الخبير من حجوزاتك. مساعد الجلسة بساعدك تحضّر أسئلة؛ الملخص والمهام بظهروا بعد ما الخبير يراجعهم ويشاركهم. مسودات الخبير الخاصة ما بتظهر إلك. دخول الاجتماع من صفحة الجلسة لما يتاح.");
                Link("Sessions", "الجلسات", role=="expert"?"/Experts/Meetings":role=="company"?"/Companies/Bookings?kind=sessions":role=="user"?"/Users/Bookings?tab=sessions":"/"+area+"/Dashboard"); break;
            case "inventory":
                reply.Message = T("The owner prepares a draft: listing and pricing, desks/private/meeting rooms, cover and additional photos, optional floor plan, then review and submit to admin. The 3D arrangement follows the configured units; a floor-plan image is a reference, not automatic image recognition. Existing reservations keep their agreed prices.", "المالك بجهّز مسودة: بيانات المساحة والأسعار، الديسكات والغرف الخاصة والاجتماعات، صورة الغلاف والصور الإضافية، ومخطط اختياري؛ بعدين براجع وببعتها للأدمن. الـ3D حسب الوحدات المسجلة؛ صورة المخطط مرجع، مش تحويل تلقائي للصورة. الحجوزات السابقة بتحافظ على أسعارها المتفق عليها.");
                if(role=="owner")Link("My workspaces", "مساحاتي", "/Owners/Inventory"); break;
            case "approvals":
                reply.Message = role=="admin" ? T("Open Approvals, inspect the complete workspace/expert application and evidence, then use Approve or Decline. A decline needs a reason; confirm the decision on its review screen. AI can explain the checklist but cannot decide or approve for you.", "افتح الموافقات وراجع طلب المساحة أو الخبير كامل مع الأدلة والمرفقات، بعدين اختار موافقة أو رفض. الرفض بده سبب، والقرار بتأكده من شاشة المراجعة. AI بشرح قائمة المراجعة لكنه ما بقرر ولا بوافق عنك.") : T("Platform applications are reviewed by the admin after submission. Workspace reservations use the owner's instant/manual approval setting; expert requests are handled in the expert's portal. Approval is separate from payment. Check the request's current status on its original page.", "طلبات الانضمام أو نشر المساحة براجعها الأدمن بعد الإرسال. حجوزات المساحات حسب الموافقة الفورية أو اليدوية عند المالك، وطلبات الخبير من بوابته. الموافقة منفصلة عن الدفع. راجع حالة طلبك من صفحته الأصلية.");
                if(role=="admin")Link("Review applications", "الموافقات", "/Admin/Approvals"); else if(role=="owner")Link("My workspaces", "مساحاتي", "/Owners/Inventory"); break;
            case "security":
                reply.Message = T("Keep passwords, real card details, PINs and verification codes out of chat. Change your password through account settings or use Forgot password on sign-in. Each role's permissions are checked on the server. AI can explain a step but cannot approve, pay, send a message or change records.", "لا تبعث كلمة سر أو بيانات بطاقة حقيقية أو PIN أو رمز تحقق بالشات. غيّر كلمة السر من إعدادات الحساب أو استخدم نسيت كلمة المرور بصفحة الدخول. صلاحيات كل دور بتتفحص بالسيرفر. AI بشرحلك الخطوة، لكنه ما بوافق أو بدفع أو ببعت رسالة أو بغيّر سجلات.");Link("Settings", "الإعدادات", "/"+area+"/Settings"); break;
            default:
                reply.Message = T("NEXUS connects workspaces, expert consultations and messaging. You can compare workspace options and available 3D desks/rooms, find experts using your problem, manage reservations and use reviewed session notes/tasks. Each role has its own portal: members book, experts manage sessions, owners manage spaces, companies manage team reservations, and admins review applications. What would you like to do?", "NEXUS بتجمع مساحات العمل واستشارات الخبراء والرسائل. بتقدر تقارن المساحات وتختار ديسك أو غرفة من 3D، تلاقي خبير حسب مشكلتك، وتتابع الحجوزات وملاحظات ومهام الجلسات المُراجعة. لكل دور بوابته: العضو بحجز، الخبير بدير جلساته، المالك مساحاته، الشركة حجوزات الفريق، والأدمن المراجعة. شو بدك تعمل؟"); break;
        }
        if(reply.Suggestions.Count==0)reply.Suggestions=role switch {
            "expert" => ar?["كيف أشوف تفاصيل الجلسة؟", "كيف أشارك ملاحظات الجلسة؟"]:["How do I view session details?", "How do I share session notes?"],
            "owner" => ar?["كيف أضيف مساحة؟", "كيف أشوف طلبات الموافقة؟"]:["How do I add a workspace?", "How do I review requests?"],
            "admin" => ar?["كيف أراجع طلب موافقة؟", "كيف أتواصل مع المستخدم؟"]:["How do I review an application?", "How do I contact a user?"],
            _ => ar?["كيف أدفع؟", "كيف أوصل لبروفايلي؟", "شو دوام المساحة؟"]:["How do I pay?", "How do I open my profile?", "What are the workspace opening hours?"]};
        // Offer a next step rather than repeating the question that was just answered.
        reply.Suggestions = reply.Suggestions.Where(q => Detect(q) != topic).Take(3).ToList();
        if (reply.Suggestions.Count == 0) reply.Suggestions = ar ? ["كيف أوصل لبروفايلي؟", "كيف أشوف الإشعارات؟"] : ["How do I open my profile?", "How do I view notifications?"];
        return reply;
    }
}
