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
    async refreshPublicSession() {
      try {
        const res = await fetch("/Home/Session", { credentials: "same-origin", cache: "no-store", headers: {Accept:"application/json"} });
        let current;
        if (res.status === 404) {
          // During a rolling/local update an older running server can still verify
          // the same HttpOnly cookie via the established server-rendered directory.
          const legacy = await fetch("/Spaces/Spaces", { credentials:"same-origin", cache:"no-store", headers:{Accept:"text/html"} });
          if(!legacy.ok) throw Error("Session unavailable");
          const doc = new DOMParser().parseFromString(await legacy.text(),"text/html");
          const context = doc.getElementById("nx-server-user");
          const account = context ? JSON.parse(context.textContent) : null;
          current = account ? {...account,authenticated:true} : {authenticated:false};
        } else {
          if (!res.ok) throw Error("Session unavailable");
          current = await res.json();
        }
        if (!current.authenticated || !NX.ROLES[current.role] || !current.id) { sessionStorage.removeItem("nx_store_session"); return null; }
        const previous=readSession();
        const verified={id:current.id,name:current.name,email:current.email,role:current.role,avatar:current.avatar || (previous && String(previous.id)===String(current.id) && previous.role===current.role ? previous.avatar : null)};
        sessionStorage.setItem("nx_store_session",JSON.stringify(verified));
        return Auth.user();
      } catch (_) { try { sessionStorage.removeItem("nx_store_session"); } catch (_) {} return null; }
    },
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
