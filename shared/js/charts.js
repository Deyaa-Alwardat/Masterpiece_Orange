/* NEXUS — shared data-visualisation helpers (SVG/CSS only, no libraries).
   Every chart is built from real data passed in by the page, has a text alternative
   (aria-label + legend with numbers, so colour is never the only cue), a hover/focus tooltip
   and an empty state. Motion is CSS-only and switched off by prefers-reduced-motion. */
(function () {
  "use strict";
  const NX = window.NX;
  const esc = NX.esc;
  const PAL = ["#7c5cff", "#29d6f0", "#ffc24b", "#ff5e9c", "#34d6a0", "#8f9bb8"];
  NX.PAL = PAL;
  const num = (n, d) => Number(n || 0).toLocaleString("en-US", { maximumFractionDigits: d == null ? 0 : d });

  /* ---------- isometric mini-scenes for empty states ---------- */
  const SCENES = {
    chart: [[0, 2, 0.6, 0], [1, 2, 1.1, 1], [2, 2, 1.7, 2], [3, 2, 2.4, 3]],
    desk: [[0, 0, 0.35, 0], [1, 0, 0.35, 1], [0, 1, 0.35, 4], [1, 1, 0.35, 2], [0.4, 0.4, 0.9, 3]],
    stack: [[1, 1, 0.45, 4], [1, 1, 0.45, 0, 0.45], [1, 1, 0.45, 1, 0.9], [1, 1, 0.45, 2, 1.35]],
    grid: [[0, 0, 0.4, 0], [1, 0, 0.4, 1], [2, 0, 0.4, 2], [0, 1, 0.4, 3], [1, 1, 0.9, 0], [2, 1, 0.4, 4], [0, 2, 0.4, 2], [1, 2, 0.4, 3], [2, 2, 0.4, 1]],
  };
  const KIND = { chart: "chart", chart2: "chart", desk: "desk", people: "desk", wallet: "stack", inbox: "stack", calendar: "grid", star: "grid", grid: "grid" };
  /** a tiny floating isometric scene; kind = chart | desk | stack | grid (or an icon name) */
  NX.iso = (kind) => {
    const set = SCENES[KIND[kind] || kind] || SCENES.grid;
    return `<div class="iso" aria-hidden="true"><div class="iso-s">${set
      .map(([x, y, h, c, z], i) => `<i class="cube" style="--x:${x};--y:${y};--h:${h};--z:${z || 0};--c:${PAL[c % PAL.length]};--i:${i}"><b class="t"></b><b class="f"></b><b class="r"></b></i>`)
      .join("")}</div></div>`;
  };
  /** empty state for a chart/panel: tiny 3D scene + one useful sentence */
  NX.vizEmpty = (text, kind) => `<div class="viz-empty">${NX.iso(kind || "grid")}<p>${esc(text)}</p></div>`;

  /** Larger isometric scene from a spec: {S: plate size in cubes, cubes: [{x,y,w,d,h,z,c,glow,plate}], labels: [{t, s, l, tp, c}]} */
  NX.scene = (spec, label) => {
    const cubes = spec.cubes.map((k, i) => `<i class="cube${k.glow ? " glow" : ""}${k.plate ? " plate" : ""}" style="--x:${k.x};--y:${k.y};--w:${k.w || 1};--dp:${k.d || 1};--h:${k.h};--z:${k.z || 0};--c:${k.c};--i:${i}"><b class="t"></b><b class="f"></b><b class="r"></b></i>`).join("");
    const labs = (spec.labels || []).map((l, i) => `<span class="sc3d-l" style="left:${l.l}%;top:${l.tp}%;--c:${l.c};--i:${i}"><b>${esc(l.t)}</b>${l.s ? `<small>${esc(l.s)}</small>` : ""}</span>`).join("");
    return `<div class="sc3d" role="img" aria-label="${esc(label || "Illustration")}" style="--S:${spec.S}"><div class="sc3d-s">${cubes}</div>${labs}</div>`;
  };
  /* pointer parallax for every .sc3d on the page */
  if (!NX.reduced) {
    let raf = 0;
    document.addEventListener("pointermove", (e) => {
      if (raf) return;
      raf = requestAnimationFrame(() => {
        raf = 0;
        document.querySelectorAll(".sc3d").forEach((el) => {
          const r = el.getBoundingClientRect();
          if (r.bottom < 0 || r.top > innerHeight) return;
          const x = Math.max(-1, Math.min(1, (e.clientX - (r.left + r.width / 2)) / innerWidth * 2)), y = Math.max(-1, Math.min(1, (e.clientY - (r.top + r.height / 2)) / innerHeight * 2));
          el.style.setProperty("--px", x.toFixed(3)); el.style.setProperty("--py", y.toFixed(3));
        });
      });
    }, { passive: true });
  }

  /* ---------- donut ---------- */
  /** items: [{label, value, color?}] — opts: {label, center:{v,l}, fmt} */
  NX.donut = (items, opts) => {
    opts = opts || {};
    const list = (items || []).filter((d) => d.value > 0);
    const total = list.reduce((a, d) => a + d.value, 0);
    if (!total) return NX.vizEmpty(opts.empty || "Nothing to show yet.", opts.kind || "chart");
    let acc = 0;
    const segs = list
      .map((d, i) => {
        const p = (d.value / total) * 100, col = d.color || PAL[i % PAL.length];
        const seg = `<circle class="dn-seg" cx="60" cy="60" r="44" pathLength="100" stroke="${col}" stroke-dasharray="${Math.max(0, p - 1.2).toFixed(2)} ${(100 - p + 1.2).toFixed(2)}" stroke-dashoffset="${(-acc).toFixed(2)}" style="--i:${i}" tabindex="0" data-tip="${esc(d.label)}: ${num(d.value)} (${Math.round(p)}%)"/>`;
        acc += p;
        return seg;
      })
      .join("");
    const c = opts.center || { v: num(total), l: "Total" };
    return `<div class="dn" role="img" aria-label="${esc((opts.label || "Distribution") + ": " + list.map((d) => d.label + " " + d.value).join(", "))}">
      <svg viewBox="0 0 120 120"><circle class="dn-track" cx="60" cy="60" r="44" pathLength="100"/>${segs}</svg>
      <div class="dn-c"><b>${esc(c.v)}</b><span>${esc(c.l)}</span></div>
      <ul class="dn-l">${list.map((d, i) => `<li><i style="background:${d.color || PAL[i % PAL.length]}"></i><span>${esc(d.label)}</span><b>${esc(opts.fmt ? opts.fmt(d.value) : num(d.value))}</b></li>`).join("")}</ul></div>`;
  };

  /* ---------- ring (single progress value) ---------- */
  NX.ring = (pct, opts) => {
    opts = opts || {};
    const p = Math.max(0, Math.min(100, Math.round(pct || 0)));
    return `<div class="rg" role="img" aria-label="${esc((opts.label || "Progress") + ": " + p + "%")}"><svg viewBox="0 0 120 120"><defs><linearGradient id="rgG${p}${opts.label ? opts.label.length : 0}" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="${opts.from || "#7c5cff"}"/><stop offset="1" stop-color="${opts.to || "#29d6f0"}"/></linearGradient></defs>
      <circle class="dn-track" cx="60" cy="60" r="48" pathLength="100"/><circle class="rg-v" cx="60" cy="60" r="48" pathLength="100" stroke="url(#rgG${p}${opts.label ? opts.label.length : 0})" stroke-dasharray="${p} ${100 - p}" style="--p:${p}"/></svg>
      <div class="dn-c"><b>${p}%</b><span>${esc(opts.label || "")}</span></div></div>`;
  };

  /* ---------- area / line over time ---------- */
  /** data: [{label, value}] oldest first — opts: {fmt, label, color} */
  NX.area = (data, opts) => {
    opts = opts || {};
    const v = (data || []).map((d) => Number(d.value) || 0);
    if (v.length < 2 || !v.some((n) => n > 0)) return NX.vizEmpty(opts.empty || "No activity in this period yet.", "chart");
    const max = Math.max(...v) || 1, W = 300, H = 120, pad = 10;
    const pts = v.map((n, i) => [(i / (v.length - 1)) * W, H - pad - (n / max) * (H - pad * 2)]);
    const d = pts.map((p, i) => (i ? "L" : "M") + p[0].toFixed(1) + " " + p[1].toFixed(1)).join(" ");
    const col = opts.color || "#7c5cff", fmt = opts.fmt || num;
    return `<div class="ar" role="img" aria-label="${esc((opts.label || "Trend") + ": " + data.map((x) => x.label + " " + fmt(x.value)).join(", "))}">
      <div class="ar-plot"><svg viewBox="0 0 ${W} ${H}" preserveAspectRatio="none"><defs><linearGradient id="arG" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="${col}" stop-opacity=".45"/><stop offset="1" stop-color="${col}" stop-opacity="0"/></linearGradient></defs>
        <path class="ar-g" d="M0 ${H * 0.25} H${W} M0 ${H * 0.5} H${W} M0 ${H * 0.75} H${W}"/><path class="ar-a" d="${d} L${W} ${H} L0 ${H} Z" fill="url(#arG)"/><path class="ar-l" pathLength="1" d="${d}" stroke="${col}"/></svg>
        ${pts.map((p, i) => `<button type="button" class="ar-p" style="left:${(p[0] / W) * 100}%;top:${(p[1] / H) * 100}%;--c:${col};--i:${i}" data-tip="${esc(data[i].label)}: ${esc(fmt(data[i].value))}" aria-label="${esc(data[i].label + ": " + fmt(data[i].value))}"></button>`).join("")}</div>
      <div class="ar-x">${data.map((x) => `<span>${esc(x.label)}</span>`).join("")}</div></div>`;
  };

  /* ---------- horizontal comparison bars ---------- */
  /** items: [{label, value, sub?}] — opts: {max, fmt, color} */
  NX.hbars = (items, opts) => {
    opts = opts || {};
    const list = items || [];
    if (!list.length) return NX.vizEmpty(opts.empty || "Nothing to compare yet.", "chart");
    const max = opts.max || Math.max(1, ...list.map((d) => d.value)), fmt = opts.fmt || num;
    return `<div class="hb" role="img" aria-label="${esc(opts.label || "Comparison")}">${list
      .map((d, i) => `<div class="hb-r" data-tip="${esc(d.label)}: ${esc(fmt(d.value))}${d.sub ? " · " + esc(d.sub) : ""}" tabindex="0"><div class="hb-t"><span>${esc(d.label)}</span><b>${esc(fmt(d.value))}</b></div><div class="hb-m"><i style="--w:${Math.max(2, Math.min(100, (d.value / max) * 100))}%;--c:${d.color || PAL[i % PAL.length]};--i:${i}"></i></div>${d.sub ? `<small>${esc(d.sub)}</small>` : ""}</div>`)
      .join("")}</div>`;
  };

  /* ---------- tooltip (one shared element) ---------- */
  let tip;
  const show = (el) => {
    const t = el.getAttribute("data-tip");
    if (!t) return;
    if (!tip) { tip = document.createElement("div"); tip.className = "nx-tip"; tip.setAttribute("role", "tooltip"); document.body.appendChild(tip); }
    tip.textContent = NX.i18n && NX.i18n.t ? NX.i18n.t(t) : t;
    const r = el.getBoundingClientRect();
    tip.style.opacity = "1";
    const w = tip.offsetWidth;
    tip.style.left = Math.max(8, Math.min(innerWidth - w - 8, r.left + r.width / 2 - w / 2)) + "px";
    tip.style.top = Math.max(8, r.top - tip.offsetHeight - 10) + "px";
  };
  const hide = () => { if (tip) tip.style.opacity = "0"; };
  document.addEventListener("mouseover", (e) => { const el = e.target.closest && e.target.closest("[data-tip]"); el ? show(el) : hide(); });
  document.addEventListener("focusin", (e) => { const el = e.target.closest && e.target.closest("[data-tip]"); el ? show(el) : hide(); });
  document.addEventListener("focusout", hide);
  document.addEventListener("scroll", hide, { passive: true });
})();
