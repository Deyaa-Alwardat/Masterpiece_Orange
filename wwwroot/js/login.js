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
  let CAN_REGISTER = ROLE !== "admin";
  let mode = PAGE_MODE;
  let registrationDocPicker = null;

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
    ROLE = r;
    applyRole(true);
    const currentUrl = new URL(location.href);
    currentUrl.searchParams.set("role", ROLE);
    history.replaceState(null, "", currentUrl.pathname + currentUrl.search + currentUrl.hash);
    render(true);
  }

  const field = (id, type, label, extra = "") => {
    const names = { fName: "Name", fEmail: "Email", fPass: "Password", fPass2: "ConfirmPassword", fCity: "City", fTitle: "Title", fCompany: "CompanyName", fIndustry: "Industry" };
    return `<div class="fl ${type === "password" ? "has-eye" : ""}"><input id="${id}" name="${names[id] || id}" type="${type}" placeholder=" " autocomplete="${extra}" required><label for="${id}">${label}</label>${type === "password" ? `<button type="button" class="eye" aria-label="Show password"><svg class="i"><use href="#i-eye"/></svg></button>` : ""}<div class="err" role="alert"></div></div>`;
  };
  const select = (id, label, opts) => {
    const names = { fCity: "City", fIndustry: "Industry" };
    return `<div class="fl"><select id="${id}" name="${names[id] || id}" class="sel" aria-label="${label}">${opts.map((o) => `<option>${o}</option>`).join("")}</select></div>`;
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
      <div><h2 class="form-title">Welcome back</h2><p class="form-sub">Sign in to the ${COPY.nouns} portal.</p>${NX.qs("next") ? `<div class="banner" role="status">Sign in or create an account to continue.</div>` : ""}</div>
      ${field("fEmail", "email", "Email", "email")}${field("fPass", "password", "Password", "current-password")}<div class="forgot-row"><a class="link" href="/Users/Account/ForgotPassword?role=${encodeURIComponent(ROLE)}">Forgot password?</a></div>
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
      <div><h2 class="form-title">Create your ${COPY.nouns} account</h2><p class="form-sub">${NEEDS_DOCS ? "Step 1 of 2: your details. Next, you upload a verification document." : "It takes less than a minute."}</p>${NX.qs("next") ? `<div class="banner" role="status">Create your account to continue with your booking.</div>` : ""}</div>
      <div class="reg-s1" id="regS1">${field("fName", "text", ROLE === "company" ? "Your full name" : "Full name", "name")}${extra}${field("fEmail", "email", "Email", "email")}${field("fPass", "password", "Password", "new-password")}
      <div class="meter" data-s="0" aria-hidden="true"><i></i><i></i><i></i><i></i><span></span></div>
      <ul class="pw-rules" id="pwRules" aria-live="polite" aria-label="Password requirements">
        <li data-r="len"><i></i><span>At least 8 characters</span></li>
        <li data-r="letter"><i></i><span>A letter</span></li>
        <li data-r="digit"><i></i><span>A number</span></li>
        <li data-r="case" class="opt"><i></i><span>Upper and lower case (stronger)</span></li>
        <li data-r="sym" class="opt"><i></i><span>A symbol such as ! or # (stronger)</span></li>
      </ul>
      ${field("fPass2", "password", "Confirm password", "new-password")}</div>
      ${NEEDS_DOCS ? `<div class="reg-s2" id="regS2" hidden><button class="reg-back" type="button" id="regBack">${NX.ic("arrow-l")}<span>Back</span></button><div class="vf-reg"><h3 class="vf-reg-h">${NX.ic("shield")} Verification documents</h3><p class="form-sub">Upload a document that proves you are ${ROLE === "expert" ? "an expert" : ROLE === "owner" ? "a space owner" : "a registered company"}. An admin reviews it before your account is verified.</p><div id="vfHost"></div></div><input type="hidden" name="VerificationDocumentType" id="fVerificationDocumentType"></div>` : ""}
      <div class="err banner" id="fErr" role="alert" hidden></div>${submit(NEEDS_DOCS ? "Next" : "Create account")}</form>`;
  }

  function render(animate) {
    const paint = () => {
      if (tabs) {
        tabs.dataset.mode = mode;
        $$('[role=tab]', tabs).forEach((t) =>
          t.setAttribute("aria-selected", t.dataset.mode === mode),
        );
      }
      root.innerHTML = view();
      root.classList.remove("out");
      root.classList.add("in");
      bind();
    };
    if (animate && !NX.reduced) {
      root.classList.add("out");
      setTimeout(paint, 180);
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

  function setStep(n) {
    step = n;
    const s1 = $("#regS1", root), s2 = $("#regS2", root), lbl = $(".go .lbl", root), sub = $(".form-sub", root);
    if (!s1 || !s2) return;
    s1.hidden = n !== 1;
    s2.hidden = n !== 2;
    lbl.textContent = n === 1 ? "Next" : "Create account";
    if (sub) sub.textContent = n === 1 ? "Step 1 of 2: your details. Next, you upload a verification document." : "Step 2 of 2: upload a document that proves who you are.";
    s2.classList.toggle("in", n === 2);
    if (n === 2) { const d = $(".vf-drop", s2); if (d) d.focus(); } else { const f = $("#fName", root); if (f) f.focus(); }
  }
  function bind() {
    step = 1;
    registrationDocPicker = null;
    const confirmation = $(".recovery-confirmation", root);
    if (confirmation) { confirmation.focus({ preventScroll: true }); return; }
    const form = $("form", root);
    if (!form) return;
    if (mode === "register" && NEEDS_DOCS) registrationDocPicker = NX.docPicker($("#vfHost", root), ROLE);
    const back = $("#regBack", root);
    if (back) back.addEventListener("click", () => setStep(1));
    $$(".eye", root).forEach((b) =>
      b.addEventListener("click", () => {
        const inp = $("#fPass");
        const show = inp.type === "password";
        inp.type = show ? "text" : "password";
        b.setAttribute("aria-label", show ? "Hide password" : "Show password");
        b.firstElementChild.firstElementChild.setAttribute("href", show ? "#i-lock" : "#i-eye");
      }),
    );
    const meter = $(".meter", root);
    const RULES = { len: (v) => v.length >= 8, letter: (v) => /[A-Za-z]/.test(v), digit: (v) => /\d/.test(v), case: (v) => /[A-Z]/.test(v) && /[a-z]/.test(v), sym: (v) => /[^A-Za-z0-9]/.test(v) };
    const rules = $("#pwRules", root);
    const paintPass = () => {
      const v = $("#fPass").value;
      let s = 0;
      if (rules) $$("li", rules).forEach((li) => li.classList.toggle("ok", !!v && RULES[li.dataset.r](v)));
      if (meter) {
        if (v.length >= 8) s++;
        if (v.length >= 11) s++;
        if (RULES.case(v)) s++;
        if (RULES.digit(v) && RULES.sym(v)) s++;
        if (!v) s = 0;
        meter.dataset.s = s;
        $("span", meter).textContent = ["", "Weak", "Fair", "Good", "Strong"][s];
      }
      const p2 = $("#fPass2");
      if (p2) { const f = p2.closest(".fl"); f.classList.toggle("ok", !!p2.value && p2.value === v); if (p2.value && p2.value !== v) { f.classList.add("bad"); $(".err", f).textContent = "Passwords do not match."; } else if (f.classList.contains("bad")) { f.classList.remove("bad"); $(".err", f).textContent = ""; } }
    };
    if (rules) { $("#fPass").addEventListener("input", paintPass); const p2 = $("#fPass2"); if (p2) p2.addEventListener("input", paintPass); }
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
      }),
    );
    form.addEventListener("submit", onSubmit);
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

  function onSubmit(e) {
    e.preventDefault();
    const email = ($("#fEmail")?.value || $("#fResetEmail")?.value || "").trim(),
      pass = $("#fPass")?.value || "",
      name = mode === "register" ? $("#fName").value.trim() : "";
    let ok = true;
    if (mode === "register" && name.length < 2) {
      bad("fName", "Please enter your name.");
      ok = false;
    }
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
    if (mode === "register" && ROLE === "expert" && $("#fTitle").value.trim().length < 3) {
      bad("fTitle", "Enter a professional headline.");
      ok = false;
    }
    if (mode === "register" && ROLE === "company" && $("#fCompany").value.trim().length < 2) {
      bad("fCompany", "Enter your company name.");
      ok = false;
    }
    if (!ok) {
      shake();
      const first = $(".fl.bad input", root); if (first) first.focus();
      return;
    }
    if (mode === "register" && NEEDS_DOCS && step === 1) {
      setStep(2);
      return;
    }
    if (mode === "register" && NEEDS_DOCS) {
      if (!registrationDocPicker || !registrationDocPicker.check()) { shake(); return; }
      const input = $(".vf-file", root), transfer = new DataTransfer();
      registrationDocPicker.uploadFiles().forEach((file) => transfer.items.add(file));
      input.name = "VerificationFiles";
      input.files = transfer.files;
      $("#fVerificationDocumentType", root).value = registrationDocPicker.docType();
    }
    const btn = $(".go", root);
    btn.classList.add("loading");
    btn.disabled = true;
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
  const portalMark = $("#portalMark");
  if (portalMark && NX.LOGO) portalMark.innerHTML = NX.LOGO;
  const RGB = { user: "41,214,240", expert: "124,92,255", owner: "52,214,160", company: "62,139,255", admin: "255,194,75" };
  let scene = null;
  function syncPass(swap) {
    stage.style.setProperty("--cs", RGB[ROLE]);
    document.querySelector(".auth").style.setProperty("--cs", RGB[ROLE]);
    $("#sceneCap").innerHTML = PAGE_MODE === "register"
      ? NX.esc(NX.i18n.t("Choose an account type below to open its registration form."))
      : NX.esc(NX.i18n.t("Choose an account type below to sign in."));
    if (scene) scene.setRole(ROLE);
  }
  /* choosing a portal: the scene turns to it, the card re-tints and its content glides to the new role (no page reload) */
  function go(r) {
    if (r === ROLE || !ROLE_IDS.includes(r)) return;
    card.classList.remove("rolechg"); void card.offsetWidth; card.classList.add("rolechg");
    selectRole(r);
  }
  try {
    scene = NX.LoginScene.create(sceneEl, {
      roles: ROLE_IDS,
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
