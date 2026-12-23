/* NEXUS â€” paths & roles.
   index.html uses <body data-root="">, every file in /pages uses <body data-root="../">.
   All links in JS are built with NX.page() so they work from both locations. */
(function () {
  "use strict";
  const NX = (window.NX = window.NX || {});
  NX.root = (document.body && document.body.getAttribute("data-root")) || "";

  /** URL of a page inside /pages, e.g. NX.page("space", { id: "s1" }) */
  NX.page = (name, query) => {
    let q = "";
    const m = /^(expert|owner|company|admin)-login$/.exec(name);
    if (m) {
      name = "login";
      query = Object.assign({ role: m[1] }, query);
    }
    if (
      (name === "booking-summary" || name === "checkout") &&
      (NX.qs("as") === "company" || /^company-/.test(location.pathname.split("/").pop()))
    )
      query = Object.assign({ as: "company" }, query);
    if (query) {
      const p = new URLSearchParams();
      Object.keys(query).forEach((k) => {
        if (query[k] !== undefined && query[k] !== null && query[k] !== "") p.set(k, query[k]);
      });
      q = p.toString() ? "?" + p.toString() : "";
    }
    if (name === "login") return "/Users/Account/Login" + q;
    if (name === "user-profile") return "/Users/Profile" + q;
    if (name === "user-support") return "/Users/Settings?section=support";
    if (name === "user-settings") return "/Users/Settings" + q;
    if (name === "booking-summary" || name === "checkout") return "/Home/LegacyReservation";
    if (name === "user-services") return "/Users/Services" + q;
    if (name === "about") return "/Home/About" + q;
    if (name === "contact") return "/Home/Contact" + q;
    if (name === "legal") return "/Home/Legal" + q;
    if (name === "services") return "/Home/Services" + q;
    if (name === "user-planner") return "/Users/Planner" + q;
    if (name === "register") return "/Users/Account/Register" + q;
    if (name === "expert-settings") return "/Experts/Settings" + q;
    if (name === "expert-reports") return "/Experts/Reports" + q;
    if (name === "expert-wallet") return "/Experts/Wallet" + q;
    if (name === "expert-feedback") return "/Experts/Feedback" + q;
    if (name === "expert-saved") return "/Experts/Saved" + q;
    if (name === "expert-messages") return "/Experts/Messages" + q;
    if (name === "expert-meetings") return "/Experts/Meetings" + q;
    if (name === "expert-calendar") return "/Experts/Calendar" + q;
    if (name === "expert-profile") return "/Experts/Profile" + q;
    if (name === "owner-messages") return "/Owners/Messages" + q;
    if (name === "company-bookings") return "/Companies/Bookings" + q;
    if (name === "company-meetings") return "/Companies/Meetings" + q;
    if (name === "company-reports") return "/Companies/Reports" + q;
    if (name === "company-feedback") return "/Companies/Feedback" + q;
    if (name === "company-saved") return "/Companies/Saved" + q;
    if (name === "company-messages") return "/Companies/Messages" + q;
    if (name === "company-settings") return "/Companies/Settings" + q;
    if (name === "admin-feedback") return "/Admin/Feedback" + q;
    if (name === "admin-support") return "/Admin/Support" + q;
    if (name === "admin-settings") return "/Admin/Settings" + q;
    if (name === "admin-plans") return "/Admin/Plans" + q;
    if (name === "admin-profile") return "/Admin/Profile" + q;
    if (name === "admin-reports") return "/Admin/Financials/Report" + q;
    if (name === "admin-financials") return "/Admin/Financials" + q;
    if (name === "admin-approvals") return "/Admin/Approvals" + q;
    if (name === "admin-management") return "/Admin/Management" + q;
    if (name === "admin-dashboard") return "/Admin/Dashboard" + q;
    if (name === "company-experts") return "/Home/Experts" + q;
    if (name === "company-booking") return "/Companies/Booking" + q;
    if (name === "company-profile") return "/Companies/Profile" + q;
    if (name === "company-dashboard") return "/Companies/Dashboard" + q;
    if (name === "owner-settings") return "/Owners/Settings" + q;
    if (name === "owner-feedback") return "/Owners/Feedback" + q;
    if (name === "owner-reports") return "/Owners/Reports" + q;
    if (name === "owner-financials") return "/Owners/Financials" + q;
    if (name === "owner-venue-quotes") return "/Owners/VenueQuotes" + q;
    if (name === "company-venue-quotes") return "/Companies/VenueQuotes" + q;
    if (name === "owner-bookings") return "/Owners/Bookings" + q;
    if (name === "owner-inventory") return "/Owners/Inventory" + q;
    if (name === "owner-profile") return "/Owners/Profile" + q;
    if (name === "owner-dashboard") return "/Owners/Dashboard" + q;
    if (name === "expert-dashboard") return "/Experts/Dashboard" + q;
    if (name === "user-hub") return "/Users/Hub" + q;
    if (name === "user-matchmaking") return "/Home/Experts" + q;
    if (/^(user|company|owner|expert)-promotions$/.test(name)) return "/Promotions"+q;
    if (name === "user-pass") return "/Users/Pass" + q;
    if (name === "user-dashboard") return "/Users/Dashboard" + q;
    if (name === "user-feedback") return "/Users/Reviews" + q;
    if (name === "user-saved") return "/Users/Saved" + q;
    if (name === "user-messages") return "/Users/Messages" + q;
    if (name === "user-reports") return "/Users/Reports" + q;
    if (name === "user-wallet") return "/Users/Wallet" + q;
    if (name === "user-bookings") return "/Users/Bookings" + q;
    if (name === "experts") return "/Home/Experts" + q;
    if (name === "spaces") return "/Spaces/Spaces" + q;
    if (name === "space") return "/Spaces/Spaces/Details" + q;
    return NX.root + "pages/" + name + ".html" + q;
  };
  NX.home = (hash) => "/" + (hash || "");
  NX.asset = (p) => NX.root + "assets/" + p;

  /** Role registry: login page, landing page and accent colour of every portal */
  /* each role's own profile page (used by the navbar and the portals) */
  NX.PROFILE_PAGE = {
    user: "user-profile",
    expert: "expert-profile",
    owner: "owner-profile",
    company: "company-profile",
    admin: "admin-profile",
  };
  NX.ROLES = {
    user: { label: "Member", login: "login", home: "user-bookings", accent: "cyan" },
    expert: { label: "Expert", login: "login", home: "expert-dashboard", accent: "violet" },
    owner: { label: "Space owner", login: "login", home: "owner-dashboard", accent: "mint" },
    company: {
      label: "Company",
      login: "login",
      home: "company-dashboard",
      accent: "blue",
    },
    admin: { label: "Admin", login: "login", home: "admin-dashboard", accent: "amber" },
  };

  /** NEXUS logo mark (inline SVG) â€” shared by navbar, footer and portal shell */
  NX.LOGO =
    '<svg viewBox="0 0 48 48" aria-hidden="true"><path d="M10 38V10L38 38V10" fill="none" stroke="#171b3f" stroke-width="5.2" stroke-linecap="round" stroke-linejoin="round"/><circle cx="10" cy="38" r="7" fill="#7C5CFF"/><circle cx="10" cy="10" r="7" fill="#FFC24B"/><circle cx="38" cy="38" r="7" fill="#29D6F0"/><circle cx="38" cy="10" r="7" fill="#FF5E9C"/></svg>';

  // A browser composer works even when no desktop mail handler is configured.
  NX.SUPPORT_EMAIL = 'nexus@nexus.jo';
  NX.emailCompose = (message = {}) => {
    const query=new URLSearchParams({view:'cm',fs:'1',to:NX.SUPPORT_EMAIL});
    if(message.subject)query.set('su',message.subject);
    if(message.body)query.set('body',message.body);
    return 'https://mail.google.com/mail/?'+query.toString();
  };
  /** Query-string helper */
  NX.qs = (k) => new URLSearchParams(location.search).get(k);
})();
