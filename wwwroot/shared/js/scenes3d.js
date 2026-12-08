/* NEXUS — four distinct real-3D page scenes, drawn on <canvas> with a small perspective engine (no WebGL, no libraries).
   <div data-scene3d="campus|desk|network|globe" data-label="…"></div>
   campus  = About     : a living coworking floor, desks fill up, people walk the paths
   desk    = Services  : one desk, Wi‑Fi rings, coffee steam, printer paper
   network = Experts   : a sphere of experts, your request pulses out to the best matches
   globe   = Contact   : the world turning to Amman, messages arriving along arcs */
(function () {
  "use strict";
  const NX = window.NX || (window.NX = {});
  const V = [124, 92, 255], C = [41, 214, 240], A = [255, 194, 75], P = [255, 94, 156], M = [52, 214, 160];
  const rgb = (c, k, a) => `rgba(${Math.min(255, c[0] * k) | 0},${Math.min(255, c[1] * k) | 0},${Math.min(255, c[2] * k) | 0},${a == null ? 1 : a})`;
  const reduced = () => window.matchMedia && matchMedia("(prefers-reduced-motion: reduce)").matches;
  const dark = () => document.documentElement.getAttribute("data-theme") !== "light";

  function make(el, draw) {
    const cv = document.createElement("canvas");
    cv.className = "s3d-cv"; cv.setAttribute("role", "img"); cv.setAttribute("aria-label", el.dataset.label || "");
    el.classList.add("s3d"); el.appendChild(cv);
    const ctx = cv.getContext("2d");
    let W = 0, H = 0, vis = true, t0 = performance.now(), raf = 0;
    const fit = () => { const r = cv.getBoundingClientRect(), d = Math.min(2, devicePixelRatio || 1); W = r.width; H = r.height; cv.width = W * d; cv.height = H * d; ctx.setTransform(d, 0, 0, d, 0, 0); };
    const frame = (now) => {
      raf = 0;
      if (!W) fit();
      ctx.clearRect(0, 0, W, H);
      draw(ctx, W, H, Math.max(0, now - t0) / 1000, dark());
      if (vis && !reduced()) raf = requestAnimationFrame(frame);
    };
    new ResizeObserver(() => { fit(); if (!raf) raf = requestAnimationFrame(frame); }).observe(cv);
    new IntersectionObserver((e) => { vis = e[0].isIntersecting; if (vis && !raf) raf = requestAnimationFrame(frame); }).observe(cv);
    new MutationObserver(() => { if (!raf) raf = requestAnimationFrame(frame); }).observe(document.documentElement, { attributes: true, attributeFilter: ["data-theme"] });
    raf = requestAnimationFrame(frame);
  }

  /* camera: yaw around Y, pitch around X, perspective; y is up */
  function cam(W, H, yaw, pitch, dist, fov, ox, oy) {
    const cy = Math.cos(yaw), sy = Math.sin(yaw), cp = Math.cos(pitch), sp = Math.sin(pitch), f = Math.min(W, H) * fov;
    const rot = (x, y, z) => { const x1 = x * cy - z * sy, z1 = x * sy + z * cy, y1 = y * cp - z1 * sp, z2 = y * sp + z1 * cp; return [x1, y1, z2 + dist]; };
    const proj = (x, y, z) => { const r = rot(x, y, z), s = f / r[2]; return [W / 2 + (ox || 0) + r[0] * s, H / 2 + (oy || 0) - r[1] * s, r[2], s]; };
    return { rot, proj };
  }
  const LIGHT = [-0.35, 0.8, -0.5];
  /* a box as three-ish visible faces; returns drawable with depth */
  function box(cm, x, y, z, w, h, d, col, glow) {
    const hx = w / 2, hd = d / 2, V8 = [[-1, 0, -1], [1, 0, -1], [1, 0, 1], [-1, 0, 1], [-1, 1, -1], [1, 1, -1], [1, 1, 1], [-1, 1, 1]].map((v) => [x + v[0] * hx, y + v[1] * h, z + v[2] * hd]);
    const F = [[4, 5, 6, 7, [0, 1, 0]], [0, 1, 5, 4, [0, 0, -1]], [1, 2, 6, 5, [1, 0, 0]], [2, 3, 7, 6, [0, 0, 1]], [3, 0, 4, 7, [-1, 0, 0]]];
    const pts = V8.map((v) => cm.proj(v[0], v[1], v[2]));
    const mid = cm.rot(x, y + h / 2, z)[2];
    return { depth: mid, glow, draw(ctx) {
      for (const f of F) {
        const n = cm.rot(f[4][0], f[4][1], f[4][2]); const o = cm.rot(0, 0, 0);
        const nz = n[2] - o[2]; if (nz >= 0 && f[4][1] === 0) continue; if (f[4][1] === 1 && cm.rot(0, 1, 0)[1] - o[1] <= 0) continue;
        const l = Math.max(0.22, ((n[0] - o[0]) * LIGHT[0] + (n[1] - o[1]) * LIGHT[1] + (n[2] - o[2]) * LIGHT[2]) * 0.9 + 0.55);
        ctx.beginPath(); for (let i = 0; i < 4; i++) { const p = pts[f[i]]; i ? ctx.lineTo(p[0], p[1]) : ctx.moveTo(p[0], p[1]); } ctx.closePath();
        ctx.fillStyle = rgb(col, l); ctx.fill(); ctx.strokeStyle = "rgba(255,255,255,.14)"; ctx.lineWidth = 0.7; ctx.stroke();
      }
    } };
  }
  const flush = (ctx, list) => { list.sort((a, b) => b.depth - a.depth); list.forEach((o) => o.draw(ctx)); };
  const glowDot = (ctx, x, y, r, c, a) => { const g = ctx.createRadialGradient(x, y, 0, x, y, r); g.addColorStop(0, rgb(c, 1.15, a)); g.addColorStop(1, rgb(c, 1, 0)); ctx.fillStyle = g; ctx.beginPath(); ctx.arc(x, y, r, 0, 7); ctx.fill(); };
  const ring3 = (ctx, cm, cx, cy, cz, r, col, a, lw) => { ctx.beginPath(); for (let i = 0; i <= 40; i++) { const t = (i / 40) * Math.PI * 2, p = cm.proj(cx + Math.cos(t) * r, cy, cz + Math.sin(t) * r); i ? ctx.lineTo(p[0], p[1]) : ctx.moveTo(p[0], p[1]); } ctx.strokeStyle = rgb(col, 1, a); ctx.lineWidth = lw || 1.5; ctx.stroke(); };
  const plate = (ctx, cm, s, dk) => { const q = [[-s, -s], [s, -s], [s, s], [-s, s]].map((v) => cm.proj(v[0], 0, v[1])); ctx.beginPath(); q.forEach((p, i) => (i ? ctx.lineTo(p[0], p[1]) : ctx.moveTo(p[0], p[1]))); ctx.closePath(); ctx.fillStyle = dk ? "rgba(26,32,84,.9)" : "rgba(214,220,250,.95)"; ctx.fill(); ctx.strokeStyle = dk ? "rgba(124,92,255,.5)" : "rgba(124,92,255,.35)"; ctx.lineWidth = 1.2; ctx.stroke();
    ctx.strokeStyle = dk ? "rgba(255,255,255,.07)" : "rgba(40,50,120,.1)"; ctx.lineWidth = 1; for (let i = -s + 1; i < s; i++) { let a = cm.proj(i, 0, -s), b = cm.proj(i, 0, s); ctx.beginPath(); ctx.moveTo(a[0], a[1]); ctx.lineTo(b[0], b[1]); ctx.stroke(); a = cm.proj(-s, 0, i); b = cm.proj(s, 0, i); ctx.beginPath(); ctx.moveTo(a[0], a[1]); ctx.lineTo(b[0], b[1]); ctx.stroke(); } };

  /* ---------- About: living coworking floor ---------- */
  const desks = []; for (let r = 0; r < 3; r++) for (let c = 0; c < 4; c++) desks.push({ x: -3.6 + c * 1.5 + (c > 1 ? 0.8 : 0), z: -3.4 + r * 1.6 + (r > 0 ? 0 : 0), k: r * 4 + c });
  const people = Array.from({ length: 5 }, (_, i) => ({ s: i * 1.7, c: [C, A, P, M, V][i] }));
  function campus(ctx, W, H, t, dk) {
    const cm = cam(W, H, 0.7 + Math.sin(t * 0.18) * 0.55, 0.7, 21, 1.5, 0, H * 0.02);
    plate(ctx, cm, 5, dk);
    const L = [];
    desks.forEach((d) => { const busy = ((Math.floor(t / 2.2) * 7 + d.k * 5) % 12) < 7; L.push(box(cm, d.x, 0, d.z, 1.0, 0.28, 0.7, busy ? A : C)); if (busy) L.push(box(cm, d.x, 0.28, d.z - 0.05, 0.4, 0.14, 0.3, [235, 238, 255])); });
    L.push(box(cm, 3.6, 0, 3.2, 2.2, 0.9, 1.6, P)); L.push(box(cm, 3.6, 0.9, 3.2, 1.5, 0.3, 1.0, [255, 190, 215]));
    L.push(box(cm, -3.7, 0, 3.4, 1.6, 0.7, 1.6, M));
    L.push(box(cm, 0, 0, 3.6, 1.0, 3.1 + Math.sin(t * 1.4) * 0.06, 1.0, V)); L.push(box(cm, 0, 3.1, 3.6, 0.6, 0.4, 0.6, [190, 175, 255]));
    flush(ctx, L);
    const hub = cm.proj(0, 3.8, 3.6); ctx.globalCompositeOperation = dk ? "lighter" : "source-over"; glowDot(ctx, hub[0], hub[1], 34 + Math.sin(t * 2) * 5, V, 0.8);
    /* people walking the aisle between rows */
    people.forEach((p) => { const u = ((t * 0.12 + p.s) % 1), x = -4.2 + u * 8.4, z = (p.s % 2 ? -1.45 : 1.55), q = cm.proj(x, 0.5, z); glowDot(ctx, q[0], q[1], 9, p.c, 0.95); });
    /* a booking pulse travels from the tower to a desk */
    const k = Math.floor(t / 1.6) % desks.length, u = (t / 1.6) % 1, d = desks[k], q = cm.proj(d.x * u, 3.4 * (1 - u) + 0.5 * u + Math.sin(u * 3.14) * 1.5, 3.6 + (d.z - 3.6) * u); glowDot(ctx, q[0], q[1], 12, C, 1);
    ctx.globalCompositeOperation = "source-over"; return cm;
  }

  /* ---------- Services: one desk with everything arriving ---------- */
  function deskScene(ctx, W, H, t, dk) {
    const cm = cam(W, H, -0.55 + Math.sin(t * 0.35) * 0.5, 0.55, 17, 1.55, 0, H * 0.06);
    plate(ctx, cm, 4, dk);
    const L = [];
    L.push(box(cm, 0, 1.0, 0, 4.2, 0.14, 2.4, [226, 205, 160]));
    [[-1.9, -1], [1.9, -1], [-1.9, 1], [1.9, 1]].forEach((p) => L.push(box(cm, p[0], 0, p[1], 0.18, 1.0, 0.18, [96, 104, 150])));
    L.push(box(cm, -0.2, 1.14, -0.5, 1.5, 0.06, 0.9, [200, 206, 238])); L.push(box(cm, -0.2, 1.2, -0.95, 1.5, 0.95, 0.07, [20, 24, 60], true));
    L.push(box(cm, 1.4, 1.14, 0.2, 0.34, 0.4, 0.34, A));
    L.push(box(cm, -1.55, 1.14, 0.45, 0.9, 0.5, 0.7, [236, 240, 255])); L.push(box(cm, -1.55, 1.64, 0.45, 0.8, 0.06, 0.55, [250, 250, 255]));
    L.push(box(cm, 2.7, 0, -2.4, 0.5, 2.6, 0.5, C, true));
    flush(ctx, L);
    ctx.globalCompositeOperation = dk ? "lighter" : "source-over";
    /* Wi‑Fi rings rising from the router tower */
    for (let i = 0; i < 4; i++) { const u = ((t * 0.5 + i / 4) % 1); ring3(ctx, cm, 2.7, 2.6 + u * 1.7, -2.4, 0.3 + u * 1.1, C, (1 - u) * 0.9, 2); }
    /* coffee steam */
    for (let i = 0; i < 9; i++) { const u = ((t * 0.45 + i / 9) % 1), q = cm.proj(1.4 + Math.sin(u * 7 + i) * 0.12, 1.6 + u * 1.5, 0.2 + Math.cos(u * 6 + i) * 0.1); glowDot(ctx, q[0], q[1], 5 + u * 12, [255, 255, 255], (1 - u) * 0.35); }
    /* paper sliding out of the printer */
    const pu = (t * 0.4) % 1, pp = [[-0.28, 0], [0.28, 0], [0.28, 0.7], [-0.28, 0.7]].map((v) => cm.proj(-1.55 + v[0], 1.66 + pu * 0.5 + v[1] * 0.6, 0.45 - pu * 0.9)); ctx.beginPath(); pp.forEach((p, i) => (i ? ctx.lineTo(p[0], p[1]) : ctx.moveTo(p[0], p[1]))); ctx.closePath(); ctx.fillStyle = "rgba(255,255,255,.95)"; ctx.fill();
    /* a runner brings a service to the desk */
    const ru = (t * 0.22) % 1, q = cm.proj(-3.2 + ru * 3.2, 0.5 + Math.sin(ru * 6.28) * 0.12, 2.4 - ru * 1.2); glowDot(ctx, q[0], q[1], 14, P, 1);
    ctx.globalCompositeOperation = "source-over"; return cm;
  }

  /* ---------- Experts: sphere of people, your request pulses to the best ---------- */
  const NODES = Array.from({ length: 34 }, (_, i) => { const y = 1 - (i / 33) * 2, r = Math.sqrt(1 - y * y), a = i * 2.39996; return { x: Math.cos(a) * r, y, z: Math.sin(a) * r, c: [C, A, P, M, V][i % 5] }; });
  const LINKS = []; NODES.forEach((a, i) => NODES.forEach((b, j) => { if (j > i && (a.x - b.x) ** 2 + (a.y - b.y) ** 2 + (a.z - b.z) ** 2 < 0.62) LINKS.push([i, j]); }));
  const BEST = [3, 14, 25];
  function network(ctx, W, H, t, dk) {
    const cm = cam(W, H, t * 0.22, 0.35, 5.2, 1.3, 0, 0), R = 1.55;
    ctx.globalCompositeOperation = dk ? "lighter" : "source-over";
    const g = ctx.createRadialGradient(W / 2, H / 2, 0, W / 2, H / 2, Math.min(W, H) * 0.5); g.addColorStop(0, "rgba(124,92,255,.25)"); g.addColorStop(1, "rgba(124,92,255,0)"); ctx.fillStyle = g; ctx.fillRect(0, 0, W, H);
    const P2 = NODES.map((n) => cm.proj(n.x * R, n.y * R, n.z * R));
    ctx.lineWidth = 1; LINKS.forEach(([i, j]) => { const a = P2[i], b = P2[j], dpt = 1 - Math.min(1, ((a[2] + b[2]) / 2 - 3.6) / 3.4); ctx.strokeStyle = dk ? `rgba(160,180,255,${0.08 + dpt * 0.3})` : `rgba(80,70,200,${0.1 + dpt * 0.3})`; ctx.beginPath(); ctx.moveTo(a[0], a[1]); ctx.lineTo(b[0], b[1]); ctx.stroke(); });
    /* the request: a bright core that sends pulses to the best three */
    const ce = cm.proj(0, 0, 0); glowDot(ctx, ce[0], ce[1], 30 + Math.sin(t * 3) * 4, V, 0.95);
    const cyc = (t * 0.45) % 1;
    BEST.forEach((k, n) => { const e = P2[k], u = Math.max(0, Math.min(1, cyc * 1.4 - n * 0.12)); if (u > 0 && u < 1) { const x = ce[0] + (e[0] - ce[0]) * u, y = ce[1] + (e[1] - ce[1]) * u; ctx.strokeStyle = rgb(NODES[k].c, 1, 0.8); ctx.lineWidth = 2; ctx.beginPath(); ctx.moveTo(ce[0], ce[1]); ctx.lineTo(x, y); ctx.stroke(); glowDot(ctx, x, y, 10, [255, 255, 255], 1); } });
    NODES.map((n, i) => ({ i, p: P2[i] })).sort((a, b) => b.p[2] - a.p[2]).forEach(({ i, p }) => { const best = BEST.includes(i), pulse = best ? 1 + Math.max(0, Math.sin((cyc * 1.4 - BEST.indexOf(i) * 0.12) * 3.14)) * 1.1 : 1, r = (best ? 6 : 3.4) * (p[3] / 100) * 1.6 * pulse; glowDot(ctx, p[0], p[1], r * 3.2, NODES[i].c, best ? 0.9 : 0.55); ctx.fillStyle = rgb(NODES[i].c, 1.2, 1); ctx.beginPath(); ctx.arc(p[0], p[1], Math.max(2, r), 0, 7); ctx.fill(); });
    ctx.globalCompositeOperation = "source-over"; return { cm, P2, cyc };
  }

  /* ---------- Contact: the world turns to Amman, messages arrive ---------- */
  const DOTS = []; for (let la = -70; la <= 75; la += 6) { const n = Math.max(6, Math.round(Math.cos((la * Math.PI) / 180) * 44)); for (let k = 0; k < n; k++) DOTS.push([la, (k / n) * 360 - 180]); }
  const ll = (la, lo, r) => { const a = (la * Math.PI) / 180, b = (lo * Math.PI) / 180; return [Math.cos(a) * Math.sin(b) * r, Math.sin(a) * r, -Math.cos(a) * Math.cos(b) * r]; };
  const FROM = [[40.7, -74], [51.5, 0], [-33.9, 151], [25.2, 55.3], [35.7, 139.7], [-1.3, 36.8]];
  function globe(ctx, W, H, t, dk) {
    const lon0 = 36 + Math.sin(t * 0.25) * 28, cm = cam(W, H, (-lon0 * Math.PI) / 180, -0.5, 5.4, 1.2, 0, 0), R = 1.7;
    ctx.globalCompositeOperation = "source-over";
    const c0 = cm.proj(0, 0, 0), rad = R * c0[3]; const g = ctx.createRadialGradient(c0[0] - rad * 0.3, c0[1] - rad * 0.35, rad * 0.1, c0[0], c0[1], rad); g.addColorStop(0, dk ? "#34409a" : "#4a58c4"); g.addColorStop(1, dk ? "#0c1038" : "#141a5e"); ctx.fillStyle = g; ctx.beginPath(); ctx.arc(c0[0], c0[1], rad, 0, 7); ctx.fill();
    const halo = ctx.createRadialGradient(c0[0], c0[1], rad * 0.95, c0[0], c0[1], rad * 1.25); halo.addColorStop(0, "rgba(124,92,255,.5)"); halo.addColorStop(1, "rgba(124,92,255,0)"); ctx.fillStyle = halo; ctx.beginPath(); ctx.arc(c0[0], c0[1], rad * 1.25, 0, 7); ctx.fill();
    DOTS.forEach((d) => { const w = ll(d[0], d[1], R), p = cm.proj(w[0], w[1], w[2]), n = cm.rot(w[0], w[1], w[2])[2] - cm.rot(0, 0, 0)[2]; if (n > 0.05) return; ctx.fillStyle = `rgba(190,205,255,${0.25 + -n / R * 0.6})`; ctx.fillRect(p[0] - 1, p[1] - 1, 2, 2); });
    const front = (w) => cm.rot(w[0], w[1], w[2])[2] - cm.rot(0, 0, 0)[2] < 0.15;
    ctx.globalCompositeOperation = dk ? "lighter" : "source-over";
    const am = ll(31.95, 35.9, R);
    FROM.forEach((f, i) => { const a = ll(f[0], f[1], R); let prev = null, vis = false; const u = ((t * 0.28 + i / FROM.length) % 1);
      ctx.strokeStyle = rgb([[C, A, P, M, V][i % 5]][0], 1, 0.45); ctx.lineWidth = 1.4; ctx.beginPath();
      let head = null;
      for (let s = 0; s <= 28; s++) { const k = s / 28, x = a[0] + (am[0] - a[0]) * k, y = a[1] + (am[1] - a[1]) * k, z = a[2] + (am[2] - a[2]) * k, l = Math.hypot(x, y, z), lift = 1 + Math.sin(k * 3.14) * 0.42; const w = [x / l * R * lift, y / l * R * lift, z / l * R * lift], p = cm.proj(w[0], w[1], w[2]), ok = front(w) || lift > 1.15; if (ok) { prev ? ctx.lineTo(p[0], p[1]) : ctx.moveTo(p[0], p[1]); prev = p; } else prev = null; if (Math.abs(k - u) < 0.018 && ok) head = p; }
      ctx.stroke(); if (head) glowDot(ctx, head[0], head[1], 11, [255, 255, 255], 1); const o = cm.proj(a[0], a[1], a[2]); if (front(a)) glowDot(ctx, o[0], o[1], 8, [[C, A, P, M, V][i % 5]][0], 0.9); });
    const ap = cm.proj(am[0], am[1], am[2]); if (front(am)) { const pu = (t * 0.9) % 1; ring3Screen(ctx, ap, 10 + pu * 26, 1 - pu); glowDot(ctx, ap[0], ap[1], 22, V, 1); ctx.fillStyle = "#fff"; ctx.beginPath(); ctx.arc(ap[0], ap[1], 4, 0, 7); ctx.fill(); }
    ctx.globalCompositeOperation = "source-over"; return { cm, am, ap, front: front(am), R };
  }
  const ring3Screen = (ctx, p, r, a) => { ctx.strokeStyle = `rgba(190,175,255,${a})`; ctx.lineWidth = 2; ctx.beginPath(); ctx.arc(p[0], p[1], r, 0, 7); ctx.stroke(); };

  /* ---------- labelled call-outs: every scene says what it shows ---------- */
  const tr = (x) => (NX.i18n && NX.i18n.t ? NX.i18n.t(x) : x);
  let PLACED = [];
  function tag(ctx, W, p, text, col, dk, o) {
    o = o || {}; const fs = Math.max(11, Math.min(14, W / 38)), txt = tr(text);
    ctx.font = `700 ${fs}px Inter, system-ui, sans-serif`; const tw = ctx.measureText(txt).width, w = tw + 30, h = fs + 14, x = p[0] - w / 2; let y = p[1] - h - (o.lift == null ? 14 : o.lift);
    for (let n = 0; n < 8 && PLACED.some((r) => x < r[0] + r[2] + 4 && x + w + 4 > r[0] && y < r[1] + r[3] + 4 && y + h + 4 > r[1]); n++) y -= h + 5;
    PLACED.push([x, y, w, h]);
    ctx.save(); ctx.globalAlpha = o.a == null ? 1 : o.a; ctx.shadowColor = "rgba(10,8,60,.35)"; ctx.shadowBlur = 14; ctx.shadowOffsetY = 4;
    ctx.fillStyle = dk ? "rgba(14,18,52,.92)" : "rgba(255,255,255,.96)"; ctx.beginPath(); ctx.roundRect(x, y, w, h, h / 2); ctx.fill(); ctx.shadowColor = "transparent";
    ctx.strokeStyle = rgb(col, 1, 0.9); ctx.lineWidth = 1.5; ctx.stroke();
    ctx.fillStyle = rgb(col, 1, 1); ctx.beginPath(); ctx.arc(x + 13, y + h / 2, 4, 0, 7); ctx.fill();
    ctx.fillStyle = dk ? "#eef0ff" : "#171c4a"; ctx.textBaseline = "middle"; ctx.textAlign = "left"; ctx.fillText(txt, x + 22, y + h / 2 + 0.5);
    ctx.strokeStyle = rgb(col, 1, 0.7); ctx.lineWidth = 1.2; ctx.beginPath(); ctx.moveTo(p[0], y + h); ctx.lineTo(p[0], p[1]); ctx.stroke(); ctx.restore();
  }
  const campusTags = (ctx, cm, W, H, t, dk) => {
    tag(ctx, W, cm.proj(0, 3.9, 3.6), "NEXUS", V, dk, { lift: 10 });
    tag(ctx, W, cm.proj(-0.8, 0.5, -1.7), "Book a desk", A, dk);
    tag(ctx, W, cm.proj(-3.7, 0.8, 3.4), "Desk services", M, dk);
    tag(ctx, W, cm.proj(3.6, 1.3, 3.2), "Expert advice", P, dk);
  };
  const deskTags = (ctx, cm, W, H, t, dk) => {
    tag(ctx, W, cm.proj(2.7, 2.7, -2.4), "Wi‑Fi", C, dk);
    tag(ctx, W, cm.proj(1.4, 1.65, 0.2), "Coffee", A, dk, { lift: 22 });
    tag(ctx, W, cm.proj(-1.55, 1.75, 0.45), "Printing", P, dk, { lift: 22 });
    const ru = (t * 0.22) % 1; tag(ctx, W, cm.proj(-3.2 + ru * 3.2, 0.5, 2.4 - ru * 1.2), ru < 0.9 ? "On its way" : "Delivered", P, dk, { lift: 18 });
    tag(ctx, W, cm.proj(-0.2, 2.2, -0.95), "Order from your seat", V, dk, { lift: 10 });
  };
  const netTags = (ctx, r, W, H, t, dk) => {
    const { cm, P2, cyc } = r, ce = cm.proj(0, 0, 0); tag(ctx, W, ce, "Your request", V, dk, { lift: 22 });
    [["Pricing · 94%", C], ["Growth · 81%", A], ["Sales · 67%", P]].forEach((x, n) => { const u = cyc * 1.4 - n * 0.12; if (u > 0.55 && u < 1.6 + 0.3) tag(ctx, W, P2[BEST[n]], x[0], x[1], dk, { lift: 12, a: Math.min(1, (u - 0.55) * 4) }); });
    tag(ctx, W, [W / 2, H - 6], "Best-matched experts", M, dk, { lift: 0 });
  };
  const globeTags = (ctx, r, W, H, t, dk) => { if (r.front) { tag(ctx, W, r.ap, "NEXUS · Amman", V, dk, { lift: 26 }); } tag(ctx, W, [W / 2, H - 6], "Messages reach us from everywhere · reply within a day", C, dk, { lift: 0 }); };
  const wrap = (fn, tg) => (ctx, W, H, t, dk) => { PLACED = []; const r = fn(ctx, W, H, t, dk); tg(ctx, r, W, H, t, dk); };
  const SC = { campus: wrap(campus, (c, r, W, H, t, d) => campusTags(c, r, W, H, t, d)), desk: wrap(deskScene, (c, r, W, H, t, d) => deskTags(c, r, W, H, t, d)), network: wrap(network, netTags), globe: wrap(globe, globeTags) };
  const mount = () => document.querySelectorAll("[data-scene]").forEach((el) => { const f = SC[{ pin: "globe" }[el.dataset.scene] || el.dataset.scene]; if (f && !el.dataset.m3) { el.dataset.m3 = 1; el.innerHTML = ""; make(el, f); } });
  NX.mountScenes = mount;
  document.readyState === "loading" ? document.addEventListener("DOMContentLoaded", mount) : mount();
  let tm = 0; new MutationObserver(() => { clearTimeout(tm); tm = setTimeout(mount, 60); }).observe(document.documentElement, { childList: true, subtree: true });
})();
