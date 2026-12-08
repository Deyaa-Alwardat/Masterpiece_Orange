/* SQL data for the original space UI. No demo store, browser business data or booking writes. */
(() => {
  const NX = window.NX;
  const initial = JSON.parse(document.getElementById("workspaceVisualData").textContent);
  const token = () => document.querySelector('#workspaceCsrf [name="__RequestVerificationToken"]').value;
  NX.UNIT_TYPES = {
    desk: { label: "Individual desk", short: "Desk", icon: "desk", note: "One seat in the shared floor" },
    private: { label: "Private room", short: "Private room", icon: "lock", note: "A closed room for focused work", min: 1 },
    team: { label: "Team meeting room", short: "Team room", icon: "users", note: "A room for meetings and team days", min: 2 }
  };
  NX.AMENITIES = {};
  NX.SERVICES = {};
  const apply = payload => {
    initial.notice = payload.notice;
    for (const service of payload.services) NX.SERVICES[service.key] = { en: service.name, icon: "zap" };
    return payload.space;
  };
  apply(initial);
  NX.bookableServices = space => Object.keys(space.servicePrices || {});
  NX.servicePrice = (space, key) => Number(space.servicePrices[key] || 0);
  NX.priceTag = (space, key) => NX.servicePrice(space, key) ? "+" + NX.servicePrice(space, key).toFixed(2) + " JOD" : "Included";
  NX.serviceNames = keys => keys.map(key => NX.SERVICES[key]?.en || key);
  let saved = initial.saved, initialUsed = false;
  NX.WorkspaceData = {
    initial, token,
    async space(id, date, schedule) {
      if (!initialUsed) { initialUsed = true; return apply(initial); }
      const query = new URLSearchParams({ id, date, ...schedule });
      const response = await fetch("/Spaces/Spaces/Preview?" + query, { credentials: "same-origin", cache: "no-store", signal: AbortSignal.timeout(10000) });
      if (!response.ok) throw Error("Availability is temporarily unavailable. Please try again.");
      const payload = await response.json();
      if (payload.error) throw Error(payload.error);
      return apply(payload);
    },
    async publicSettings() { return initial.settings; },
    async favorites() { return { spaces: saved ? [initial.space.id] : [] }; },
    async toggleFavorite(kind, id) {
      const response = await fetch("/Spaces/Spaces/Favorite", { method: "POST", credentials: "same-origin", headers: { "Content-Type": "application/x-www-form-urlencoded" }, body: new URLSearchParams({ id, save: String(!saved), __RequestVerificationToken: token() }) });
      if (!response.ok || !(response.headers.get("content-type") || "").includes("application/json")) throw Error("Your saved items could not be updated. Sign in again and retry.");
      saved = (await response.json()).saved;
      return saved;
    }
  };
})();
