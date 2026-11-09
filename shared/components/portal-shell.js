/* NEXUS — shared component: portal shell for every signed-in area.
   All five portals (user · expert · owner · company · admin) share one grouped, collapsible sidebar
   (.side) with the role's links, an account card (opens Profile) and a Log out button, plus a slim top
   bar with a Home shortcut, breadcrumbs, the chip and the light/dark switch.
   Usage in a page:
     <body data-root="../" data-portal="user">
     <div id="nx-portal"></div>
     ...
     const pg = NX.Portal.init({ role: "user", page: "user-dashboard", title: "Dashboard", sub: "…", actions: "<a…>" });
   init() runs the role guard first and returns null (after redirecting) if access is denied.
   Sign-out uses the project's existing NX.Auth.logout() (screens-only: there is no stored session)
   and then sends the user to the sign-in page of their own role. */
(function () {
  "use strict";
  const NX = window.NX;
  const P = NX.page;

  /* ---------- link registry ----------
     [page, label, icon, badgeKey?]  — every entry points at an existing page. */
  const NAV = {
    user: [
      ["user-hub", "More", "grid"],
      ["user-dashboard", "Overview", "grid"],
      ["user-bookings", "Bookings & payments", "calendar"],
      ["user-pass", "NEXUS Pass", "star"],
      ["user-matchmaking", "Expert matching", "spark"],
      ["user-messages", "Messages", "chat", "msg"],
      ["user-saved", "Saved spaces & experts", "heart"],
      ["user-feedback", "My reviews", "star"],
      ["user-wallet", "Wallet & invoices", "wallet"],
      ["user-profile", "My profile", "user"],
      ["user-settings", "Settings & support", "settings"],
    ],
    expert: [
      ["expert-dashboard", "Overview", "grid"],
      ["expert-calendar", "Availability calendar", "calendar"],
      ["expert-meetings", "Session requests", "video"],
      ["expert-messages", "Messages", "chat", "msg"],
      ["expert-saved", "Saved", "heart"],
      ["expert-feedback", "My reviews", "star"],
      ["expert-wallet", "Earnings wallet", "wallet"],
      ["expert-profile", "My profile", "user"],
      ["expert-settings", "Settings", "settings"],
    ],
    owner: [
      ["owner-dashboard", "Overview", "grid"],
      ["owner-inventory", "Space inventory", "building"],
      ["owner-bookings", "Booking requests", "calendar"],
      ["owner-financials", "Financials & payouts", "wallet"],
      ["owner-messages", "Messages", "chat", "msg"],
      ["owner-feedback", "Guest reviews", "star"],
      ["owner-profile", "My profile", "user"],
      ["owner-settings", "Settings", "settings"],
    ],
    company: [
      ["company-dashboard", "Overview", "grid"],
      ["company-booking", "Book for the team", "plus"],
      ["company-experts", "Find an expert", "briefcase"],
      ["company-bookings", "Team bookings", "calendar"],
      ["company-meetings", "Video meetings", "video"],
      ["company-reports", "Reports", "chart"],
      ["company-feedback", "Reviews", "star"],
      ["company-saved", "Saved", "heart"],
      ["company-messages", "Messages", "chat", "msg"],
      ["company-profile", "Company profile", "user"],
      ["company-settings", "Settings & billing", "settings"],
    ],
    admin: [
      ["admin-dashboard", "Overview", "grid"],
      ["admin-management", "Users & bookings", "users"],
      ["admin-approvals", "Approvals", "check-c", "appr"],
      ["admin-feedback", "Reviews", "star"],
      ["admin-financials", "Financials & payouts", "wallet"],
      ["admin-profile", "My profile", "user"],
      ["admin-settings", "Platform settings", "settings"],
    ],
  };

  /* Public pages reachable from a portal */
  const SITE = {
    user: [
      ["spaces", "Explore spaces", "search"],
      ["experts", "Find an expert", "briefcase"],
      ["services", "Desk services", "zap"],
    ],
    expert: [["experts", "Public experts page", "briefcase"]],
    owner: [["spaces", "Public spaces page", "search"]],
    company: [
      ["spaces", "Explore spaces", "search"],
      ["experts", "Find an expert", "briefcase"],
      ["services", "Desk services", "zap"],
    ],
    admin: [["spaces", "Public site", "search"]],
  };

  /* Sidebar groups per role: [title, [page ids]] — ids come from NAV above, so every link is a real page */
  const GROUPS = {
    user: [
      ["Overview", ["user-hub", "user-dashboard"]],
      ["Workspace", ["user-bookings", "user-pass", "user-matchmaking", "user-messages", "user-saved", "user-feedback"]],
      ["Account", ["user-wallet", "user-profile", "user-settings"]],
    ],
    expert: [
      ["Overview", ["expert-dashboard"]],
      ["Work", ["expert-calendar", "expert-meetings", "expert-messages", "expert-saved", "expert-feedback"]],
      ["Account", ["expert-wallet", "expert-profile", "expert-settings"]],
    ],
    owner: [
      ["Overview", ["owner-dashboard"]],
      ["Manage", ["owner-inventory", "owner-bookings", "owner-messages", "owner-feedback"]],
      ["Finance", ["owner-financials"]],
      ["Account", ["owner-profile", "owner-settings"]],
    ],
    company: [
      ["Overview", ["company-dashboard"]],
      ["Team", ["company-booking", "company-experts", "company-bookings", "company-meetings", "company-messages", "company-saved"]],
      ["Insights", ["company-reports", "company-feedback"]],
      ["Account", ["company-profile", "company-settings"]],
    ],
    admin: [
      ["Overview", ["admin-dashboard"]],
      ["Operations", ["admin-management", "admin-approvals", "admin-feedback"]],
      ["Finance", ["admin-financials"]],
      ["Account", ["admin-profile", "admin-settings"]],
    ],
  };
  /* Page that "Profile" means for each role */
  const PROFILE = NX.PROFILE_PAGE;

  /* Heading tile: an icon + a tone per kind of page, so each page reads differently without extra chrome */
  const TONE = {
    grid: "accent",
    calendar: "cyan",
    video: "cyan",
    spark: "violet",
    chat: "violet",
    building: "mint",
    search: "mint",
    plus: "mint",
    wallet: "amber",
    "check-c": "amber",
    users: "amber",
    chart: "blue",
    star: "amber",
    heart: "pink",
    user: "plain",
    settings: "plain",
  };

  const LOGO = NX.LOGO;

  const find = (role, page) => NAV[role].find((n) => n[0] === page);
  const cur = (on) => (on ? ' aria-current="page"' : "");

  /* Sign out: run the project's existing logout, then open the sign-in page of this role.
     replace() keeps the portal page out of the Back-button path. */
  function signOut(role) {
    try {
      NX.Auth.logout();
    } catch (e) {}
    try {
      NX.Store.set("flash", { msg: "You have been signed out." });
    } catch (e) {}
    location.replace(P("login", { role }));
  }

  const langTip = NX.i18n && NX.i18n.rtl ? "Switch language: English" : "تغيير اللغة: العربية";

  const Portal = {
    nav: NAV,
    init(o) {
      const user = NX.Auth.guard(o.role);
      if (!user) return null;
      const role = user.role;
      const page = String(o.page).replace("{role}", role);
      const host = document.getElementById("nx-portal");
      document.body.dataset.portal = role;
      const roleName = NX.ROLES[role].label;
      const company = role === "company" ? (NX.DB.find("companies", user.companyId) || {}).name : "";
      const shownName = company || user.name;

      const here = find(role, page) || [];
      const tone = TONE[here[2]] || "plain";
      const headIcon = here[2] || "grid";
      const head = (cls) => `<div class="pg-head${cls || ""}">
        <div class="pg-title"><span class="pg-ic" data-tone="${tone}">${NX.ic(headIcon)}</span>
        <div><h1>${NX.esc(o.title)}</h1>${o.sub ? `<p>${NX.esc(o.sub)}</p>` : ""}</div></div>
        <div class="pg-actions" id="pgActions">${o.actions || ""}</div>
      </div>`;

      const link = (n, cls) =>
        `<a class="side-link${cls || ""}" href="${P(n[0])}" data-tip="${n[1]}"${cur(n[0] === page)}>${NX.ic(n[2])}<span>${n[1]}</span>${n[3] ? `<b class="side-badge" data-badge="${n[3]}" hidden></b>` : ""}</a>`;
      const groups = GROUPS[role]
        .map(([title, ids]) => `<div class="side-group"><div class="side-group-t">${title}</div><nav class="side-nav">${ids.map((id) => link(find(role, id))).join("")}</nav></div>`)
        .join("");
      const browse = (SITE[role] || []).map((n) => link(n, " sub")).join("");
      const profileId = PROFILE[role];
      const acctInner = `${NX.userAvatar(user, 38)}<div class="su-t"><b>${NX.esc(shownName)}</b><span>${NX.esc(user.email)}</span></div>`;
      const acct = profileId
        ? `<a class="side-acct" href="${P(profileId)}" data-tip="Profile" aria-label="Profile — ${NX.esc(shownName)}"${cur(profileId === page)}>${acctInner}</a>`
        : `<div class="side-acct">${acctInner}</div>`;
      /* Members get a top navigation bar instead of a sidebar; "All pages" opens a card hub with everything else. */
      const MBAR = ["user-bookings", "user-pass", "user-matchmaking", "user-messages"];
      const mlink = (n) => `<a class="mbar-link" href="${P(n[0])}"${cur(n[0] === page)}>${n[1]}${n[3] ? `<b class="side-badge" data-badge="${n[3]}" hidden></b>` : ""}</a>`;
      const mbar = `
<header class="mbar" id="mbar">
  <div class="mbar-in">
    <a class="brand mbar-brand" href="${NX.home()}" aria-label="NEXUS — public site">${LOGO}<span class="wordmark">NEXUS</span></a>
    <button class="icon-btn mbar-burger" id="mbarBtn" type="button" aria-label="Open menu" aria-expanded="false" aria-controls="mbarNav">${NX.ic("menu")}</button>
    <nav class="mbar-nav" id="mbarNav" aria-label="Member navigation">
      ${role === "user" ? `<a class="mbar-link" href="${P("spaces")}">Spaces</a><a class="mbar-link" href="${P("experts")}">Experts</a>${["user-bookings", "user-pass", "user-messages"].map((id) => { const n = find(role, id); return mlink([n[0], { "user-bookings": "My bookings", "user-pass": "NEXUS Pass", "user-messages": "Messages" }[id], n[2], n[3]]); }).join("")}` : ""}
      <a class="mbar-link mbar-all" href="${P("user-hub")}"${cur("user-hub" === page)}>${NX.ic("grid")}<span>More</span></a>
    </nav>
    <div class="mbar-end">
      ${NX.bellHTML()}
      <button class="lang-btn" id="langBtn" type="button" data-no-i18n title="${langTip}" data-tip="${langTip}" aria-label="${langTip}">${NX.ic("translate")}</button>
      <button class="theme-btn" id="themeBtn" type="button" aria-label="Switch theme"><svg class="i i-sun" aria-hidden="true"><use href="#i-sun"/></svg><svg class="i i-moon" aria-hidden="true"><use href="#i-moon"/></svg></button>
      <a class="mbar-me" href="${P("user-profile")}" aria-label="My profile — ${NX.esc(user.name)}"${cur("user-profile" === page)}>${NX.userAvatar(user, 34)}</a>
      <button class="side-logout mbar-out" id="signOut" type="button">${NX.ic("logout")}<span>Log out</span></button>
    </div>
  </div>
</header>`;
      if (role === "user") {
        host.outerHTML = `
<a class="skip" href="#main">Skip to content</a>
<div class="portal portal-top">
  ${mbar}
  <main id="main" class="pg-main">
    ${head()}
    <div id="pg"><div class="nx-loader" role="status" aria-label="Loading">${NX.LOGO}<i></i><i></i><i></i></div>${NX.skeleton(3)}</div>
  </main>
</div>
<dialog class="dlg" id="dlg" aria-labelledby="dlg-t"></dialog>
<div id="toasts" aria-live="polite"></div>`;
        const mb = document.getElementById("mbarBtn"), mn = document.getElementById("mbarNav");
        mb.addEventListener("click", () => { const o = mn.classList.toggle("open"); mb.setAttribute("aria-expanded", String(o)); });
        document.addEventListener("keydown", (e) => { if (e.key === "Escape") { mn.classList.remove("open"); mb.setAttribute("aria-expanded", "false"); } });
      } else {
      const chrome = `
<aside class="side" id="side" aria-label="${roleName} navigation">
  <div class="side-head">
    <a class="brand side-brand" href="${NX.home()}" aria-label="NEXUS — public site">${LOGO}<span class="wordmark">NEXUS</span></a>
    <button class="icon-btn side-collapse" id="sideCollapse" type="button" aria-label="Collapse sidebar" aria-pressed="false" title="Collapse sidebar">${NX.ic("arrow-l")}</button>
  </div>
  <div class="side-role"><span class="dot"></span><span>${roleName} portal</span></div>
  <div class="side-scroll">${groups}${browse ? `<div class="side-group"><div class="side-group-t">Browse</div><nav class="side-nav">${browse}</nav></div>` : ""}</div>
  <div class="side-user">
    ${acct}
    <button class="side-logout" id="signOut" type="button" data-tip="Log out">${NX.ic("logout")}<span>Log out</span></button>
  </div>
</aside>
<div class="side-scrim" id="sideScrim"></div>`;

      host.outerHTML = `
<a class="skip" href="#main">Skip to content</a>
<div class="portal portal-side">
  ${chrome}
  <div class="portal-main">
    <header class="topbar">
      <button class="icon-btn menu" id="sideBtn" type="button" aria-label="Open menu" aria-expanded="false" aria-controls="side">${NX.ic("menu")}</button>
      <a class="top-home" href="${NX.home()}" title="Back to the NEXUS home page">${NX.ic("home")}<span>Home</span></a>
      <nav class="crumbs" aria-label="Breadcrumb"><a href="${P(NAV[role][0][0])}">${roleName}</a><span>/</span><b>${NX.esc(o.title)}</b></nav>
      <div class="top-actions">
        ${NX.bellHTML()}
      <button class="lang-btn" id="langBtn" type="button" data-no-i18n title="${langTip}" data-tip="${langTip}" aria-label="${langTip}">${NX.ic("translate")}</button>
        <button class="theme-btn" id="themeBtn" type="button" aria-label="Switch theme"><svg class="i i-sun" aria-hidden="true"><use href="#i-sun"/></svg><svg class="i i-moon" aria-hidden="true"><use href="#i-moon"/></svg></button>
      </div>
    </header>
    <main id="main" class="pg-main">
      ${head()}
      <div id="pg"><div class="nx-loader" role="status" aria-label="Loading">${NX.LOGO}<i></i><i></i><i></i></div>${NX.skeleton(3)}</div>
    </main>
  </div>
</div>
<dialog class="dlg" id="dlg" aria-labelledby="dlg-t"></dialog>
<div id="toasts" aria-live="polite"></div>`;
      }

      NX.showFlash && NX.showFlash();

      /* ---------- signature motion: "Nexus link" ----------
         When a page's content arrives, a spark of light leaves the active sidebar item, travels to the page
         heading and lights it; the cards then ripple in by distance from that point. Cards also tilt in 3D
         under the pointer. Everything is skipped for reduced-motion users. */
      if (!NX.reduced) {
        let played = false;
        const link = () => {
          const pgBox = document.getElementById("pg");
          if (played || !pgBox || pgBox.querySelector(":scope > .skel-wrap")) return;
          played = true;
          const from = document.querySelector(".side [aria-current=page], .mbar-link[aria-current=page]");
          const to = document.querySelector(".pg-ic") || document.querySelector(".pg-head h1");
          if (!to) return;
          const tr = to.getBoundingClientRect();
          const fr = from ? from.getBoundingClientRect() : { left: tr.left - 120, top: tr.top, width: 0, height: 0 };
          const sx = fr.left + fr.width - 6, sy = fr.top + fr.height / 2, ex = tr.left + tr.width / 2, ey = tr.top + tr.height / 2;
          if (innerWidth > 900) {
            const dot = document.createElement("i");
            dot.className = "nx-spark";
            document.body.append(dot);
            const mx = (sx + ex) / 2, my = Math.min(sy, ey) - 46;
            dot.animate(
              [
                { transform: `translate(${sx}px,${sy}px) scale(.4)`, opacity: 0 },
                { transform: `translate(${mx}px,${my}px) scale(1.15)`, opacity: 1, offset: 0.5 },
                { transform: `translate(${ex}px,${ey}px) scale(.5)`, opacity: 0 },
              ],
              { duration: 780, easing: "cubic-bezier(.4,.1,.2,1)" },
            ).onfinish = () => {
              dot.remove();
              to.classList.add("lit");
              setTimeout(() => to.classList.remove("lit"), 900);
            };
          }
          pgBox.querySelectorAll(".stat, .panel, .card").forEach((c) => {
            const r = c.getBoundingClientRect();
            const dist = Math.hypot(r.left + r.width / 2 - ex, r.top - ey);
            c.style.setProperty("--ripple", Math.min(700, Math.round(dist * 0.55)) + "ms");
            c.classList.add("nx-in");
          });
        };
        new MutationObserver(link).observe(document.getElementById("pg"), { childList: true });
        if ("ontouchstart" in window === false)
          document.addEventListener("pointermove", (e) => {
            const c = e.target.closest && e.target.closest("#pg .stat");
            document.querySelectorAll("#pg .stat.tilt").forEach((x) => x !== c && (x.classList.remove("tilt"), x.style.transform = ""));
            if (!c) return;
            const r = c.getBoundingClientRect();
            const px = (e.clientX - r.left) / r.width - 0.5, py = (e.clientY - r.top) / r.height - 0.5;
            c.classList.add("tilt");
            c.style.transform = `perspective(700px) rotateX(${(-py * 9).toFixed(2)}deg) rotateY(${(px * 11).toFixed(2)}deg) translateZ(6px)`;
            c.style.setProperty("--gx", (px + 0.5) * 100 + "%");
            c.style.setProperty("--gy", (py + 0.5) * 100 + "%");
          });
      }

      /* ---------- page states: every portal page ends in content, an empty state or an error, never a stuck skeleton ---------- */
      const stuck = () => {
        const box = document.getElementById("pg");
        return box && box.querySelector(":scope > .skel-wrap");
      };
      const fail = (reason) => {
        const box = document.getElementById("pg");
        if (!stuck()) return;
        const msg = (reason && reason.message) || "This page could not be loaded.";
        box.innerHTML = NX.errorBox(msg);
      };
      window.addEventListener("unhandledrejection", (e) => fail(e.reason));
      window.addEventListener("error", (e) => fail(e.error || { message: e.message }));
      setTimeout(() => {
        const box = stuck();
        if (box && !box.querySelector(".skel-slow")) box.insertAdjacentHTML("beforeend", '<p class="skel-slow hint" role="status">This is taking longer than usual. The data loads in your browser, so a refresh usually fixes it.</p>');
      }, 6000);

      /* ---------- behaviour ---------- */
      const $ = (s) => document.querySelector(s);
      const portal = $(".portal");

      /* Log out */
      $("#signOut").addEventListener("click", () => signOut(role));

      /* sidebar: mobile drawer + collapse (preference kept in localStorage) */
      const side = $("#side");
      const sideBtn = $("#sideBtn");
      const sideScrim = $("#sideScrim");
      const setSide = (open) => {
        if (!side || !sideBtn || !sideScrim) return;
        side.classList.toggle("open", open);
        sideScrim.classList.toggle("on", open);
        sideBtn.setAttribute("aria-expanded", String(open));
      };
      sideBtn && sideBtn.addEventListener("click", () => setSide(!side.classList.contains("open")));
      sideScrim && sideScrim.addEventListener("click", () => setSide(false));
      const collapseBtn = $("#sideCollapse");
      const setCollapsed = (c, save) => {
        if (!portal || !collapseBtn) return;
        portal.classList.toggle("collapsed", c);
        collapseBtn.setAttribute("aria-pressed", String(c));
        const t = c ? "Expand sidebar" : "Collapse sidebar";
        collapseBtn.setAttribute("aria-label", t);
        collapseBtn.title = t;
        if (save) {
          try { localStorage.setItem("nx-admin-side", c ? "1" : "0"); } catch (e) {}
        }
      };
      if (collapseBtn) {
        let saved = false;
        try { saved = localStorage.getItem("nx-admin-side") === "1"; } catch (e) {}
        setCollapsed(saved, false);
        collapseBtn.addEventListener("click", () => setCollapsed(!portal.classList.contains("collapsed"), true));
      }

      document.addEventListener("keydown", (e) => {
        if (e.key !== "Escape") return;
        setSide(false);
      });

      /* count-up for dashboard figures: animates the leading number of each ".stat .v" once, then restores the exact original text */
      if (!NX.reduced && "IntersectionObserver" in window) {
        const seen = new WeakSet();
        const countUp = (el) => {
          const m = /^(\d[\d,]*)(\.\d+)?([^\d]*)$/.exec(el.textContent.trim());
          if (!m) return;
          const final = el.textContent;
          const dec = m[2] ? m[2].length - 1 : 0;
          const target = parseFloat(m[1].replace(/,/g, "") + (m[2] || ""));
          if (!(target > 0)) return;
          const t0 = performance.now();
          const step = (now) => {
            const k = Math.min(1, (now - t0) / 700);
            const v = target * (1 - Math.pow(1 - k, 3));
            el.textContent = k === 1 ? final : (m[1].includes(",") ? v.toLocaleString("en-US", { minimumFractionDigits: dec, maximumFractionDigits: dec }) : v.toFixed(dec)) + m[3];
            if (k < 1) requestAnimationFrame(step);
          };
          requestAnimationFrame(step);
        };
        const io = new IntersectionObserver((entries) => entries.forEach((e) => {
          if (e.isIntersecting) { io.unobserve(e.target); countUp(e.target); }
        }));
        new MutationObserver(() =>
          document.querySelectorAll("#pg .stat .v").forEach((el) => {
            if (!seen.has(el) && !el.children.length) { seen.add(el); io.observe(el); }
          }),
        ).observe(document.getElementById("pg"), { childList: true, subtree: true });
      }

      /* badges (unread messages / pending approvals) */
      const badge = (key, n) =>
        document.querySelectorAll(`[data-badge="${key}"]`).forEach((b) => {
          b.textContent = n > 9 ? "9+" : n;
          b.hidden = !n;
        });
      NX.Api.unread().then((n) => badge("msg", n));
      NX.Portal.refreshBadges = () => NX.Api.unread().then((n) => badge("msg", n));
      if (role === "admin") NX.Api.adminStats().then((s) => badge("appr", s.pendingApprovals));

      NX.mountBell(role);
      if (NX.verifyBar) NX.verifyBar(role, document.getElementById("pg"));

      return document.getElementById("pg");
    },
  };
  NX.Portal = Portal;
})();
