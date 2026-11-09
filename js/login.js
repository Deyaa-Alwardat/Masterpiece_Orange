/* NEXUS — login.js: animated sign in / create account.
   One script serves all five sign-in pages; <body data-role="user|expert|owner|company|admin"> decides
   the copy, the registration fields and which accounts may sign in (DEMO auth — see shared/js/auth.js). */
document.addEventListener("DOMContentLoaded", () => {
  const NX = window.NX,
    $ = NX.$,
    $$ = NX.$$;
  const ROLE_IDS = ["user", "expert", "owner", "company", "admin"];
  let ROLE = ROLE_IDS.includes(NX.qs("role")) ? NX.qs("role") : "user";
  const root = $("#authRoot"),
    tabs = $(".tabs"),
    card = $("#authCard");

  const COPIES = {
    user: {
      eyebrow: "Member sign in",
      words: ["workspaces.", "services.", "experts."],
      lead: "One account for",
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
      words: ["clients.", "sessions.", "income."],
      lead: "Grow your practice with",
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
      words: ["desks.", "bookings.", "revenue."],
      lead: "Manage your",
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
      words: ["teams.", "desks.", "budgets."],
      lead: "Book and report for your",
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
      words: ["approvals.", "payouts.", "platform."],
      lead: "Run the",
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
  let mode = CAN_REGISTER && NX.qs("mode") !== "login" && !NX.qs("next") ? "register" : "login";
  if (NX.qs("mode") === "register" && CAN_REGISTER) mode = "register";

  /* stage copy + tabs follow the chosen role */
  function applyRole(flip) {
    COPY = COPIES[ROLE];
    NEEDS_DOCS = ["expert", "owner", "company"].includes(ROLE);
    CAN_REGISTER = ROLE !== "admin";
    document.body.dataset.role = ROLE;
    document.body.dataset.portal = ROLE;
    if (!CAN_REGISTER) mode = "login";
    const tt = (x) => NX.i18n.t(x);
    $("#stEye").textContent = tt(COPY.eyebrow);
    $("#stH").innerHTML = `${NX.esc(tt(COPY.lead))}<br><span class="rotor" aria-live="off">${COPY.words.map((w) => `<b>${NX.esc(tt(w))}</b>`).join("")}</span>`;
    const reg = $("[data-mode=register]", tabs);
    if (reg) reg.hidden = !CAN_REGISTER;
    tabs.classList.toggle("single", !CAN_REGISTER);
    syncPass(flip);
    document.title = COPY.eyebrow + " | NEXUS";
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
    history.replaceState(
      null,
      "",
      NX.page("login", { role: ROLE, ...(NX.qs("next") ? { next: NX.qs("next") } : {}) }),
    );
    render(true);
  }

  const field = (id, type, label, extra = "") =>
    `<div class="fl ${type === "password" ? "has-eye" : ""}"><input id="${id}" type="${type}" placeholder=" " autocomplete="${extra}" required><label for="${id}">${label}</label>${type === "password" ? `<button type="button" class="eye" aria-label="Show password"><svg class="i"><use href="#i-eye"/></svg></button>` : ""}<div class="err" role="alert"></div></div>`;
  const select = (id, label, opts) =>
    `<div class="fl"><select id="${id}" class="sel" aria-label="${label}">${opts.map((o) => `<option>${o}</option>`).join("")}</select></div>`;
  let NEEDS_DOCS = ["expert", "owner", "company"].includes(ROLE);
  let step = 1;
  const submit = (txt) =>
    `<button class="btn btn-primary btn-lg go" type="submit" style="width:100%"><span class="lbl">${txt}</span><span class="spin"></span><span class="okc"><svg class="i"><use href="#i-check"/></svg></span></button>`;

  const demoBox = () =>
    `<div class="demo-box"><div><b>Quick sign-in · ${COPY.nouns} account</b><small>${NX.DEMO_ACCOUNTS[ROLE]} · Tap Fill in to load it</small></div><button class="btn btn-ghost btn-sm" type="button" id="useDemo">Fill in</button></div>`;

  function view() {
    if (mode === "login")
      return `<form class="form-stack" novalidate>
      <div><h2 class="form-title">Welcome back</h2><p class="form-sub">Sign in to the ${COPY.nouns} portal.</p>${NX.qs("next") ? `<div class="banner" role="status">Sign in or create an account to continue.</div>` : ""}</div>
      ${demoBox()}
      ${field("fEmail", "email", "Email", "email")}${field("fPass", "password", "Password", "current-password")}
      <div class="err banner" id="fErr" role="alert" hidden></div>${submit("Sign in")}</form>`;
    const extra =
      ROLE === "expert"
        ? field(
            "fTitle",
            "text",
            "Professional headline (e.g. UX consultant)",
            "organization-title",
          )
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
            ])
          : ROLE === "user"
            ? select("fCity", "Your city", ["Amman", "Irbid", "Zarqa", "Aqaba", "Madaba", "Salt", "Other"])
            : "";
    return `<form class="form-stack" novalidate>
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
      ${NEEDS_DOCS ? `<div class="reg-s2" id="regS2" hidden><button class="reg-back" type="button" id="regBack">${NX.ic("arrow-l")}<span>Back</span></button><div class="vf-reg"><h3 class="vf-reg-h">${NX.ic("shield")} Verification documents</h3><p class="form-sub">Upload a document that proves you are ${ROLE === "expert" ? "an expert" : ROLE === "owner" ? "a space owner" : "a registered company"}. An admin reviews it before your account is verified.</p><div id="vfHost"></div></div></div>` : ""}
      <div class="err banner" id="fErr" role="alert" hidden></div>${submit(NEEDS_DOCS ? "Next" : "Create account")}</form>`;
  }

  function render(animate) {
    const paint = () => {
      tabs.dataset.mode = mode;
      $$("[role=tab]", tabs).forEach((t) =>
        t.setAttribute("aria-selected", t.dataset.mode === mode),
      );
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
      location.reload();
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
    const form = $("form", root);
    const back = $("#regBack", root);
    if (back) back.addEventListener("click", () => setStep(1));
    const demo = $("#useDemo", root);
    if (demo)
      demo.addEventListener("click", () => {
        $("#fEmail").value = NX.DEMO_ACCOUNTS[ROLE];
        $("#fPass").value = NX.DEMO_PASSWORD;
        $$(".fl", root).forEach((f) => f.classList.remove("bad"));
        $("#fPass").focus();
      });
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
    picker = null;
    if (mode === "register" && $("#vfHost")) picker = NX.docPicker($("#vfHost"), ROLE);
    /* ticks on valid name / email / company as the visitor types */
    const CHECKS = { fName: (v) => v.trim().length >= 2, fEmail: (v) => /^\S+@\S+\.\S+$/.test(v.trim()), fCompany: (v) => v.trim().length >= 2, fTitle: (v) => v.trim().length >= 4 };
    if (mode === "register") Object.keys(CHECKS).forEach((id) => { const el = $("#" + id, root); if (el) { const run = () => el.closest(".fl").classList.toggle("ok", CHECKS[id](el.value)); el.addEventListener("input", run); el.addEventListener("blur", () => { if (el.value && !CHECKS[id](el.value)) el.closest(".fl").classList.add("bad"), ($(".err", el.closest(".fl")).textContent = id === "fEmail" ? "Enter a valid email address." : "Please complete this field."); }); } });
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

  let picker = null;
  async function onSubmit(e) {
    e.preventDefault();
    const email = $("#fEmail").value.trim(),
      pass = $("#fPass").value,
      name = mode === "register" ? $("#fName").value.trim() : "";
    let ok = true;
    if (mode === "register" && name.length < 2) {
      bad("fName", "Please enter your name.");
      ok = false;
    }
    if (mode === "register" && ROLE === "company" && $("#fCompany").value.trim().length < 2) {
      bad("fCompany", "Enter your company name.");
      ok = false;
    }
    if (mode === "register" && ROLE === "expert" && $("#fTitle").value.trim().length < 4) {
      bad("fTitle", "Add a short professional headline.");
      ok = false;
    }
    if (!/^\S+@\S+\.\S+$/.test(email)) {
      bad("fEmail", "Enter a valid email address.");
      ok = false;
    }
    if (
      mode === "register" ? !(pass.length >= 8 && /\d/.test(pass) && /[A-Za-z]/.test(pass)) : !pass
    ) {
      bad(
        "fPass",
        mode === "register"
          ? "Use 8+ characters with at least one letter and one number."
          : "Enter your password.",
      );
      ok = false;
    }
    if (mode === "register" && ok !== false && pass !== $("#fPass2").value) {
      bad("fPass2", "Passwords do not match.");
      ok = false;
    } else if (mode === "register" && !$("#fPass2").value) {
      bad("fPass2", "Confirm your password.");
      ok = false;
    }
    if (ok && mode === "register" && NEEDS_DOCS && step === 1) {
      setStep(2);
      return;
    }
    if (mode === "register" && picker && !picker.check()) ok = false;
    if (!ok) {
      if (mode === "register" && NEEDS_DOCS && step === 2 && !$(".fl.bad", root)) { shake(); return; }
      shake();
      const first = $(".fl.bad input", root); if (first) first.focus();
      return;
    }
    const btn = $(".go", root);
    btn.classList.add("loading");
    btn.disabled = true;
    try {
      await NX.sleep(NX.reduced ? 0 : 600);
      const u =
        mode === "register"
          ? NX.Auth.register({
              name,
              email,
              password: pass,
              role: ROLE,
              title: ROLE === "expert" ? $("#fTitle").value.trim() : undefined,
              company: ROLE === "company" ? $("#fCompany").value.trim() : undefined,
              industry: ROLE === "company" ? $("#fIndustry").value : undefined,
              city: ROLE === "user" ? $("#fCity").value : undefined,
            })
          : NX.Auth.login(email, pass, ROLE);
      if (mode === "register" && picker) await NX.Api.submitVerification({ docType: picker.docType(), files: picker.files(), name });
      btn.classList.remove("loading");
      btn.classList.add("success");
      if (scene) scene.surge();
      const r = btn.getBoundingClientRect();
      await NX.sleep(NX.reduced ? 100 : 1500);
      if (!NX.reduced) {
        const w = document.createElement("div");
        w.className = "wipe";
        w.style.setProperty("--wx", r.left + r.width / 2 + "px");
        w.style.setProperty("--wy", r.top + r.height / 2 + "px");
        w.innerHTML = `<span>Welcome${u.name ? ", " + NX.esc(u.name.split(" ")[0]) : ""}!</span>`;
        document.body.append(w);
        await NX.sleep(950);
      }
      location.href = NX.Auth.landing(u.role);
    } catch (err) {
      btn.classList.remove("loading");
      btn.disabled = false;
      const b = $("#fErr");
      b.textContent = err.message || "Something went wrong.";
      b.hidden = false;
      shake();
    }
  }

  tabs.addEventListener("click", (e) => {
    const t = e.target.closest("[role=tab]");
    if (!t || t.dataset.mode === mode) return;
    mode = t.dataset.mode;
    render(true);
  });

  /* tilt + glow following the pointer */
  const wrap = $(".panel-wrap");
  if (!NX.reduced) {
    wrap.addEventListener("pointermove", (e) => {
      const r = card.getBoundingClientRect(),
        x = (e.clientX - r.left) / r.width,
        y = (e.clientY - r.top) / r.height;
      card.style.transform = `rotateY(${(x - 0.5) * 5}deg) rotateX(${(0.5 - y) * 4}deg)`;
      card.style.setProperty("--gx", x * 100 + "%");
      card.style.setProperty("--gy", y * 100 + "%");
    });
    wrap.addEventListener("pointerleave", () => {
      card.style.transform = "";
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
  const RGB = { user: "41,214,240", expert: "124,92,255", owner: "52,214,160", company: "62,139,255", admin: "255,194,75" };
  let scene = null;
  function syncPass(swap) {
    stage.style.setProperty("--cs", RGB[ROLE]);
    document.querySelector(".auth").style.setProperty("--cs", RGB[ROLE]);
    $("#sceneCap").innerHTML = `<b>${NX.esc(NX.i18n.t(NX.ROLES[ROLE].label))}</b> · ${NX.esc(NX.i18n.t(ROLE_NOTE[ROLE]))}`;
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
  if (signedInBox()) card.classList.add("signed");
  else render(false);
});
