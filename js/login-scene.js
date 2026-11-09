/* ==========================================================
   NEXUS — login-scene.js
   "The NEXUS network": a small dependency-free 3D engine (perspective projection on a 2D canvas).
   One hub (the platform) is wired to workspaces, experts and services; five portals stand on the
   ground, each one a real control. Choosing a portal turns the camera to it and lights only the
   part of the network that role works with. Hover any node to read what it is.
   API: NX.LoginScene.create(root, { roles, labels, icons, onPick }) -> { setRole, surge }
   ========================================================== */
(function () {
  "use strict";
  var TAU = Math.PI * 2;
  var COL = { workspace: [52, 214, 160], expert: [124, 92, 255], service: [41, 214, 240] };
  var ROLE_COL = { user: [41, 214, 240], expert: [124, 92, 255], owner: [52, 214, 160], company: [62, 139, 255], admin: [255, 194, 75] };
  /* which node kinds each portal works with */
  var USES = {
    user: { workspace: 1, service: 1 },
    expert: { expert: 1 },
    owner: { workspace: 1 },
    company: { workspace: 1, expert: 1 },
    admin: { workspace: 1, expert: 1, service: 1 },
  };

  function rnd(seed) {
    var s = seed;
    return function () { s = (s * 16807) % 2147483647; return (s - 1) / 2147483646; };
  }
  function rgba(c, a) { return "rgba(" + c[0] + "," + c[1] + "," + c[2] + "," + a + ")"; }
  function mix(a, b, t) { return [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t].map(Math.round); }

  function create(root, opt) {
    var cv = root.querySelector("canvas"), ctx = cv.getContext("2d");
    var nav = root.querySelector(".portals"), tip = root.querySelector(".scene-tip");
    var reduced = !!(window.NX && NX.reduced);
    var roles = opt.roles, R = 5.7, HUB_H = 2.7;
    var W = 0, H = 0, dpr = 1, running = true, visible = true;
    var role = roles[0];
    var yaw = 0, yawT = 0, px = 0, py = 0, pxT = 0, pyT = 0, glow = 0, surgeT = -9, last = performance.now(), clock = 0;
    var hover = null, LT = false;

    /* ---------- world ---------- */
    var rand = rnd(20260), nodes = [], links = [], portals = [];
    function place(kind, n, r0, r1, build) {
      for (var i = 0; i < n; i++) {
        var a = (i / n) * TAU + rand() * 0.5, r = r0 + rand() * (r1 - r0);
        nodes.push(build({ kind: kind, x: Math.sin(a) * r, z: Math.cos(a) * r, ph: rand() * TAU, i: i }));
      }
    }
    place("workspace", 9, 2.5, 4.4, function (n) { n.w = 0.5 + rand() * 0.35; n.h = 0.55 + rand() * 1.15; n.y = 0; n.lit = []; for (var k = 0; k < 6; k++) n.lit.push(rand()); return n; });
    place("expert", 7, 1.8, 3.6, function (n) { n.y = 2.2 + rand() * 1.2; n.s = 0.2 + rand() * 0.08; return n; });
    place("service", 9, 2.0, 3.3, function (n) { n.y = 0.35 + rand() * 0.5; n.s = 0.1 + rand() * 0.04; return n; });
    nodes.forEach(function (n, i) {
      var from = [n.x, n.kind === "workspace" ? n.h : n.y, n.z], to = [0, HUB_H, 0];
      var mid = [(from[0] + to[0]) / 2, Math.max(from[1], to[1]) + 0.9 + rand() * 0.5, (from[2] + to[2]) / 2];
      links.push({ n: n, a: from, m: mid, b: to, t: rand(), sp: 0.1 + rand() * 0.07 });
    });
    roles.forEach(function (r, i) {
      var a = (i / roles.length) * TAU;
      portals.push({ role: r, a: a, x: Math.sin(a) * R, z: Math.cos(a) * R, el: null, col: ROLE_COL[r] || [124, 92, 255] });
    });

    /* ---------- camera ---------- */
    var F = 1, cx = 0, cy = 0, D = 13, PITCH = 0.5;
    function cam(x, y, z) {
      var c = Math.cos(yaw + px), s = Math.sin(yaw + px);
      var x1 = x * c - z * s, z1 = x * s + z * c, y1 = y - 1.5;
      var cp = Math.cos(PITCH + py), sp = Math.sin(PITCH + py);
      var y2 = y1 * cp - z1 * sp, z2 = y1 * sp + z1 * cp + D;
      var k = F / z2;
      return [cx + x1 * k, cy - y2 * k, z2, k];
    }

    function resize() {
      var r = cv.getBoundingClientRect();
      W = Math.max(1, r.width); H = Math.max(1, r.height);
      dpr = Math.min(window.devicePixelRatio || 1, 2);
      cv.width = Math.round(W * dpr); cv.height = Math.round(H * dpr);
      ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
      cx = W / 2; cy = H * 0.5;
      F = Math.min(W / 9.6, H / 6.3) * 9.4;
    }

    /* ---------- drawing helpers ---------- */
    function active(n) { return !!USES[role][n.kind]; }
    function curve(l, t) {
      var u = 1 - t;
      return [u * u * l.a[0] + 2 * u * t * l.m[0] + t * t * l.b[0], u * u * l.a[1] + 2 * u * t * l.m[1] + t * t * l.b[1], u * u * l.a[2] + 2 * u * t * l.m[2] + t * t * l.b[2]];
    }
    function drawGround() {
      var i, p, q, a;
      ctx.lineWidth = 1;
      for (i = -8; i <= 8; i++) {
        [[i, -8, i, 8], [-8, i, 8, i]].forEach(function (g) {
          p = cam(g[0], 0, g[1]); q = cam(g[2], 0, g[3]);
          a = 0.11 * (1 - Math.abs(i) / 9);
          ctx.strokeStyle = LT ? "rgba(70,80,170," + (a * 1.9).toFixed(3) + ")" : "rgba(150,170,255," + a.toFixed(3) + ")";
          ctx.beginPath(); ctx.moveTo(p[0], p[1]); ctx.lineTo(q[0], q[1]); ctx.stroke();
        });
      }
      [R, 3.6, 1.5].forEach(function (rad, ri) {
        ctx.strokeStyle = ri === 0 ? rgba(ROLE_COL[role], 0.35) : (LT ? "rgba(70,80,170,.28)" : "rgba(160,175,255,.16)");
        ctx.setLineDash(ri === 1 ? [3, 7] : []);
        ctx.beginPath();
        for (var k = 0; k <= 72; k++) { var a2 = (k / 72) * TAU, pt = cam(Math.sin(a2) * rad, 0, Math.cos(a2) * rad); k ? ctx.lineTo(pt[0], pt[1]) : ctx.moveTo(pt[0], pt[1]); }
        ctx.stroke(); ctx.setLineDash([]);
      });
    }
    function poly(pts, fill, stroke, lw) {
      ctx.beginPath(); ctx.moveTo(pts[0][0], pts[0][1]);
      for (var i = 1; i < pts.length; i++) ctx.lineTo(pts[i][0], pts[i][1]);
      ctx.closePath();
      if (fill) { ctx.fillStyle = fill; ctx.fill(); }
      if (stroke) { ctx.strokeStyle = stroke; ctx.lineWidth = lw || 1; ctx.stroke(); }
    }
    function prism(cxw, czw, hw, h, sides, rot, fillTop, fillSide, stroke, dim, litRows) {
      var base = [], top = [], i;
      for (i = 0; i < sides; i++) {
        var a = rot + (i / sides) * TAU, x = cxw + Math.sin(a) * hw, z = czw + Math.cos(a) * hw;
        base.push(cam(x, 0, z)); top.push(cam(x, h, z));
      }
      /* side faces, far to near */
      var faces = [];
      for (i = 0; i < sides; i++) { var j = (i + 1) % sides; faces.push({ i: i, j: j, z: base[i][2] + base[j][2] }); }
      faces.sort(function (p, q) { return q.z - p.z; });
      faces.forEach(function (f, idx) {
        var q = [base[f.i], base[f.j], top[f.j], top[f.i]];
        /* back-face cull via screen-space winding */
        var area = (q[1][0] - q[0][0]) * (q[2][1] - q[0][1]) - (q[1][1] - q[0][1]) * (q[2][0] - q[0][0]);
        if (area > 0) return;
        var shade = 0.55 + 0.45 * (idx / faces.length);
        poly(q, fillSide(shade), stroke, 1);
        if (litRows) {
          for (var r = 0; r < litRows.length; r++) {
            var yy = 0.14 + (r + 1) * (h - 0.2) / (litRows.length + 1), t0 = 0.22, t1 = 0.78;
            var A = [q[0][0] + (q[1][0] - q[0][0]) * t0, q[0][1] + (q[1][1] - q[0][1]) * t0, 0], Bp = [q[0][0] + (q[1][0] - q[0][0]) * t1, q[0][1] + (q[1][1] - q[0][1]) * t1, 0];
            var up = (yy / h);
            var A2 = [A[0] + (q[3][0] + (q[2][0] - q[3][0]) * t0 - A[0]) * up, A[1] + (q[3][1] + (q[2][1] - q[3][1]) * t0 - A[1]) * up];
            var B2 = [Bp[0] + (q[3][0] + (q[2][0] - q[3][0]) * t1 - Bp[0]) * up, Bp[1] + (q[3][1] + (q[2][1] - q[3][1]) * t1 - Bp[1]) * up];
            if (litRows[r] > 0.35) {
              ctx.strokeStyle = rgba(COL.workspace, (0.25 + 0.5 * litRows[r]) * dim);
              ctx.lineWidth = 1.2;
              ctx.beginPath(); ctx.moveTo(A2[0], A2[1]); ctx.lineTo(B2[0], B2[1]); ctx.stroke();
            }
          }
        }
      });
      poly(top, fillTop, stroke, 1.2);
    }
    function octa(n, dim, boost) {
      var s = n.s * (1 + boost * 0.25), y = n.y + Math.sin(clock * 1.1 + n.ph) * 0.12, a = clock * 0.5 + n.ph;
      var V = [[s, 0, 0], [-s, 0, 0], [0, s * 1.5, 0], [0, -s * 1.5, 0], [0, 0, s], [0, 0, -s]].map(function (v) {
        var c = Math.cos(a), si = Math.sin(a);
        return cam(n.x + v[0] * c - v[2] * si, y + v[1], n.z + v[0] * si + v[2] * c);
      });
      var F8 = [[0, 2, 4], [4, 2, 1], [1, 2, 5], [5, 2, 0], [0, 3, 4], [4, 3, 1], [1, 3, 5], [5, 3, 0]].map(function (f) { return { f: f, z: V[f[0]][2] + V[f[1]][2] + V[f[2]][2] }; });
      F8.sort(function (p, q) { return q.z - p.z; });
      F8.forEach(function (o, i) {
        var t = i / 8;
        poly([V[o.f[0]], V[o.f[1]], V[o.f[2]]], rgba(mix(LT ? [236, 230, 255] : [30, 24, 70], COL.expert, 0.25 + t * 0.6), (0.55 + 0.4 * t) * dim), rgba(COL.expert, (0.5 + boost * 0.4) * dim), 1);
      });
      return cam(n.x, y, n.z);
    }
    function orb(n, dim, boost) {
      var p = cam(n.x, n.y + Math.sin(clock * 1.4 + n.ph) * 0.06, n.z), r = n.s * p[3] * (1 + boost * 0.3);
      var g = ctx.createRadialGradient(p[0], p[1], 0, p[0], p[1], r * 3.2);
      g.addColorStop(0, rgba(COL.service, 0.55 * dim)); g.addColorStop(1, rgba(COL.service, 0));
      ctx.fillStyle = g; ctx.beginPath(); ctx.arc(p[0], p[1], r * 3.2, 0, TAU); ctx.fill();
      ctx.fillStyle = rgba(mix(COL.service, LT ? [10, 70, 110] : [255, 255, 255], 0.35), 0.95 * dim);
      ctx.beginPath(); ctx.arc(p[0], p[1], Math.max(1.6, r), 0, TAU); ctx.fill();
      return p;
    }
    function hubGlyph(p, scale, col) {
      /* the full NEXUS wordmark, stroked letter by letter as a billboard above the tower */
      var s = scale, x = p[0], y = p[1], w = 0.6 * s, gap = 0.2 * s, h = 0.42 * s;
      var total = 5 * w + 4 * gap, x0 = x - total / 2;
      var L = [ /* each letter: polylines in a 0..1 (x) by -1..1 (y) box */
        [[[0, 1], [0, -1], [1, 1], [1, -1]]],                                   /* N */
        [[[1, -1], [0, -1], [0, 1], [1, 1]], [[0, 0], [0.8, 0]]],               /* E */
        [[[0, -1], [1, 1]], [[1, -1], [0, 1]]],                                  /* X */
        [[[0, -1], [0, 0.45], [0.2, 0.85], [0.5, 1], [0.8, 0.85], [1, 0.45], [1, -1]]], /* U */
        [[[1, -0.7], [0.75, -1], [0.25, -1], [0, -0.7], [0, -0.3], [0.25, 0], [0.75, 0], [1, 0.3], [1, 0.7], [0.75, 1], [0.25, 1], [0, 0.7]]] /* S */
      ];
      ctx.save();
      ctx.lineCap = "round"; ctx.lineJoin = "round";
      ctx.shadowColor = rgba(col, 0.9); ctx.shadowBlur = 16 * (0.6 + glow * 0.8);
      ctx.strokeStyle = LT ? "rgba(76,48,214,1)" : "rgba(255,255,255,.96)"; ctx.lineWidth = Math.max(2, s * 0.13);
      for (var i = 0; i < 5; i++) {
        var lx = x0 + i * (w + gap);
        for (var j = 0; j < L[i].length; j++) {
          ctx.beginPath();
          for (var k = 0; k < L[i][j].length; k++) { var q = L[i][j][k], px_ = lx + q[0] * w, py_ = y + q[1] * h; k ? ctx.lineTo(px_, py_) : ctx.moveTo(px_, py_); }
          ctx.stroke();
        }
      }
      ctx.restore();
    }

    /* ---------- frame ---------- */
    var drawn = []; /* screen positions for hover */
    function frame(now) {
      if (!running) return;
      var dt = Math.min(0.05, (now - last) / 1000); last = now; clock += reduced ? 0 : dt;
      yaw += (yawT - yaw) * Math.min(1, dt * 4.2);
      px += (pxT - px) * Math.min(1, dt * 3); py += (pyT - py) * Math.min(1, dt * 3);
      glow += ((now / 1000 - surgeT < 1.4 ? 1 : 0) - glow) * Math.min(1, dt * 5);
      LT = document.documentElement.dataset.theme === "light";
      ctx.clearRect(0, 0, W, H);
      var rc = ROLE_COL[role], i, n, l, p;

      /* ambient floor glow */
      var gp = cam(0, 0, 0), gg = ctx.createRadialGradient(gp[0], gp[1], 0, gp[0], gp[1], F * 0.5);
      gg.addColorStop(0, rgba(rc, 0.2 + glow * 0.25)); gg.addColorStop(1, rgba(rc, 0));
      ctx.fillStyle = gg; ctx.fillRect(0, 0, W, H);
      drawGround();

      /* links (under everything) */
      for (i = 0; i < links.length; i++) {
        l = links[i]; var on = active(l.n), col = on ? mix(COL[l.n.kind], rc, 0.25) : COL[l.n.kind];
        ctx.lineWidth = on ? 1.4 : 1; ctx.strokeStyle = rgba(col, on ? 0.42 : 0.1);
        ctx.beginPath();
        for (var k = 0; k <= 16; k++) { p = cam.apply(null, curve(l, k / 16)); k ? ctx.lineTo(p[0], p[1]) : ctx.moveTo(p[0], p[1]); }
        ctx.stroke();
        if (!reduced) l.t = (l.t + dt * l.sp * (on ? 1.5 : 0.5) * (1 + glow * 3)) % 1;
        var tt = reduced ? 0.5 : l.t;
        for (var tr = 0; tr < (on ? 5 : 1); tr++) {
          var q = cam.apply(null, curve(l, Math.max(0, tt - tr * 0.025)));
          ctx.fillStyle = rgba(mix(col, [255, 255, 255], 0.5), (on ? 0.95 : 0.35) * (1 - tr / 5));
          ctx.beginPath(); ctx.arc(q[0], q[1], (on ? 2.4 : 1.6) * (1 - tr * 0.14), 0, TAU); ctx.fill();
        }
      }
      /* portal pads -> hub (ground cables) */
      portals.forEach(function (pt) {
        var a = cam(pt.x, 0.02, pt.z), b = cam(0, 0.02, 0), sel = pt.role === role;
        ctx.strokeStyle = rgba(pt.col, sel ? 0.7 : 0.14); ctx.lineWidth = sel ? 2 : 1;
        ctx.beginPath(); ctx.moveTo(a[0], a[1]); ctx.lineTo(b[0], b[1]); ctx.stroke();
        if (sel && !reduced) {
          for (var m = 0; m < 3; m++) {
            var f = ((clock * 0.45 + m / 3) % 1), x = a[0] + (b[0] - a[0]) * f, y = a[1] + (b[1] - a[1]) * f;
            ctx.fillStyle = rgba(mix(pt.col, [255, 255, 255], 0.5), 0.95);
            ctx.beginPath(); ctx.arc(x, y, 3, 0, TAU); ctx.fill();
          }
        }
      });

      /* solid objects, far to near */
      var items = nodes.map(function (nn) { return { n: nn, z: cam(nn.x, 0, nn.z)[2] }; });
      items.push({ hub: true, z: cam(0, 0, 0)[2] });
      portals.forEach(function (pt) { items.push({ pad: pt, z: cam(pt.x, 0, pt.z)[2] }); });
      items.sort(function (a, b) { return b.z - a.z; });
      drawn.length = 0;
      items.forEach(function (it) {
        if (it.hub) {
          prism(0, 0, 0.78, HUB_H, 6, 0.3, "rgba(60,48,150,.95)", function (s) { return "rgba(" + Math.round(24 + 34 * s) + "," + Math.round(22 + 26 * s) + "," + Math.round(70 + 80 * s) + ",.96)"; }, rgba(rc, 0.85), 1);
          prism(0, 0, 0.5, HUB_H + 0.5, 6, 0.3, "rgba(150,130,255,.9)", function (s) { return "rgba(" + Math.round(70 + 50 * s) + "," + Math.round(60 + 40 * s) + "," + Math.round(160 + 70 * s) + ",.95)"; }, "rgba(255,255,255,.7)", 1);
          var top = cam(0, HUB_H + 0.5, 0);
          for (var rr = 0; rr < 3; rr++) {
            var rad = 0.9 + ((clock * 0.35 + rr / 3) % 1) * 1.6; ctx.strokeStyle = rgba(rc, 0.5 * (1 - (rad - 0.9) / 1.6) * (0.6 + glow));
            ctx.lineWidth = 1.2; ctx.beginPath();
            for (var k2 = 0; k2 <= 48; k2++) { var a3 = (k2 / 48) * TAU, q2 = cam(Math.sin(a3) * rad, 0.03, Math.cos(a3) * rad); k2 ? ctx.lineTo(q2[0], q2[1]) : ctx.moveTo(q2[0], q2[1]); }
            ctx.stroke();
          }
          var gl = cam(0, HUB_H + 2.2, 0); hubGlyph(gl, gl[3] * 0.56, rc);
          return;
        }
        if (it.pad) {
          var pt = it.pad, sel = pt.role === role, c0 = cam(pt.x, 0, pt.z);
          ctx.lineWidth = sel ? 2 : 1.2; ctx.strokeStyle = rgba(pt.col, sel ? 0.95 : 0.35); ctx.fillStyle = rgba(pt.col, sel ? 0.16 : 0.04);
          ctx.beginPath();
          for (var k3 = 0; k3 <= 40; k3++) { var a4 = (k3 / 40) * TAU, q3 = cam(pt.x + Math.sin(a4) * 0.62, 0, pt.z + Math.cos(a4) * 0.62); k3 ? ctx.lineTo(q3[0], q3[1]) : ctx.moveTo(q3[0], q3[1]); }
          ctx.closePath(); ctx.fill(); ctx.stroke();
          if (sel) { ctx.strokeStyle = rgba(pt.col, 0.4); ctx.beginPath(); for (var k4 = 0; k4 <= 40; k4++) { var a5 = (k4 / 40) * TAU, rd = 0.85 + Math.sin(clock * 2) * 0.05, q4 = cam(pt.x + Math.sin(a5) * rd, 0, pt.z + Math.cos(a5) * rd); k4 ? ctx.lineTo(q4[0], q4[1]) : ctx.moveTo(q4[0], q4[1]); } ctx.stroke(); }
          /* the button floats over its pad */
          var bp = cam(pt.x, 0.95, pt.z), sc = Math.max(0.62, Math.min(1.12, 1.15 - (bp[2] - D) * 0.05));
          var depth = Math.max(0, Math.min(1, (bp[2] - (D - R)) / (2 * R)));
          if (pt.el) {
            pt.el.style.transform = "translate(" + bp[0].toFixed(1) + "px," + bp[1].toFixed(1) + "px) translate(-50%,-50%) scale(" + sc.toFixed(3) + ")";
            pt.el.style.opacity = (sel ? 1 : 1 - depth * 0.55).toFixed(2);
            pt.el.style.zIndex = Math.round((1 - depth) * 10) + (sel ? 20 : 0);
          }
          return;
        }
        n = it.n; var dim = active(n) ? 1 : 0.32, boost = active(n) ? 1 : 0, sp;
        if (n.kind === "workspace") {
          prism(n.x, n.z, n.w, n.h, 4, Math.PI / 4, rgba(mix(LT ? [244, 247, 255] : [30, 40, 70], COL.workspace, active(n) ? 0.35 : 0.08), 0.95 * (0.5 + dim / 2)), function (s) { return rgba(mix(LT ? [214, 224, 246] : [14, 20, 44], COL.workspace, (active(n) ? 0.22 : 0.05) * s), 0.94); }, rgba(COL.workspace, 0.55 * dim + 0.1), dim, n.lit);
          sp = cam(n.x, n.h, n.z);
        } else if (n.kind === "expert") sp = octa(n, dim, boost);
        else sp = orb(n, dim, boost);
        drawn.push({ n: n, x: sp[0], y: sp[1] });
      });

      /* surge: a ring of light leaves the hub when you sign in */
      var sg = now / 1000 - surgeT;
      if (sg >= 0 && sg < 1.4) {
        var o = cam(0, 0.05, 0); ctx.strokeStyle = rgba(rc, 0.8 * (1 - sg / 1.4)); ctx.lineWidth = 2.5;
        ctx.beginPath();
        for (var k5 = 0; k5 <= 64; k5++) { var a6 = (k5 / 64) * TAU, r6 = sg * 8, q6 = cam(Math.sin(a6) * r6, 0.05, Math.cos(a6) * r6); k5 ? ctx.lineTo(q6[0], q6[1]) : ctx.moveTo(q6[0], q6[1]); }
        ctx.stroke();
      }
      if (!reduced) requestAnimationFrame(frame);
    }

    /* ---------- portals (real buttons, positioned by the projection) ---------- */
    nav.innerHTML = "";
    portals.forEach(function (pt, i) {
      var b = document.createElement("button");
      b.type = "button"; b.className = "pt"; b.setAttribute("role", "radio"); b.dataset.r = pt.role;
      b.style.setProperty("--c", rgba(pt.col, 1)); b.style.setProperty("--cs", pt.col.join(","));
      b.innerHTML = '<span class="pt-dot">' + opt.icons[pt.role] + '</span><span class="pt-lbl">' + opt.labels[pt.role] + "</span>";
      b.addEventListener("click", function () { opt.onPick(pt.role); });
      nav.appendChild(b); pt.el = b;
    });
    nav.addEventListener("keydown", function (e) {
      var step = { ArrowRight: 1, ArrowDown: 1, ArrowLeft: -1, ArrowUp: -1 }[e.key], i = roles.indexOf(role);
      if (step) i = (i + step + roles.length) % roles.length; else if (e.key === "Home") i = 0; else if (e.key === "End") i = roles.length - 1; else return;
      e.preventDefault(); opt.onPick(roles[i]); portals[i].el.focus();
    });

    function setRole(r, instant) {
      var i = roles.indexOf(r); if (i < 0) return;
      role = r;
      /* turn the world so this portal faces the viewer, by the shortest way round */
      var target = portals[i].a, d = ((target - yawT + Math.PI) % TAU + TAU) % TAU - Math.PI;
      yawT = yawT + d; if (instant) yaw = yawT;
      portals.forEach(function (pt) {
        var on = pt.role === r; pt.el.setAttribute("aria-checked", on); pt.el.tabIndex = on ? 0 : -1; pt.el.classList.toggle("on", on);
      });
      root.style.setProperty("--c", rgba(ROLE_COL[r], 1)); root.style.setProperty("--cs", ROLE_COL[r].join(","));
      surgeT = -9;
      if (reduced) draw1();
    }
    function surge() { surgeT = performance.now() / 1000; if (reduced) draw1(); }
    function draw1() { requestAnimationFrame(function (t) { running = true; var was = reduced; frame(t); }); }

    /* ---------- pointer: parallax + hover labels ---------- */
    root.addEventListener("pointermove", function (e) {
      var r = root.getBoundingClientRect(), mx = (e.clientX - r.left) / r.width - 0.5, my = (e.clientY - r.top) / r.height - 0.5;
      if (!reduced) { pxT = mx * 0.22; pyT = -my * 0.1; }
      var best = null, bd = 18 * 18, X = e.clientX - r.left, Y = e.clientY - r.top;
      for (var i = 0; i < drawn.length; i++) { var d = drawn[i], dd = (d.x - X) * (d.x - X) + (d.y - Y) * (d.y - Y); if (dd < bd) { bd = dd; best = d; } }
      if (best) {
        var kinds = { workspace: "Workspace", expert: "Expert", service: "Service" };
        var t = (window.NX && NX.i18n && NX.i18n.t) ? NX.i18n.t : function (s) { return s; };
        var names = opt.names && opt.names[best.n.kind] ? t(opt.names[best.n.kind][best.n.i % opt.names[best.n.kind].length]) : "";
        tip.textContent = t(kinds[best.n.kind]) + (names ? " · " + names : "");
        tip.style.transform = "translate(" + best.x.toFixed(0) + "px," + (best.y - 16).toFixed(0) + "px) translate(-50%,-100%)";
        tip.classList.add("on");
      } else tip.classList.remove("on");
    });
    root.addEventListener("pointerleave", function () { pxT = pyT = 0; tip.classList.remove("on"); });

    new ResizeObserver(function () { resize(); if (reduced) draw1(); }).observe(root);
    new IntersectionObserver(function (es) {
      visible = es[0].isIntersecting; var was = running; running = visible && !document.hidden;
      if (running && !was) { last = performance.now(); requestAnimationFrame(frame); }
    }).observe(root);
    document.addEventListener("visibilitychange", function () { var was = running; running = visible && !document.hidden; if (running && !was) { last = performance.now(); requestAnimationFrame(frame); } });

    resize(); setRole(role, true);
    root.classList.add("ready");
    requestAnimationFrame(frame);
    return { setRole: setRole, surge: surge, _cam: cam };
  }
  (window.NX = window.NX || {}).LoginScene = { create: create };
})();
