/* NEXUS — authentication (screens only, NOT secure).
   There are no credentials and no server. "Signing in" stores which sample account this browser tab is using
   (tab sessionStorage via NX.Store: key "session") so the navbar and the pages agree about who is signed in.
   - portal pages (user-*, expert-*, owner-*, company-*, admin-*) show the account of their own role;
   - public pages show the account stored in the tab session, or nothing when nobody is signed in;
   - Log out clears the session and marks the tab as signed out, so portal pages send you to the sign-in page
     until you sign in again.
   A production build must use real server-side sessions, hashed passwords and role checks. */
(function () {
  "use strict";
  const NX = window.NX;
  const DB = NX.DB;
  const SHARED = ["booking-summary", "checkout", "services"];
  /* The sample account of a role, unless this tab is signed in as a member who registered here (session.email). */
  const account = (role) => {
    const s = NX.Store.get("session", null);
    if (s && s.role === role && s.email) {
      const mine = DB.all("users").find((x) => x.email.toLowerCase() === String(s.email).toLowerCase() && x.role === role);
      if (mine) return mine;
    }
    return DB.all("users").find((x) => x.email === NX.DEMO_ACCOUNTS[role]) || null;
  };
  const findMember = (email) => DB.all("users").find((x) => x.role === "user" && x.email.toLowerCase() === String(email || "").toLowerCase());
  const file = () => location.pathname.split("/").pop().replace(".html", "");

  const Auth = {
    /** Role implied by the current page, or null on public / shared pages */
    pageRole() {
      const as = NX.qs("as");
      if (as === "company") return "company";
      const m = /^(user|expert|owner|company|admin)-/.exec(file());
      return m ? m[1] : null;
    },
    /** What this tab is signed in as: { role, at } or null */
    session() {
      const s = NX.Store.get("session", null);
      return s && NX.ROLES[s.role] ? s : null;
    },
    signedOut() {
      return !!NX.Store.get("signedout", false);
    },
    /** The account shown on this page, or null (public page and nobody signed in) */
    user() {
      const role = Auth.pageRole();
      if (role) {
        if (Auth.signedOut()) return null; // portal pages respect an explicit log out
        const s = Auth.session();
        if (!s || s.role !== role) NX.Store.set("session", { role, at: Date.now() }); // opening a portal page = sign-in
        return account(role);
      }
      const s = Auth.session();
      if (s) return account(s.role);
      return null;
    },
    /** Sample member used by public pages so booking flows work without signing in */
    demo() {
      return account("user");
    },
    role() {
      const u = Auth.user();
      return u ? u.role : null;
    },
    profileUrl(role) {
      return NX.page(NX.PROFILE_PAGE[role || Auth.role()] || "user-profile");
    },

    /** Screens only: no credentials are checked — the form just opens the chosen portal. */
    login(email, password, role) {
      const member = (role || "user") === "user" ? findMember(email) : null;
      NX.Store.del("signedout");
      if (member) {
        NX.Store.set("session", { role: "user", email: member.email, at: Date.now() });
        return Object.assign({}, member);
      }
      const u = account(role || "user");
      NX.Store.set("session", { role: u.role, at: Date.now() });
      return Object.assign({}, u);
    },
    /** Members get a real record, so what they book belongs to them and shows up for the owner. */
    register(d) {
      if ((d.role || "user") === "user" && d.email) {
        let rec = findMember(d.email);
        if (!rec) {
          rec = { id: "u" + Date.now().toString(36), name: d.name || d.email.split("@")[0], email: String(d.email).trim(), role: "user", ph: (NX.DB.all("users")[0] || {}).ph, phone: "", city: d.city || "", bio: "", status: "active", created: Date.now() };
          DB.save("users", DB.all("users").concat(rec));
        }
        NX.Store.del("signedout");
        NX.Store.set("session", { role: "user", email: rec.email, at: Date.now() });
        return Object.assign({}, rec);
      }
      const u = account(d.role || "user");
      NX.Store.del("signedout");
      NX.Store.set("session", { role: u.role, at: Date.now() });
      return Object.assign({}, u, { name: d.name || u.name });
    },
    logout() {
      NX.Store.del("session");
      NX.Store.set("signedout", true);
    },

    audit(actor, action, detail) {
      try {
        const l = DB.all("audit");
        l.unshift({ id: "L-" + Date.now(), at: Date.now(), actor, action, detail: detail || "" });
        DB.save("audit", l.slice(0, 80));
      } catch (e) {}
    },

    /** Where to go after sign-in: ?next= if it is a local page, otherwise the role home */
    landing(role) {
      const next = NX.qs("next");
      if (next && /^[a-z0-9\-]+\.html(\?[\w=&%.,:+\-]*)?$/i.test(next))
        return NX.root + "pages/" + next;
      return NX.page(NX.ROLES[role].home);
    },

    /** Sign-up page for a visitor who is not signed in; ?next= brings them back to what they were doing
        (a local page name + query, e.g. "booking-summary.html?space=s1&desks=T01"). */
    registerUrl(next, role) {
      return NX.page("login", Object.assign({ role: role || "user", mode: "register" }, next ? { next } : {}));
    },
    /** "booking-summary.html?space=…" from a full NX.page() URL */
    localNext(url) {
      const i = String(url).indexOf("pages/");
      return i < 0 ? String(url) : String(url).slice(i + 6);
    },
    /** Page guard. Call at the top of a protected page; returns the user or null (and redirects).
        roles: a role string or an array of allowed roles. */
    guard(roles) {
      const allowed = [].concat(roles);
      const u = Auth.user();
      if (!u && SHARED.includes(file())) {
        /* a visitor who is not signed in tried to book: send them to sign-up and bring them back here afterwards */
        location.replace(Auth.registerUrl(file() + ".html" + location.search));
        return null;
      }
      if (!u || !allowed.includes(u.role)) {
        location.replace(NX.page("login", { role: allowed[0] }));
        return null;
      }
      return u;
    },
  };
  NX.Auth = Auth;
})();
