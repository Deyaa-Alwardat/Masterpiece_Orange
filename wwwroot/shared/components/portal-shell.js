/* NEXUS — shared component: portal shell for every signed-in area.
   Members use the shared top navbar and grouped sidebar; other roles use their grouped sidebar
   (.side) with an account card and Log out button, plus a slim top bar with breadcrumbs and controls.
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
      ["user-dashboard", "Dashboard", "grid"],
      ["user-reports", "Reports", "chart"],
      ["user-planner", "Plan my day", "spark"],
      ["user-bookings", "Bookings & payments", "calendar"],
      ["user-services","Desk services","zap"],
      ["user-pass", "NEXUS Rewards", "star"],
      ["user-promotions", "Offers & discounts", "receipt"],
      ["user-matchmaking", "Expert matching", "spark"],
      ["user-messages", "Messages", "chat", "msg"],
      ["user-saved", "Saved spaces & experts", "heart"],
      ["user-feedback", "My reviews", "star"],
      ["user-wallet", "Wallet & invoices", "wallet"],
      ["user-profile", "My profile", "user"],
      ["user-settings", "Settings", "settings"],
      ["user-support", "Support", "help"],
    ],
    expert: [
      ["expert-dashboard", "Overview", "grid"],
      ["expert-reports", "Reports", "chart"],
      ["expert-calendar", "Availability calendar", "calendar"],
      ["expert-meetings", "Session requests", "video"],
      ["expert-promotions", "Manage offers", "receipt"],
      ["expert-messages", "Messages", "chat", "msg"],
      ["expert-saved", "Saved", "heart"],
      ["expert-feedback", "My reviews", "star"],
      ["expert-wallet", "Earnings wallet", "wallet"],
      ["expert-profile", "My profile", "user"],
      ["expert-settings", "Settings", "settings"],
    ],
    owner: [
      ["owner-dashboard", "Overview", "grid"],
      ["owner-reports", "Reports", "chart"],
      ["owner-inventory", "My spaces", "building"],
      ["owner-bookings", "Bookings", "calendar"],
      ["owner-venue-quotes", "Event requests", "briefcase"],
      ["owner-promotions", "Manage offers", "receipt"],
      ["owner-financials", "Earnings & payouts", "wallet"],
      ["owner-messages", "Messages", "chat", "msg"],
      ["owner-feedback", "Guest reviews", "star"],
      ["owner-profile", "My profile", "user"],
      ["owner-settings", "Settings", "settings"],
    ],
    company: [
      ["company-dashboard", "Overview", "grid"],
      ["company-booking", "Book for the team", "plus"],
      ["company-venue-quotes", "Venue offers", "briefcase"],
      ["company-promotions", "Offers & discounts", "receipt"],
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
      ["admin-reports", "Reports", "chart"],
      ["admin-management", "Users & bookings", "users"],
      ["admin-approvals", "Approvals", "check-c", "appr"],
      ["admin-feedback", "Reviews", "star"],
      ["admin-support", "Support inbox", "mail"],
      ["admin-financials", "Financials & payouts", "wallet"],
      ["admin-plans", "Subscription plans", "star"],
      ["admin-profile", "My profile", "user"],
      ["admin-settings", "Platform settings", "settings"],
    ],
  };

  /* Public pages reachable from a portal */
  const SITE = {
    user: [
      ["spaces", "Explore spaces", "search"],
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
      ["Dashboard", ["user-dashboard", "user-reports"]],
      ["My workspace", ["user-bookings", "user-messages", "user-saved", "user-feedback"]],
      ["Discover", ["user-planner", "user-matchmaking"]],
      ["Account", ["user-pass", "user-promotions", "user-wallet", "user-profile", "user-settings", "user-support"]],
    ],
    expert: [
      ["Overview", ["expert-dashboard", "expert-reports"]],
      ["Work", ["expert-calendar", "expert-meetings", "expert-promotions", "expert-messages", "expert-saved", "expert-feedback"]],
      ["Account", ["expert-wallet", "expert-profile", "expert-settings"]],
    ],
    owner: [
      ["Overview", ["owner-dashboard", "owner-reports"]],
      ["Manage", ["owner-inventory", "owner-bookings", "owner-venue-quotes", "owner-promotions", "owner-messages", "owner-feedback"]],
      ["Finance", ["owner-financials"]],
      ["Account", ["owner-profile", "owner-settings"]],
    ],
    company: [
      ["Overview", ["company-dashboard"]],
      ["Team", ["company-booking", "company-venue-quotes", "company-promotions", "company-experts", "company-bookings", "company-meetings", "company-messages", "company-saved"]],
      ["Insights", ["company-reports", "company-feedback"]],
      ["Account", ["company-profile", "company-settings"]],
    ],
    admin: [
      ["Overview", ["admin-dashboard", "admin-reports"]],
      ["Operations", ["admin-management", "admin-approvals", "admin-support", "admin-feedback"]],
      ["Finance", ["admin-financials", "admin-plans"]],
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
    receipt: "mint",
    heart: "pink",
    user: "plain",
    settings: "plain",
  };

  const LOGO = NX.LOGO;

  const find = (role, page) => NAV[role].find((n) => n[0] === page);
  const cur = (on) => (on ? ' aria-current="page"' : "");

  /* Server clears the HttpOnly authentication cookie after this redirect. */
  function signOut() { NX.Auth.logout(); }

  const langTip = NX.i18n && NX.i18n.rtl ? "Switch language: English" : "تغيير اللغة: العربية";


  /* Shared presentation enhancement. No business data, access checks or form submissions are changed. */
  function mountReferenceDesign(role, page, pg) {
    if (!pg) return;
    const motionSeen = new WeakSet(), settingSeen = new WeakSet(), venueSeen = new WeakSet();
    const t = s => NX.i18n?.t ? NX.i18n.t(s) : s;
    const icon = (name, cls) => {
      const el = document.createElement("span");
      el.className = cls; el.setAttribute("aria-hidden", "true"); el.innerHTML = NX.ic(name); return el;
    };
    function metricIcons() {
      const packs = [
        [".md-stats > .md-stat", ["calendar", "wallet", "chat", "clock"], 1],
        [".cd-stats > .cd-panel", ["wallet", "chart", "calendar", "receipt"], 0],
        [".ad-stats > .ad-panel", ["wallet", "chart", "building", "video"], 0]
      ];
      for (const [selector, symbols, featured] of packs) {
        pg.querySelectorAll(selector).forEach((card, index) => {
          if (card.querySelector(".nx-ref-metric-icon")) return;
          if (index === featured) card.classList.add("nx-ref-featured");
          card.append(icon(symbols[index % symbols.length], "nx-ref-metric-icon"));
        });
      }
      pg.querySelectorAll(".nx-ref-metric[data-nx-icon]").forEach(card => {
        if (!card.querySelector(".nx-ref-metric-icon")) card.append(icon(card.dataset.nxIcon, "nx-ref-metric-icon"));
      });
    }
    function settingsTabs() {
      const layout = pg.querySelector(".settings-layout");
      if (!layout || settingSeen.has(layout)) return;
      const nav = layout.querySelector(".settings-shortcuts"), main = layout.querySelector(".settings-main"), form = layout.querySelector("#preferencesForm");
      if (!nav || !main || !form || document.body.dataset.supportOnly === "true") return;
      settingSeen.add(layout);
      const security = main.querySelector("#account-security"), updates = main.querySelector("#account-updates");
      const groups = [
        { id:"preferences", title:"Preferences", help:"Notifications and display time", symbol:"settings", nodes:["preferencesForm"] },
        security ? { id:"account-security", title:"Security", help:"Password and account access", symbol:"shield", nodes:["account-security"] }
          : { id:"account-security", title:"Security", help:"Password and account access", symbol:"shield", nodes:[], external:layout.querySelector(".settings-security-link")?.getAttribute("href") },
        ...(updates ? [{id:"account-updates", title:"Updates", help:"Recent account activity", symbol:"inbox", nodes:["account-updates","account-update"]}] : []),
        { id:"contact-support", title:"Support", help:"Help and request history", symbol:"chat", nodes:["contact-support","your-requests"] }
      ].filter(g => g.external || g.nodes.some(id => main.querySelector("#"+id)));
      if (groups.length < 2) return;
      // If the server displays an account update independently of the section, never hide it without a tab.
      const accountHelp = main.querySelector(".settings-account-help");
      const getNode = id => document.getElementById(id);
      const groupFor = hash => {
        const id = (hash || "").replace(/^#/, "");
        const target = getNode(id);
        return groups.find(g => !g.external && (g.id === id || g.nodes.includes(id) || (target && g.nodes.some(n => getNode(n)?.contains(target))))) || groups[0];
      };
      const select = g => {
        if (!g || g.external) return;
        main.dataset.nxSection = g.id;
        for (const item of groups) {
          if (item.link) {
            if (item === g) item.link.setAttribute("aria-current","page"); else item.link.removeAttribute("aria-current");
          }
          for (const id of item.nodes) {const node=getNode(id);if(node)node.hidden=item!==g;}
        }
        if (accountHelp) accountHelp.hidden = g.id !== "contact-support";
      };
      const links = groups.map(g => {
        const a = document.createElement("a");
        a.href = g.external || "#"+g.id;
        if (!g.external) a.setAttribute("aria-controls",g.nodes.join(" "));
        a.append(icon(g.symbol, "nx-ref-setting-icon"));
        const copy=document.createElement("span");copy.className="nx-ref-setting-copy";
        const strong=document.createElement("strong");strong.textContent=t(g.title);
        const small=document.createElement("small");small.textContent=t(g.help);
        copy.append(strong,small);a.append(copy);g.link=a;
        if(!g.external) a.addEventListener("click", e => { e.preventDefault(); if(location.hash!=="#"+g.id) history.replaceState(null,"","#"+g.id); select(g); });
        return a;
      });
      nav.replaceChildren(...links);
      layout.classList.add("nx-ref-settings");
      select(groupFor(location.hash));
      // Keep deep links and native validation reachable; switching sections never resets inputs.
      window.addEventListener("hashchange",()=>select(groupFor(location.hash)));
      const error=main.querySelector(".settings-field-error:not(:empty),.input-validation-error,[aria-invalid=true]");
      if(error){const group=groups.find(g=>g.nodes.some(id=>getNode(id)?.contains(error)));if(group)select(group);}
      const passPanel=main.querySelector("#expertPasswordPanel[open]");
      if(passPanel && security && !error) select(groups.find(g=>g.id==="account-security"));
    }
    function venueFilters() {
      const section=pg.querySelector(".vq-page");
      if (!section || venueSeen.has(section)) return;
      const tools=section.querySelector(".nx-ref-venue-tools"), list=section.querySelector(".vq-index");
      if (!tools || !list) return;
      venueSeen.add(section);
      const search=tools.querySelector("input[type=search]");
      const buttons=Array.from(tools.querySelectorAll("[data-nx-vq-filter]"));
      const entries=Array.from(list.querySelectorAll(".vq-list-entry[data-nx-vq-state]"));
      const empty=list.querySelector(".nx-ref-venue-no-results");
      let selected="all";
      const apply=()=>{
        const q=(search?.value||"").trim().toLocaleLowerCase();
        let count=0;
        for(const entry of entries){
          const match=(selected==="all"||entry.dataset.nxVqState===selected)&&(!q||entry.textContent.toLocaleLowerCase().includes(q));
          entry.hidden=!match;if(match)count++;
        }
        if(empty) empty.hidden=entries.length===0||count>0;
        buttons.forEach(b=>b.setAttribute("aria-pressed",String(b.dataset.nxVqFilter===selected)));
      };
      search?.addEventListener("input",apply);
      buttons.forEach(b=>b.addEventListener("click",()=>{selected=b.dataset.nxVqFilter;apply();}));
      apply();
    }
    const candidates = ".md-welcome,.cd-hero,.ad-hero,.ed-editorial-overview,#ownerOverview,.md-stat,.cd-stats>.cd-panel,.ad-stats>.ad-panel,.g4>.stat,.panel,.ad-panel,.cd-panel,.md-panel,.mb-card,.meeting-card,.meetings-stat-card,.ef-stat,.ef-review-card,.ob-stats>a,.or-metrics>div,.vq-panel,.vq-offer,.nx-ref-metric,.settings-card,.profile-section,.afr-summary,.afr-followup,.ew-record,.ew-ledger";
    let scheduled = false;
    function update() {
      scheduled=false;
      if (role!=="owner") { metricIcons(); settingsTabs(); if(role==="company")venueFilters(); }
      if (NX.reduced || matchMedia("(prefers-reduced-motion: reduce)").matches) return;
      // Owner's page-specific motion stays intact; only the dashboard gains the shared gentle entrance.
      if(role==="owner" && page!=="owner-dashboard")return;
      let index=0;
      pg.querySelectorAll(candidates).forEach(el=>{
        if(motionSeen.has(el)||el.hidden||el.closest("[hidden]"))return;
        const parent=el.parentElement?.closest(candidates);
        // Avoid stacking entrance transforms on nested cards.
        if(parent && pg.contains(parent) && !parent.matches(".afr-summary,.afr-followup"))return;
        motionSeen.add(el);
        if(!el.getClientRects().length)return;
        el.style.setProperty("--nx-ref-delay",Math.min(index++,6)*45+"ms");
        el.classList.add("nx-ref-enter");
      });
    }
    function requestUpdate(){if(!scheduled){scheduled=true;requestAnimationFrame(update);}}
    new MutationObserver(requestUpdate).observe(pg,{childList:true,subtree:true});
    requestUpdate();
  }


  const Portal = {
    nav: NAV,
    init(o) {
      const user = NX.Auth.guard(o.role);
      if (!user) return null;
      const role = user.role;
      const page = String(o.page).replace("{role}", role);
      const host = document.getElementById("nx-portal");
      document.body.dataset.portal = role;
      if (role === "user" && !document.getElementById("nx-member-navbar-style")) {
        const style = document.createElement("link");
        style.id = "nx-member-navbar-style";
        style.rel = "stylesheet";
        style.href = "/shared/components/member-navbar.css?v=20261223-layout6";
        document.head.appendChild(style);
      }
      if (role !== "owner") document.body.classList.add("nx-unified");
      const roleName = NX.ROLES[role].label;
      const company = role === "company" && !document.getElementById("nx-server-user") ? (NX.DB?.find?.("companies", user.companyId) || {}).name : "";
      const shownName = company || user.name;

      const here = find(role, page) || [];
      if (role === "owner" && here[1]) o.title = here[1]; if (role === "user" && page === "user-dashboard") o.title = "Dashboard";
      const tone = TONE[here[2]] || "plain";
      const headIcon = here[2] || "grid";
      const topHome = `<a class="top-home" href="${NX.home()}" title="Back to the NEXUS home page">${NX.ic("home")}<span>Home</span></a>`;
      const head = (cls) => `<div class="pg-head${cls || ""}">
        <div class="pg-title"><span class="pg-ic" data-tone="${tone}">${NX.ic(headIcon)}</span>
        <div><h1>${NX.esc(o.title)}</h1>${o.sub ? `<p>${NX.esc(o.sub)}</p>` : ""}</div></div>
        <div class="pg-actions" id="pgActions">${o.actions || ""}</div>
      </div>`;

      const link = (n, cls) =>
        `<a class="side-link${cls || ""}" href="${P(n[0])}" data-tip="${n[1]}"${cur(n[0] === page)}>${NX.ic(n[2])}<span>${n[1]}</span>${n[3] ? `<b class="side-badge" data-badge="${n[3]}" hidden></b>` : ""}</a>`;
      const browse = (SITE[role] || []).map((n) => link(n, " sub")).join("");
      const browseGroup = browse ? `<div class="side-group"><div class="side-group-t">Explore</div><nav class="side-nav">${browse}</nav></div>` : "";
      const accountIndex = GROUPS[role].findIndex(([title]) => title === "Account");
      const groups = GROUPS[role]
        .map(([title, ids], index) => {
          const group = `<div class="side-group"><div class="side-group-t">${title}</div><nav class="side-nav">${ids.map((id) => link(find(role, id))).join("")}</nav></div>`;
          return role === "user" && index === accountIndex ? browseGroup + group : group;
        })
        .join("") + (role === "user" ? "" : browseGroup);
      const profileId = PROFILE[role];
      const acctInner = `${NX.userAvatar(user, 38)}<div class="su-t"><b>${NX.esc(shownName)}</b><span>${NX.esc(user.email)}</span></div>`;
      const acct = profileId
        ? `<a class="side-acct" href="${P(profileId)}" data-tip="Profile" aria-label="Profile — ${NX.esc(shownName)}"${cur(profileId === page)}>${acctInner}</a>`
        : `<div class="side-acct">${acctInner}</div>`;
      const chrome = `
<aside class="side" id="side" aria-label="${roleName} navigation">
  <div class="side-head">
    <a class="brand side-brand" href="${NX.home()}" aria-label="NEXUS — public site">${LOGO}<span class="wordmark">NEXUS</span></a>
    <button class="icon-btn side-collapse" id="sideCollapse" type="button" aria-label="Collapse sidebar" aria-pressed="false" title="Collapse sidebar">${NX.ic("arrow-l")}</button>
  </div>
  <div class="side-role"><span class="dot"></span><span>${roleName} portal</span></div>
  <div class="side-scroll">${groups}</div>
  <div class="side-user">
    ${acct}
    <button class="side-logout" id="signOut" type="button" aria-label="Log out" data-tip="Log out">${NX.ic("logout")}<span>Log out</span></button>
  </div>
</aside>
<div class="side-scrim" id="sideScrim"></div>`;

      const mainContent = `<main id="main" class="pg-main">
        ${head()}
        <div id="pg" tabindex="-1"><div class="nx-loader" role="status" aria-label="Loading">${NX.LOGO}<i></i><i></i><i></i></div>${NX.skeleton(3)}</div>
      </main>`;
      const memberPrimary = [find("user","user-dashboard"),["spaces","Spaces","building"],["user-matchmaking","Experts","briefcase"],find("user","user-planner"),["user-bookings","My bookings","calendar"],find("user","user-services")];
      const memberAccount = [find("user","user-profile"),find("user","user-wallet"),find("user","user-pass"),find("user","user-messages"),find("user","user-saved"),find("user","user-reports"),find("user","user-feedback"),find("user","user-settings"),find("user","user-support")];
      const memberLink = n => `<a class="mbar-link" href="${P(n[0])}"${cur(n[0]===page)}>${NX.ic(n[2])}<span>${n[1]}</span>${n[3] ? `<b class="side-badge" data-badge="${n[3]}" hidden></b>` : ""}</a>`;
      const memberFrame = () => NX.customerNavHTML ? `<div class="portal portal-top member-customer">${NX.customerNavHTML(user,page)}<div class="portal-main">${mainContent}</div></div>` : `<div class="portal portal-top member-customer"><header class="mbar member-navbar"><div class="mbar-in">
      <a class="brand mbar-brand" href="/" aria-label="NEXUS - home">${LOGO}<span class="wordmark">NEXUS</span></a>
      <nav class="mbar-nav" id="mbarNav" aria-label="Main navigation">${memberPrimary.map(memberLink).join("")}</nav>
      <div class="mbar-end">${NX.bellHTML()}<div class="member-utility"><button class="lang-btn" id="langBtn" type="button" data-no-i18n title="${langTip}" aria-label="${langTip}">${NX.ic("translate")}</button><button class="theme-btn" id="themeBtn" type="button" aria-label="Switch theme"><svg class="i i-sun" aria-hidden="true"><use href="#i-sun"/></svg><svg class="i i-moon" aria-hidden="true"><use href="#i-moon"/></svg></button></div>
      <button class="icon-btn mbar-burger" id="mbarBtn" type="button" aria-label="Open menu" aria-expanded="false" aria-controls="mbarNav">${NX.ic("menu")}</button>
      <details class="member-account" id="memberAccount"><summary aria-label="Account menu">${NX.userAvatar(user,36)}<span class="member-account-label">Account</span><span class="member-account-caret" aria-hidden="true">▾</span></summary>
      <div class="member-account-menu"><div class="member-account-identity"><b data-no-i18n>${NX.esc(shownName)}</b><span data-no-i18n>${NX.esc(user.email)}</span></div><nav aria-label="Account navigation">${memberAccount.map(memberLink).join("")}</nav>
      <div class="member-account-controls"><button class="mbar-out" id="signOut" type="button" aria-label="Log out">${NX.ic("logout")}<span>Log out</span></button></div>
      </div></details></div></div></header><div class="portal-main">${mainContent}</div></div>`;
      const portalFrame = role === "user" ? memberFrame() : `<div class="portal portal-side">
            ${chrome}
            <div class="portal-main">
              <header class="topbar">
                <button class="icon-btn menu" id="sideBtn" type="button" aria-label="Open menu" aria-expanded="false" aria-controls="side">${NX.ic("menu")}</button>
                ${topHome}
                <nav class="crumbs" aria-label="Breadcrumb"><a href="${P(NAV[role][0][0])}">${roleName}</a><span>/</span><b>${NX.esc(o.title)}</b></nav>
                <label class="portal-nav-search" for="portalNavSearch"><span class="sr">Search navigation</span><input id="portalNavSearch" type="search" placeholder="Search navigation…" autocomplete="off" /></label>
                <div class="top-actions">
                  ${NX.bellHTML()}
                  <button class="lang-btn" id="langBtn" type="button" data-no-i18n title="${langTip}" data-tip="${langTip}" aria-label="${langTip}">${NX.ic("translate")}</button>
                  <button class="theme-btn" id="themeBtn" type="button" aria-label="Switch theme"><svg class="i i-sun" aria-hidden="true"><use href="#i-sun" /></svg><svg class="i i-moon" aria-hidden="true"><use href="#i-moon" /></svg></button>
                </div>
              </header>
              ${mainContent}
            </div>
          </div>`;

      host.outerHTML = `<a class="skip" href="#main">Skip to content</a>${portalFrame}
<dialog class="dlg" id="dlg" aria-labelledby="dlg-t"></dialog>
<div id="toasts" aria-live="polite"></div>`;

      NX.showFlash && NX.showFlash();

      mountReferenceDesign(role, page, document.getElementById("pg"));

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
      const memberBtn = $("#mbarBtn");
      const memberNav = $("#mbarNav");
      memberBtn && memberNav && memberBtn.addEventListener("click", () => {
        const open = memberNav.classList.toggle("open");
        memberBtn.setAttribute("aria-expanded", String(open));
      });
      const collapseBtn = $("#sideCollapse");
      const navSearch = $("#portalNavSearch");
      navSearch && navSearch.addEventListener("input", () => {
        const query = navSearch.value.trim().toLowerCase();
        document.querySelectorAll("#side .side-group").forEach((group) => {
          let visible = 0;
          group.querySelectorAll(".side-link").forEach((item) => {
            const match = !query || item.textContent.toLowerCase().includes(query);
            item.hidden = !match;
            if (match) visible += 1;
          });
          group.hidden = !!query && !visible;
        });
      });
      const setCollapsed = (c, save) => {
        if (!portal || !collapseBtn) return;
        portal.classList.toggle("collapsed", c);
        collapseBtn.setAttribute("aria-pressed", String(c));
        const t = c ? "Expand sidebar" : "Collapse sidebar";
        collapseBtn.setAttribute("aria-label", t);
        collapseBtn.title = t;
        if (save) {
          try { localStorage.setItem(`nx-side-${role}`, c ? "1" : "0"); } catch (e) {}
        }
      };
      if (collapseBtn) {
        let saved = false;
        try { saved = localStorage.getItem(`nx-side-${role}`) === "1"; } catch (e) {}
        setCollapsed(saved, false);
        collapseBtn.addEventListener("click", () => setCollapsed(!portal.classList.contains("collapsed"), true));
      }

      document.addEventListener("keydown", (e) => {
        if (e.key !== "Escape") return;
        setSide(false);
      });

      const accountDetails = $("#memberAccount");
      if (accountDetails) {
        const closeNav=()=>{memberNav?.classList.remove("open");memberBtn?.setAttribute("aria-expanded","false")};
        accountDetails.addEventListener("toggle",()=>{if(accountDetails.open)closeNav()});
        memberBtn?.addEventListener("click",()=>{accountDetails.open=false});
        document.addEventListener("pointerdown",e=>{if(!accountDetails.contains(e.target))accountDetails.open=false});
        document.addEventListener("keydown",e=>{if(e.key==="Escape"){accountDetails.open=false;closeNav()}});
      }
      /* Financial values remain exact while their cards animate. */

      /* badges (unread messages / pending approvals) */
      const badge = (key, n) =>
        document.querySelectorAll(`[data-badge="${key}"]`).forEach((b) => {
          b.textContent = n > 9 ? "9+" : n;
          b.hidden = !n;
        });
      if (NX.Api?.unread) NX.Api.unread().then((n) => badge("msg", n));
      NX.Portal.refreshBadges = () => NX.Api?.unread?.().then((n) => badge("msg", n));
      if (role === "admin" && NX.Api?.adminStats) NX.Api.adminStats().then((s) => badge("appr", s.pendingApprovals));

      NX.mountBell(role);
      if (NX.verifyBar) NX.verifyBar(role, document.getElementById("pg"));

      return document.getElementById("pg");
    },
  };
  NX.Portal = Portal;
})();
