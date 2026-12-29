/* NEXUS — login/register UI. Credentials are posted to the ASP.NET account controller. */
document.addEventListener("DOMContentLoaded", () => {
  const NX = window.NX,
    $ = NX.$,
    $$ = NX.$$;
  const ROLE_IDS = ["user", "expert", "owner", "company", "admin"];
  const SERVER_STATE = document.getElementById("authServerState");
  let ROLE = ROLE_IDS.includes(SERVER_STATE?.dataset.role) ? SERVER_STATE.dataset.role
    : ROLE_IDS.includes(NX.qs("role")) ? NX.qs("role") : "user";
  const PAGE_MODE = ["login", "register", "forgot", "reset"].includes(document.body.dataset.authFlow)
    ? document.body.dataset.authFlow
    : ["login", "register"].includes(document.body.dataset.authPage) ? document.body.dataset.authPage : "login";
  document.body.classList.toggle("login-arranged", PAGE_MODE === "login");
  document.body.classList.toggle("register-arranged", PAGE_MODE === "register");
  const registrationDraft = { common: {}, roles: {} };
  const otpText = (en, ar) => document.documentElement.lang.startsWith("ar") ? ar : en;
  let renderTimer = 0;
  let loginChooser = null;
  if (!document.getElementById("authServerState") && location.pathname.toLowerCase().endsWith("/pages/" + PAGE_MODE + ".html")) {
    location.replace(`/Users/Account/${PAGE_MODE === "register" ? "Register" : "Login"}${location.search}`);
    return;
  }
  if (PAGE_MODE === "login" && NX.qs("mode") === "register" && ROLE !== "admin") {
    location.replace(NX.page("register", { role: ROLE, next: NX.qs("next") }));
    return;
  }
  const root = $("#authRoot"),
    tabs = $(".tabs"),
    card = $("#authCard");

  const COPIES = {
    user: {
      eyebrow: "Member sign in",
      words: ["workspaces.", "services.", "experts."],
      lead: "One network for",
      text: "Book a specific desk, request help from your seat and get matched with a local expert — all from one place.",
      perks: [
        "Choose your exact desk from a live floor plan",
        "Request services without leaving your seat",
        "AI-assisted expert matching, you stay in control",
      ],
      nouns: "member",
      tag: "Book desks, services and experts",
    },
    expert: {
      eyebrow: "Expert portal",
      words: ["new clients.", "better sessions.", "more people."],
      lead: "Bring your work to",
      text: "Offer paid consultations online, in person or inside a workspace — you set the hours and the rate.",
      perks: [
        "Receive session requests matched to your specialty",
        "Manage availability in a calendar",
        "Request payouts of your earnings",
      ],
      nouns: "expert",
      tag: "Offer paid consultations",
    },
    owner: {
      eyebrow: "Space owner portal",
      words: ["more workdays.", "better bookings.", "new ideas."],
      lead: "Make space for",
      text: "List your workspace, control availability and watch reservations and payouts in one dashboard.",
      perks: [
        "List spaces and block or release desks",
        "Confirm reservations and answer guests",
        "Track earnings and request payouts",
      ],
      nouns: "space owner",
      tag: "List and manage your spaces",
    },
    company: {
      eyebrow: "Company portal",
      words: ["better workdays.", "flexible spaces.", "the right experts."],
      lead: "Connect your team to",
      text: "Reserve desks and expert sessions for your whole team, pay from one wallet and keep spend under control.",
      perks: [
        "Book desks for any teammate",
        "Company wallet, invoices and monthly reports",
        "Rate every booking in one place",
      ],
      nouns: "company",
      tag: "Book and report for your team",
    },
    admin: {
      eyebrow: "Admin console",
      words: ["moving.", "trusted.", "in sync."],
      lead: "Keep the network",
      text: "Review listings, manage accounts, process payouts and tune platform rules. Authorised administrators only.",
      perks: [
        "Approve spaces, experts and companies",
        "Process payout requests",
        "Platform-wide settings",
      ],
      nouns: "admin",
      tag: "Staff only · authorised administrators",
    },
  };
  let COPY = COPIES[ROLE];
  function loginSubtitle() {
    const portal = { user: "الأعضاء", expert: "الخبراء", owner: "أصحاب المساحات", company: "الشركات", admin: "الإدارة" };
    return otpText(`Sign in to the ${COPY.nouns} portal.`, `سجّل الدخول إلى بوابة ${portal[ROLE]}.`);
  }
  let CAN_REGISTER = ROLE !== "admin";
  let mode = PAGE_MODE;
  let registrationDocPicker = null;
  let registrationEmail = null;
  const emailStep = () => NEEDS_DOCS ? 4 : 3;

  /* stage copy + tabs follow the chosen role */
  function applyRole(flip) {
    COPY = COPIES[ROLE];
    NEEDS_DOCS = ["expert", "owner", "company"].includes(ROLE);
    CAN_REGISTER = ROLE !== "admin";
    document.body.dataset.role = ROLE;
    document.body.dataset.portal = ROLE;
    if (!CAN_REGISTER && mode === "register" && PAGE_MODE !== "register") mode = "login";
    const tt = (x) => NX.i18n.t(x);
    const eyebrow = PAGE_MODE === "register" ? "Create your account" : PAGE_MODE === "forgot" ? "Password recovery" : PAGE_MODE === "reset" ? "Choose a new password" : COPY.eyebrow;
    $("#stEye").textContent = tt(eyebrow);
    $("#stH").innerHTML = `${NX.esc(tt(COPY.lead))}<br><span class="rotor" aria-live="off">${COPY.words.map((w) => `<b>${NX.esc(tt(w))}</b>`).join("")}</span>`;
    if (tabs) {
      const reg = $("[data-mode=register]", tabs);
      if (reg) reg.hidden = !CAN_REGISTER;
      tabs.classList.toggle("single", !CAN_REGISTER);
    }
    const switchCopy = $("#authSwitchCopy"), switchLink = $("#authSwitchLink"), authSwitch = $("#authSwitch");
    if (authSwitch) authSwitch.hidden = !CAN_REGISTER || !["login", "register"].includes(PAGE_MODE);
    if (switchCopy && switchLink) {
      const next = NX.qs("next");
      if (PAGE_MODE === "register") {
        switchCopy.textContent = tt("Already have an account?");
        switchLink.textContent = tt("Sign in");
        switchLink.href = NX.page("login", { role: ROLE, next });
      } else {
        switchCopy.textContent = tt("New to NEXUS?");
        switchLink.textContent = tt("Create account");
        switchLink.href = NX.page("register", { role: ROLE, next });
      }
    }
    syncPass(flip);
    const pageTitle = PAGE_MODE === "register" ? "Create account" : PAGE_MODE === "forgot" ? "Forgot password" : PAGE_MODE === "reset" ? "Reset password" : "Sign in";
    document.title = pageTitle + " · " + NX.ROLES[ROLE].label + " | NEXUS";
    if (flip) {
      const c = $(".stage-copy");
      c.classList.remove("flip");
      void c.offsetWidth;
      c.classList.add("flip");
    }
  }
  /* choose a portal: update copy, orbit, address bar and the form */
  function selectRole(r) {
    if (r === ROLE || !ROLE_IDS.includes(r)) return;
    if (PAGE_MODE === "register") {
      // Keep drafts only in this page's memory; never persist credentials to browser storage.
      ["fName", "fEmail", "fCity", "fPass", "fPass2"].forEach(id => {
        const input = $("#" + id, root); if (input) registrationDraft.common[id] = input.value;
      });
      const draft = registrationDraft.roles[ROLE] ||= {};
      ["fTitle", "fCompany", "fIndustry"].forEach(id => {
        const input = $("#" + id, root); if (input) draft[id] = input.value;
      });
    }
    ROLE = r;
    applyRole(true);
    const currentUrl = new URL(location.href);
    currentUrl.searchParams.set("role", ROLE);
    history.replaceState(null, "", currentUrl.pathname + currentUrl.search + currentUrl.hash);
    if (PAGE_MODE === "login" && $("form", root)) {
      // Account selection changes context, not the credential form or its input state.
      $("input[name='Role']", root).value = ROLE;
      $(".form-sub", root).textContent = loginSubtitle();
      $(".forgot-row a", root).href = `/Users/Account/ForgotPassword?role=${encodeURIComponent(ROLE)}`;
      return;
    }
    render(false);
  }

  const field = (id, type, label, extra = "") => {
    const names = { fName: "Name", fEmail: "Email", fPass: "Password", fPass2: "ConfirmPassword", fCity: "City", fTitle: "Title", fCompany: "CompanyName", fIndustry: "Industry" };
    return `<div class="fl ${type === "password" ? "has-eye" : ""}"><input id="${id}" name="${names[id] || id}" type="${type}" placeholder=" " autocomplete="${extra}" required><label for="${id}">${label}</label>${type === "password" ? `<button type="button" class="eye" aria-label="Show password"><svg class="i"><use href="#i-eye"/></svg></button>` : ""}<div class="err" role="alert"></div></div>`;
  };
  const select = (id, label, opts) => {
    const names = { fCity: "City", fIndustry: "Industry" };
    return `<div class="fl reg-select"><label class="reg-select-label" for="${id}">${label}</label><select id="${id}" name="${names[id] || id}" class="sel" required><option value="" disabled selected>${label}</option>${opts.map((o) => `<option value="${NX.esc(o)}">${NX.esc(o)}</option>`).join("")}</select><div class="err" role="alert"></div></div>`;
  };
  let NEEDS_DOCS = ["expert", "owner", "company"].includes(ROLE);
  let step = 1;
  const submit = (txt) =>
    `<button class="btn btn-primary btn-lg go" type="submit" style="width:100%"><span class="lbl">${txt}</span><span class="spin"></span><span class="okc"><svg class="i"><use href="#i-check"/></svg></span></button>`;

  const serverState = () => $("#authServerState");
  const nativeForm = (pageMode) => {
    const state = serverState();
    const token = $("input[name='__RequestVerificationToken']", state);
    const action = { register: "Register", login: "Login", forgot: "ForgotPassword", reset: "ResetPassword" }[pageMode] || "Login";
    return `<form class="form-stack" method="post" action="/Users/Account/${action}" novalidate>
      <input type="hidden" name="Role" value="${NX.esc(ROLE)}">
      <input type="hidden" name="returnUrl" value="${NX.esc((state && state.dataset.next) || NX.qs("next") || "")}">
      ${token ? `<input type="hidden" name="__RequestVerificationToken" value="${NX.esc(token.value)}">` : ""}`;
  };

  function view() {
    if (mode === "forgot" && serverState()?.dataset.success) {
      const t = (text) => NX.esc(NX.i18n.t(text));
      return `<section class="recovery-confirmation form-stack" role="status" tabindex="-1" aria-labelledby="recoveryTitle">
        <span class="recovery-mail" aria-hidden="true"><svg viewBox="0 0 32 32" fill="none"><rect x="4" y="7" width="24" height="18" rx="4" stroke="currentColor" stroke-width="1.7"/><path d="m5 9 11 8L27 9" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"/></svg></span>
        <div><h2 class="form-title" id="recoveryTitle">${t("Check your email")}</h2>
        <p class="form-sub">${t("If an active account uses this email, you’ll receive a password reset link. Check your inbox and Spam folder.")}</p></div>
        <p class="recovery-address" dir="ltr">${NX.esc(serverState().dataset.email || "")}</p>
        <p class="recovery-expiry">${t("The link is valid for 2 minutes and can only be used once.")}</p>
        <a class="btn btn-primary btn-lg" href="/Users/Account/Login?role=${encodeURIComponent(ROLE)}">${t("Back to sign in")}</a>
        <a class="link recovery-back" href="/Users/Account/ForgotPassword?role=${encodeURIComponent(ROLE)}">${t("Use a different email")}</a>
      </section>`;
    }
    if (mode === "forgot")
      return `${nativeForm("forgot")}<div><h2 class="form-title">Forgot your password?</h2><p class="form-sub">Enter the email on your account and we’ll send a reset link if it exists.</p></div>${field("fEmail", "email", "Email", "email")}<div class="err banner" id="fErr" role="alert" hidden></div>${submit("Send reset link")}<a class="link recovery-back" href="/Users/Account/Login?role=${encodeURIComponent(ROLE)}">Back to sign in</a></form>`;
    if (mode === "reset") {
      const state = serverState();
      return `${nativeForm("reset")}<div><h2 class="form-title">Choose a new password</h2><p class="form-sub">Use a password you haven’t used before.</p></div><input type="hidden" id="fResetEmail" name="Email" value="${NX.esc(state?.dataset.email || "")}"><input type="hidden" name="Token" value="${NX.esc(state?.dataset.resetToken || "")}">${field("fPass", "password", "New password", "new-password")}${field("fPass2", "password", "Confirm new password", "new-password")}<div class="err banner" id="fErr" role="alert" hidden></div>${submit("Change password")}<a class="link recovery-back" href="/Users/Account/Login?role=${encodeURIComponent(ROLE)}">Back to sign in</a></form>`;
    }
    if (mode === "login")
      return `${nativeForm("login")}
      <div><h2 class="form-title">Welcome back</h2><p class="form-sub" data-no-i18n>${NX.esc(loginSubtitle())}</p>${NX.qs("next") ? `<div class="banner" role="status">Sign in or create an account to continue.</div>` : ""}</div>
      <div class="login-role-slot"></div>${field("fEmail", "email", "Email", "email")}${field("fPass", "password", "Password", "current-password")}<div class="forgot-row"><a class="link" href="/Users/Account/ForgotPassword?role=${encodeURIComponent(ROLE)}">Forgot password?</a></div>
      <div class="err banner" id="fErr" role="alert" hidden></div>${submit("Sign in")}</form>`;
    if (ROLE === "admin")
      return `<div class="admin-register-state" role="status"><span class="admin-register-kicker">STAFF ACCESS</span><h2 class="form-title">Admin accounts are managed by NEXUS</h2><p class="form-sub">Public sign-up is not available for administrators. Choose another account type below to create an account, or sign in to the admin console.</p><a class="btn btn-primary btn-lg" href="${NX.page("login", { role: "admin", next: NX.qs("next") })}">Go to admin sign in</a></div>`;
    const extra =
      ROLE === "expert"
        ? field(
            "fTitle",
            "text",
            "Professional headline",
            "organization-title",
          ) + select("fCity", "Governorate", ["Amman", "Ajloun", "Aqaba", "Balqa", "Irbid", "Jerash", "Karak", "Ma'an", "Madaba", "Mafraq", "Tafilah", "Zarqa"])
        : ROLE === "company"
          ? field("fCompany", "text", "Company name", "organization") +
            select("fIndustry", "Industry", [
              "Software",
              "Consulting",
              "Marketing",
              "Finance",
              "Education",
              "Retail",
              "Other",
            ]) + select("fCity", "Governorate", ["Amman", "Ajloun", "Aqaba", "Balqa", "Irbid", "Jerash", "Karak", "Ma'an", "Madaba", "Mafraq", "Tafilah", "Zarqa"])
          : select("fCity", "Governorate", ["Amman", "Ajloun", "Aqaba", "Balqa", "Irbid", "Jerash", "Karak", "Ma'an", "Madaba", "Mafraq", "Tafilah", "Zarqa"]);
    return `${nativeForm("register").replace('novalidate>', 'enctype="multipart/form-data" novalidate>')}
      <div><h2 class="form-title">Create your ${COPY.nouns} account</h2><p class="form-sub">${NX.esc(NX.i18n.t("Your account, one step at a time."))}</p>${NX.qs("next") ? `<div class="banner" role="status">Create your account to continue with your booking.</div>` : ""}</div>
      <div class="register-role-slot"></div>
      <ol class="register-progress" aria-label="${NX.esc(NX.i18n.t("Registration progress"))}">${["Your details", "Password", ...(NEEDS_DOCS ? [otpText("Documents", "المستندات")] : []), otpText("Verify email", "تأكيد البريد")].map((label, i) => `<li data-reg-progress="${i + 1}"><span>${i + 1}</span><b>${NX.esc(NX.i18n.t(label))}</b></li>`).join("")}</ol>
      <section class="reg-panel reg-s1" id="regS1" data-register-step="1" aria-label="${NX.esc(NX.i18n.t("Your details"))}">${field("fName", "text", ROLE === "company" ? "Your full name" : "Full name", "name")}${field("fEmail", "email", "Email", "email")}${extra}
      </section>
      <section class="reg-panel reg-security" id="regSecurity" data-register-step="2" hidden aria-label="${NX.esc(NX.i18n.t("Password"))}">${field("fPass", "password", "Password", "new-password")}
      <div class="password-guide"><p>${NX.esc(NX.i18n.t("Password requirements"))}</p>
      <div class="meter" data-s="0" aria-hidden="true"><i></i><i></i><i></i><i></i><span></span></div>
      <ul class="pw-rules" id="pwRules" aria-live="polite" aria-label="Password requirements">
        <li data-r="len"><i></i><span>At least 8 characters</span></li>
        <li data-r="letter"><i></i><span>A letter</span></li>
        <li data-r="digit"><i></i><span>A number</span></li>
        <li data-r="case" class="opt"><i></i><span>Upper and lower case (stronger)</span></li>
        <li data-r="sym" class="opt"><i></i><span>A symbol such as ! or # (stronger)</span></li>
      </ul></div>
      ${field("fPass2", "password", "Confirm password", "new-password")}</section>
      ${NEEDS_DOCS ? `<section class="reg-panel reg-s2" id="regS2" data-register-step="3" hidden aria-label="${NX.esc(NX.i18n.t("Verification"))}"><div class="vf-reg"><h3 class="vf-reg-h">${NX.ic("shield")} Verification documents</h3><p class="form-sub">${ROLE === "owner" ? otpText("Required: a deed or lease contract, plus a business licence.", "أرفق سند ملكية أو عقد إيجار، بالإضافة إلى رخصة مهن.") : ROLE === "expert" ? otpText("Attach a CV or professional certificate, or add your portfolio link. One is enough.", "أرفق سيرتك الذاتية أو شهادة مهنية أو رابط معرض أعمالك. يكفي خيار واحد.") : otpText("Attach at least one company document for admin review.", "أرفق مستندًا واحدًا على الأقل يخص الشركة لمراجعة الإدارة.")}</p><div id="vfHost"></div></div><input type="hidden" name="VerificationDocumentType" id="fVerificationDocumentType"></section>` : ""}
      <section class="reg-panel reg-email" data-register-step="${emailStep()}" hidden aria-labelledby="regEmailTitle">
        <div class="reg-email-icon">${NX.ic("mail")}</div>
        <h3 id="regEmailTitle" tabindex="-1">${otpText("Verify your email", "أكّد بريدك الإلكتروني")}</h3>
        <p id="regEmailHelp">${otpText("We’ll send a 6-digit code to", "سنرسل رمزًا من ٦ أرقام إلى")}</p>
        <bdi id="regEmailAddress" class="reg-email-address"></bdi>
        <div id="regEmailChallenge" hidden>
          <label for="fCode">${otpText("Verification code", "رمز التحقق")}</label>
          <div class="reg-code-entry" dir="ltr">
            <input id="fCode" type="text" inputmode="numeric" autocomplete="one-time-code" aria-describedby="regEmailHelp">
            <div class="reg-code-slots" aria-hidden="true">${"<span></span>".repeat(6)}</div>
          </div>
          <p class="reg-code-clock"><span id="regCodeTime" dir="ltr"></span> <span id="regCodeExpiry"></span></p>
          <button type="button" class="reg-back" id="sendCode">${otpText("Resend code", "أعد إرسال الرمز")}</button>
        </div>
        <p id="codeStatus" role="status" class="reg-code-status"></p>
        <input type="hidden" name="EmailVerificationTicket">
      </section>
      <div class="err banner" id="fErr" role="alert" hidden></div><div class="register-actions"><button class="reg-back" type="button" id="regBack" hidden>${NX.ic("arrow-l")}<span>Back</span></button>${submit("Next")}</div></form>`;
  }

  function render(animate) {
    clearTimeout(renderTimer);
    const paint = () => {
      const firstPaint = !root.firstElementChild;
      const restoreChooserFocus = loginChooser?.contains(document.activeElement);
      if (tabs) {
        tabs.dataset.mode = mode;
        $$('[role=tab]', tabs).forEach((t) =>
          t.setAttribute("aria-selected", t.dataset.mode === mode),
        );
      }
      root.innerHTML = view();
      if (PAGE_MODE === "login" && loginChooser) $(".login-role-slot", root)?.append(loginChooser);
      if (PAGE_MODE === "register" && loginChooser) $(".register-role-slot", root)?.append(loginChooser);
      root.classList.remove("out");
      root.classList.toggle("in", firstPaint && !NX.reduced);
      bind();
      if (PAGE_MODE === "register" && ROLE !== "admin") {
        Object.entries({ ...registrationDraft.common, ...registrationDraft.roles[ROLE] }).forEach(([id, value]) => {
          const input = $("#" + id, root); if (input) { input.value = value; input.dispatchEvent(new Event("input", { bubbles: true })); }
        });
        setStep(1, false);
        if (serverState()?.dataset.error) { $("#fErr", root).textContent = serverState().dataset.error; $("#fErr", root).hidden = false; }
      }
      if (restoreChooserFocus) loginChooser.querySelector('[aria-checked="true"]')?.focus({ preventScroll: true });
    };
    if (animate && !NX.reduced) {
      root.classList.add("out");
      renderTimer = setTimeout(paint, 180);
    } else paint();
  }

  function signedInBox() {
    const u = NX.Auth.user();
    if (!u) return false;
    const same = u.role === ROLE;
    root.innerHTML = `<div class="form-stack"><div><h2 class="form-title">You are signed in</h2><p class="form-sub">${NX.esc(u.name)} · ${NX.esc(NX.ROLES[u.role].label)} account</p></div>
      <a class="btn btn-primary btn-lg" style="width:100%" href="${NX.page(NX.ROLES[u.role].home)}">${u.role === "user" ? "Go to my bookings" : "Go to my dashboard"}</a>
      <button class="btn btn-ghost" type="button" id="signOutHere" style="width:100%">Sign out${same ? "" : " to use a different account"}</button></div>`;
    $("#signOutHere").addEventListener("click", () => {
      NX.Auth.logout();
    });
    return true;
  }

  function setStep(n, focus = true) {
    step = n;
    const panels = $$("[data-register-step]", root);
    if (!panels.length) return;
    panels.forEach(panel => { panel.hidden = Number(panel.dataset.registerStep) !== n; });
    document.dispatchEvent(new CustomEvent("nx:registration-step", { detail: { step: n } }));
    $$("[data-reg-progress]", root).forEach(item => {
      const index = Number(item.dataset.regProgress);
      item.classList.toggle("is-done", index < n);
      if (index === n) item.setAttribute("aria-current", "step"); else item.removeAttribute("aria-current");
    });
    const label = n === emailStep() ? otpText("Send verification code", "إرسال رمز التحقق") : NX.i18n.t("Next");
    $(".go .lbl", root).textContent = label;
    $(".go", root).setAttribute("aria-label", label);
    registrationEmail?.paint();
    $("#regBack", root).hidden = n === 1;
    $(".register-role-slot", root).hidden = n !== 1;
    $("#fErr", root).hidden = true;
    if (focus) {
      const panel = panels.find(panel => !panel.hidden);
      const target = n === emailStep() ? $("#regEmailTitle", panel)
        : $("input:not([hidden]), .reg-doc-attach", panel);
      target?.focus();
    }
  }
  function bind() {
    step = 1;
    registrationDocPicker = null;
    const confirmation = $(".recovery-confirmation", root);
    if (confirmation) { confirmation.focus({ preventScroll: true }); return; }
    const form = $("form", root);
    if (!form) return;
    registrationEmail = mode === "register" ? bindRegistrationEmail(form) : null;
    if (mode === "register" && NEEDS_DOCS) registrationDocPicker = NX.docPicker($("#vfHost", root), ROLE);
    const back = $("#regBack", root);
    if (back) back.addEventListener("click", () => setStep(Math.max(1, step - 1)));
    $$(".eye", root).forEach((b) =>
      b.addEventListener("click", () => {
        const inp = b.closest(".fl").querySelector("input");
        const show = inp.type === "password";
        inp.type = show ? "text" : "password";
        b.setAttribute("aria-label", NX.i18n.t(show ? "Hide password" : "Show password"));
        b.setAttribute("aria-pressed", String(show));
        b.firstElementChild.firstElementChild.setAttribute("href", show ? "#i-eye-off" : "#i-eye");
      }),
    );
    const meter = $(".meter", root);
    const RULES = { len: (v) => v.length >= 8, letter: (v) => /[A-Za-z]/.test(v), digit: (v) => /\d/.test(v), case: (v) => /[A-Z]/.test(v) && /[a-z]/.test(v), sym: (v) => /[^A-Za-z0-9]/.test(v) };
    const rules = $("#pwRules", root);
    const paintPass = () => {
      const v = $("#fPass").value;
      let s = 0;
      if (rules) $$("li", rules).forEach((li) => {
        const met = !!v && RULES[li.dataset.r](v);
        li.classList.toggle("ok", met);
        li.setAttribute("aria-label", NX.i18n.t(met ? "Met" : "Not met") + ": " + li.textContent.trim());
      });
      if (meter) {
        if (v.length >= 8) s++;
        if (v.length >= 11) s++;
        if (RULES.case(v)) s++;
        if (RULES.digit(v) && RULES.sym(v)) s++;
        if (!v) s = 0;
        meter.dataset.s = s;
        $("span", meter).textContent = NX.i18n.t(["", "Weak", "Fair", "Good", "Strong"][s]);
      }
      const p2 = $("#fPass2");
      if (p2) { const f = p2.closest(".fl"); f.classList.toggle("ok", !!p2.value && p2.value === v); if (p2.value && p2.value !== v) { f.classList.add("bad"); $(".err", f).textContent = "Passwords do not match."; } else if (f.classList.contains("bad")) { f.classList.remove("bad"); $(".err", f).textContent = ""; } }
    };
    if (rules) { $("#fPass").setAttribute("aria-describedby", "pwRules"); $("#fPass").addEventListener("input", paintPass); const p2 = $("#fPass2"); if (p2) p2.addEventListener("input", paintPass); }
    /* ticks on valid name / email / company as the visitor types */
    const CHECKS = { fName: (v) => v.trim().length >= 2, fEmail: (v) => /^\S+@\S+\.\S+$/.test(v.trim()), fCompany: (v) => v.trim().length >= 2, fTitle: (v) => v.trim().length >= 4 };
    if (mode === "register") Object.keys(CHECKS).forEach((id) => { const el = $("#" + id, root); if (el) { const run = () => el.closest(".fl").classList.toggle("ok", CHECKS[id](el.value)); el.addEventListener("input", run); el.addEventListener("blur", () => { if (el.value && !CHECKS[id](el.value)) el.closest(".fl").classList.add("bad"), ($(".err", el.closest(".fl")).textContent = id === "fEmail" ? "Enter a valid email address." : "Please complete this field."); }); } });
    const state = serverState();
    if (state) {
      const email = $("#fEmail", root), name = $("#fName", root), city = $("#fCity", root);
      if (email) email.value = state.dataset.email || "";
      if (name) name.value = state.dataset.name || "";
      if (city && state.dataset.city) city.value = state.dataset.city;
      const title = $("#fTitle", root), company = $("#fCompany", root), industry = $("#fIndustry", root);
      if (title) title.value = state.dataset.title || "";
      if (company) company.value = state.dataset.company || "";
      if (industry && state.dataset.industry) industry.value = state.dataset.industry;
      if (state.dataset.error) { const box = $("#fErr", root); if (box) { box.textContent = state.dataset.error; box.hidden = false; } }
      if (state.dataset.success) { const box = document.createElement("div"); box.className = "banner"; box.setAttribute("role", "status"); box.textContent = state.dataset.success; const intro = $(".form-sub", root); if (intro) intro.after(box); }
    }
    $$("input", root).forEach((i) =>
      i.addEventListener("input", () => {
        if (!i.closest(".fl")) return;
        i.closest(".fl").classList.remove("bad");
        $(".err", i.closest(".fl")).textContent = "";
        $("#fErr").hidden = true;
        if (rules && ["fPass", "fPass2"].includes(i.id)) paintPass();
      }),
    );
    form.addEventListener("submit", onSubmit);
    if (mode === "register") $$("select", root).forEach(select => select.addEventListener("change", () => {
      const field = select.closest(".fl");
      if (field) { field.classList.remove("bad"); $(".err", field).textContent = ""; }
      $("#fErr", root).hidden = true;
    }));
  }

  const bad = (id, msg) => {
    const f = $("#" + id).closest(".fl");
    f.classList.add("bad");
    $(".err", f).textContent = msg;
  };
  const shake = () => {
    card.classList.remove("shake");
    void card.offsetWidth;
    card.classList.add("shake");
  };

  async function postCode(form, action, code) {
    const body = new URLSearchParams({ email: form.elements.Email.value.trim(),
      __RequestVerificationToken: form.elements.__RequestVerificationToken.value });
    if (code !== undefined) body.set("code", code);
    let response;
    try { response = await fetch("/Users/Account/" + action, { method: "POST", body }); }
    catch { throw new Error(otpText("Connection failed. Try again.", "تعذّر الاتصال. حاول مرة أخرى.")); }
    if (response.status === 429) throw new Error(otpText("Please wait a minute before trying again.", "انتظر دقيقة قبل المحاولة مجددًا."));
    if (!response.ok) { const error = new Error(action === "VerifyRegistrationCode" && response.status === 400
      ? otpText("Invalid or expired code. Check it or request a new one.", "الرمز خاطئ أو منتهي الصلاحية. تحقّق منه أو اطلب رمزًا جديدًا.")
      : otpText("Email verification is unavailable. Try again shortly.", "تعذّر تأكيد البريد حاليًا. حاول بعد قليل."));
      error.otpRejected = action === "VerifyRegistrationCode" && response.status === 400;
      throw error;
    }
    return response;
  }

  function bindRegistrationEmail(form) {
    const email = form.elements.Email, ticket = form.elements.EmailVerificationTicket;
    const code = $("#fCode", form), status = $("#codeStatus", form);
    const challenge = $("#regEmailChallenge", form), resend = $("#sendCode", form);
    const submitButton = $(".go", form);
    const panel = challenge.closest(".reg-email");
    const resultCard = document.createElement("div");
    resultCard.className = "reg-otp-result"; resultCard.hidden = true;
    resultCard.innerHTML = `<div class="reg-otp-result-label"><i></i><span></span></div><div class="reg-otp-finger-shell" aria-hidden="true"><svg class="reg-otp-finger" viewBox="0 0 200 200" fill="none" stroke="currentColor" stroke-linecap="round" stroke-linejoin="round">
    <path style="--i:0" d="M43 46C59 29 80 20 101 20c35 0 63 18 77 43"/><path style="--i:1" d="M29 65c16-27 42-40 72-40 38 0 67 22 77 51"/><path style="--i:2" d="M22 86c11-35 42-54 78-54 39 0 71 25 78 62"/><path style="--i:3" d="M22 105c4-39 35-64 76-64 38 0 67 25 72 62 2 17 0 33-7 47"/><path style="--i:4" d="M31 128c0-44 26-77 66-77 35 0 64 23 64 60 0 22-4 36-13 51"/><path style="--i:5" d="M41 144c-2-45 20-84 56-84 31 0 54 22 54 52 0 24-6 44-16 59"/><path style="--i:6" d="M53 155c-4-39 8-81 43-85 29-3 46 18 46 43 0 26-8 47-19 63"/><path style="--i:7" d="M65 166c-9-33-3-80 30-87 23-5 38 12 37 35-1 27-8 47-20 65"/><path style="--i:8" d="M77 176c-12-29-9-75 17-85 17-7 29 5 29 23 0 25-8 48-21 65"/><path style="--i:9" d="M87 180c-12-26-10-66 6-78 10-7 20-1 20 13 0 23-7 45-16 58"/><path style="--i:10" d="M91 158c-7-16-7-34 1-44 4-5 11-3 11 5 0 13-4 27-9 37"/><path style="--i:11" d="M179 113c1 9 0 20-3 29M25 116c0 12 3 22 7 31M47 163c5 8 12 14 20 19"/></svg><div class="reg-otp-scan"></div><div class="reg-otp-badge"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-linecap="round" stroke-linejoin="round"><path/></svg></div></div><div class="reg-otp-result-copy" role="status" aria-live="polite"><strong tabindex="-1"></strong><p></p></div><button type="button" class="reg-otp-retry" hidden></button>`;
    panel.append(resultCard);
    let expiresAt = 0, resendAt = 0, timer, busy = false, resultState = "", committing = false;
    const retry = $(".reg-otp-retry", resultCard);
    retry.textContent = otpText("Try again", "حاول مجددا");
    function clearResult() { resultState = ""; delete panel.dataset.otpResult; resultCard.hidden = true; }
    function showResult(ok) {
      resultState = ok ? "verified" : "rejected"; panel.dataset.otpResult = resultState;
      resultCard.hidden = true;
      $(".reg-otp-result-label span", resultCard).textContent = ok ? otpText("EMAIL VERIFIED", "تم تأكيد البريد") : otpText("CODE REJECTED", "تم رفض الرمز");
      $(".reg-otp-result-copy strong", resultCard).textContent = ok ? otpText("Your email is verified.", "تم تأكيد بريدك.") : otpText("Code not accepted.", "الرمز غير مقبول.");
      $(".reg-otp-result-copy p", resultCard).textContent = ok ? otpText("Completing your registration...", "جارٍ إكمال التسجيل...") : otpText("Check the code or request a new one.", "تحقق من الرمز أو اطلب رمزا جديدا.");
      $(".reg-otp-badge path", resultCard).setAttribute("d", ok ? "M5 12l4.5 4.5L19 7" : "M6 6L18 18M18 6L6 18");
      retry.hidden = ok; void resultCard.offsetWidth; resultCard.hidden = false; paint();
      (ok ? $(".reg-otp-result-copy strong", resultCard) : retry).focus({ preventScroll: true });
    }
    retry.addEventListener("click", () => { if (resultState !== "rejected" || busy) return; clearResult(); paint(); if (secondsUntil(expiresAt)) { code.focus(); code.select(); } else resend.focus(); });
    const secondsUntil = deadline => Math.max(0, Math.ceil((deadline - Date.now()) / 1000));

    function paint() {
      if (!form.isConnected) { clearInterval(timer); return; }
      const issued = expiresAt > 0, remaining = secondsUntil(expiresAt);
      const wait = secondsUntil(resendAt);
      $("#regEmailAddress", form).textContent = email.value.trim();
      if (step !== emailStep() && resultState === "rejected") clearResult();
      challenge.hidden = !issued || !!resultState;
      $("#regEmailHelp", form).textContent = issued
        ? otpText("Enter the code we sent to", "أدخل الرمز الذي أرسلناه إلى")
        : otpText("We’ll send a 6-digit code to", "سنرسل رمزًا من ٦ أرقام إلى");
      $("#regCodeTime", form).textContent = remaining ? Math.floor(remaining / 60) + ":" + String(remaining % 60).padStart(2, "0") : "";
      $("#regCodeExpiry", form).textContent = remaining ? otpText("until the code expires", "حتى انتهاء صلاحية الرمز") : otpText("Code expired. Request a new one.", "انتهت صلاحية الرمز. اطلب رمزًا جديدًا.");
      const resendLabel = otpText("Resend code", "أعد إرسال الرمز");
      resend.textContent = wait ? resendLabel + " (" + wait + ")" : resendLabel;
      resend.disabled = busy || wait > 0;
      code.disabled = issued && (!remaining || busy || committing || !!resultState);
      if (step === emailStep()) {
        const label = issued ? otpText("Verify and create account", "تأكيد البريد وإنشاء الحساب") : otpText("Send verification code", "إرسال رمز التحقق");
        $(".lbl", submitButton).textContent = label;
        submitButton.setAttribute("aria-label", label);
      }
      submitButton.disabled = busy || committing || !!resultState || (step === emailStep() && issued && !remaining);
      $("#regBack", form).disabled = busy || committing;
      if (!remaining && !wait) clearInterval(timer);
    }

    function paintDigits() {
      code.value = code.value.replace(/[٠-٩۰-۹]/g, digit => String(digit.charCodeAt(0) & 15)).replace(/\D/g, "").slice(0, 6);
      $$(".reg-code-slots span", form).forEach((slot, index) => {
        slot.textContent = code.value[index] || "";
        slot.classList.toggle("is-current", index === Math.min(code.value.length, 5));
      });
    }

    async function send() {
      if (busy || committing || secondsUntil(resendAt)) return;
      clearResult();
      const address = email.value.trim(), requestedAt = Date.now();
      status.textContent = "";
      busy = true;
      paint();
      try {
        await postCode(form, "SendRegistrationCode");
        if (!form.isConnected || email.value.trim() !== address) return;
        expiresAt = requestedAt + 120_000;
        resendAt = requestedAt + 60_000;
        ticket.value = code.value = "";
        code.removeAttribute("aria-invalid");
        paintDigits();
        status.textContent = otpText("Code sent. Check your inbox or spam folder.", "أُرسل الرمز. تحقّق من البريد الوارد أو الرسائل غير المرغوب فيها.");
        clearInterval(timer);
        timer = setInterval(paint, 1000);
      } catch (error) {
        status.textContent = error.message;
      } finally {
        busy = false;
        paint();
        if (step === emailStep() && secondsUntil(expiresAt)) code.focus();
      }
    }

    email.addEventListener("input", () => {
      clearResult(); committing = false;
      expiresAt = resendAt = 0;
      ticket.value = code.value = status.textContent = "";
      paintDigits();
      paint();
    });
    code.addEventListener("input", () => { paintDigits(); code.removeAttribute("aria-invalid"); status.textContent = ""; });
    resend.addEventListener("click", send);
    paintDigits();
    return {
      paint,
      async verify() {
        if (busy || committing || resultState) return false;
        if (!expiresAt) { await send(); return false; }
        if (!secondsUntil(expiresAt)) { paint(); return false; }
        if (!/^\d{6}$/.test(code.value)) {
          status.textContent = otpText("Enter all 6 digits.", "أدخل الأرقام الستة.");
          code.setAttribute("aria-invalid", "true");
          code.focus();
          return false;
        }
        busy = true;
        paint();
        const address = email.value.trim();
        try {
          const response = await postCode(form, "VerifyRegistrationCode", code.value);
          const result = await response.json();
          if (!form.isConnected || email.value.trim() !== address || step !== emailStep()) return false;
          if (typeof result.ticket !== "string" || !result.ticket) throw new Error(otpText("Email verification is unavailable. Try again shortly.", "تعذر التحقق من البريد."));
          ticket.value = result.ticket; committing = true; showResult(true);
          await new Promise(resolve => setTimeout(resolve, NX.reduced || matchMedia("(prefers-reduced-motion: reduce)").matches ? 100 : 2050));
          if (!form.isConnected || email.value.trim() !== address || step !== emailStep() || !ticket.value) { committing = false; clearResult(); return false; }
          return true;
        } catch (error) {
          status.textContent = error.message;
          if (form.isConnected && email.value.trim() === address && step === emailStep() && error.otpRejected) { ticket.value = ""; code.setAttribute("aria-invalid", "true"); showResult(false); }
          else code.setAttribute("aria-invalid", "true");
          return false;
        } finally { busy = false; paint(); }
      }
    };
  }

  async function onRegisterSubmit(e) {
    const form = e.currentTarget;
    const value = id => $("#" + id, root)?.value || "";
    const validations = [
      [1, "fName", value("fName").trim().length >= 2, "Please enter your name."],
      [1, "fEmail", /^\S+@\S+\.\S+$/.test(value("fEmail").trim()), "Enter a valid email address."],
      [1, "fCity", !!value("fCity"), "Choose your governorate."],
      ...(ROLE === "expert" ? [[1, "fTitle", value("fTitle").trim().length >= 3, "Enter a professional headline."]] : []),
      ...(ROLE === "company" ? [[1, "fCompany", value("fCompany").trim().length >= 2, "Enter your company name."], [1, "fIndustry", !!value("fIndustry"), "Choose your industry."]] : []),
      [2, "fPass", value("fPass").length >= 8 && /[A-Za-z]/.test(value("fPass")) && /\d/.test(value("fPass")), "Use 8+ characters with at least one letter and one number."],
      [2, "fPass2", !!value("fPass2") && value("fPass2") === value("fPass"), "Passwords do not match."]
    ];
    const finalStep = emailStep();
    const failed = validations.filter(([section, , valid]) => !valid && (section === step || step === finalStep));
    if (failed.length) {
      if (failed[0][0] !== step) setStep(failed[0][0], false);
      failed.forEach(([, id, , message]) => bad(id, NX.i18n.t(message)));
      shake();
      const invalid = $("#" + failed[0][1], root);
      const trigger = document.getElementById(failed[0][1] + "Trigger");
      if (trigger) trigger.setAttribute("aria-invalid", "true");
      (trigger || invalid)?.focus(); return;
    }
    if (NEEDS_DOCS && step >= 3 && !registrationDocPicker?.check()) {
      if (step !== 3) { setStep(3, false); registrationDocPicker?.check(); }
      shake(); return;
    }
    if (step < finalStep) { setStep(step + 1); return; }
    if (!await registrationEmail.verify()) return;
    if (NEEDS_DOCS) {
      const input = $(".vf-file", root), transfer = new DataTransfer();
      registrationDocPicker.uploadFiles().forEach(file => transfer.items.add(file));
      input.name = "VerificationFiles"; input.files = transfer.files;
      $("#fVerificationDocumentType", root).value = registrationDocPicker.docType();
      form.querySelectorAll('[name="VerificationDocumentTypes"]').forEach(el => el.remove());
      registrationDocPicker.documentTypes().forEach(type => {
        const hidden = document.createElement("input");
        hidden.type = "hidden"; hidden.name = "VerificationDocumentTypes"; hidden.value = type;
        form.appendChild(hidden);
      });
    }
    const btn = $(".go", root); btn.classList.add("loading"); btn.disabled = true;
    scene?.surge();
    HTMLFormElement.prototype.submit.call(form);
  }

  function onSubmit(e) {
    e.preventDefault();
    if (mode === "register") { onRegisterSubmit(e); return; }
    const email = ($("#fEmail")?.value || $("#fResetEmail")?.value || "").trim(),
      pass = $("#fPass")?.value || "";
    let ok = true;
    if (mode !== "reset" && !/^\S+@\S+\.\S+$/.test(email)) {
      bad("fEmail", "Enter a valid email address.");
      ok = false;
    }
    const needsPassword = ["login", "register", "reset"].includes(mode);
    const strongPassword = ["register", "reset"].includes(mode);
    if (needsPassword && (strongPassword ? !(pass.length >= 8 && /\d/.test(pass) && /[A-Za-z]/.test(pass)) : !pass)) {
      bad(
        "fPass",
        strongPassword
          ? "Use 8+ characters with at least one letter and one number."
          : "Enter your password.",
      );
      ok = false;
    }
    if (strongPassword && ok !== false && pass !== $("#fPass2").value) {
      bad("fPass2", "Passwords do not match.");
      ok = false;
    } else if (strongPassword && !$("#fPass2").value) {
      bad("fPass2", "Confirm your password.");
      ok = false;
    }
    if (!ok) {
      shake();
      const first = $(".fl.bad input", root); if (first) first.focus();
      return;
    }
    const btn = $(".go", root);
    btn.classList.add("loading");
    btn.disabled = true;
    if (PAGE_MODE === "login" && mode === "login") {
      btn.setAttribute("aria-label", NX.i18n.t("Signing in"));
      btn.setAttribute("aria-busy", "true");
      e.currentTarget.setAttribute("aria-busy", "true");
    }
    if (scene) scene.surge();
    HTMLFormElement.prototype.submit.call(e.currentTarget);
  }

  tabs?.addEventListener("click", (e) => {
    const t = e.target.closest("[role=tab]");
    if (!t || t.dataset.mode === mode) return;
    mode = t.dataset.mode;
    render(true);
  });

  /* Let the card glow gently follow the pointer without tilting the form. */
  const wrap = $(".panel-wrap");
  if (!NX.reduced) {
    wrap.addEventListener("pointermove", (e) => {
      const r = card.getBoundingClientRect(),
        x = (e.clientX - r.left) / r.width,
        y = (e.clientY - r.top) / r.height;
      card.style.setProperty("--gx", x * 100 + "%");
      card.style.setProperty("--gy", y * 100 + "%");
    });
    wrap.addEventListener("pointerleave", () => {
      card.style.setProperty("--gx", "50%");
      card.style.setProperty("--gy", "0%");
    });
  }


  /* ---------- The NEXUS network: a tower in the middle, five portals around it ---------- */
  const ICON = { user: "user", expert: "briefcase", owner: "building", company: "users", admin: "shield" };
  const ROLE_NOTE = {
    user: "Workspaces and services you can book",
    expert: "Clients matched to your specialty",
    owner: "Your spaces, wired into the platform",
    company: "Desks and experts for the whole team",
    admin: "The whole network, in one view",
  };
  const stage = $("#stage"), sceneEl = $("#scene");
  if (["login", "register"].includes(PAGE_MODE)) {
    loginChooser = document.createElement("section");
    loginChooser.className = PAGE_MODE === "login" ? "login-role-selector" : "register-role-selector";
    loginChooser.setAttribute("aria-labelledby", "sceneCap");
    loginChooser.append($("#sceneCap"), $("#orbitNav"));
    root.before(loginChooser);
  }
  const portalMark = $("#portalMark");
  if (portalMark && NX.LOGO) portalMark.innerHTML = NX.LOGO;
  const RGB = { user: "41,214,240", expert: "124,92,255", owner: "52,214,160", company: "62,139,255", admin: "255,194,75" };
  let scene = null;
  function syncPass(swap) {
    stage.style.setProperty("--cs", RGB[ROLE]);
    document.querySelector(".auth").style.setProperty("--cs", RGB[ROLE]);
    $("#sceneCap").innerHTML = PAGE_MODE === "login" ? NX.esc(NX.i18n.t("Choose your account type")) : PAGE_MODE === "register"
      ? NX.esc(NX.i18n.t("Choose your account type"))
      : NX.esc(NX.i18n.t("Choose an account type below to sign in."));
    if (scene) scene.setRole(ROLE);
  }
  /* choosing a portal: the scene turns to it, the card re-tints and its content glides to the new role (no page reload) */
  function go(r) {
    if (r === ROLE || !ROLE_IDS.includes(r)) return;
    selectRole(r);
  }
  try {
    scene = NX.LoginScene.create(sceneEl, {
      roles: PAGE_MODE === "register" ? ROLE_IDS.filter(r => r !== "admin") : ROLE_IDS,
      icons: Object.fromEntries(ROLE_IDS.map((r) => [r, NX.ic(ICON[r])])),
      labels: Object.fromEntries(ROLE_IDS.map((r) => [r, NX.esc(NX.i18n.t(NX.ROLES[r].label))])),
      names: {
        workspace: ["Idea House", "Aqaba Gate", "Abdoun Corner", "Sweifieh Hive", "Jubeiha Station", "Irbid Workshop"],
        expert: ["Legal advice", "Marketing", "Data analytics", "Accounting"],
        service: ["Wi-Fi reset", "Printing", "Hospitality", "Maintenance"],
      },
      onPick: go,
    });
  } catch (e) { scene = null; }
  window.__nxScene = scene;
  applyRole();
  const initialState = serverState();
  if (initialState && initialState.dataset.clearSession === "true") sessionStorage.removeItem("nx_store_session");
  render(false);
});
