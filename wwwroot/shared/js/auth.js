/* NEXUS client-side account context. The authoritative session is the ASP.NET HttpOnly cookie;
   this tab-only copy exists only so the existing static portal UI can display the signed-in user. */
(function () {
  "use strict";
  const NX = window.NX;
  const shared = ["booking-summary", "checkout", "services"];
  const file = () => location.pathname.split("/").pop().replace(/\.html$/i, "");
  const readSession = () => {
    const serverUser = document.getElementById("nx-server-user");
    if (serverUser) {
      try { return JSON.parse(serverUser.textContent); } catch (_) { return null; }
    }
    try {
      const s = JSON.parse(sessionStorage.getItem("nx_store_session") || "null");
      return s && NX.ROLES[s.role] && s.id ? s : null;
    } catch (_) { return null; }
  };
  const Auth = {
    pageRole() {
      if (NX.qs("as") === "company") return "company";
      const match = /^(user|expert|owner|company|admin)-/.exec(file());
      return match ? match[1] : null;
    },
    session: readSession,
    signedOut() { return false; },
    user() {
      const session = readSession();
      if (!session) return null;
      const role = Auth.pageRole();
      if (role && role !== session.role) return null;
      return { id: Number(session.id), name: session.name || "", email: session.email || "", avatar: typeof session.avatar === "string" && session.avatar.startsWith("/") && !session.avatar.startsWith("//") ? session.avatar : null, role: session.role, status: "active" };
    },
    demo() { return null; },
    role() { return Auth.user()?.role || null; },
    profileUrl(role) { return NX.page(NX.PROFILE_PAGE[role || Auth.role()] || "user-profile"); },
    login() { throw new Error("Sign in is handled securely by the NEXUS server."); },
    register() { throw new Error("Registration is handled securely by the NEXUS server."); },
    logout() {
      sessionStorage.removeItem("nx_store_session");
      sessionStorage.removeItem("nx_expert_home_draft");
      location.href = "/Users/Account/Logout";
    },
    audit() {},
    landing(role) { return NX.page(NX.ROLES[role]?.home || "user-bookings"); },
    registerUrl(next, role) { return NX.page("register", Object.assign({ role: role || "user" }, next ? { next } : {})); },
    localNext(url) {
      const i = String(url).indexOf("pages/");
      return i < 0 ? String(url) : String(url).slice(i + 6);
    },
    guard(roles) {
      const allowed = [].concat(roles);
      const user = Auth.user();
      if (!user && shared.includes(file())) {
        location.replace(Auth.registerUrl(file() + ".html" + location.search));
        return null;
      }
      if (!user || !allowed.includes(user.role)) {
        location.replace(NX.page("login", { role: allowed[0] }));
        return null;
      }
      return user;
    },
  };
  NX.Auth = Auth;
})();
