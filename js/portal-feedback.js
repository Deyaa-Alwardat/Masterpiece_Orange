/* NEXUS — Feedback page for every portal.
   user / company : rate completed bookings and sessions, see what you sent
   expert / owner : read the reviews you received, plus feedback about NEXUS
   admin          : every review on the platform */
document.addEventListener("DOMContentLoaded", async () => {
  const NX = window.NX;
  const esc = NX.esc;
  const role = NX.Auth.pageRole();
  const page = role + "-feedback";
  const rates = role === "user" || role === "company";
  const pg = NX.Portal.init({
    role,
    page,
    title: "Feedback",
    sub: rates
      ? "Rate completed bookings and sessions so owners and experts can improve."
      : role === "admin"
        ? "Every review left on the platform."
        : role === "expert"
          ? "What clients say about your sessions."
          : "What guests say about your spaces.",
  });
  if (!pg) return;

  const dist = (list) =>
    [5, 4, 3, 2, 1]
      .map((n) => {
        const c = list.filter((f) => f.rating === n).length;
        const pct = list.length ? Math.round((c / list.length) * 100) : 0;
        return `<div class="row" style="align-items:center;gap:.7rem"><span style="width:2.2rem">${n} ★</span><span style="flex:1;height:8px;border-radius:99px;background:var(--fill-2);overflow:hidden"><i style="display:block;height:100%;width:${pct}%;background:var(--amber)"></i></span><b style="width:2.6rem;text-align:right">${c}</b></div>`;
      })
      .join("");
  const tagCounts = (list) => {
    const m = {};
    list.forEach((f) => (f.tags || []).forEach((t) => (m[t] = (m[t] || 0) + 1)));
    return Object.entries(m).sort((a, b) => b[1] - a[1]).slice(0, 6);
  };
  const item = (f, who) =>
    `<div class="li" style="align-items:flex-start"><div class="grow"><div class="t" style="white-space:normal">${esc(who)} ${NX.stars(f.rating)}</div><div class="s" style="white-space:normal">“${esc(f.text)}”</div><div class="s">${esc(f.fromName)} · ${NX.dshort(f.at)}${f.tags && f.tags.length ? " · " + esc(f.tags.join(", ")) : ""}</div></div></div>`;
  const avgOf = (l) => (l.length ? Math.round((l.reduce((a, f) => a + f.rating, 0) / l.length) * 10) / 10 : 0);

  async function drawRate() {
    const [pending, given] = await Promise.all([NX.Api.pendingReviews(), NX.Api.feedbackList()]);
    const avg = avgOf(given);
    pg.innerHTML = `
      <div class="g3">
        ${NX.statCard("Waiting for feedback", pending.length, { icon: "clock", cls: pending.length ? "warn" : "", sub: "Completed, not yet rated" })}
        ${NX.statCard("Feedback given", given.length, { icon: "star", sub: "All time" })}
        ${NX.statCard("Average rating given", avg || "—", { icon: "trend", sub: "Out of 5" })}
      </div>
      <div class="g2 mt">
        <div class="panel card"><div class="panel-h"><h2>Rate now</h2></div>
          ${pending.length ? pending.map((r, i) => `<div class="li">${NX.dayBox(r.date)}<div class="grow"><div class="t">${esc(r.title)}</div><div class="s">${r.kind === "space" ? "Space booking" : "Expert session"} · ${esc(r.bookedBy)}</div></div><button class="btn btn-primary btn-sm" data-r="${i}" type="button">Rate</button></div>`).join("") : NX.empty("check-c", "All caught up", "Completed bookings and sessions will show here for rating.")}
          <div class="form-foot"><button class="btn btn-ghost btn-sm" id="plat" type="button">Give feedback about NEXUS</button></div>
        </div>
        <div class="panel card"><div class="panel-h"><h2>Your feedback</h2></div>
          ${given.length ? given.map((f) => item(f, f.targetName || "NEXUS")).join("") : '<p class="hint">You have not left feedback yet.</p>'}
        </div>
      </div>`;
    NX.observe();
    NX.$$("[data-r]", pg).forEach((b) =>
      b.addEventListener("click", () => NX.Feedback.open(pending[+b.dataset.r], draw)),
    );
    NX.$("#plat").addEventListener("click", () => NX.Feedback.open({ kind: "platform", title: "NEXUS" }, draw));
  }

  async function drawReceived() {
    const list = await NX.Api.feedbackList();
    const five = list.filter((f) => f.rating === 5).length;
    const tags = tagCounts(list);
    pg.innerHTML = `
      <div class="g3">
        ${NX.statCard("Reviews", list.length, { icon: "chat", sub: role === "admin" ? "On the platform" : "Received" })}
        ${NX.statCard("Average rating", avgOf(list) || "—", { icon: "star", sub: "Out of 5" })}
        ${NX.statCard("5-star share", list.length ? Math.round((five / list.length) * 100) : 0, { icon: "trend", suffix: "%", sub: five + " five-star reviews" })}
      </div>
      <div class="g2 mt">
        <div class="panel card"><div class="panel-h"><h2>Latest reviews</h2></div>
          ${list.length ? list.map((f) => item(f, role === "admin" ? f.targetName : f.fromName)).join("") : NX.empty("star", "No reviews yet", "Reviews appear here after completed bookings or sessions are rated.")}
        </div>
        <div class="stack">
          <div class="panel card"><div class="panel-h"><h2>Rating spread</h2></div>${dist(list)}</div>
          <div class="panel card"><div class="panel-h"><h2>What stood out</h2></div>
            ${tags.length ? `<div class="chips-i">${tags.map(([t, n]) => `<span class="tag">${esc(t)} · ${n}</span>`).join("")}</div>` : '<p class="hint">Highlights show once reviewers pick tags.</p>'}
            ${role === "admin" ? "" : '<div class="form-foot"><button class="btn btn-ghost btn-sm" id="plat" type="button">Give feedback about NEXUS</button></div>'}
          </div>
        </div>
      </div>`;
    NX.observe();
    const p = NX.$("#plat");
    if (p) p.addEventListener("click", () => NX.Feedback.open({ kind: "platform", title: "NEXUS" }, draw));
  }

  async function draw() {
    try {
      await (rates ? drawRate() : drawReceived());
    } catch (e) {
      pg.innerHTML = NX.errorBox(e.message);
    }
  }
  draw();
});
