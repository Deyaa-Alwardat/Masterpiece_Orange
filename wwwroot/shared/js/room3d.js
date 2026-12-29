/* NEXUS — interactive 3D desk map (no libraries, no WebGL): a small perspective engine on <canvas>.
   NX.Room3D.mount(host, { desks:[{id,zone,busy,blocked}], picked:[], label, onPick(id) }) → { set(desks, picked), destroy() }
   Drag (or the arrow buttons) to turn the room, the +/- buttons to zoom, tap a desk to pick it.
   Camera state is kept between mounts so the room does not jump when the page redraws. */
(function () {
  "use strict";
  const NX = window.NX || (window.NX = {});
  const T = (x) => (NX.i18n && NX.i18n.t ? NX.i18n.t(x) : x);
  const reduced = () => window.matchMedia && matchMedia("(prefers-reduced-motion: reduce)").matches;
  const dark = () => document.documentElement.getAttribute("data-theme") !== "light";
  const camDefault = { yaw: 0.62, zoom: 1, auto: true, mode: "3d" }, bookingCam = { yaw: Math.PI+.62, zoom: 1, auto: false, mode: "3d", panX: 0, panY: 0 };
  const PITCH = 0.62;
  const clamp = (v, min, max) => Math.max(min, Math.min(max, v));
  const L = norm([-0.45, 0.82, -0.35]);

  function norm(v) { const m = Math.hypot(v[0], v[1], v[2]) || 1; return [v[0] / m, v[1] / m, v[2] / m]; }
  function hex(h) { const n = parseInt(h.slice(1), 16); return [(n >> 16) & 255, (n >> 8) & 255, n & 255]; }
  function mix(a, b, t) { return [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t]; }
  function css(c, k, a) { return `rgba(${Math.max(0, Math.min(255, c[0] * k)) | 0},${Math.max(0, Math.min(255, c[1] * k)) | 0},${Math.max(0, Math.min(255, c[2] * k)) | 0},${a == null ? 1 : a})`; }
  const C = { free: hex("#34D6A0"), pick: hex("#7C5CFF"), busy: hex("#8B93A7"), blocked: hex("#FF5E9C"), warm: hex("#FFC24B"), cyan: hex("#29D6F0") };

  /* the 6 faces of a box: outward normal + 4 corner indexes */
  const FACES = [
    { n: [0, 1, 0], v: [3, 2, 6, 7] }, { n: [0, -1, 0], v: [0, 1, 5, 4] },
    { n: [1, 0, 0], v: [1, 2, 6, 5] }, { n: [-1, 0, 0], v: [0, 3, 7, 4] },
    { n: [0, 0, 1], v: [4, 5, 6, 7] }, { n: [0, 0, -1], v: [0, 1, 2, 3] },
  ];

  const esc = (v) => String(v).replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
  const narrowK = () => (window.innerWidth < 520 ? .62 : .75);
  function mount(host, opts) {
    host.classList.add("r3d");
    const booking = !!opts.booking, contextual = booking && !!opts.contextual, cam = booking ? bookingCam : camDefault;
    const tr = (en, ar) => document.documentElement.lang === "ar" ? ar : en;
    let panMode = false;
    if (booking) { cam.panX ||= 0; cam.panY ||= 0; if (!cam.bookingSeen) { cam.auto = false; cam.mode = "3d"; cam.yaw = Math.PI+.62; cam.bookingSeen = true; } }
    const cv = document.createElement("canvas");
    cv.className = "r3d-cv";
    cv.tabIndex = 0;
    cv.setAttribute("role", "img");
    cv.setAttribute("aria-label", (opts.label || "3D desk map") + (booking ? tr(". Rotate or move the view with the controls. Use the unit list to select with the keyboard.", "۔ استخدم أزرار التحكم للتدوير أو التحريك، وقائمة الوحدات للاختيار بلوحة المفاتيح.") : ". Drag to turn the room and tap a desk to pick it. Use the Grid view to choose with the keyboard."));
    host.appendChild(cv);
    const tip = document.createElement("div");
    tip.className = "r3d-tip"; tip.hidden = true; tip.setAttribute("aria-hidden", "true");
    host.appendChild(tip);
    const ctl = document.createElement("div");
    ctl.className = "r3d-ctl";
    const btn = (k, label, svg) => `<button type="button" data-r3d="${k}" aria-label="${label}" title="${label}">${svg}</button>`;
    const sv = (d) => `<svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${d}</svg>`;
    ctl.innerHTML = btn("left", T("Turn left"), sv('<path d="M15 6l-6 6 6 6"/>')) + btn("right", T("Turn right"), sv('<path d="M9 6l6 6-6 6"/>')) + btn("in", T("Zoom in"), sv('<path d="M12 5v14M5 12h14"/>')) + btn("out", T("Zoom out"), sv('<path d="M5 12h14"/>')) + btn("reset", T("Reset view"), sv('<path d="M4 12a8 8 0 1 0 3-6.2M4 4v4h4"/>'));
    if (booking) {
      ctl.innerHTML += btn("pan", tr("Move view", "تحريك العرض"), sv('<path d="M12 3v18M3 12h18M9 6l3-3 3 3M9 18l3 3 3-3M6 9l-3 3 3 3M18 9l3 3-3 3"/>'));
      ctl.innerHTML += btn("top", tr("Overhead view", "عرض علوي"), sv('<path d="M3 7l9-4 9 4-9 4-9-4zm0 5l9 4 9-4m-18 5l9 4 9-4"/>'));
      ctl.querySelector('[data-r3d="pan"]').setAttribute("aria-pressed", "false");
      ctl.querySelector('[data-r3d="top"]').setAttribute("aria-pressed", String(cam.mode === "top"));
    }
    host.appendChild(ctl);
    const hint = document.createElement("div");
    hint.className = "r3d-hint"; hint.innerHTML = sv('<path d="M12 3v18M3 12h18M7 7l-4 5 4 5M17 7l4 5-4 5"/>') + "<span>" + T("Drag to turn") + "</span>";
    host.appendChild(hint);

    let ctx = cv.getContext("2d");
    let desks = opts.desks || [], rooms = opts.rooms || [], picked = opts.picked || [];
    const focus = opts.focus || "all";
    const LAY = opts.layout && (opts.layout.desks || opts.layout.rooms) ? opts.layout : null;
    let planImg = null;
    if (LAY && LAY.plan) { planImg = new Image(); planImg.onload = () => redraw(); planImg.src = LAY.plan; }
    let W = 0, H = 0, dpr = 1, raf = 0, vis = true, hover = null, t0 = performance.now();
    let hits = [], inspected = opts.inspected || null, fam = "system-ui, sans-serif";
    try { fam = getComputedStyle(document.body).fontFamily || fam; } catch (e) { /* ignore */ }

    /* ---------- layout: the whole floor — quiet desks, social desks, private rooms, team rooms ---------- */
    let lay = [], secs = [], RW = 8, RD = 6;
    const CELL = { desk: [2.15, 2.55], private: [3.7, 3.7], team: [4.9, 4.3] };
    function layout() {
      const groups = [
        { k: "quiet", kind: "desk", label: "Quiet zone", list: desks.filter((d) => d.zone === "quiet") },
        { k: "social", kind: "desk", label: "Social zone", list: desks.filter((d) => d.zone !== "quiet") },
        { k: "private", kind: "room", label: "Private rooms", list: rooms.filter((r) => r.type === "private") },
        { k: "team", kind: "room", label: "Team rooms", list: rooms.filter((r) => r.type === "team") },
      ].filter((g) => g.list.length);
      const place = (g) => {
        const cell = g.kind === "desk" ? CELL.desk : CELL[g.k];
        const n = g.list.length;
        const cols = Math.max(1, Math.min(n, g.kind === "desk" ? Math.min(6, Math.ceil(Math.sqrt(n * 1.25))) : g.k === "team" ? 3 : 4));
        g.cols = cols; g.rows = Math.ceil(n / cols); g.cell = cell;
        g.w = cols * cell[0] + 1.0; g.d = g.rows * cell[1] + 1.4;
        return g;
      };
      const rowOf = (arr, gap) => {
        let x = 0, d = 0;
        arr.forEach((g) => { place(g); g.ox = x; x += g.w + gap; d = Math.max(d, g.d); });
        return { w: Math.max(0, x - gap), d, arr };
      };
      const top = rowOf(groups.filter((g) => g.kind === "desk"), 1.4);
      const bot = rowOf(groups.filter((g) => g.kind === "room"), 1.4);
      RW = Math.max(top.w, bot.w, 6) + 1.6;
      RD = top.d + bot.d + (top.d && bot.d ? 1.4 : 0) + 1.0;
      secs = []; lay = [];
      if (LAY) { customLayout(groups); return; }
      let z0 = -RD / 2 + 0.5;
      [top, bot].forEach((r) => {
        if (!r.arr.length) return;
        const x0 = -r.w / 2;
        r.arr.forEach((g) => {
          g.x0 = x0 + g.ox; g.z0 = z0; secs.push(g);
          g.list.forEach((it, i) => {
            const c = i % g.cols, rr = Math.floor(i / g.cols);
            const cx0 = g.x0 + 0.5 + (c + 0.5) * g.cell[0], cz0 = z0 + 0.9 + (rr + 0.5) * g.cell[1];
            lay.push({ kind: g.kind, g, it, x: cx0, z: cz0 - (g.kind === "desk" ? 0.25 : 0), n: +String(it.id).replace(/\D/g, "") || i + 1, i });
          });
        });
        z0 += r.d + 1.4;
      });
    }

    /* the owner placed every desk and room by hand on the floor plan */
    function customLayout(groups) {
      RW = Math.max(10, +LAY.w || 24); RD = Math.max(8, +LAY.d || 16);
      let free = 0;
      groups.forEach((g) => {
        const pos = (g.kind === "desk" ? LAY.desks : LAY.rooms) || {};
        g.list = g.list.filter(it => Array.isArray(pos[it.id]) && pos[it.id].length === 2);
        if (!g.list.length) return;
        let minx = 1e9, maxx = -1e9, minz = 1e9, maxz = -1e9;
        g.list.forEach((it, i) => {
          let uv = pos[it.id];
          if (!uv) { uv = [0.06 + ((free++ * 0.07) % 0.88), 0.93]; }
          const x = (uv[0] - 0.5) * RW, z = (uv[1] - 0.5) * RD;
          const hw = g.kind === "desk" ? 1.05 : g.k === "team" ? 2.45 : 1.85, hd = g.kind === "desk" ? 1.5 : g.k === "team" ? 2.15 : 1.85;
          minx = Math.min(minx, x - hw); maxx = Math.max(maxx, x + hw); minz = Math.min(minz, z - hd); maxz = Math.max(maxz, z + hd);
          lay.push({ kind: g.kind, g, it, x, z, n: +String(it.id).replace(/\D/g, "") || i + 1, i });
        });
        g.x0 = minx - 0.5; g.z0 = minz - 0.9; g.w = maxx - minx + 1; g.d = maxz - minz + 1.4; secs.push(g);
      });
    }

    /* ---------- projection ---------- */
    let SC = 1, cx = 0, cy = 0, sY = 0, cY = 1, sP = Math.sin(PITCH), cP = Math.cos(PITCH), dist = 20, foc = 600;
    function setup() {
      sY = Math.sin(cam.yaw); cY = Math.cos(cam.yaw);
      const pitch = booking && cam.mode === "top" ? Math.PI / 2 : PITCH;
      sP = Math.sin(pitch); cP = Math.cos(pitch);
      const span = Math.hypot(RW, RD);
      dist = span * 1.15 + 6;
      foc = (Math.min(W * 1.0, H * 1.55) / (span * 1.04 + 1.5)) * dist * 1.12 * cam.zoom;
      cx = W / 2; cy = H * 0.56;
      if (LAY || booking) {
        // Fit the full floor and room height, including generated wide/narrow plans.
        const bounds = [];
        for (const x of [-RW / 2, RW / 2]) for (const z of [-RD / 2, RD / 2]) for (const y of [0, 3.2]) {
          const c = cam3(x, y, z);
          bounds.push([c[0] / (c[2] + dist), -c[1] / (c[2] + dist)]);
        }
        const minX = Math.min(...bounds.map(p => p[0])), maxX = Math.max(...bounds.map(p => p[0]));
        const minY = Math.min(...bounds.map(p => p[1])), maxY = Math.max(...bounds.map(p => p[1]));
        foc = Math.min((W - (contextual?18:40)) / Math.max(.0001,maxX - minX), (H - (contextual?54:100)) / Math.max(.0001,maxY - minY)) * cam.zoom;
        cx = W / 2 - (minX + maxX) * foc / 2;
        cy = (H + (contextual?12:-40)) / 2 - (minY + maxY) * foc / 2;
      }
      if (booking) { cx += cam.panX * W; cy += cam.panY * H; }
    }
    function cam3(x, y, z) {
      const x1 = x * cY - z * sY, z1 = x * sY + z * cY;
      return [x1, y * cP + z1 * sP, z1 * cP - y * sP];
    }
    function proj(x, y, z) {
      const c = cam3(x, y, z), k = foc / (c[2] + dist);
      return [cx + c[0] * k, cy - c[1] * k, c[2], k];
    }
    const camN = (n) => { const x1 = n[0] * cY - n[2] * sY, z1 = n[0] * sY + n[2] * cY; return [x1, n[1] * cP + z1 * sP, z1 * cP - n[1] * sP]; };

    /* ---------- drawing helpers ---------- */
    let items = [];
    function poly(pts, fill, stroke, lw) {
      ctx.beginPath();
      pts.forEach((p, i) => (i ? ctx.lineTo(p[0], p[1]) : ctx.moveTo(p[0], p[1])));
      ctx.closePath();
      if (fill) { ctx.fillStyle = fill; ctx.fill(); }
      if (stroke) { ctx.strokeStyle = stroke; ctx.lineWidth = lw || 1; ctx.stroke(); }
    }
    /* a lit box. x,y,z = centre of the base; w,h,d = size. */
    function box(x, y, z, w, h, d, col, o) {
      o = o || {};
      const x0 = x - w / 2, x1 = x + w / 2, z0 = z - d / 2, z1 = z + d / 2, y0 = y, y1 = y + h;
      const V = [[x0, y0, z0], [x1, y0, z0], [x1, y1, z0], [x0, y1, z0], [x0, y0, z1], [x1, y0, z1], [x1, y1, z1], [x0, y1, z1]].map((p) => proj(p[0], p[1], p[2]));
      const ctr = cam3(x, y + h / 2, z);
      FACES.forEach((f) => {
        const nc = camN(f.n);
        const toward = nc[0] * ctr[0] + nc[1] * ctr[1] + nc[2] * (ctr[2] + dist);
        if (toward >= 0) return;
        const lit = Math.max(0, f.n[0] * L[0] + f.n[1] * L[1] + f.n[2] * L[2]);
        const k = (dark() ? 0.46 : 0.62) + lit * (dark() ? 0.62 : 0.5) + (o.glow || 0);
        poly(f.v.map((i) => V[i]), css(col, k, o.alpha), o.edge || null, 1);
      });
    }
    let curDim = false;
    const add = (z, fn) => { const dm = curDim; items.push({ z, fn: dm ? () => { ctx.globalAlpha = 0.26; fn(); ctx.globalAlpha = 1; } : fn }); };

    /* draw one triangle of an image onto the screen (affine map) */
    function tri(img, s0, s1, s2, d0, d1, d2) {
      const den = (s0[0] * (s1[1] - s2[1]) + s1[0] * (s2[1] - s0[1]) + s2[0] * (s0[1] - s1[1]));
      if (!den) return;
      const a = (d0[0] * (s1[1] - s2[1]) + d1[0] * (s2[1] - s0[1]) + d2[0] * (s0[1] - s1[1])) / den;
      const b = (d0[1] * (s1[1] - s2[1]) + d1[1] * (s2[1] - s0[1]) + d2[1] * (s0[1] - s1[1])) / den;
      const c = (d0[0] * (s2[0] - s1[0]) + d1[0] * (s0[0] - s2[0]) + d2[0] * (s1[0] - s0[0])) / den;
      const d = (d0[1] * (s2[0] - s1[0]) + d1[1] * (s0[0] - s2[0]) + d2[1] * (s1[0] - s0[0])) / den;
      const e = (d0[0] * (s1[0] * s2[1] - s2[0] * s1[1]) + d1[0] * (s2[0] * s0[1] - s0[0] * s2[1]) + d2[0] * (s0[0] * s1[1] - s1[0] * s0[1])) / den;
      const f = (d0[1] * (s1[0] * s2[1] - s2[0] * s1[1]) + d1[1] * (s2[0] * s0[1] - s0[0] * s2[1]) + d2[1] * (s0[0] * s1[1] - s1[0] * s0[1])) / den;
      ctx.save();
      /* grow the clip by half a pixel so seams between triangles stay invisible */
      const cxm = (d0[0] + d1[0] + d2[0]) / 3, cym = (d0[1] + d1[1] + d2[1]) / 3, g = (p) => [p[0] + Math.sign(p[0] - cxm) * 1.1, p[1] + Math.sign(p[1] - cym) * 1.1];
      const g0 = g(d0), g1 = g(d1), g2 = g(d2);
      ctx.beginPath(); ctx.moveTo(g0[0], g0[1]); ctx.lineTo(g1[0], g1[1]); ctx.lineTo(g2[0], g2[1]); ctx.closePath(); ctx.clip();
      ctx.transform(a, b, c, d, e, f);
      ctx.drawImage(img, 0, 0);
      ctx.restore();
    }
    const plant = (x, z, sc) => add(cam3(x, .6, z)[2], () => {
      const dk = dark();
      box(x, 0, z, .42 * sc, .38 * sc, .42 * sc, dk ? [58, 52, 104] : [200, 190, 240]);
      [[0, .78, 0, .36], [-.14, .66, .08, .26], [.15, .7, -.06, .27], [.02, 1.0, .02, .22]].forEach((l) => {
        const p = proj(x + l[0] * sc, l[1] * sc + .3, z + l[2] * sc);
        ctx.beginPath(); ctx.arc(p[0], p[1], p[3] * l[3] * sc, 0, 6.2832);
        ctx.fillStyle = dk ? "rgba(40,170,120,.92)" : "rgba(48,190,130,.95)"; ctx.fill();
        ctx.beginPath(); ctx.arc(p[0] - p[3] * l[3] * sc * .25, p[1] - p[3] * l[3] * sc * .25, p[3] * l[3] * sc * .5, 0, 6.2832);
        ctx.fillStyle = "rgba(120,240,180,.35)"; ctx.fill();
      });
    });

    /* ---------- the scene ---------- */
    function drawRoom() {
      const dk = dark();
      const hw = RW / 2, hd = RD / 2, wallH = 2.5;
      const base = C.cyan;
      const f = [proj(-hw, 0, -hd), proj(hw, 0, -hd), proj(hw, 0, hd), proj(-hw, 0, hd)];
      /* soft shadow under the slab */
      const sh = [proj(-hw - .3, -.18, -hd - .3), proj(hw + .3, -.18, -hd - .3), proj(hw + .3, -.18, hd + .3), proj(-hw - .3, -.18, hd + .3)];
      poly(sh, contextual ? "rgba(44,42,40,.12)" : dk ? "rgba(0,0,0,.35)" : "rgba(60,50,120,.14)");
      /* slab edge */
      const fb = [proj(-hw, -.28, -hd), proj(hw, -.28, -hd), proj(hw, -.28, hd), proj(-hw, -.28, hd)];
      [[0, 1], [1, 2], [2, 3], [3, 0]].forEach((e, i) => {
        const nrm = [[0, 0, -1], [1, 0, 0], [0, 0, 1], [-1, 0, 0]][i];
        const c = cam3((e[0] === 0 || e[0] === 3 ? -hw : hw) * 0.0, 0, 0);
        const m = [(f[e[0]][0] + f[e[1]][0]) / 2, (f[e[0]][1] + f[e[1]][1]) / 2];
        const nc = camN(nrm);
        const mid = [(i === 1 ? hw : i === 3 ? -hw : 0), -.1, (i === 0 ? -hd : i === 2 ? hd : 0)];
        const cc = cam3(mid[0], mid[1], mid[2]);
        if (nc[0] * cc[0] + nc[1] * cc[1] + nc[2] * (cc[2] + dist) >= 0 || !c || !m) return;
        poly([f[e[0]], f[e[1]], fb[e[1]], fb[e[0]]], contextual ? "#c0ac90" : dk ? "rgba(22,26,52,.95)" : "rgba(196,198,226,.95)");
      });
      /* floor */
      const g = ctx.createLinearGradient(f[0][0], f[0][1], f[2][0], f[2][1]);
      g.addColorStop(0, booking ? "#f4e8d1" : css(mix(base, dk ? [20, 24, 52] : [250, 250, 255], dk ? 0.82 : 0.9), 1));
      g.addColorStop(1, booking ? "#d3bea1" : css(mix(base, dk ? [12, 15, 38] : [236, 238, 252], dk ? 0.88 : 0.82), 1));
      poly(f,g,contextual?"rgba(120,104,81,.33)":dk?"rgba(140,150,255,.35)":"rgba(110,100,200,.35)",1.2);
      /* tile lines */
      ctx.strokeStyle = contextual ? "rgba(146,121,88,.15)" : dk ? "rgba(150,160,255,.10)" : "rgba(90,80,170,.10)"; ctx.lineWidth = contextual?.65:1;
      for (let x=-hw+(contextual?Math.max(.34,RW/150):1); x<hw-.01; x+=contextual?Math.max(.34,RW/150):1) { const a = proj(x, 0, -hd), b = proj(x, 0, hd); ctx.beginPath(); ctx.moveTo(a[0], a[1]); ctx.lineTo(b[0], b[1]); ctx.stroke(); }
      for (let z=-hd+(contextual?1.8:1); z<hd-.01; z+=contextual?1.8:1) { const a = proj(-hw, 0, z), b = proj(hw, 0, z); ctx.beginPath(); ctx.moveTo(a[0], a[1]); ctx.lineTo(b[0], b[1]); ctx.stroke(); }
      /* the owner's floor-plan picture, laid on the floor */
      if (planImg && planImg.complete && planImg.naturalWidth) {
        const N = 8;
        for (let i = 0; i < N; i++) for (let j = 0; j < N; j++) {
          const u0 = i / N, u1 = (i + 1) / N, v0 = j / N, v1 = (j + 1) / N;
          const A = proj(-hw + u0 * RW, .012, -hd + v0 * RD), B2 = proj(-hw + u1 * RW, .012, -hd + v0 * RD), Cc = proj(-hw + u1 * RW, .012, -hd + v1 * RD), D = proj(-hw + u0 * RW, .012, -hd + v1 * RD);
          const iw = planImg.naturalWidth, ih = planImg.naturalHeight;
          tri(planImg, [u0 * iw, v0 * ih], [u1 * iw, v0 * ih], [u1 * iw, v1 * ih], A, B2, Cc);
          tri(planImg, [u0 * iw, v0 * ih], [u1 * iw, v1 * ih], [u0 * iw, v1 * ih], A, Cc, D);
        }
        poly(f, dk ? "rgba(12,14,46,.34)" : "rgba(255,255,255,0)");
      }
      /* tinted pads + sign for each zone / room group */
      const TINT = booking ? { quiet: hex("#a7b5c2"), social: hex("#aab9ac"), private: hex("#a6b6cc"), team: hex("#b5aba1") } : { quiet: C.pick, social: C.free, private: C.warm, team: C.blocked };
      if (!LAY) secs.forEach((g) => {
        const x0 = g.x0, x1 = g.x0 + g.w, z0 = g.z0, z1 = g.z0 + g.d;
        const P = [proj(x0, .015, z0), proj(x1, .015, z0), proj(x1, .015, z1), proj(x0, .015, z1)];
        const t = TINT[g.k];
        const dimG = focus !== "all" && g.k !== focus;
        ctx.globalAlpha = dimG ? .3 : 1;
        poly(P,css(t,1,contextual?.075:dk?.13:.12),css(t,1,contextual?.26:dk?.55:.6),contextual?.7:1.2);
        ctx.globalAlpha = 1;
        curDim = dimG;
        const free = g.list.filter((u) => !u.busy && !u.blocked).length;
        if (!contextual) add(cam3((x0 + x1) / 2, 0, z0)[2] - 2, () => {
          const q = proj((x0 + x1) / 2, .02, z0 + .42), k = Math.max(narrowK(), Math.min(1.35, q[3] / 62));
          const narrow = W < 520; const txt = T(g.label) + (narrow ? " " : "  ·  ") + free + "/" + g.list.length + (narrow ? "" : " " + T("free"));
          ctx.font = `700 ${Math.round(11.5 * k)}px ${fam}`;
          const w = ctx.measureText(txt).width + 22 * k, h = 22 * k;
          ctx.beginPath(); ctx.roundRect ? ctx.roundRect(q[0] - w / 2, q[1] - h / 2, w, h, h / 2) : ctx.rect(q[0] - w / 2, q[1] - h / 2, w, h);
          ctx.fillStyle = dk ? "rgba(14,18,42,.82)" : "rgba(255,255,255,.9)"; ctx.fill();
          ctx.strokeStyle = css(t, 1, .9); ctx.lineWidth = 1.4; ctx.stroke();
          ctx.fillStyle = dk ? css(mix(t, [255, 255, 255], .55), 1) : css(mix(t, [20, 20, 60], .45), 1);
          ctx.textAlign = "center"; ctx.textBaseline = "middle"; ctx.fillText(txt, q[0], q[1] + .5);
        });
        if (g.k === "quiet") {
          /* frosted glass walls round the whole quiet zone, with one open door at the front */
          const wx0 = x0 + .12, wx1 = x1 - .12, wz0 = z0 + .12, wz1 = z1 - .12, wh2 = 2.3, cxw = (wx0 + wx1) / 2, czw = (wz0 + wz1) / 2, gap = Math.min(2.4, (wx1 - wx0) * .4);
          const wallc = contextual ? [155,176,187] : mix(C.pick, dk ? [20, 24, 64] : [255, 255, 255], dk ? .25 : .35), we = contextual ? "rgba(209,228,241,.42)" : css(C.pick, 1.2, .55), wa = contextual ? .12 : dk ? .2 : .24;
          const wall = (xc, zc, w, d) => add(cam3(xc, wh2 / 2, zc)[2], () => box(xc, 0, zc, w, wh2, d, wallc, { alpha: wa, edge: we, glow: .04 }));
          wall(cxw, wz0, wx1 - wx0, .08);
          wall(wx0, czw, .08, wz1 - wz0);
          wall(wx1, czw, .08, wz1 - wz0);
          const seg = (wx1 - wx0 - gap) / 2;
          wall(wx0 + seg / 2, wz1, seg, .08);
          wall(wx1 - seg / 2, wz1, seg, .08);
          if (!contextual) add(cam3(cxw, wh2, wz1)[2] - 2.5, () => {
            const q = proj(cxw, wh2 + .35, wz1), k = Math.max(narrowK(), Math.min(1.3, q[3] / 62));
            const txt = T("Silent zone · no calls");
            ctx.font = `700 ${Math.round(11 * k)}px ${fam}`;
            const w = ctx.measureText(txt).width + 38 * k, h = 24 * k;
            ctx.beginPath(); ctx.roundRect ? ctx.roundRect(q[0] - w / 2, q[1] - h / 2, w, h, h / 2) : ctx.rect(q[0] - w / 2, q[1] - h / 2, w, h);
            ctx.fillStyle = css(C.pick, 1, 1); ctx.fill();
            ctx.strokeStyle = "#fff"; ctx.lineWidth = 1.6 * k;
            const ix = q[0] - w / 2 + 14 * k, iy = q[1];
            ctx.beginPath(); ctx.moveTo(ix - 4 * k, iy - 2.5 * k); ctx.lineTo(ix - 1 * k, iy - 2.5 * k); ctx.lineTo(ix + 3 * k, iy - 6 * k); ctx.lineTo(ix + 3 * k, iy + 6 * k); ctx.lineTo(ix - 1 * k, iy + 2.5 * k); ctx.lineTo(ix - 4 * k, iy + 2.5 * k); ctx.closePath(); ctx.stroke();
            ctx.beginPath(); ctx.moveTo(ix - 5 * k, iy + 7 * k); ctx.lineTo(ix + 6 * k, iy - 7 * k); ctx.stroke();
            ctx.fillStyle = "#fff"; ctx.textAlign = "left"; ctx.textBaseline = "middle"; ctx.fillText(txt, ix + 11 * k, iy + .5);
          });
        }
        curDim = false;
      });
      if (!LAY) [[-hw + .7, -hd + .7], [hw - .7, -hd + .7], [-hw + .7, hd - .7], [hw - .7, hd - .7]].forEach((c) => plant(c[0], c[1], 1.15));
      /* walls that sit behind the room (the ones facing the camera are left open so we can see in) */
      const walls = [
        { a: [-hw, -hd], b: [hw, -hd], n: [0, 0, 1], name: "window" },
        { a: [hw, -hd], b: [hw, hd], n: [-1, 0, 0], name: "door" },
        { a: [hw, hd], b: [-hw, hd], n: [0, 0, -1], name: "plain" },
        { a: [-hw, hd], b: [-hw, -hd], n: [1, 0, 0], name: "plain" },
      ];
      if (!LAY) walls.forEach((w) => {
        const nc = camN(w.n), mid = cam3((w.a[0] + w.b[0]) / 2, wallH / 2, (w.a[1] + w.b[1]) / 2);
        if(contextual ? mid[2]<0 : nc[0]*mid[0]+nc[1]*mid[1]+nc[2]*(mid[2]+dist)<=0)return;
        const P = [proj(w.a[0], 0, w.a[1]), proj(w.b[0], 0, w.b[1]), proj(w.b[0], wallH, w.b[1]), proj(w.a[0], wallH, w.a[1])];
        const wg = ctx.createLinearGradient(0, P[3][1], 0, P[0][1]);
        wg.addColorStop(0,contextual?"#f4f3ee":dk?"rgba(70,78,150,.50)":"rgba(150,148,225,.34)");
        wg.addColorStop(1,contextual?"#dcdcd5":dk?"rgba(34,40,92,.16)":"rgba(190,190,240,.10)");
        poly(P,wg,contextual?"rgba(147,150,150,.38)":dk?"rgba(150,160,255,.28)":"rgba(110,100,200,.30)",1);
        const at = (u, v) => proj(w.a[0] + (w.b[0] - w.a[0]) * u, v, w.a[1] + (w.b[1] - w.a[1]) * u);
        if (w.name === "window") {
                    const bays=contextual?[[.08,.23],[.25,.40],[.42,.57],[.59,.74],[.76,.91]]:[[.14,.44],[.56,.86]];
          bays.forEach(r=>poly([at(r[0],.65),at(r[1],.65),at(r[1],2.13),at(r[0],2.13)],contextual?"#ccdce3":dk?"rgba(120,200,255,.34)":"rgba(120,200,255,.42)",contextual?"#5977b7":dk?"rgba(190,230,255,.55)":"rgba(80,150,230,.55)",contextual?1.25:1.4));
        }
        if(w.name==="door")poly([at(.62,0),at(.8,0),at(.8,2.0),at(.62,2.0)],contextual?"#c8cbd0":dk?"rgba(255,194,75,.22)":"rgba(255,170,40,.28)",contextual?"#8e9cb1":"rgba(255,194,75,.7)",1.4);
      });
    }

    /* a whole person sitting down: legs, body, arms, head (and headphones in the quiet zone) */
    const SHIRTS = ["#4F8DF7", "#F2A93B", "#E8618C", "#3FB6A8", "#8A7CF0", "#E5604D", "#5BA55B"];
    const SKINS = ["#f2c9a0", "#d9a577", "#b98055", "#8d5a3b"];
    const HAIR = ["#2a2438", "#4a3426", "#8a5a2b", "#c9a14a", "#1b1b24"];
    function seated(px, pz, face, seed, phones, bob) {
      const dk = dark(), pick = (arr, k) => hex(arr[(seed * 7 + k * 3) % arr.length]);
      const shirt = pick(SHIRTS, 1), skin = pick(SKINS, 2), hair = pick(HAIR, 3);
      const pants = dk ? [52, 58, 96] : [92, 98, 140], shoe = dk ? [24, 26, 48] : [60, 62, 90];
      [-.11, .11].forEach((dx) => {
        box(px + dx, .43, pz + face * .30, .13, .13, .5, pants);
        box(px + dx, .02, pz + face * .52, .12, .43, .12, pants);
        box(px + dx, 0, pz + face * .58, .13, .06, .22, shoe);
      });
      box(px, .5, pz, .4, .56 + bob, .22, shirt);
      [-.25, .25].forEach((dx) => box(px + dx, .8 + bob, pz + face * .28, .09, .09, .6, mix(shirt, [255, 255, 255], .08)));
      box(px, 1.05 + bob, pz, .12, .1, .12, skin);
      const h = proj(px, 1.28 + bob, pz + face * .02), r = h[3] * .15;
      ctx.beginPath(); ctx.arc(h[0], h[1], r, 0, 6.2832); ctx.fillStyle = css(skin, dk ? .92 : 1); ctx.fill();
      ctx.beginPath(); ctx.arc(h[0], h[1] - r * .22, r * 1.04, Math.PI * 1.02, 6.2832 - Math.PI * .02); ctx.fillStyle = css(hair, dk ? .9 : 1); ctx.fill();
      if (phones) {
        ctx.strokeStyle = "rgba(30,30,60,.95)"; ctx.lineWidth = Math.max(1.5, r * .22);
        ctx.beginPath(); ctx.arc(h[0], h[1] - r * .1, r * 1.12, Math.PI * 1.06, 6.2832 - Math.PI * .06); ctx.stroke();
        ctx.fillStyle = "rgba(124,92,255,.95)";
        [-1, 1].forEach((sd) => { ctx.beginPath(); ctx.ellipse(h[0] + sd * r * 1.08, h[1] + r * .1, r * .3, r * .46, 0, 0, 6.2832); ctx.fill(); });
      }
    }
    function person(d, x, z, col, tNow, idx) {
      /* someone sitting at a taken desk */
      add(cam3(x, 0.6, z + .55)[2], () => {
        const bob = reduced() ? 0 : Math.sin(tNow * 1.8 + idx) * 0.012;
        seated(x, z + .83, -1, idx + 2, d.zone === "quiet", bob);
      });
    }

    function drawDesk(e, tNow, i) {
      const d = e.it, x = e.x, z = e.z;
      const busy = d.busy || d.blocked, sel = picked.includes(d.id), isHover = hover === d.id || (contextual && inspected === d.id);
      const col = sel ? C.pick : d.blocked ? C.blocked : busy ? C.busy : C.free;
      const lift = sel ? 0.06 + (reduced() ? 0 : Math.sin(tNow * 3) * 0.02) : 0;
      const depth = cam3(x, 0.5, z)[2];
      add(depth, () => {
        const dk = dark();
        if (sel) {
          const b0 = proj(x, 0, z + .2), b1 = proj(x, 2.6, z + .2), bg = ctx.createLinearGradient(0, b0[1], 0, b1[1]);
          bg.addColorStop(0, css(C.pick, 1.1, .38)); bg.addColorStop(1, css(C.pick, 1.1, 0));
          ctx.fillStyle = bg; ctx.beginPath(); ctx.moveTo(b0[0] - b0[3] * .55, b0[1]); ctx.lineTo(b0[0] + b0[3] * .55, b0[1]); ctx.lineTo(b1[0] + b1[3] * .3, b1[1]); ctx.lineTo(b1[0] - b1[3] * .3, b1[1]); ctx.closePath(); ctx.fill();
        }
        /* glow disc on the floor */
        if (sel || isHover) {
          const c = proj(x, 0.01, z + 0.35);
          const r = c[3] * (sel ? 1.25 : 1.0);
          const gr = ctx.createRadialGradient(c[0], c[1], 2, c[0], c[1], r);
          gr.addColorStop(0, css(col, 1.1, sel ? 0.55 : 0.35)); gr.addColorStop(1, css(col, 1, 0));
          ctx.save(); ctx.translate(0, 0); ctx.scale(1, 1);
          ctx.beginPath(); ctx.ellipse(c[0], c[1], r * 1.15, r * 0.7, 0, 0, 6.2832); ctx.fillStyle = gr; ctx.fill(); ctx.restore();
        }
        const top = contextual ? (sel ? [194,185,236] : busy ? [179,174,168] : [221,199,163]) : dk ? mix(col, [18, 22, 46], busy ? 0.55 : 0.28) : mix(col, [255, 255, 255], busy ? 0.55 : 0.4);
        const leg = dk ? [60, 66, 108] : [150, 152, 190];
        const sh0 = proj(x, .01, z + .3), shr = sh0[3];
        ctx.beginPath(); ctx.ellipse(sh0[0], sh0[1], shr * 1.15, shr * .62, 0, 0, 6.2832); ctx.fillStyle = dk ? "rgba(0,0,0,.24)" : "rgba(70,60,130,.12)"; ctx.fill();
        /* legs */
        [[-.68, -.3], [.68, -.3], [-.68, .3], [.68, .3]].forEach((l) => box(x + l[0], 0, z + l[1], .07, .7, .07, leg));
        /* chair */
        const chc = contextual ? (sel ? [111,88,208] : [77,105,159]) : busy ? mix(C.busy, [30, 34, 60], dk ? 0.5 : 0.1) : mix(col, [20, 24, 50], dk ? 0.42 : 0.1);
        box(x, 0, z + .78, .07, .42, .07, leg);
        box(x, .42, z + .78, .5, .07, .48, chc);
        box(x, .46, z + 1.02, .48, .5, .06, chc);
        /* desk top */
        box(x, .7 + lift, z, 1.6, .07, .86, top, { edge: sel || isHover ? css(col, 1.25, .95) : (dk ? "rgba(255,255,255,.08)" : "rgba(60,50,120,.10)"), glow: sel ? .08 : isHover ? .05 : 0 });
        /* monitor + keyboard */
        const mon = busy ? [34, 38, 66] : sel ? mix(C.pick, [255, 255, 255], .25) : mix(C.cyan, [20, 26, 56], .35);
        box(x, .77 + lift, z - .22, .08, .16, .08, leg);
        box(x, .93 + lift, z - .22, .62, .38, .05, mon, { glow: busy ? 0 : .12 });
        box(x, .77 + lift, z + .18, .42, .02, .15, dk ? [88, 94, 140] : [200, 202, 232]);
        if (busy) { box(x + .52, .77 + lift, z + .12, .13, .1, .13, dk ? [120, 100, 150] : [190, 170, 215]); }
      });
      if (d.zone === "quiet") {
        /* sound-absorbing panels: one on each side and one behind the monitor */
        const pc = contextual ? (sel ? [129,111,218] : [100,113,131]) : busy ? mix(C.busy, [30, 34, 60], dark() ? .45 : .05) : mix(C.pick, [20, 24, 60], dark() ? .35 : -.05);
        const pe = contextual && !sel ? "rgba(190,214,233,.45)" : css(C.pick, 1.2, sel ? .9 : .5);
        add(cam3(x, .6, z - .52)[2], () => box(x, 0, z - .52, 1.74, 1.3, .06, pc, { edge: pe, glow: .03 }));
        add(cam3(x - .9, .6, z)[2], () => box(x - .9, 0, z - .05, .06, 1.22, .98, pc, { edge: pe, glow: .03 }));
        add(cam3(x + .9, .6, z)[2], () => box(x + .9, 0, z - .05, .06, 1.22, .98, pc, { edge: pe, glow: .03 }));
      }
      if (!contextual && busy && !d.blocked) person(d, x, z, C.busy, tNow, i);
      /* number badge, always upright and readable */
      if (!contextual) add(depth - 1.4, () => {
        const p = proj(x, 1.62 + lift, z - .05), k = Math.max(.7, Math.min(1.4, p[3] / 64)), r = 13 * k;
        const dk = dark();
        if (d.blocked) {
          ctx.beginPath(); ctx.arc(p[0], p[1], r, 0, 6.2832);
          ctx.fillStyle = dk ? "rgba(255,94,156,.2)" : "rgba(255,94,156,.16)"; ctx.fill();
          ctx.strokeStyle = "rgba(255,94,156,.9)"; ctx.lineWidth = 1.6 * k; ctx.stroke();
          ctx.beginPath(); ctx.moveTo(p[0] - r * .45, p[1] - r * .45); ctx.lineTo(p[0] + r * .45, p[1] + r * .45); ctx.moveTo(p[0] + r * .45, p[1] - r * .45); ctx.lineTo(p[0] - r * .45, p[1] + r * .45); ctx.stroke();
          return;
        }
        ctx.beginPath(); ctx.arc(p[0], p[1], r * (isHover ? 1.12 : 1), 0, 6.2832);
        ctx.fillStyle = sel ? css(C.pick, 1, 1) : busy ? (dk ? "rgba(120,128,160,.55)" : "rgba(150,156,190,.55)") : (dk ? "rgba(52,214,160,.20)" : "rgba(52,214,160,.22)");
        ctx.fill();
        ctx.strokeStyle = sel ? "rgba(255,255,255,.95)" : busy ? (dk ? "rgba(170,176,205,.7)" : "rgba(120,126,170,.7)") : "rgba(52,214,160,.95)"; ctx.lineWidth = 1.6 * k; ctx.stroke();
        ctx.fillStyle = sel ? "#fff" : busy ? (dk ? "rgba(225,228,245,.8)" : "rgba(60,64,110,.8)") : (dk ? "#c9fff0" : "#087a58");
        ctx.font = `700 ${Math.round((opts.manage ? 9 : 12.5) * k)}px ${fam}`; ctx.textAlign = "center"; ctx.textBaseline = "middle";
        ctx.fillText(String(opts.manage ? d.label || e.n : e.n), p[0], p[1] + .5);
        if (sel) {
          ctx.beginPath(); ctx.arc(p[0] + r * .85, p[1] - r * .85, r * .46, 0, 6.2832); ctx.fillStyle = "#34D6A0"; ctx.fill();
          ctx.strokeStyle = "#fff"; ctx.lineWidth = 1.5 * k; ctx.beginPath(); ctx.moveTo(p[0] + r * .62, p[1] - r * .85); ctx.lineTo(p[0] + r * .8, p[1] - r * .66); ctx.lineTo(p[0] + r * 1.1, p[1] - r * 1.05); ctx.stroke();
        }
      });
      /* hit area = hull of the desk box (incl. monitor and chair) */
      const pts = [];
      [-.85, .85].forEach((dx) => [-.5, 1.1].forEach((dz) => [0, 1.7].forEach((dy) => pts.push(proj(x + dx, dy, z + dz)))));
      return { id: d.id, kind: "desk", zone: d.zone, hull: hullOf(pts), z: depth, busy, n: e.n, blocked: !!d.blocked };
    }

    /* a glass-walled private / team room with its table and chairs */
    function drawMeet(e, tNow, i) {
      const r = e.it, x = e.x, z = e.z, team = r.type === "team";
      const busy = r.busy || r.blocked, sel = picked.includes(r.id), isHover = hover === r.id || (contextual && inspected === r.id);
      const col = sel ? C.pick : r.blocked ? C.blocked : busy ? C.busy : team ? C.blocked : C.warm;
      const stc = sel ? C.pick : r.blocked ? C.blocked : busy ? C.busy : C.free;
      const w = team ? 4.2 : 3.1, d = team ? 3.5 : 3.0, wh = 2.2;
      const cap = Math.min(10, Math.max(1, +r.capacity || 2));
      const dk = dark();
      const lift = sel ? 0.05 + (reduced() ? 0 : Math.sin(tNow * 3) * 0.015) : 0;
      const gl = (xx, zz, ww, dd) => add(cam3(xx, wh / 2, zz)[2], () => box(xx, 0, zz, ww, wh, dd, contextual ? [170,194,209] : col, { alpha: contextual ? .12 : dk ? .2 : .22, glow: sel ? .06 : .02, edge: contextual && !sel && !isHover ? "rgba(189,211,227,.55)" : css(stc, 1.2, sel || isHover ? .95 : .55) }));
      const depth = cam3(x, .6, z)[2];
      /* floor pad */
      add(depth + 2.5, () => {
        const P = [proj(x - w / 2, .03, z - d / 2), proj(x + w / 2, .03, z - d / 2), proj(x + w / 2, .03, z + d / 2), proj(x - w / 2, .03, z + d / 2)];
        poly(P, contextual ? (sel ? "rgba(124,92,255,.30)" : isHover ? "rgba(41,214,240,.20)" : "rgba(221,226,232,.20)") : css(stc,1,sel?.5:isHover?.38:dk?.2:.22), contextual && !sel && !isHover ? "rgba(232,238,245,.42)" : css(stc,1.1,.85), sel || isHover ? 2 : 1.2);
      });
      /* glass walls (back ones are drawn before the furniture, front ones after) */
      gl(x, z - d / 2, w, .06); gl(x, z + d / 2, w, .06); gl(x - w / 2, z, .06, d); gl(x + w / 2, z, .06, d);
      /* table + chairs */
      add(depth, () => {
        const tw = team ? 2.5 : 1.5, td = team ? 1.2 : .8, tc = contextual ? (sel ? [162,143,234] : [195,162,120]) : dk ? mix(stc, [20, 24, 50], .5) : mix(stc, [255, 255, 255], .45);
        box(x, 0, z, .12, .7, .12, dk ? [60, 66, 108] : [150, 152, 190]);
        box(x, .7 + lift, z, tw, .07, td, tc, { glow: sel ? .08 : 0 });
        const chair = (cx, cz, side) => { const cc = contextual ? (sel ? [110,91,204] : [77,88,103]) : busy ? mix(C.busy, [30,34,60],dk?.5:.1) : mix(stc,[20,24,50],dk?.45:.12); if(!contextual){box(cx,0,cz,.42,.42,.42,cc);return;} box(cx,0,cz,.08,.4,.08,[67,76,88]);box(cx,.4,cz,.43,.07,.43,cc);box(cx,.46,cz+side*.2,.43,.42,.045,cc); };
        const per = Math.ceil(cap / 2);
        for (let k = 0; k < cap; k++) {
          const side = k % 2 ? 1 : -1, idx = Math.floor(k / 2);
          const px = x + (per === 1 ? 0 : (idx - (per - 1) / 2) * Math.min(.85, (tw - .4) / Math.max(1, per - 1)));
          chair(px, z + side * (td / 2 + .45), side);
          if (!contextual && busy && !r.blocked && k < Math.max(1, Math.ceil(cap * .6))) seated(px, z + side * (td / 2 + .45), -side, i * 5 + k * 3 + 1, false, 0);
        }
        /* screen on the back wall of a team room */
        if (team) box(x, 1.05, z - d / 2 + .12, 1.5, .8, .05, busy ? [30, 34, 60] : mix(C.cyan, [20, 26, 56], .35), { glow: busy ? 0 : .12 });
      });
      /* badge: id + seats */
      if (!contextual) add(depth - 1.8, () => {
        const p = proj(x, wh + .35 + lift, z), k = Math.max(.7, Math.min(1.4, p[3] / 64));
        const txt = (opts.manage ? r.name || r.id : r.id) + "  ·  " + r.capacity;
        ctx.font = `700 ${Math.round(12 * k)}px ${fam}`;
        const bw = ctx.measureText(txt).width + 26 * k, bh = 24 * k;
        ctx.beginPath(); ctx.roundRect ? ctx.roundRect(p[0] - bw / 2, p[1] - bh / 2, bw, bh, bh / 2) : ctx.rect(p[0] - bw / 2, p[1] - bh / 2, bw, bh);
        ctx.fillStyle = sel ? css(C.pick, 1, 1) : busy ? (dk ? "rgba(120,128,160,.6)" : "rgba(150,156,190,.6)") : (dk ? "rgba(14,18,42,.88)" : "rgba(255,255,255,.94)"); ctx.fill();
        ctx.strokeStyle = sel ? "rgba(255,255,255,.95)" : css(stc, 1.1, .95); ctx.lineWidth = (isHover ? 2.4 : 1.6) * k; ctx.stroke();
        ctx.fillStyle = sel ? "#fff" : busy ? (dk ? "rgba(225,228,245,.85)" : "rgba(60,64,110,.85)") : (dk ? "#c9fff0" : "#087a58");
        ctx.textAlign = "center"; ctx.textBaseline = "middle"; ctx.fillText(txt, p[0] - 5 * k, p[1] + .5);
        /* tiny person glyph = seats */
        const gx = p[0] + ctx.measureText(txt).width / 2 + 2 * k - 5 * k;
        ctx.beginPath(); ctx.arc(gx + 6 * k, p[1] - 3 * k, 2.4 * k, 0, 6.2832); ctx.fill();
        ctx.beginPath(); ctx.arc(gx + 6 * k, p[1] + 5 * k, 4 * k, Math.PI, 6.2832); ctx.fill();
        if (r.blocked) { ctx.strokeStyle = "rgba(255,94,156,.95)"; ctx.lineWidth = 1.6 * k; ctx.beginPath(); ctx.moveTo(p[0] - bw / 2 + 4 * k, p[1]); ctx.lineTo(p[0] + bw / 2 - 4 * k, p[1]); ctx.stroke(); }
      });
      const pts = [];
      [-w / 2, w / 2].forEach((dx) => [-d / 2, d / 2].forEach((dz) => [0, wh + .6].forEach((dy) => pts.push(proj(x + dx, dy, z + dz)))));
      return { id: r.id, kind: "room", hull: hullOf(pts), z: depth, busy, n: r.id, blocked: !!r.blocked, name: r.name, cap: r.capacity, team };
    }

    /* Render a close-up of the ACTUAL unit geometry from the same scene. No stock
       images, WebGL duplication, fake photos or second live viewport. Drawing is
       synchronous in an isolated canvas; then every live projection variable is restored. */
    function renderUnitPreview(id, width=420, height=280) {
      const source=lay.find(e=>e.it.id===id);
      if(!source)return null;
      const out=document.createElement("canvas");out.width=width;out.height=height;
      const previewCtx=out.getContext("2d");if(!previewCtx)return null;
      const old={ctx,W,H,dpr,items,curDim,picked,hover,inspected,cx,cy,sY,cY,sP,cP,dist,foc};
      try{
        ctx=previewCtx;W=width;H=height;dpr=1;items=[];curDim=false;picked=[];hover=null;inspected=null;
        const e={...source,x:0,z:0,it:{...source.it,busy:false,blocked:false}},room=e.kind==="room",team=e.it.type==="team";
        const hx=room?(team?2.65:2.05):1.37,hz=room?(team?2.2:1.9):1.48,maxY=room?2.6:1.6;
        // The view differs according to where a unit sits in the real model.
        // For similar desks the same furniture is shown at its natural orientation.
        const yaw=Math.PI+(source.x<0?.54:.76),pitch=.67;
        sY=Math.sin(yaw);cY=Math.cos(yaw);sP=Math.sin(pitch);cP=Math.cos(pitch);
        dist=Math.hypot(hx,hz)*4.3+5;
        const bounds=[];for(const x of [-hx,hx])for(const z of [-hz,hz])for(const y of [0,maxY]){const q=cam3(x,y,z);bounds.push([q[0]/(q[2]+dist),-q[1]/(q[2]+dist)]);}
        const l=Math.min(...bounds.map(a=>a[0])),r=Math.max(...bounds.map(a=>a[0])),top=Math.min(...bounds.map(a=>a[1])),bottom=Math.max(...bounds.map(a=>a[1]));
        foc=Math.min((W*.91)/(r-l),(H*.91)/(bottom-top));cx=W/2-(l+r)*foc/2;cy=H/2-(top+bottom)*foc/2;
        const bg=ctx.createLinearGradient(0,0,W,H);bg.addColorStop(0,"#f5f4f0");bg.addColorStop(1,"#d9dcd9");ctx.fillStyle=bg;ctx.fillRect(0,0,W,H);
        const slab=[proj(-hx,0,-hz),proj(hx,0,-hz),proj(hx,0,hz),proj(-hx,0,hz)],shadow=[proj(-hx-.12,-.14,-hz-.12),proj(hx+.12,-.14,-hz-.12),proj(hx+.12,-.14,hz+.12),proj(-hx-.12,-.14,hz+.12)];
        poly(shadow,"rgba(69,61,48,.10)");const lower=[proj(-hx,-.10,-hz),proj(hx,-.10,-hz),proj(hx,-.10,hz),proj(-hx,-.10,hz)];for(let i=0;i<4;i++){const j=(i+1)%4;poly([slab[i],slab[j],lower[j],lower[i]],"#c8b79c");}
        const timber=ctx.createLinearGradient(slab[0][0],slab[0][1],slab[2][0],slab[2][1]);timber.addColorStop(0,"#f1e3c9");timber.addColorStop(1,"#ddc9aa");poly(slab,timber,"#d2c3a7",.5);
        ctx.strokeStyle="rgba(134,115,86,.16)";ctx.lineWidth=.6;for(let x=-hx+.28;x<hx;x+=.28){const a=proj(x,.006,-hz),b=proj(x,.006,hz);ctx.beginPath();ctx.moveTo(a[0],a[1]);ctx.lineTo(b[0],b[1]);ctx.stroke();}
        if(room)drawMeet(e,0,0);else drawDesk(e,0,0);
        items.sort((a,b)=>b.z-a.z);items.forEach(a=>a.fn());
        return out.toDataURL("image/png");
      } finally {
        ({ctx,W,H,dpr,items,curDim,picked,hover,inspected,cx,cy,sY,cY,sP,cP,dist,foc}=old);
      }
    }

    function hullOf(pts) {
      const P = pts.map((p) => [p[0], p[1]]).sort((a, b) => a[0] - b[0] || a[1] - b[1]);
      const cr = (o, a, b) => (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0]);
      const lo = [], up = [];
      P.forEach((p) => { while (lo.length > 1 && cr(lo[lo.length - 2], lo[lo.length - 1], p) <= 0) lo.pop(); lo.push(p); });
      for (let i = P.length - 1; i >= 0; i--) { const p = P[i]; while (up.length > 1 && cr(up[up.length - 2], up[up.length - 1], p) <= 0) up.pop(); up.push(p); }
      return lo.slice(0, -1).concat(up.slice(0, -1));
    }
    function inside(h, x, y) {
      let c = false;
      for (let i = 0, j = h.length - 1; i < h.length; j = i++) {
        if ((h[i][1] > y) !== (h[j][1] > y) && x < ((h[j][0] - h[i][0]) * (y - h[i][1])) / (h[j][1] - h[i][1]) + h[i][0]) c = !c;
      }
      return c;
    }

    function frame(now) {
      raf = 0;
      if (!W) fit();
      const tNow = Math.max(0, now - t0) / 1000;
      if (cam.auto && !reduced()) cam.yaw = 0.62 + Math.sin(tNow * 0.55) * 0.5;
      if (vel) { cam.yaw += vel; vel *= 0.93; if (Math.abs(vel) < 0.0004) vel = 0; }
      setup();
      ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
      ctx.clearRect(0, 0, W, H);
      items.length = 0; hits = [];
      drawRoom();
      lay.forEach((e, i) => { curDim = focus !== "all" && e.g.k !== focus; const h = e.kind === "room" ? drawMeet(e, tNow, i) : drawDesk(e, tNow, i); hits.push(h); });
      items.sort((a, b) => b.z - a.z);
      curDim = false;
      items.forEach((it) => it.fn());
      if(contextual && opts.onAnchors){
        opts.onAnchors(lay.map(e=>{
          const p=proj(e.x,e.kind==="room"?2.65:1.6,e.z);
          return {id:e.it.id,x:p[0]/W,y:p[1]/H,depth:p[2]};
        }).filter(p=>p.x>0&&p.x<1&&p.y>0&&p.y<1));
      }
      if (vis && !reduced() && (cam.auto || vel || (!booking && picked.length))) raf = requestAnimationFrame(frame);
    }
    function fit() {
      const r = cv.getBoundingClientRect();
      dpr = Math.min(2, window.devicePixelRatio || 1);
      W = Math.max(200, r.width); H = Math.max(200, r.height);
      cv.width = Math.round(W * dpr); cv.height = Math.round(H * dpr);
    }
    const redraw = () => { if (!raf) raf = requestAnimationFrame(frame); };

    /* ---------- interaction ---------- */
    let down = null, vel = 0;
    const local = (e) => { const r = cv.getBoundingClientRect(); return [e.clientX - r.left, e.clientY - r.top]; };
    const pick = (x, y) => {
      let best = null;
      hits.forEach((h) => { if (inside(h.hull, x, y) && (!best || h.z < best.z)) best = h; });
      return best;
    };
    cv.addEventListener("pointerdown", (e) => {
      cv.setPointerCapture && cv.setPointerCapture(e.pointerId);
      down = { x: e.clientX, y: e.clientY, yaw: cam.yaw, panX: cam.panX || 0, panY: cam.panY || 0, move: booking && (panMode || e.shiftKey), moved: false, last: e.clientX, id: e.pointerId };
      vel = 0;
    });
    cv.addEventListener("pointermove", (e) => {
      const [lx, ly] = local(e);
      if (down) {
        const dx = e.clientX - down.x;
        if (Math.abs(dx) > 4 || Math.abs(e.clientY - down.y) > 4) { down.moved = true; cam.auto = false; hint.classList.add("off"); }
        if (down.moved) {
          if (down.move) { cam.panX = clamp(down.panX + dx / W, -.8, .8); cam.panY = clamp(down.panY + (e.clientY - down.y) / H, -.8, .8); }
          else { cam.yaw = down.yaw + dx * 0.008; vel = reduced() || booking ? 0 : (e.clientX - down.last) * 0.004; }
          down.last = e.clientX; tip.hidden = true;
        }
        redraw();
        return;
      }
      const h = pick(lx, ly);
      const id = h ? h.id : null;
      if (id !== hover) { hover = id; cv.style.cursor = h && (contextual || opts.manage || !h.busy) ? "pointer" : h ? "not-allowed" : "grab"; }
      if (h && !contextual) {
        tip.hidden = false;
        tip.innerHTML = `<b>${h.kind === "room" ? esc(T(h.name)) + " · " + h.cap + " " + T("seats") : T("Desk") + " " + h.n}</b><span>${T(h.blocked ? "Blocked by the owner" : h.busy ? "Taken for this time" : picked.includes(h.id) ? "Your pick · tap to remove" : "Available · tap to pick")}</span>`;
        const w = tip.offsetWidth || 150;
        if (opts.manage) {
          const unit = [...desks, ...rooms].find(u => u.id === h.id);
          tip.innerHTML = `<b>${esc(unit?.label || unit?.name || h.id)}</b><span>${esc(T(opts.readOnly ? "Saved unit location" : "Click to edit details"))}</span>`;
        }
        tip.style.left = Math.max(6, Math.min(W - w - 6, lx - w / 2)) + "px";
        tip.style.top = Math.max(6, ly - 62) + "px";
      } else tip.hidden = true;
      redraw();
    });
    const up = (e) => {
      if (!down) return;
      const was = down; down = null;
      if (!was.moved) {
        const [lx, ly] = local(e), h = pick(lx, ly);
        cam.auto = false; hint.classList.add("off");
        if (h && booking) opts.onInspect?.(h.id, h.kind);
        if (!contextual && h && (opts.manage || !h.busy) && opts.onPick) opts.onPick(h.id, h.kind, h);
        else if (!contextual && h && h.busy && opts.onBlocked) opts.onBlocked(h);
      }
      redraw();
    };
    cv.addEventListener("pointerup", up);
    cv.addEventListener("pointercancel", () => { down = null; });
    cv.addEventListener("pointerleave", () => { if (!down) { hover = null; tip.hidden = true; redraw(); } });
    cv.addEventListener("keydown", (e) => {
      if (booking && panMode && ["ArrowLeft","ArrowRight","ArrowUp","ArrowDown"].includes(e.key)) {
        cam.panX = clamp(cam.panX + (e.key === "ArrowLeft" ? -.06 : e.key === "ArrowRight" ? .06 : 0), -.8, .8);
        cam.panY = clamp(cam.panY + (e.key === "ArrowUp" ? -.06 : e.key === "ArrowDown" ? .06 : 0), -.8, .8);
        e.preventDefault(); redraw(); return;
      }
      if (e.key === "ArrowLeft") { cam.yaw -= 0.18; cam.auto = false; e.preventDefault(); redraw(); }
      if (e.key === "ArrowRight") { cam.yaw += 0.18; cam.auto = false; e.preventDefault(); redraw(); }
      if (e.key === "+" || e.key === "=") { cam.zoom = Math.min(2.2, cam.zoom * 1.15); redraw(); }
      if (e.key === "-") { cam.zoom = Math.max(0.6, cam.zoom / 1.15); redraw(); }
    });
    /* two-finger pinch + ctrl/⌘ wheel zoom (a plain wheel keeps scrolling the page) */
    const touches = new Map(); let pinch = 0;
    cv.addEventListener("touchstart", (e) => { if (e.touches.length === 2) { pinch = Math.hypot(e.touches[0].clientX - e.touches[1].clientX, e.touches[0].clientY - e.touches[1].clientY); if (booking && down) down.moved = true; } }, { passive: true });
    cv.addEventListener("touchmove", (e) => {
      if (e.touches.length === 2 && pinch) {
        const d = Math.hypot(e.touches[0].clientX - e.touches[1].clientX, e.touches[0].clientY - e.touches[1].clientY);
        cam.zoom = Math.max(0.6, Math.min(2.2, cam.zoom * (d / pinch))); pinch = d; cam.auto = false; redraw();
      }
    }, { passive: true });
    cv.addEventListener("wheel", (e) => { if (!(e.ctrlKey || e.metaKey)) return; e.preventDefault(); cam.zoom = Math.max(0.6, Math.min(2.2, cam.zoom * (e.deltaY < 0 ? 1.1 : 0.9))); cam.auto = false; redraw(); }, { passive: false });
    ctl.addEventListener("click", (e) => {
      const b = e.target.closest("[data-r3d]"); if (!b) return;
      const k = b.dataset.r3d; cam.auto = false; hint.classList.add("off");
      if (k === "left" || k === "right") {
        const sign = k === "left" ? -1 : 1;
        if (booking || reduced()) { cam.yaw += sign * .30; vel = 0; }
        else vel = sign * .07;
      }
      if (booking && k === "pan") { panMode = !panMode; b.setAttribute("aria-pressed", String(panMode)); }
      if (booking && k === "top") { cam.mode = cam.mode === "top" ? "3d" : "top"; b.setAttribute("aria-pressed", String(cam.mode === "top")); cam.yaw = cam.mode === "top" ? 0 : contextual ? Math.PI+.62 : .62; cam.panX = cam.panY = 0; }
      if (k === "in") cam.zoom = Math.min(2.2, cam.zoom * 1.18);
      if (k === "out") cam.zoom = Math.max(0.6, cam.zoom / 1.18);
      if (k === "reset") {
        cam.yaw = contextual ? Math.PI+.62 : 0.62; cam.zoom = 1; vel = 0;
        if (booking) { cam.panX = cam.panY = 0; cam.mode = "3d"; panMode = false; ctl.querySelector('[data-r3d="pan"]').setAttribute("aria-pressed", "false"); ctl.querySelector('[data-r3d="top"]').setAttribute("aria-pressed", "false"); }
      }
      redraw();
    });

    const ro = new ResizeObserver(() => { fit(); redraw(); });
    ro.observe(cv);
    const io = new IntersectionObserver((en) => { vis = en[0].isIntersecting; if (vis) redraw(); });
    io.observe(cv);
    const mo = new MutationObserver(redraw);
    mo.observe(document.documentElement, { attributes: true, attributeFilter: ["data-theme"] });

    layout();
    fit();
    if (!cam.seen) { cam.seen = true; if (W < 520 && !booking) cam.zoom = 1.3; }
    redraw();
    if (reduced() || booking) { cam.auto = false; }
    return {
      set(nd, nr, np) { desks = nd; rooms = nr; picked = np; layout(); redraw(); },
      renderUnitPreview, setInspected(id) { inspected=id;redraw(); }, getLayout() { return { width: RW, depth: RD, units: lay.map(e => ({ x: e.x, z: e.z, kind: e.kind, unit: e.it })) }; },
      destroy() { ro.disconnect(); io.disconnect(); mo.disconnect(); if (raf) cancelAnimationFrame(raf); host.innerHTML = ""; host.classList.remove("r3d"); },
    };
  }

  NX.Room3D = { mount, cam: camDefault };
})();
