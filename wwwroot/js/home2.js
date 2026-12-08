/* NEXUS — home2.js (v10): counters, platform accordion, live space/expert cards, rail, voices, key-card */
document.addEventListener("DOMContentLoaded", () => {
  const NX = window.NX, $ = (s, r = document) => r.querySelector(s), $$ = (s, r = document) => [...r.querySelectorAll(s)];
  const reduced = NX && NX.reduced;
  const T = (s) => (NX.i18n && NX.i18n.t ? NX.i18n.t(s) : s);
  const all = (k) => { try { return NX.DB.all(k) || []; } catch (e) { return []; } };
  const spaces = all("spaces"), experts = all("experts");
  const esc = NX.esc || ((s) => String(s));

  /* numbers */
  const N = { spaces: spaces.length, desks: spaces.reduce((a, s) => a + (+s.desks || 0), 0), experts: experts.length, services: NX.SERVICES ? Object.keys(NX.SERVICES).length : 0 };
  const run = (el) => {
    const to = N[el.dataset.stat] || 0;
    if (reduced || !to) { el.textContent = to; return; }
    let t0 = null;
    const tick = () => { const t = performance.now(); if (t0 === null) t0 = t; const p = Math.min(1, (t - t0) / 1100); el.textContent = Math.round(to * (1 - Math.pow(1 - p, 3))); if (p < 1) requestAnimationFrame(tick); };
    requestAnimationFrame(tick);
  };
  const seen = (els, cb, th = 0.4) => {
    if (!("IntersectionObserver" in window)) return els.forEach(cb);
    const io = new IntersectionObserver((es) => es.forEach((e) => { if (e.isIntersecting) { io.unobserve(e.target); cb(e.target); } }), { threshold: th });
    els.forEach((el) => io.observe(el));
  };
  seen($$("[data-stat]"), run, 0.6);

  /* platform accordion: one open at a time */
  const pls = $$("#plList .pl");
  const open = (p) => pls.forEach((x) => { const on = x === p; x.classList.toggle("on", on); $(".pl-head", x).setAttribute("aria-expanded", on); });
  pls.forEach((p) => $(".pl-head", p).addEventListener("click", () => open(p)));

  /* live workspace cards: a floor plan per space */
  const grid = $("#spGrid");
  if (grid) (async () => {
    const response = await fetch("/Home/FeaturedWorkspaces", { credentials: "same-origin", cache: "no-store" });
    if (!response.ok) throw Error("Workspace cards unavailable");
    const top = await response.json();
    grid.innerHTML = top.map((s, i) => {
      const busy = s.busyCount, free = Math.max(0, s.desks - busy);
      const nd = Math.min(18, s.desks), dots = Array.from({ length: nd }, (_, k) => `<i class="${k < Math.round((busy / s.desks) * nd) ? "bz" : ""}" style="--k:${k}"></i>`).join("");
      const cols = Math.min(9, Math.ceil(nd / 2));
      const am = (s.am || []).slice(0, 3).map((a) => `<span>${esc(T(NX.AMENITIES[a] || a))}</span>`).join("");
      return `<a class="sp-card rv" style="--h:${s.hue};--d:${i * 0.08}s" href="${NX.page("space", { id: s.id })}">
        <div class="tk"><div class="sp-plan"><span class="sp-no">${esc(T("Day pass"))} · 0${i + 1}</span><div class="sp-dots" style="--cols:${cols}" aria-hidden="true">${dots}</div><span class="sp-tag">${free} ${esc(T("desks free"))}</span></div>
        <div class="sp-info"><h3>${esc(s.name)}</h3><span class="loc">${esc(s.area)} · ${esc(s.city)}</span><div class="sp-am">${am}</div>
        <div class="sp-meta"><span><b>${s.price.toFixed(2)}</b> <small>JOD / ${esc(T("day"))}</small></span><span class="stars">${s.rating ? "★ " + s.rating : T("New")}</span></div><span class="sp-cta">View space<svg class="i" aria-hidden="true"><use href="#i-arrow-r"/></svg></span></div></div></a>`;
    }).join("");
    seen([grid], (g) => g.classList.add("in"), 0.2);
    $$(".sp-card", grid).forEach((c) => c.classList.add("in"));
  })().catch(() => { grid.replaceChildren(); const link=document.createElement("a");link.className="btn btn-ghost";link.href="/Spaces/Spaces";link.textContent=T("Browse all spaces");grid.append(link); });

  const avg = $("[data-avg]");
  const rated = spaces.filter((s) => +s.rating > 0);
  if (avg && rated.length) avg.textContent = (rated.reduce((a, s) => a + +s.rating, 0) / rated.length).toFixed(1);
  $$(".num").forEach((n) => seen([n], (el) => el.classList.add("in"), 0.3));

  /* data-driven number cards: what the listings really contain */
  const cities = [...new Set(spaces.map((s) => s.city).filter(Boolean))];
  const cEl = $("#numCities");
  if (cEl) cEl.innerHTML = cities.map((c) => `<span>${esc(c)}</span>`).join("");
  const freeNow = spaces.reduce((a, s) => a + Math.max(0, (+s.desks || 0) - (s.busyIds || []).length), 0);
  const fEl = $("#numFree");
  if (fEl && N.desks) {
    $("i", fEl).style.setProperty("--free", Math.round((freeNow / N.desks) * 100) + "%");
    $("small", fEl).textContent = `${freeNow} ${T("free today")}`;
  }
  const faces = $("#numFaces");
  if (faces && experts.length) {
    const lo = Math.min(...experts.map((e) => +e.rate || 0).filter(Boolean));
    faces.innerHTML = experts.slice(0, 4).map((e, i) => `<span class="avatar" style="--h:${(i * 83 + 200) % 360}">${esc(e.name.split(/\s+/).map((w) => w[0]).join("").slice(0, 2))}</span>`).join("") + (isFinite(lo) ? `<small>${T("from")} ${lo} JOD/${T("hr")}</small>` : "");
  }

  /* experts */
  const ex = $("#exList");
  if (ex) {
    ex.innerHTML = experts.slice().sort((a, b) => b.rating - a.rating).slice(0, 4).map((e, i) => {
      const ini = e.name.split(/\s+/).map((w) => w[0]).join("").slice(0, 2);
      return `<a class="ex-row rv" data-tilt style="--h:${(i * 83 + 200) % 360};--d:${i * 0.07}s" href="${NX.page("experts")}"><span class="avatar" style="--h:${(i * 83 + 200) % 360}">${esc(ini)}</span><span class="nm"><b>${esc(e.name)}</b><small>${esc(e.title)}</small></span><span class="rt"><b>${e.rate} JOD<small style="display:inline"> / ${esc(T("hr"))}</small></b><small>★ ${e.rating} · ${e.n}</small></span></a>`;
    }).join("");
    $$(".ex-row", ex).forEach((r) => r.classList.add("in"));
  }

  /* how it works: draw the line once */
  const hw = $("#hwList");
  if (hw) seen([hw], (el) => el.classList.add("in"), 0.3);

  /* voices */
  const tabs = $(".tst-tabs");
  if (tabs) {
    const btns = $$("button", tabs), quotes = $$(".tq");
    let cur = 0, timer;
    const show = (i, user) => {
      cur = i; quotes.forEach((q, k) => q.classList.toggle("on", k === i));
      btns.forEach((b, k) => { b.classList.toggle("on", k === i); b.setAttribute("aria-selected", k === i); });
      if (user) { tabs.classList.add("paused"); clearInterval(timer); }
      else { const on = btns[i]; on.classList.remove("on"); void on.offsetWidth; on.classList.add("on"); }
    };
    btns.forEach((b, k) => b.addEventListener("click", () => show(k, true)));
    if (!reduced) timer = setInterval(() => show((cur + 1) % btns.length, false), 7000);
  }

  /* key-card tilt */
  const kc = $("#keyCard");
  if (kc && !reduced) {
    const box = kc.parentElement;
    box.addEventListener("pointermove", (e) => { const r = kc.getBoundingClientRect(); kc.style.setProperty("--ry", (((e.clientX - r.left) / r.width - 0.5) * 16).toFixed(1) + "deg"); kc.style.setProperty("--rx", ((-((e.clientY - r.top) / r.height - 0.5)) * 14).toFixed(1) + "deg"); });
    box.addEventListener("pointerleave", () => { kc.style.setProperty("--ry", "0deg"); kc.style.setProperty("--rx", "0deg"); });
  }

  /* section rail */
  const rail = $("#rail");
  if (rail && "IntersectionObserver" in window) {
    const links = $$("a", rail), map = {};
    links.forEach((a) => (map[a.dataset.s] = a));
    const io = new IntersectionObserver((es) => es.forEach((e) => { if (e.isIntersecting) links.forEach((a) => a.classList.toggle("on", a === map[e.target.id])); }), { rootMargin: "-45% 0px -50% 0px" });
    links.forEach((a) => { const t = document.getElementById(a.dataset.s); if (t) io.observe(t); });
  }
});
