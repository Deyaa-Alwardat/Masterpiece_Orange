/* NEXUS — company booking: desks for the team, or an expert session */
document.addEventListener("DOMContentLoaded", async () => {
  const NX = window.NX;
  const esc = NX.esc;
  const pg = NX.Portal.init({
    role: "company",
    page: "company-booking",
    title: "Book for the team",
    sub: "Reserve desks for teammates or book an expert session.",
  });
  if (!pg) return;
  let tab = NX.qs("tab") === "expert" ? "expert" : "desks";
  const state = { space: NX.qs("space") || "", date: NX.todayISO, desks: [], type: "desk", people: 0, services: [] };

  async function draw() {
    const co = await NX.Api.myCompany();
    pg.innerHTML = `
      ${co.status !== "approved" ? `<div class="banner">${NX.ic("clock")}<span>Your company account is awaiting approval — you can explore, but payment is locked until an admin approves it.</span></div>` : ""}
      <div class="tabs" role="tablist"><button class="tab" role="tab" data-tab="desks" aria-selected="${tab === "desks"}">${NX.ic("desk")} Workspace desks</button><button class="tab" role="tab" data-tab="expert" aria-selected="${tab === "expert"}">${NX.ic("briefcase")} Expert session</button></div>
      <div id="tabBody"></div>`;
    NX.$$(".tab", pg).forEach((b) =>
      b.addEventListener("click", () => {
        tab = b.dataset.tab;
        draw();
      }),
    );
    const body = NX.$("#tabBody", pg);
    if (tab === "expert") await NX.Matchmaker.mount(body);
    else await desks(body);
  }

  async function desks(body) {
    const spaces = await NX.Api.spaces(state.date);
    if (!spaces.length) {
      body.innerHTML = NX.empty("building", "No spaces available", "Check back soon.");
      return;
    }
    if (!spaces.some((s) => s.id === state.space)) state.space = spaces[0].id;
    const sp = spaces.find((s) => s.id === state.space);
    state.desks = state.desks.filter((id) =>
      state.type === "desk"
        ? sp.desks.some((d) => d.id === id && !d.busy && !d.blocked)
        : (sp.rooms || []).some((r) => r.id === id && r.type === state.type && !r.busy && !r.blocked),
    );
    const isRoom = state.type !== "desk";
    const rooms = (sp.rooms || []).filter((r) => r.type === state.type);
    const room = isRoom ? rooms.find((r) => r.id === state.desks[0]) : null;
    if (isRoom && !room) state.desks = [];
    const UT = NX.UNIT_TYPES;
    const peopleErr = room ? (state.people < UT[state.type].min ? `At least ${UT[state.type].min} people.` : state.people > room.capacity ? `${room.name} fits up to ${room.capacity} people.` : "") : "";
    const roomOk = !!room && !peopleErr;
    const svcOpts = NX.bookableServices(sp, state.type);
    state.services = state.services.filter((k) => svcOpts.includes(k));
    const free = sp.desks.filter((d) => !d.busy && !d.blocked).length;
    body.innerHTML = `
      <div class="g-main">
        <div class="panel card">
          <div class="form-grid">
            ${NX.field("cbSpace", "Space", `<select id="cbSpace">${spaces.map((s) => `<option value="${s.id}"${s.id === state.space ? " selected" : ""}>${esc(s.name)} — ${esc(s.city)} · ${NX.jod(s.price)}/day</option>`).join("")}</select>`)}
            ${NX.field("cbDate", "Date", `<input id="cbDate" type="date" min="${NX.todayISO}" max="${NX.addDays(NX.todayISO, 60)}" value="${state.date}">`)}
          </div>
          ${NX.field("cbType", "Booking type", `<select id="cbType">${Object.keys(UT).map((t) => `<option value="${t}"${t === state.type ? " selected" : ""}>${UT[t].label}</option>`).join("")}</select>`)}
          ${isRoom ? `<div class="panel-h" style="margin-top:1.2rem"><h3>Pick a ${UT[state.type].short.toLowerCase()} <span class="sub">(${rooms.filter((r) => !r.busy && !r.blocked).length} of ${rooms.length} free for the day)</span></h3></div>
          <div class="desk-grid" id="cbGrid" style="grid-template-columns:repeat(auto-fill,minmax(180px,1fr))">${rooms.map((r) => `<button type="button" class="dk${r.busy || r.blocked ? " busy" : ""}${state.desks.includes(r.id) ? " picked" : ""}" data-d="${r.id}" ${r.busy || r.blocked ? "disabled" : ""} aria-pressed="${state.desks.includes(r.id)}" style="width:auto;height:auto;padding:.8rem;text-align:left"><b>${esc(r.name)}</b><br><small>Up to ${r.capacity} people · ${NX.jod(r.price)}/day${r.busy ? " · taken" : ""}</small></button>`).join("") || '<p class="hint">This space has no rooms of this type.</p>'}</div>
          ${room ? NX.field("cbPeople", `How many people? (max ${room.capacity})`, `<input id="cbPeople" type="number" min="${UT[state.type].min}" max="${room.capacity}" value="${state.people || ""}">`, state.people ? peopleErr : "") : ""}` : `<div class="panel-h" style="margin-top:1.2rem"><h3>Pick desks <span class="sub">(${free} of ${sp.desks.length} free)</span></h3></div>
          <div class="desk-grid" id="cbGrid">${sp.desks.map((d) => `<button type="button" class="dk ${d.zone}${d.busy || d.blocked ? " busy" : ""}${state.desks.includes(d.id) ? " picked" : ""}" data-d="${d.id}" ${d.busy || d.blocked ? "disabled" : ""} aria-pressed="${state.desks.includes(d.id)}" title="${d.id} · ${d.zone}${d.busy ? " · taken" : ""}">${d.id.slice(1)}</button>`).join("")}</div>
          `}
          ${svcOpts.length ? `<div class="field" style="margin-top:1rem"><span class="lb">Add services <span class="hint">(optional · set by the space owner)</span></span><div class="chips">${svcOpts.map((k) => `<label class="chip"><input type="checkbox" data-svc="${k}"${state.services.includes(k) ? " checked" : ""}>${esc(NX.SERVICES[k].en)} <small class="muted">· ${NX.priceTag(sp, k)}</small></label>`).join("")}</div></div>` : ""}
          <div class="cal-legend"><span><i style="background:var(--cyan)"></i>Quiet</span><span><i style="background:var(--violet)"></i>Social</span><span><i style="background:var(--amber)"></i>Unavailable</span><span><i style="background:#fff;outline:2px solid var(--accent)"></i>Selected</span></div>
        </div>
        <aside class="stack"><div class="panel card"><div class="panel-h"><h3>Your selection</h3></div>
          <div class="row"><span class="muted">Type</span><b>${UT[state.type].label}</b></div>
          <div class="row"><span class="muted">${isRoom ? "Room" : "Desks"}</span><b>${room ? esc(room.name) : state.desks.length ? esc(state.desks.join(", ")) : "—"}</b></div>
          ${state.services.length ? `<div class="row"><span class="muted">Services</span><b>${esc(NX.serviceNames(state.services).join(", "))}</b></div>` : ""}
          ${isRoom ? `<div class="row"><span class="muted">Capacity</span><b>${room ? `${state.people || "—"} of ${room.capacity}` : "—"}</b></div>` : ""}
          <div class="row"><span class="muted">Date</span><b>${NX.fmtDate(state.date, { weekday: "short", day: "numeric", month: "short" })}</b></div>
          <div class="row"><span>Total</span><span class="total">${NX.jod((isRoom ? (room ? room.price : 0) : sp.price * state.desks.length) + state.services.reduce((a, k) => a + NX.servicePrice(sp, k), 0))}</span></div>
          <p class="hint">Before the workspace fee; includes priced services. Full-day booking; use the space page for hourly.</p>
          <a class="btn btn-primary btn-lg btn-block${(isRoom ? roomOk : state.desks.length) ? "" : " disabled"}" id="cbGo" ${(isRoom ? roomOk : state.desks.length) ? "" : 'aria-disabled="true"'} href="${(isRoom ? roomOk : state.desks.length) ? NX.page("booking-summary", { space: sp.id, desks: state.desks.join(","), date: state.date, ...(isRoom ? { type: state.type, people: state.people } : {}), ...(state.services.length ? { services: state.services.join(",") } : {}) }) : "#"}">Review &amp; pay ${NX.ic("arrow-r")}</a>
          <p class="hint" style="margin-top:.7rem">You choose who the booking is for at checkout.</p></div></aside>
      </div>`;
    NX.$("#cbSpace", body).addEventListener("change", (e) => {
      state.space = e.target.value;
      state.desks = [];
      draw();
    });
    NX.$$("[data-svc]", body).forEach((c) =>
      c.addEventListener("change", () => {
        state.services = c.checked ? state.services.concat(c.dataset.svc) : state.services.filter((k) => k !== c.dataset.svc);
        desks(body);
      }),
    );
    NX.$("#cbType", body).addEventListener("change", (e) => {
      state.type = e.target.value;
      state.desks = [];
      state.people = 0;
      draw();
    });
    const pe = NX.$("#cbPeople", body);
    if (pe) pe.addEventListener("change", (e) => { state.people = Math.floor(Number(e.target.value)) || 0; desks(body); });
    NX.$("#cbDate", body).addEventListener("change", (e) => {
      const v = e.target.value;
      state.date = v >= NX.todayISO ? v : NX.todayISO;
      state.desks = [];
      draw();
    });
    NX.$("#cbGrid", body)?.addEventListener("click", (e) => {
      const b = e.target.closest("[data-d]");
      if (!b || b.disabled) return;
      const id = b.dataset.d;
      if (state.type !== "desk") { state.desks = [id]; desks(body); return; }
      state.desks = state.desks.includes(id)
        ? state.desks.filter((x) => x !== id)
        : state.desks.concat(id);
      desks(body);
    });
  }
  try {
    await draw();
  } catch (e) {
    pg.innerHTML = NX.errorBox(e.message);
  }
});
