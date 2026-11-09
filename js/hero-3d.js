/* ==========================================================
   NEXUS — hero-3d.js
   A real-time 3D coworking building, written against raw WebGL2 (no libraries, no external assets).
   Cut-away "dollhouse": ground floor (lobby · café · workshop), floor 1 (private offices · team table ·
   meeting room), floor 2 (hot desks · small meeting rooms · lounge), and a roof terrace with the NEXUS sign.
   Rendering: instanced meshes, sun shadow map (PCF), warm interior point lights, fresnel glass.
   Interaction: drag / pointer to orbit, zone chips fly the camera to a part of the building.
   API: NX.Hero3D.mount(root) -> { destroy }.
   ========================================================== */
(function () {
  "use strict";
  var NXr = (window.NX = window.NX || {});

  /* ---------- tiny math ---------- */
  function m4() { return new Float32Array(16); }
  function persp(f, a, n, fa) { var o = m4(), t = 1 / Math.tan(f / 2); o[0] = t / a; o[5] = t; o[10] = (fa + n) / (n - fa); o[11] = -1; o[14] = 2 * fa * n / (n - fa); return o; }
  /* perspective with a lens shift: (sx, sy) move the picture by that fraction of the screen (NDC) without moving the camera */
  function perspS(f, a, n, fa, sx, sy) { var o = persp(f, a, n, fa); o[8] = -(sx || 0); o[9] = -(sy || 0); return o; }
  function ortho(l, r, b, t, n, f) { var o = m4(); o[0] = 2 / (r - l); o[5] = 2 / (t - b); o[10] = -2 / (f - n); o[12] = -(r + l) / (r - l); o[13] = -(t + b) / (t - b); o[14] = -(f + n) / (f - n); o[15] = 1; return o; }
  function sub(a, b) { return [a[0] - b[0], a[1] - b[1], a[2] - b[2]]; }
  function norm(a) { var l = Math.hypot(a[0], a[1], a[2]) || 1; return [a[0] / l, a[1] / l, a[2] / l]; }
  function cross(a, b) { return [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]]; }
  function dot(a, b) { return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]; }
  function look(e, c, u) {
    var z = norm(sub(e, c)), x = norm(cross(u, z)), y = cross(z, x), o = m4();
    o[0] = x[0]; o[1] = y[0]; o[2] = z[0]; o[4] = x[1]; o[5] = y[1]; o[6] = z[1]; o[8] = x[2]; o[9] = y[2]; o[10] = z[2];
    o[12] = -dot(x, e); o[13] = -dot(y, e); o[14] = -dot(z, e); o[15] = 1; return o;
  }
  function mul(a, b) { var o = m4(); for (var i = 0; i < 4; i++) for (var j = 0; j < 4; j++) { var s = 0; for (var k = 0; k < 4; k++) s += a[k * 4 + j] * b[i * 4 + k]; o[i * 4 + j] = s; } return o; }
  function hex(h) { var n = parseInt(h.slice(1), 16); return [Math.pow(((n >> 16) & 255) / 255, 2.2), Math.pow(((n >> 8) & 255) / 255, 2.2), Math.pow((n & 255) / 255, 2.2)]; }
  function lerp(a, b, t) { return a + (b - a) * t; }

  /* ---------- primitive meshes ---------- */
  function cubeMesh() {
    var P = [], N = [], I = [], f = [[[1, 0, 0], [0, 1, 0], [0, 0, 1]], [[-1, 0, 0], [0, 0, 1], [0, 1, 0]], [[0, 1, 0], [0, 0, 1], [1, 0, 0]], [[0, -1, 0], [1, 0, 0], [0, 0, 1]], [[0, 0, 1], [1, 0, 0], [0, 1, 0]], [[0, 0, -1], [0, 1, 0], [1, 0, 0]]];
    f.forEach(function (q, i) {
      var n = q[0], u = q[1], v = q[2], b = i * 4;
      [[-1, -1], [1, -1], [1, 1], [-1, 1]].forEach(function (c) {
        P.push(n[0] * .5 + u[0] * c[0] * .5 + v[0] * c[1] * .5, n[1] * .5 + u[1] * c[0] * .5 + v[1] * c[1] * .5, n[2] * .5 + u[2] * c[0] * .5 + v[2] * c[1] * .5); N.push(n[0], n[1], n[2]);
      });
      I.push(b, b + 1, b + 2, b, b + 2, b + 3);
    });
    return { p: P, n: N, i: I };
  }
  function cylMesh(seg) {
    var P = [], N = [], I = [], k;
    for (k = 0; k <= seg; k++) { var a = k / seg * Math.PI * 2, c = Math.cos(a) * .5, s = Math.sin(a) * .5; P.push(c, -.5, s, c, .5, s); N.push(c * 2, 0, s * 2, c * 2, 0, s * 2); if (k < seg) { var b = k * 2; I.push(b, b + 1, b + 3, b, b + 3, b + 2); } }
    var base = P.length / 3; P.push(0, .5, 0); N.push(0, 1, 0);
    for (k = 0; k <= seg; k++) { var a2 = k / seg * Math.PI * 2; P.push(Math.cos(a2) * .5, .5, Math.sin(a2) * .5); N.push(0, 1, 0); if (k < seg) I.push(base, base + 1 + k + 1, base + 1 + k); }
    var b2 = P.length / 3; P.push(0, -.5, 0); N.push(0, -1, 0);
    for (k = 0; k <= seg; k++) { var a3 = k / seg * Math.PI * 2; P.push(Math.cos(a3) * .5, -.5, Math.sin(a3) * .5); N.push(0, -1, 0); if (k < seg) I.push(b2, b2 + 1 + k, b2 + 1 + k + 1); }
    return { p: P, n: N, i: I };
  }
  function sphMesh(a, b) {
    var P = [], N = [], I = [];
    for (var y = 0; y <= b; y++) for (var x = 0; x <= a; x++) { var th = y / b * Math.PI, ph = x / a * Math.PI * 2, nx = Math.sin(th) * Math.cos(ph), ny = Math.cos(th), nz = Math.sin(th) * Math.sin(ph); P.push(nx * .5, ny * .5, nz * .5); N.push(nx, ny, nz); }
    for (var y2 = 0; y2 < b; y2++) for (var x2 = 0; x2 < a; x2++) { var i0 = y2 * (a + 1) + x2, i1 = i0 + a + 1; I.push(i0, i1, i0 + 1, i1, i1 + 1, i0 + 1); }
    return { p: P, n: N, i: I };
  }

  /* ---------- the building (data only) ---------- */
  var C = {
    wall: hex("#e7e4f6"), wall2: hex("#cfcce8"), dark: hex("#141935"), dark2: hex("#222850"), wood: hex("#c99b69"), wood2: hex("#9b6f48"), floor: hex("#a98260"),
    floorL: hex("#d9d4ec"), violet: hex("#7c5cff"), violetD: hex("#4b36b8"), cyan: hex("#36dff2"), mint: hex("#34d6a0"), amber: hex("#ffc24b"), pink: hex("#ff7fb0"),
    green: hex("#2fa36b"), green2: hex("#1f7d52"), pot: hex("#262b55"), sofa: hex("#5a45c9"), sofa2: hex("#39407a"), white: hex("#f6f5ff"), steel: hex("#8f95b8"), skin: hex("#e3b08c"), skin2: hex("#a9704f"),
    ground: hex("#0d1030"), path: hex("#1c2147"), screen: hex("#5ee8ff")
  };
  function build() {
    var S = { cube: { o: [], g: [] }, cyl: { o: [], g: [] }, sph: { o: [], g: [] } }, zones = [], lights = [];
    function add(mesh, pass, cx, cy, cz, w, h, d, col, o) {
      o = o || {};
      S[mesh][pass].push(cx, cy, cz, w, h, d, o.rx || 0, o.ry || 0, o.rz || 0, col[0], col[1], col[2], o.e || 0, o.g || 0, o.ph || 0, o.a || 0);
    }
    function B(cx, cy, cz, w, h, d, col, o) { add("cube", "o", cx, cy, cz, w, h, d, col, o); }
    function Bc(x0, y0, z0, x1, y1, z1, col, o) { B((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2, x1 - x0, y1 - y0, z1 - z0, col, o); }
    function G(x0, y0, z0, x1, y1, z1, tint, g) { add("cube", "g", (x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2, x1 - x0, y1 - y0, z1 - z0, tint || C.cyan, { g: g || 1 }); }
    function Cy(cx, cy, cz, r, h, col, o) { add("cyl", "o", cx, cy, cz, r * 2, h, r * 2, col, o); }
    function Sp(cx, cy, cz, r, col, o) { add("sph", "o", cx, cy, cz, r * 2, r * 2, r * 2, col, o); }
    function light(x, y, z, c, k) { lights.push([x, y, z, c[0] * k * 1.5, c[1] * k * 1.5, c[2] * k * 1.5]); }

    var F = [0, 3.7, 7.4], X0 = -10, X1 = 10, Z0 = -5.5, Z1 = 5.5, H = 3.4;

    /* ground & surroundings */
    add("cube", "g", 0, -0.45, 2, 120, 0.3, 90, C.ground, { g: 2 });
    Bc(-14, -0.3, 6.6, 14, -0.28, 8.4, C.path);
    Bc(-3, -0.3, 5.5, 3, -0.27, 6.6, C.path);
    for (var i = -2; i <= 2; i += 1) { Bc(i * 5 - 0.08, -0.26, 7.3, i * 5 + 0.08, -0.25, 7.5, C.violet, { e: 1.2 }); }
    /* plinth & structure */
    Bc(X0 - 0.4, -0.3, Z0 - 0.3, X1 + 0.4, 0, Z1 + 0.5, C.dark2);
    F.forEach(function (fy, fi) {
      /* slab (floor) — wood on floors, lighter in lobby */
      Bc(X0, fy - 0.3, Z0, X1, fy, Z1, fi === 0 ? C.floorL : C.floor);
      Bc(X0 - 0.2, fy - 0.34, Z1, X1 + 0.2, fy - 0.0, Z1 + 0.25, C.dark2);
      Bc(X0 - 0.2, fy - 0.12, Z1 + 0.25, X1 + 0.2, fy - 0.04, Z1 + 0.3, fi % 2 ? C.cyan : C.violet, { e: 1.6 }); /* brand light line on every slab edge */
      /* side + back walls (opaque cut-away shell) */
      Bc(X0 - 0.3, fy, Z0 - 0.3, X0, fy + H, Z1, C.wall2);
      Bc(X1, fy, Z0 - 0.3, X1 + 0.3, fy + H, Z1, C.wall2);
      Bc(X0, fy, Z0 - 0.3, X1, fy + H, Z0, C.wall);
      /* ceiling strip lights */
      for (var cx = -7.5; cx <= 7.6; cx += 5) Bc(cx - 1.2, fy + H - 0.05, -0.3, cx + 1.2, fy + H, 0.3, C.white, { e: 1.4 });
    });
    /* roof slab */
    var RY = F[2] + H;
    Bc(X0 - 0.4, RY, Z0 - 0.4, X1 + 0.4, RY + 0.35, Z1 + 0.4, C.dark2);
    Bc(X0 - 0.4, RY + 0.12, Z1 + 0.4, X1 + 0.4, RY + 0.2, Z1 + 0.45, C.violet, { e: 1.8 });
    /* columns + front glass facade */
    [-10, -3.3, 3.3, 10].forEach(function (x) { Bc(x - 0.14, 0, Z1 - 0.14, x + 0.14, RY, Z1 + 0.14, C.dark); });
    F.forEach(function (fy) { G(X0, fy, Z1 + 0.05, X1, fy + H, Z1 + 0.08, C.cyan, 1); });

    /* ---------- helpers: furniture ---------- */
    function desk(x, y, z, w, d, ry, top) { var c = Math.cos(ry || 0), s = Math.sin(ry || 0); B(x, y + 0.74, z, w, 0.06, d, top || C.wood, { ry: ry }); [[-1, -1], [1, -1], [1, 1], [-1, 1]].forEach(function (q) { var lx = q[0] * (w / 2 - 0.08), lz = q[1] * (d / 2 - 0.08); B(x + lx * c + lz * s, y + 0.37, z - lx * s + lz * c, 0.05, 0.74, 0.05, C.dark, { ry: ry }); }); }
    var CHS = [], LAPS = [];
    function chair(x, y, z, ry, col) { CHS.push([x, y, z, ry]); var c = Math.cos(ry), s = Math.sin(ry); B(x, y + 0.46, z, 0.48, 0.08, 0.48, col || C.dark2, { ry: ry }); B(x - s * 0.22, y + 0.78, z - c * 0.22, 0.48, 0.55, 0.07, col || C.dark2, { ry: ry }); Cy(x, y + 0.22, z, 0.04, 0.44, C.steel); B(x, y + 0.03, z, 0.5, 0.04, 0.05, C.steel, { ry: ry }); B(x, y + 0.03, z, 0.05, 0.04, 0.5, C.steel, { ry: ry }); }
    function monitor(x, y, z, ry, on) { var s = Math.sin(ry || 0), c = Math.cos(ry || 0); B(x, y + 0.77, z, 0.12, 0.04, 0.1, C.dark); B(x, y + 1.02, z, 0.62, 0.36, 0.03, C.dark, { ry: ry }); B(x + s * 0.02, y + 1.02, z + c * 0.02, 0.56, 0.31, 0.02, on || C.screen, { ry: ry, e: 0.9, ph: x * 3 + z }); }
    function drawLaptop(x, y, z, ry) { var s = Math.sin(ry), c = Math.cos(ry); B(x, y + 0.78, z, 0.32, 0.02, 0.22, C.steel, { ry: ry }); B(x - s * 0.1, y + 0.9, z - c * 0.1, 0.32, 0.2, 0.015, C.screen, { ry: ry, rx: -0.2, e: 0.9, ph: x + z * 2 }); }
    /* laptops are placed first and turned later so every screen faces the person who sits at it */
    function laptop(x, y, z, ry) { LAPS.push([x, y, z, ry]); }
    function placeLaptops() {
      LAPS.forEach(function (L) {
        var near = CHS.filter(function (c) { return Math.abs(c[1] - L[1]) < 0.5 && Math.hypot(c[0] - L[0], c[2] - L[2]) < 1.9; })
          .sort(function (a, b) { return Math.hypot(a[0] - L[0], a[2] - L[2]) - Math.hypot(b[0] - L[0], b[2] - L[2]); });
        if (!near.length) { drawLaptop(L[0], L[1], L[2], L[3]); return; }
        var c1 = near[0], d1 = Math.hypot(c1[0] - L[0], c1[2] - L[2]), c2 = near.filter(function (c) { return c !== c1 && Math.hypot(c[0] - L[0], c[2] - L[2]) < d1 + 0.45 && Math.cos(c[3] - c1[3]) < -0.5; })[0];
        var users = c2 ? [c1, c2] : [c1];
        users.forEach(function (u) {
          var dx = u[0] - L[0], dz = u[2] - L[2], d = Math.hypot(dx, dz) || 1, k = c2 ? 0.3 : 0;
          drawLaptop(L[0] + dx / d * k, L[1], L[2] + dz / d * k, u[3] + Math.PI);
        });
      });
    }
    function lampDesk(x, y, z, col) { Cy(x, y + 0.78, z, 0.07, 0.03, C.dark); B(x, y + 0.98, z, 0.02, 0.4, 0.02, C.dark); B(x + 0.08, y + 1.18, z, 0.18, 0.04, 0.08, col || C.amber, { e: 1.6 }); }
    function plant(x, y, z, s, o) {
      s = s || 1; Cy(x, y + 0.22 * s, z, 0.24 * s, 0.44 * s, C.pot); Cy(x, y + 0.46 * s, z, 0.27 * s, 0.05 * s, C.dark2);
      [[0, 0.85, 0, 0.34, 0], [0.12, 1.12, -0.05, 0.26, 1], [-0.14, 1.0, 0.1, 0.24, 0], [0.1, 0.72, 0.14, 0.22, 1], [-0.1, 0.7, -0.12, 0.2, 1]].forEach(function (q, i) {
        if (o === "s" && i > 2) return;
        add("sph", "o", x + q[0] * s, y + q[1] * s, z + q[2] * s, q[3] * s * 1.2, q[3] * s * 1.05, q[3] * s * 1.2, q[4] ? C.green2 : C.green, { a: 2, ph: x + z + i });
      });
    }
    /* trees: tapered trunk with roots, clustered canopies of several greens; round, olive, pine and cypress kinds */
    var TG = [C.green, C.green2, hex("#3fb877"), hex("#287f52")], OLV = [hex("#8da67b"), hex("#6f8c63"), hex("#a3b78e")], BARK = hex("#6d4b33");
    function tree(x, y, z, s, kind) {
      kind = kind || "round"; var r = function (i) { return ((Math.sin(x * 12.9 + z * 78.2 + i * 37.7) * 43758.5) % 1 + 1) % 1; };
      var mk = function (cx, cy, cz, w, h, d, col) { add("sph", "o", x + cx * s, y + cy * s, z + cz * s, w * s, h * s, d * s, col, { a: 2, ph: x + cx + z }); };
      Cy(x, y + 0.12 * s, z, 0.5 * s, 0.24 * s, BARK);                                        /* root flare */
      if (kind === "cypress") {
        Cy(x, y + 0.5 * s, z, 0.18 * s, 1.0 * s, BARK);
        [[0, 1.9, 0, 1.0, 2.2, 1.0, 0], [0, 3.2, 0, 0.85, 1.6, 0.85, 1], [0, 4.2, 0, 0.55, 1.2, 0.55, 3]].forEach(function (q) { mk(q[0], q[1], q[2], q[3], q[4], q[5], TG[q[6]]); });
        return;
      }
      if (kind === "pine") {
        Cy(x, y + 0.9 * s, z, 0.2 * s, 1.8 * s, BARK);
        [[1.7, 1.9, 0], [2.4, 1.55, 1], [3.05, 1.2, 3], [3.6, 0.85, 0], [4.05, 0.5, 2]].forEach(function (q) { mk(0, q[0], 0, q[1], 0.75, q[1], TG[q[2]]); });
        return;
      }
      /* round / olive: leaning trunk, thicker below, then a cluster of canopy blobs */
      Cy(x, y + 0.6 * s, z, 0.3 * s, 1.2 * s, BARK); Cy(x + 0.04 * s, y + 1.6 * s, z, 0.2 * s, 1.1 * s, BARK);
      [-1, 1].forEach(function (k) { add("cyl", "o", x + 0.28 * k * s, y + 2.15 * s, z + 0.05 * s, 0.09 * s, 0.9 * s, 0.09 * s, BARK, { rz: -0.7 * k }); });
      var pal = kind === "olive" ? OLV : TG, n = 8;
      for (var i = 0; i < n; i++) {
        var ang = i / n * 6.283 + r(i) * 0.6, rad = i ? 0.7 + r(i + 9) * 0.35 : 0, hh = 2.7 + (i % 3) * 0.32 + (i ? 0 : 0.5), w = 1.15 - (i % 3) * 0.14 + r(i + 3) * 0.2;
        mk(Math.cos(ang) * rad, hh, Math.sin(ang) * rad, w * 1.15, w * 0.95, w * 1.1, pal[(i + (r(i) > 0.5 ? 1 : 0)) % pal.length]);
      }
      mk(0, 3.35, 0, 1.1, 0.9, 1.1, pal[2 % pal.length]);
    }
    function shrub(x, y, z, s, col) { col = col || C.green2; var q = [[0, 0.28, 0, 0.62], [0.36, 0.22, 0.05, 0.46], [-0.34, 0.2, 0.1, 0.44], [0.05, 0.42, -0.1, 0.4]]; q.forEach(function (c, i) { add("sph", "o", x + c[0] * s, y + c[1] * s, z + c[2] * s, c[3] * s * 1.15, c[3] * s * 0.9, c[3] * s * 1.1, i % 2 ? TG[0] : col, { a: 2, ph: x + i }); }); }
    function flowers(x, y, z, n, cols) { for (var i = 0; i < n; i++) Sp(x + (i % 4) * 0.22 - 0.33, y + 0.5 + (i % 2) * 0.05, z + Math.floor(i / 4) * 0.2 - 0.1, 0.07, cols[i % cols.length], { a: 2, ph: i + x }); }
    function sofa(x, y, z, ry, w, col) { var s = Math.sin(ry), c = Math.cos(ry); B(x, y + 0.25, z, w, 0.5, 0.9, col, { ry: ry }); B(x - s * 0.4, y + 0.65, z - c * 0.4, w, 0.5, 0.2, col, { ry: ry }); B(x + c * (w / 2 - 0.1), y + 0.45, z - s * (w / 2 - 0.1), 0.2, 0.55, 0.9, col, { ry: ry }); B(x - c * (w / 2 - 0.1), y + 0.45, z + s * (w / 2 - 0.1), 0.2, 0.55, 0.9, col, { ry: ry }); }
    /* people: natural proportions built from ellipsoids and tapered limbs (head, ears, nose, eyes, brows, lips, hair styles, headscarf, sleeves, hands, shoes) */
    /* people drawn exactly like the booking map: blocky body, round head, hair dome, optional headphones.
       They lean, breathe, type, gesture and glance around (animation modes 5 idle · 6 typing · 7 head). */
    var SKINS = [hex("#f2c9a0"), hex("#d9a577"), hex("#b98055"), hex("#8d5a3b")], HAIRS = [hex("#2a2438"), hex("#4a3426"), hex("#8a5a2b"), hex("#c9a14a"), hex("#1b1b24")];
    var SHIRTS = [hex("#4F8DF7"), hex("#F2A93B"), hex("#E8618C"), hex("#3FB6A8"), hex("#8A7CF0"), hex("#E5604D"), hex("#5BA55B")], PANTS = [hex("#5c629a"), hex("#343a60"), hex("#4a5078")], SHOE = hex("#1f2142"), PHONE = hex("#7c5cff");
    /* only a handful of people (by their id) so the building feels calm and every figure can be read clearly */
    var KEEP = [1, 2, 5, 8, 11, 13, 20, 22, 24, 26, 31, 34, 41, 43, 50, 60, 62];
    function figure(x, y, z, ry, shirt, seated, ph, walk) {
      if (!walk && KEEP.indexOf(ph) < 0) return;
      var s = Math.sin(ry), c = Math.cos(ry), seed = Math.abs(x * 13 + z * 7 + (ph || 0) * 3), n = Math.floor(seed);
      var top = SHIRTS[(n + 1) % SHIRTS.length], bot = PANTS[n % PANTS.length], skin = SKINS[(n * 3 + 2) % SKINS.length], hair = HAIRS[(n * 7 + 3) % HAIRS.length], phones = seated && n % 3 === 0;
      var P = ph || 0, lean = seated ? 0.14 : 0.03, talk = !seated && P % 2 === 0;
      var BODY = walk ? { a: 3, ph: P } : { a: 5, ph: P }, HEAD = walk ? { a: 3, ph: P } : { a: 7, ph: P }, ARM = walk ? { a: 3, ph: P } : { a: seated ? 6 : 5, ph: P }, LO = walk ? { a: 3, ph: P } : {};
      var H = seated ? 0.56 : 0.9;
      function put(kind, f, sd, uy, w, h, d, col, an, ex) {
        var o = { ry: ry }; for (var k in an) o[k] = an[k]; for (var k2 in ex) o[k2] = ex[k2];
        if (an !== LO && uy > H + 0.05) f += lean * (uy - H - 0.05);          /* upper body leans forward */
        add(kind, "o", x + s * f + c * sd, y + uy, z + c * f - s * sd, w, h, d, col, o);
      }
      [-1, 1].forEach(function (k) {
        var sd = 0.11 * k;
        if (seated) {
          put("cube", 0.28, sd, H - 0.02, 0.13, 0.13, 0.5, bot, LO);                    /* thigh */
          put("cube", 0.5, sd, 0.27, 0.12, 0.5, 0.12, bot, LO);                         /* shin */
          put("cube", 0.56, sd, 0.03, 0.13, 0.06, 0.22, SHOE, LO);                      /* shoe */
        } else {
          put("cube", 0, sd, 0.45, 0.14, 0.9, 0.14, bot, LO);
          put("cube", 0.04, sd, 0.03, 0.14, 0.06, 0.26, SHOE, LO);
        }
      });
      put("cube", 0, 0, H + 0.28, 0.4, 0.56, 0.22, top, BODY);                          /* torso */
      [-1, 1].forEach(function (k) {
        if (seated) {                                                                      /* upper arm down, elbow bent, forearm + hand on the keyboard */
          put("cube", 0.02, 0.24 * k, H + 0.34, 0.09, 0.3, 0.09, top, BODY);
          put("cube", 0.2, 0.2 * k, H + 0.24, 0.08, 0.08, 0.36, top, ARM);
          put("cube", 0.43, 0.19 * k, H + 0.23, 0.08, 0.04, 0.1, skin, ARM);
        } else if (talk && k === 1) {
          put("cube", 0.02, 0.24 * k, H + 0.34, 0.09, 0.3, 0.09, top, BODY);              /* one arm bent forward, speaking */
          put("cube", 0.19, 0.22 * k, H + 0.24, 0.08, 0.08, 0.34, top, ARM);
          put("cube", 0.4, 0.22 * k, H + 0.24, 0.08, 0.08, 0.1, skin, ARM);
        } else {
          put("cube", 0, 0.25 * k, H + 0.29, 0.09, 0.54, 0.09, top, ARM);                /* arm hanging, hand at the end */
          put("cube", 0, 0.25 * k, H - 0.02, 0.08, 0.1, 0.08, skin, ARM);
        }
      });
      put("cube", 0, 0, H + 0.59, 0.12, 0.1, 0.12, skin, BODY);                         /* neck */
      var hy = H + 0.78;
      put("sph", 0, 0, hy, 0.3, 0.3, 0.3, skin, HEAD);                                  /* round head, no face */
      put("sph", -0.035, 0, hy + 0.02, 0.34, 0.34, 0.34, hair, HEAD);                    /* hair: covers the top, sides and back; the face stays open at the front */
      if (phones) {
        [-1, 1].forEach(function (k) { put("cyl", 0, 0.158 * k, hy - 0.01, 0.12, 0.05, 0.12, PHONE, HEAD, { rz: 1.5708 }); put("cube", 0, 0.14 * k, hy + 0.1, 0.02, 0.2, 0.03, hex("#1e1e3c"), HEAD); });
      }
    }
    function person(x, y, z, ry, shirt, seated, ph) { figure(x, y, z, ry, shirt, seated, ph, false); }
    function walker(x, z, shirt, ph) { figure(x, 0, z, 1.57, shirt, false, ph, true); }
    function pendant(x, y, z, col) { B(x, y + 0.6, z, 0.015, 1.2, 0.015, C.dark); Sp(x, y, z, 0.18, col || C.amber, { e: 1.8 }); }
    function glassBox(x0, y0, z0, x1, y1, z1, tint, doorSide) { /* thin glass walls with dark frames */
      var t = 0.05;
      G(x0, y0, z0, x1, y1, z0 + t, tint); G(x0, y0, z1 - t, x1, y1, z1, tint); G(x0, y0, z0, x0 + t, y1, z1, tint); G(x1 - t, y0, z0, x1, y1, z1, tint);
      [[x0, z0], [x1, z0], [x0, z1], [x1, z1]].forEach(function (p) { Bc(p[0] - 0.04, y0, p[1] - 0.04, p[0] + 0.04, y1, p[1] + 0.04, C.dark); });
      Bc(x0, y1 - 0.06, z0, x1, y1, z0 + 0.06, C.dark); Bc(x0, y1 - 0.06, z1 - 0.06, x1, y1, z1, C.dark);
    }
    var FONT = { A: "01110 10001 10001 11111 10001 10001 10001", B: "11110 10001 10001 11110 10001 10001 11110", C: "01111 10000 10000 10000 10000 10000 01111", D: "11110 10001 10001 10001 10001 10001 11110", E: "11111 10000 10000 11110 10000 10000 11111", F: "11111 10000 10000 11110 10000 10000 10000", G: "01111 10000 10000 10011 10001 10001 01111", H: "10001 10001 10001 11111 10001 10001 10001", I: "11111 00100 00100 00100 00100 00100 11111", K: "10001 10010 10100 11000 10100 10010 10001", L: "10000 10000 10000 10000 10000 10000 11111", M: "10001 11011 10101 10101 10001 10001 10001", N: "10001 11001 10101 10011 10001 10001 10001", O: "01110 10001 10001 10001 10001 10001 01110", P: "11110 10001 10001 11110 10000 10000 10000", R: "11110 10001 10001 11110 10100 10010 10001", S: "01111 10000 10000 01110 00001 00001 11110", T: "11111 00100 00100 00100 00100 00100 00100", U: "10001 10001 10001 10001 10001 10001 01110", V: "10001 10001 10001 10001 10001 01010 00100", W: "10001 10001 10001 10101 10101 11011 10001", X: "10001 10001 01010 00100 01010 10001 10001", Y: "10001 10001 01010 00100 00100 00100 00100" };
    /* glowing pixel-letter sign facing +z; cx = centre x, by = bottom y, p = pixel size, d = depth, cols = colour per letter (array or single) */
    function text(str, cx, by, z, p, d, cols, e, back) {
      var n = str.length, w = n * 6 * p - p, x0 = cx - w / 2;
      if (back) Bc(x0 - p * 1.5, by - p * 1.2, z - d * 0.5 - 0.03, x0 + w + p * 1.5, by + 7 * p + p * 1.2, z - d * 0.5 - 0.005, C.dark);
      for (var i = 0; i < n; i++) {
        var g = FONT[str[i]]; if (!g) continue;
        var rows = g.split(" "), col = Array.isArray(cols) ? cols[i % cols.length] : cols;
        for (var r = 0; r < 7; r++) {
          var row = rows[r], c = 0;
          while (c < 5) {
            if (row[c] === "1") { var c0 = c; while (c < 5 && row[c] === "1") c++; B(x0 + i * 6 * p + (c0 + c) / 2 * p, by + (6 - r) * p + p / 2, z, (c - c0) * p, p, d, col, { e: e || 1.6 }); } else c++;
          }
        }
      }
    }
    function sign(x, y, z, w, h, col) { B(x, y, z, w, h, 0.06, col, { e: 1.6 }); }

    /* ================= GROUND FLOOR ================= */
    var y0 = F[0];
    /* lobby (left): reception, sofas, plants, NEXUS wall logo */
    B(-8.3, y0 + 0.55, -3.4, 3.4, 1.1, 0.9, C.dark2); B(-8.3, y0 + 1.12, -3.4, 3.5, 0.06, 1.0, C.wood); B(-8.3, y0 + 0.55, -2.93, 3.3, 0.9, 0.04, C.violet, { e: 1.4 });
    monitor(-8.8, y0 + 0.36, -3.5, 0, C.screen); person(-8.4, y0, -4.4, 0, C.violet, false, 1);
    sofa(-6.6, y0, 1.8, 0, 3, C.sofa); sofa(-8.9, y0, 2.6, Math.PI / 2, 2.4, C.sofa2); B(-7.2, y0 + 0.2, 2.8, 1.5, 0.05, 0.9, C.wood2); B(-7.2, y0 + 0.18, 2.8, 1.2, 0.36, 0.7, C.dark);
    plant(-9.4, y0, 4.6, 1.5); plant(-4.1, y0, -4.8, 1.3); plant(-4.1, y0, 3.8, 1);
    person(-7.4, y0, 0.6, 2.6, C.cyan, false, 2); person(-6.2, y0, 0.9, -2.5, C.amber, false, 3);
    text("NEXUS", -6.8, y0 + 2.2, Z0 + 0.1, 0.09, 0.06, [C.violet, C.white, C.cyan, C.white, C.violet], 1.5, true);
    light(-7.5, y0 + 3.0, 0, [1, 0.7, 0.42], 1.7);
    /* partition lobby | café */
    G(-3.5, y0, Z0, -3.45, y0 + H, 1.5, C.cyan);
    /* café: counter + stools + pendants */
    B(-0.2, y0 + 0.55, -3.6, 4.6, 1.1, 0.9, C.dark2); B(-0.2, y0 + 1.12, -3.6, 4.7, 0.06, 1.0, C.wood); B(-0.2, y0 + 0.55, -3.13, 4.4, 0.9, 0.04, C.cyan, { e: 1.0 });
    for (var s = -2; s <= 2; s++) { Cy(-0.2 + s * 1.0, y0 + 0.7, -2.6, 0.19, 0.05, C.violet); Cy(-0.2 + s * 1.0, y0 + 0.35, -2.6, 0.03, 0.7, C.steel); Cy(-0.2 + s * 1.0, y0 + 0.3, -2.6, 0.2, 0.03, C.steel); }
    person(-1.2, y0, -4.4, 0, C.amber, false, 4); person(-1.2, y0 + 0.2, -2.6, 3.14, C.pink, true, 5);
    B(-2.4, y0 + 2.2, Z0 + 0.04, 1.6, 0.9, 0.06, C.amber, { e: 0.5 }); B(1.9, y0 + 2.2, Z0 + 0.04, 1.2, 0.9, 0.06, C.violet, { e: 0.5 });
    desk(0, y0, 1.8, 1.3, 0.8, 0, C.wood); chair(-0.9, y0, 1.8, -Math.PI / 2, C.violetD); chair(0.9, y0, 1.8, Math.PI / 2, C.violetD); person(-0.9, y0, 1.8, -Math.PI / 2, C.mint, true, 6);
    desk(1.8, y0, 3.6, 1.0, 0.8, 0, C.wood); chair(1.8, y0, 4.3, Math.PI, C.violetD);
    pendant(-1.5, y0 + 2.7, -1.5, C.amber); pendant(0.5, y0 + 2.7, -1.5, C.amber); pendant(2.2, y0 + 2.7, -1.5, C.amber); plant(2.6, y0, -4.6, 1.2);
    light(-0.5, y0 + 2.6, -0.5, [1, 0.72, 0.4], 1.7);
    /* services: coffee machine + printer on the counter, IT technician, cleaning trolley */
    B(-1.7, y0 + 1.42, -3.7, 0.5, 0.56, 0.4, C.dark); B(-1.7, y0 + 1.3, -3.48, 0.3, 0.06, 0.04, C.amber, { e: 1.8 });
    B(1.4, y0 + 1.27, -3.6, 0.62, 0.22, 0.46, C.white); B(1.4, y0 + 1.4, -3.6, 0.5, 0.03, 0.34, C.cyan, { e: 1.2 }); B(1.4, y0 + 1.16, -3.34, 0.4, 0.02, 0.1, C.white);
    person(0.9, y0, 0.2, 3.14, C.mint, false, 80); B(1.3, y0 + 0.14, 0.45, 0.4, 0.28, 0.2, C.amber);
    B(2.2, y0 + 0.5, 0.9, 0.7, 0.5, 0.45, C.cyan); B(2.2, y0 + 1.0, 0.7, 0.04, 0.7, 0.04, C.steel); Cy(2.5, y0 + 0.9, 1.0, 0.14, 0.26, C.violet); B(1.95, y0 + 1.05, 0.9, 0.05, 1.1, 0.05, C.wood2, { rz: 0.15 });
    G(3, y0, Z0, 3.05, y0 + H, 1.5, C.cyan);
    zones.push({ id: "services", pos: [0, 1.9, 0], zoom: 0.55 });
    /* workshop (right): two long tables, laptops, people, wall screen */
    desk(6.6, y0, -1.8, 4.4, 1.2, 0, C.wood); desk(6.6, y0, 2.2, 4.4, 1.2, 0, C.wood);
    [-1.6, 0, 1.6].forEach(function (dx, k) {
      chair(6.6 + dx, y0, -0.7, Math.PI, C.dark2); chair(6.6 + dx, y0, -2.9, 0, C.dark2); laptop(6.6 + dx, y0, -1.8, 0); laptop(6.6 + dx, y0, 2.2, Math.PI);
      chair(6.6 + dx, y0, 3.3, Math.PI, C.violetD); chair(6.6 + dx, y0, 1.1, 0, C.violetD);
    });
    person(5.0, y0, -2.9, 0, C.violet, true, 7); person(8.2, y0, -0.7, Math.PI, C.cyan, true, 8); person(6.6, y0, 1.1, 0, C.pink, true, 9); person(8.2, y0, 3.3, Math.PI, C.amber, true, 10);
    B(6.6, y0 + 2.1, Z0 + 0.05, 4.6, 1.8, 0.05, C.dark); B(6.6, y0 + 2.1, Z0 + 0.09, 4.4, 1.6, 0.03, C.violetD, { e: 0.7 });
    B(5.4, y0 + 2.2, Z0 + 0.12, 1.4, 0.1, 0.02, C.cyan, { e: 1.5 }); B(5.8, y0 + 1.9, Z0 + 0.12, 2.2, 0.1, 0.02, C.white, { e: 1.0 }); B(7.4, y0 + 2.4, Z0 + 0.12, 1.2, 0.5, 0.02, C.mint, { e: 1.2 });
    pendant(5.2, y0 + 2.75, 0, C.cyan); pendant(8.0, y0 + 2.75, 0, C.cyan); plant(9.5, y0, -4.8, 1.4); plant(9.5, y0, 4.8, 1.1);
    light(6.6, y0 + 2.8, 0.2, [0.7, 0.85, 1], 1.6);
    zones.push({ id: "lobby", pos: [-1, 1.9, 0], zoom: 0.55, y: 1.9 });

    /* ================= FLOOR 1 ================= */
    var y1 = F[1];
    /* individual private offices: 2 x 2 glass pods */
    var pods = [[-10, -5.5, -5.5, 0], [-5.5, -1, -5.5, 0], [-10, -5.5, 0, 5.5], [-5.5, -1, 0, 5.5]];
    pods.forEach(function (p, k) {
      var x0 = p[0], x1 = p[1], z0 = p[2], z1 = p[3], cx = (x0 + x1) / 2, cz = (z0 + z1) / 2, front = z0 > 0;
      var tint = k % 2 ? C.violet : C.cyan;
      if (k === 1) glassBox(x0 + (k === 1 ? 0 : 0), y1, z0, x1, y1 + 2.6, z1 - 0.01, tint); else glassBox(x0, y1, z0, x1, y1 + 2.6, z1, tint);
      B(cx, y1 + 0.02, cz, x1 - x0 - 0.4, 0.03, z1 - z0 - 0.4, k % 2 ? C.violetD : C.wall2); /* rug */
      var deskZ = front ? z1 - 1.0 : z0 + 1.0, face = front ? 0 : Math.PI;
      desk(cx, y1, deskZ, 1.7, 0.8, 0, C.wood); monitor(cx - 0.2, y1, deskZ, 0, C.screen); laptop(cx + 0.55, y1, deskZ, 0); lampDesk(cx - 0.75, y1, deskZ - 0.1);
      chair(cx, y1, deskZ + (front ? -0.9 : 0.9), front ? 0 : Math.PI, C.dark2);
      plant(x0 + 0.5, y1, front ? z0 + 0.6 : z1 - 0.6, 0.9); B(x1 - 0.35, y1 + 1.0, cz, 0.3, 2.0, 1.6, C.wall2); B(x1 - 0.2, y1 + 1.4, cz, 0.04, 0.04, 1.2, C.amber, { e: 1.3 }); B(x1 - 0.2, y1 + 0.9, cz, 0.04, 0.04, 1.2, C.amber, { e: 1.3 });
      if (k !== 2) person(cx, y1, deskZ + (front ? -0.9 : 0.9), front ? 0 : Math.PI, [C.violet, C.mint, C.cyan, C.pink][k], true, 11 + k);
      light(cx, y1 + 2.4, cz, [1, 0.74, 0.46], 0.75);
    });
    /* team table zone */
    var tx = 3.4, tz = 0.4;
    B(tx, y1 + 0.74, tz, 6.0, 0.08, 1.7, C.wood); B(tx - 2.2, y1 + 0.36, tz, 0.12, 0.72, 1.2, C.dark); B(tx + 2.2, y1 + 0.36, tz, 0.12, 0.72, 1.2, C.dark);
    B(tx, y1 + 0.776, tz, 6.0, 0.012, 0.18, C.violet, { e: 1.2 });
    [-2.2, -0.75, 0.75, 2.2].forEach(function (dx, k) {
      chair(tx + dx, y1, tz - 1.35, 0, [C.violetD, C.dark2][k % 2]); chair(tx + dx, y1, tz + 1.35, Math.PI, [C.dark2, C.violetD][k % 2]);
      laptop(tx + dx, y1, tz - 0.4, 0); if (k % 2 === 0) laptop(tx + dx, y1, tz + 0.4, Math.PI);
    });
    person(tx - 2.2, y1, tz - 1.35, 0, C.cyan, true, 20); person(tx - 0.75, y1, tz + 1.35, Math.PI, C.amber, true, 21); person(tx + 0.75, y1, tz - 1.35, 0, C.violet, true, 22); person(tx + 2.2, y1, tz + 1.35, Math.PI, C.pink, true, 23);
    B(tx, y1 + 2.1, Z0 + 0.05, 3.6, 1.6, 0.05, C.dark); B(tx, y1 + 2.1, Z0 + 0.09, 3.4, 1.4, 0.03, C.white, { e: 0.55 }); [-1.1, 0, 1.1].forEach(function (dx, k) { B(tx + dx, y1 + 2.15, Z0 + 0.12, 0.7, 0.5, 0.02, [C.amber, C.cyan, C.pink][k], { e: 1.0 }); });
    pendant(tx - 1.8, y1 + 2.8, tz, C.amber); pendant(tx, y1 + 2.8, tz, C.amber); pendant(tx + 1.8, y1 + 2.8, tz, C.amber);
    plant(-0.2, y1, 4.8, 1.3); plant(-0.4, y1, -4.8, 1.2);
    light(tx, y1 + 2.7, tz, [1, 0.72, 0.42], 1.2);
    /* meeting room box (back right) */
    glassBox(6.6, y1, Z0 + 0.02, 10, y1 + 2.8, -1.2, C.cyan);
    B(8.4, y1 + 0.74, -3.5, 2.4, 0.07, 1.1, C.white); B(8.4, y1 + 0.36, -3.5, 0.2, 0.7, 0.5, C.dark);
    [-0.8, 0.4, 1.6].forEach(function (dx) { chair(7.6 + dx * 0.8 + 0.5, y1, -2.5, Math.PI, C.violetD); chair(7.6 + dx * 0.8 + 0.5, y1, -4.5, 0, C.violetD); });
    B(9.9, y1 + 1.7, -3.5, 0.04, 1.2, 2.0, C.dark); B(9.86, y1 + 1.7, -3.5, 0.03, 1.1, 1.9, C.screen, { e: 0.9 });
    person(8.0, y1, -4.5, 0, C.mint, true, 24); person(9.2, y1, -2.5, Math.PI, C.amber, true, 25);
    /* expert room: standing expert presenting a chart, client seated */
    B(9.84, y1 + 1.35, -3.5, 0.02, 0.05, 1.7, C.white, { e: 1.2 }); [0.35, 0.6, 0.45, 0.8, 0.95].forEach(function (h, k) { B(9.84, y1 + 1.2 + h * 0.3, -4.1 + k * 0.32, 0.02, h * 0.6, 0.18, [C.mint, C.cyan, C.amber, C.pink, C.violet][k], { e: 1.5 }); });
    person(9.3, y1, -1.9, 1.6, C.pink, false, 26); B(9.3, y1 + 1.95, -1.9, 0.2, 0.05, 0.2, C.mint, { e: 1.8 });
    light(8.4, y1 + 2.5, -3.5, [0.7, 0.9, 1], 0.9);
    zones.push({ id: "offices", pos: [-5.5, 5.2, 0], zoom: 0.5 });

    /* ================= FLOOR 2 ================= */
    var y2 = F[2];
    /* hot-desk row along the back wall */
    for (var d = 0; d < 5; d++) {
      var dx2 = -8.6 + d * 1.7;
      desk(dx2, y2, -4.7, 1.4, 0.75, 0, C.wood); monitor(dx2, y2, -4.85, 0, C.screen); chair(dx2, y2, -3.8, Math.PI, C.dark2);
      if (d !== 2 && d !== 4) person(dx2, y2, -3.8, Math.PI, [C.cyan, C.pink, C.violet, C.mint, C.amber][d], true, 30 + d);
      if (d < 4) B(dx2 + 0.85, y2 + 0.9, -4.7, 0.04, 1.5, 0.75, C.wall2);
    }
    B(-6.2, y2 + 2.1, Z0 + 0.05, 2.6, 0.9, 0.05, C.violet, { e: 0.55 });
    desk(-6.2, y2, 1.2, 4.4, 0.9, 0, C.wood2); [-1.6, -0.55, 0.55, 1.6].forEach(function (dx, k) { chair(-6.2 + dx, y2, 2.0, Math.PI, C.dark2); chair(-6.2 + dx, y2, 0.4, 0, C.dark2); if (k !== 1) laptop(-6.2 + dx, y2, 1.2, 0); });
    person(-7.8, y2, 2.0, Math.PI, C.mint, true, 40); person(-5.65, y2, 0.4, 0, C.cyan, true, 41);
    plant(-9.4, y2, 4.6, 1.5); plant(-2.4, y2, 4.6, 1.1);
    pendant(-7.4, y2 + 2.8, 1.2, C.cyan); pendant(-5.0, y2 + 2.8, 1.2, C.cyan);
    light(-6, y2 + 2.6, 0, [1, 0.78, 0.5], 1.1);
    /* two glass meeting rooms (middle) */
    glassBox(-2, y2, Z0 + 0.02, 2.8, y2 + 2.8, -1.4, C.violet); glassBox(-2, y2, 0.2, 2.8, y2 + 2.8, 4.6, C.cyan);
    desk(0.4, y2, -3.4, 2.6, 1.1, 0, C.white); desk(0.4, y2, 2.4, 2.6, 1.1, 0, C.white);
    [-0.9, 0.9].forEach(function (dx) { chair(0.4 + dx, y2, -2.4, Math.PI, C.violetD); chair(0.4 + dx, y2, -4.4, 0, C.violetD); chair(0.4 + dx, y2, 1.4, Math.PI, C.sofa2); chair(0.4 + dx, y2, 3.4, 0, C.sofa2); });
    person(-0.5, y2, -4.4, 0, C.pink, true, 42); person(1.3, y2, -2.4, Math.PI, C.amber, true, 43); person(-0.5, y2, 3.4, 0, C.violet, true, 44);
    B(2.7, y2 + 1.7, -3.4, 0.04, 1.1, 1.8, C.dark); B(2.66, y2 + 1.7, -3.4, 0.03, 1.0, 1.7, C.screen, { e: 0.9 });
    light(0.4, y2 + 2.5, -3.4, [0.75, 0.9, 1], 0.9); light(0.4, y2 + 2.5, 2.4, [1, 0.75, 0.5], 0.9);
    /* lounge (right) */
    sofa(6.6, y2, 3.6, Math.PI, 3.4, C.sofa); sofa(9.0, y2, 0.8, -Math.PI / 2, 2.6, C.sofa2); sofa(6.6, y2, -3.2, 0, 3, C.sofa2);
    B(6.6, y2 + 0.2, 0.6, 1.6, 0.05, 1.1, C.wood2); B(6.6, y2 + 0.18, 0.6, 1.3, 0.34, 0.8, C.dark);
    Sp(4.4, y2 + 0.28, 2.6, 0.38, C.amber); Sp(4.0, y2 + 0.28, 1.6, 0.36, C.pink); Sp(4.8, y2 + 0.28, 0.6, 0.34, C.cyan);
    person(6.2, y2, 3.6, Math.PI, C.cyan, true, 50); person(9.0, y2, 0.8, -Math.PI / 2, C.amber, true, 51);
    plant(9.5, y2, -4.7, 1.8); plant(9.5, y2, 4.7, 1.4); plant(3.4, y2, 4.8, 1.2);
    B(6.6, y2 + 2.1, Z0 + 0.05, 2.4, 1.2, 0.05, C.amber, { e: 0.5 });
    pendant(5.4, y2 + 2.8, 1.4, C.pink); pendant(7.6, y2 + 2.8, 0.4, C.amber);
    light(6.8, y2 + 2.6, 0.6, [1, 0.62, 0.4], 1.2);
    zones.push({ id: "team", pos: [3.4, 5.2, 0.4], zoom: 0.5 });

    /* ================= ROOF TERRACE ================= */
    var yr = RY + 0.35;
    Bc(-9.4, yr, -5.0, 9.4, yr + 0.08, 5.0, C.green2);
    Bc(-9.4, yr, 5.0, 9.4, yr + 0.5, 5.15, C.dark2); Bc(-9.4, yr + 0.5, 5.0, 9.4, yr + 0.55, 5.15, C.cyan, { e: 1.2 });
    G(-9.4, yr + 0.55, 5.05, 9.4, yr + 1.35, 5.1, C.cyan);
    [-7, -2, 3, 7.5].forEach(function (x, k) { Bc(x - 0.9, yr + 0.08, 3.4, x + 0.9, yr + 0.5, 4.4, C.wood2); Sp(x, yr + 0.85, 3.9, 0.6, C.green, { a: 2, ph: k }); Sp(x + 0.45, yr + 0.7, 3.8, 0.38, C.green2, { a: 2, ph: k * 2 }); });
    /* pergola + bench */
    [[-8, 0], [-4, 0]].forEach(function (p) { Bc(p[0] - 0.08, yr, 0.6, p[0] + 0.08, yr + 2.5, 0.76, C.dark); Bc(p[0] - 0.08, yr, 3.0, p[0] + 0.08, yr + 2.5, 3.16, C.dark); });
    for (var q = 0; q < 6; q++) Bc(-8.2 + q * 0.8, yr + 2.5, 0.5, -8.0 + q * 0.8, yr + 2.58, 3.3, C.wood);
    desk(-6, yr - 0.02, 1.8, 2.4, 0.9, 0, C.wood); chair(-6.6, yr, 1.2, 0, C.mint); chair(-5.4, yr, 2.4, Math.PI, C.mint); person(-6.6, yr, 1.2, 0, C.violet, true, 60);
    pendant(-6.8, yr + 2.2, 1.8, C.amber); pendant(-5.2, yr + 2.2, 1.8, C.amber); light(-6, yr + 1.6, 1.8, [1, 0.72, 0.42], 0.9);
    tree(9.0, yr, -3.8, 0.8, "olive"); tree(-9.0, yr, -3.6, 0.7, "round"); plant(8.4, yr, 3.2, 1.5);
    person(3.5, yr, 3.8, 3.1, C.cyan, false, 61); person(4.3, yr, 3.9, 3.0, C.pink, false, 62);
    /* NEXUS sign: giant glowing pixel word on the roof (back) + base plinth */
    var nxp = 0.42, nxw = 29 * nxp;
    text("NEXUS", 0, yr + 0.5, -3.6, nxp, 0.5, [C.violet, C.white, C.cyan, C.white, C.violet], 1.7, false);
    Bc(-nxw / 2 - 0.5, yr + 0.08, -4.4, nxw / 2 + 0.5, yr + 0.5, -2.8, C.dark);
    Bc(-nxw / 2 - 0.5, yr + 0.5, -2.85, nxw / 2 + 0.5, yr + 0.56, -2.8, C.cyan, { e: 1.4 });
    light(0, yr + 2.2, -2.2, [0.55, 0.45, 1], 1.3);

    /* ================= ZONE LABELS (glowing pixel signs hung behind the glass front) ================= */
    var LZ = Z1 - 0.09, LP = 0.058;

    /* ================= SURROUNDINGS ================= */
    tree(-17, 0, -3, 1.6, "olive"); tree(18, 0, -4, 1.7, "round"); tree(-19, 0, 6, 1.3, "pine"); tree(19.5, 0, 6, 1.25, "pine"); tree(-13, 0, -9, 1.5, "cypress"); tree(13, 0, -9, 1.5, "cypress"); tree(-9, 0, -11, 1.3, "round"); tree(9.5, 0, -11, 1.4, "olive");
    [[-14, 7.5], [-11, 8.2], [11, 8.2], [14, 7.5], [-16, 2], [16.5, 1.5]].forEach(function (q, i) { shrub(q[0], 0, q[1], 1.3 + (i % 2) * 0.3, i % 3 === 0 ? TG[2] : C.green2); });
    flowers(-9.2, 0, 8.4, 8, [C.pink, C.amber, C.white]); flowers(9.2, 0, 8.4, 8, [C.amber, C.pink, C.white]);
    [-13, -6, 6, 13].forEach(function (x, k) { Cy(x, 1.8, 8.9, 0.05, 3.6, C.dark2); B(x, 3.65, 8.9, 0.5, 0.08, 0.2, C.amber, { e: 1.7 }); light(x, 3.2, 8.9, [1, 0.74, 0.46], 0.6); });
    placeLaptops();
    return { S: S, zones: zones, lights: lights.slice(0, 16) };
  }

  /* ---------- shaders ---------- */
  var VS = "#version 300 es\nprecision highp float;\nlayout(location=0) in vec3 aP; layout(location=1) in vec3 aN;\nlayout(location=2) in vec3 iPos; layout(location=3) in vec3 iSize; layout(location=4) in vec3 iRot; layout(location=5) in vec3 iCol; layout(location=6) in vec4 iMat;\nuniform mat4 uVP; uniform mat4 uLVP; uniform float uT;\nout vec3 vN; out vec3 vW; out vec3 vC; out vec4 vM; out vec4 vSh;\nmat3 rotM(vec3 a){float cx=cos(a.x),sx=sin(a.x),cy=cos(a.y),sy=sin(a.y),cz=cos(a.z),sz=sin(a.z);\n mat3 Rx=mat3(1.,0.,0.,0.,cx,sx,0.,-sx,cx);mat3 Ry=mat3(cy,0.,-sy,0.,1.,0.,sy,0.,cy);mat3 Rz=mat3(cz,sz,0.,-sz,cz,0.,0.,0.,1.);return Ry*Rx*Rz;}\nvoid main(){ mat3 R=rotM(iRot); vec3 w=iPos+R*(aP*iSize);\n if(iMat.w>0.5&&iMat.w<1.5){w.y+=sin(uT*1.7+iMat.z)*0.012;} if(iMat.w>1.5&&iMat.w<2.5){w.x+=sin(uT*0.8+iMat.z+w.y*1.3)*0.025*clamp(aP.y+0.6,0.,1.);} if(iMat.w>2.5&&iMat.w<3.5){w.x+=sin(uT*0.3+iMat.z)*5.0; w.y+=abs(sin(uT*5.0+iMat.z))*0.035;}\n float hh=clamp((mod(iPos.y,3.7)-0.4)/1.4,0.,1.2);\n if(iMat.w>4.5&&iMat.w<5.5){w.x+=sin(uT*0.7+iMat.z)*0.014*hh; w.z+=cos(uT*0.5+iMat.z)*0.01*hh; w.y+=sin(uT*1.6+iMat.z)*0.006*hh;}\n if(iMat.w>5.5&&iMat.w<6.5){w.x+=sin(uT*0.7+iMat.z)*0.014*hh; w.y+=sin(uT*3.2+iMat.z+iPos.x*6.)*0.004; w.z+=sin(uT*1.6+iMat.z+iPos.x*3.)*0.006;}\n if(iMat.w>6.5&&iMat.w<7.5){w.x+=sin(uT*0.7+iMat.z)*0.014*hh+sin(uT*0.42+iMat.z*1.7)*0.03; w.z+=sin(uT*0.35+iMat.z)*0.018; w.y+=sin(uT*1.1+iMat.z)*0.012;}\n vN=normalize(R*(aN/iSize)); vW=w; vC=iCol; vM=iMat; vSh=uLVP*vec4(w,1.); gl_Position=uVP*vec4(w,1.); }";
  var VSS = "#version 300 es\nprecision highp float;\nlayout(location=0) in vec3 aP; layout(location=2) in vec3 iPos; layout(location=3) in vec3 iSize; layout(location=4) in vec3 iRot; layout(location=6) in vec4 iMat;\nuniform mat4 uLVP;\nmat3 rotM(vec3 a){float cx=cos(a.x),sx=sin(a.x),cy=cos(a.y),sy=sin(a.y),cz=cos(a.z),sz=sin(a.z);\n mat3 Rx=mat3(1.,0.,0.,0.,cx,sx,0.,-sx,cx);mat3 Ry=mat3(cy,0.,-sy,0.,1.,0.,sy,0.,cy);mat3 Rz=mat3(cz,sz,0.,-sz,cz,0.,0.,0.,1.);return Ry*Rx*Rz;}\nvoid main(){ gl_Position=uLVP*vec4(iPos+rotM(iRot)*(aP*iSize),1.); }";
  var FSS = "#version 300 es\nprecision mediump float; out vec4 o; void main(){ o=vec4(1.); }";
  var FS = "#version 300 es\nprecision highp float; precision highp sampler2DShadow;\nin vec3 vN; in vec3 vW; in vec3 vC; in vec4 vM; in vec4 vSh; out vec4 o;\nuniform sampler2DShadow uSh; uniform vec3 uSun; uniform vec3 uSunC; uniform vec3 uCam; uniform vec3 uSky; uniform vec3 uGrd; uniform vec3 uFog; uniform float uT; uniform float uGlow;\nuniform vec3 uLP[16]; uniform vec3 uLC[16]; uniform int uNL; uniform vec3 uHi; uniform vec4 uHiB; uniform float uAmbG; uniform float uPlG;\nfloat shadow(){ vec3 p=vSh.xyz/vSh.w*0.5+0.5; if(p.x<0.||p.x>1.||p.y<0.||p.y>1.||p.z>1.) return 1.; float s=0.; float tx=1./2048.;\n for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++) s+=texture(uSh,vec3(p.xy+vec2(float(x),float(y))*tx*1.2,p.z-0.0035)); return s/9.; }\nvoid main(){ vec3 N=normalize(vN); vec3 V=normalize(uCam-vW); float glass=vM.y;\n if(glass>1.5){ float r=length((vW.xz-vec2(0.,2.))/vec2(46.,34.)); float a=1.-smoothstep(0.55,1.0,r); vec3 g=vC; float ring=0.5+0.5*sin(length(vW.xz)*0.9); g+= vec3(0.05,0.04,0.12)*smoothstep(26.,4.,length(vW.xz-vec2(0.,1.)))*0.9; o=vec4(pow(g,vec3(1./2.2)),a); return; }\n if(glass>0.5){ float fr=pow(1.-abs(dot(N,V)),3.); float streak=smoothstep(0.0,0.25,sin((vW.x*0.7+vW.y*1.1)*1.3)*0.5+0.5)*0.12; vec3 col=mix(vC*0.55,vec3(0.85,0.95,1.),fr*0.6); float al=0.07+0.34*fr+streak*0.5; o=vec4(pow(col,vec3(1./2.2)),al); return; }\n float ndl=max(dot(N,uSun),0.); float sh=shadow();\n vec3 amb=mix(uGrd,uSky,N.y*0.5+0.5);\n vec3 pl=vec3(0.); for(int i=0;i<16;i++){ if(i>=uNL) break; vec3 d=uLP[i]-vW; float dd=dot(d,d); float att=1./(1.+dd*0.03); att*=smoothstep(110.,14.,dd); float df=max(dot(N,normalize(d)),0.)*0.75+0.25; pl+=uLC[i]*df*att; }\n float ao=0.82+0.18*smoothstep(0.,1.2,mod(vW.y+0.3,3.7)); \n vec3 lit=vC*(amb*uAmbG*ao*(0.55+0.45*step(0.5,1.-vM.x*0.0))+uSunC*ndl*sh+pl*uPlG);\n vec3 em=vC*vM.x*(1.+0.1*sin(uT*3.+vM.z))*uGlow; vec3 col=lit+em;\n float hi=0.; if(uHiB.w>0.){ vec3 q=abs(vW-uHi); hi=step(q.x,uHiB.x)*step(q.y,uHiB.y)*step(q.z,uHiB.z)*uHiB.w; col+=vec3(0.05,0.03,0.12)*hi; }\n float dist=length(uCam-vW); float f=1.-exp(-pow(max(dist-40.,0.)*0.012,2.)); col=mix(col,uFog,clamp(f,0.,1.)*0.7);\n col=col/(1.+col*0.35); o=vec4(pow(col,vec3(1./2.2)),1.); }";

  function mount(root) {
    var cv = root.querySelector("canvas");
    var gl = cv.getContext("webgl2", { antialias: true, alpha: true, premultipliedAlpha: false, powerPreference: "high-performance" });
    if (!gl || !gl.getExtension) { root.classList.add("no-gl"); return null; }
    function sh(t, s) { var o = gl.createShader(t); gl.shaderSource(o, s); gl.compileShader(o); if (!gl.getShaderParameter(o, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(o)); return o; }
    function prog(v, f) { var p = gl.createProgram(); gl.attachShader(p, sh(gl.VERTEX_SHADER, v)); gl.attachShader(p, sh(gl.FRAGMENT_SHADER, f)); gl.linkProgram(p); if (!gl.getProgramParameter(p, gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(p)); return p; }
    var P, PS;
    try { P = prog(VS, FS); PS = prog(VSS, FSS); } catch (e) { root.classList.add("no-gl"); if (window.console) console.warn("hero-3d:", e.message); return null; }
    var world = build(), meshes = { cube: cubeMesh(), cyl: cylMesh(14), sph: sphMesh(12, 8) }, G = {};
    Object.keys(meshes).forEach(function (k) {
      var m = meshes[k], vao = gl.createVertexArray(); gl.bindVertexArray(vao);
      var pb = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, pb); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(m.p), gl.STATIC_DRAW); gl.enableVertexAttribArray(0); gl.vertexAttribPointer(0, 3, gl.FLOAT, false, 0, 0);
      var nb = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, nb); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(m.n), gl.STATIC_DRAW); gl.enableVertexAttribArray(1); gl.vertexAttribPointer(1, 3, gl.FLOAT, false, 0, 0);
      var ib = gl.createBuffer(); gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, ib); gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, new Uint16Array(m.i), gl.STATIC_DRAW);
      var passes = {};
      ["o", "g"].forEach(function (pn) {
        var arr = world.S[k][pn]; if (!arr.length) return;
        var bv = gl.createVertexArray(); gl.bindVertexArray(bv);
        gl.bindBuffer(gl.ARRAY_BUFFER, pb); gl.enableVertexAttribArray(0); gl.vertexAttribPointer(0, 3, gl.FLOAT, false, 0, 0);
        gl.bindBuffer(gl.ARRAY_BUFFER, nb); gl.enableVertexAttribArray(1); gl.vertexAttribPointer(1, 3, gl.FLOAT, false, 0, 0);
        gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, ib);
        var ibuf = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, ibuf); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(arr), gl.STATIC_DRAW);
        [[2, 3, 0], [3, 3, 3], [4, 3, 6], [5, 3, 9], [6, 4, 12]].forEach(function (a) { gl.enableVertexAttribArray(a[0]); gl.vertexAttribPointer(a[0], a[1], gl.FLOAT, false, 64, a[2] * 4); gl.vertexAttribDivisor(a[0], 1); });
        passes[pn] = { vao: bv, n: arr.length / 16 };
      });
      G[k] = { idx: m.i.length, passes: passes };
    });
    gl.bindVertexArray(null);

    /* shadow map */
    var SM = 2048, stex = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, stex);
    gl.texStorage2D(gl.TEXTURE_2D, 1, gl.DEPTH_COMPONENT24, SM, SM);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_COMPARE_MODE, gl.COMPARE_REF_TO_TEXTURE); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_COMPARE_FUNC, gl.LEQUAL);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
    var sfb = gl.createFramebuffer(); gl.bindFramebuffer(gl.FRAMEBUFFER, sfb); gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.TEXTURE_2D, stex, 0);
    gl.drawBuffers([gl.NONE]); gl.readBuffer(gl.NONE); gl.bindFramebuffer(gl.FRAMEBUFFER, null);
    var sunDir = norm([-0.55, 0.78, 0.5]), SC = [0, 5, 0];
    var LVP = mul(ortho(-17, 17, -17, 17, 1, 90), look([SC[0] + sunDir[0] * 40, SC[1] + sunDir[1] * 40, SC[2] + sunDir[2] * 40], SC, [0, 1, 0]));

    var reduced = !!(NXr.reduced);
    var cam = { yaw: 0.42, pitch: 0.3, dist: 1, tx: 0, ty: 6.3, tz: 0, zoom: 1 }, tgt = { yaw: 0.42, pitch: 0.3, tx: 0, ty: 6.3, tz: 0, zoom: 1 };
    var drag = false, lx = 0, ly = 0, moved = 0, px = 0, py = 0, W = 1, Hh = 1, running = true, vis = true, t0 = performance.now(), raf = 0, last = t0, clock = 0, glow = 0;
    var base = { yaw: 0.42, pitch: 0.3 };
    /* Journey mode (js/journey.js): the page scroll drives the camera. The hook runs inside this same render loop and
       returns a pose { eye, at, fov, sx, sy, amb, pl } so there is only one animation loop and one source of truth. */
    var J = { on: false, hook: null, chips: null, anchors: "out", canDrag: function () { return true; } };
    var ZI = { lobby: [-6.5, 2.0, -1], services: [0, 2.1, -1], offices: [-5.5, 5.8, -1], team: [3.4, 5.5, 0.4], experts: [8.4, 5.6, -3.5], hot: [-6, 9.4, -3.5], lounge: [7, 9.0, 0.8], roof: [0, 13.2, -3.6] };

    function resize() {
      var r = cv.getBoundingClientRect(), d = Math.min(window.devicePixelRatio || 1, J.on ? (r.width < 700 ? 1.25 : 1.5) : 1.75);
      W = Math.max(2, r.width); Hh = Math.max(2, r.height); cv.width = Math.round(W * d); cv.height = Math.round(Hh * d);
      var asp = W / Hh, fov = 0.52, fitV = 9.0 / Math.tan(fov / 2), fitH = 12.4 / (Math.tan(fov / 2) * asp);
      cam.dist = Math.max(fitV, fitH) * (J.on ? J.distMul || 1.28 : 1.28);
      if (reduced) frame(performance.now());
    }
    function eye() {
      var d = cam.dist * cam.zoom, cp = Math.cos(cam.pitch + py), sp = Math.sin(cam.pitch + py), yw = cam.yaw + px;
      return [cam.tx + Math.sin(yw) * cp * d, cam.ty + sp * d, cam.tz + Math.cos(yw) * cp * d];
    }
    /* live orbit pose (drag + pointer parallax); ow scales the parallax so it fades out while the camera travels */
    function orbitPose(ow) {
      var sp = px, sq = py; px *= ow; py *= ow; var e = eye(); px = sp; py = sq;
      return { eye: e, at: [cam.tx, cam.ty, cam.tz], fov: 0.52 };
    }
    var lbls = [].slice.call(root.querySelectorAll("button[data-zone]")), zoneBy = {};
    world.zones.forEach(function (z) { zoneBy[z.id] = z; });
    var ZP = { lobby: [-6.5, 0.9, 5.4], services: [0, 0.9, 5.4], offices: [-7.7, 4.6, 5.4], team: [4.4, 4.6, 5.4], experts: [8.4, 4.6, 5.4], hot: [-6, 8.3, 5.4], lounge: [7.2, 8.3, 5.4], roof: [-4, 12.6, 4.4] };
    var FOCUS = { lobby: [-3.5, 1.8, 0, 0.55], offices: [-5.5, 5.5, 0, 0.5], team: [4.5, 5.5, 0, 0.5], hot: [-6, 9.2, 0, 0.5], lounge: [6.5, 9.2, 0, 0.5], roof: [0, 12, -1, 0.55], experts: [8.4, 5.5, -3, 0.42], services: [-0.2, 1.8, 0, 0.55] };
    var active = null, flyK = 0;
    function focus(id, force) {
      flyK = 0;
      if ((active === id && !force) || !FOCUS[id]) { active = null; tgt.tx = 0; tgt.ty = 6.3; tgt.tz = 0; tgt.zoom = 1; tgt.yaw = base.yaw; tgt.pitch = base.pitch; }
      else { active = id; var f = FOCUS[id], zm = root._zm || 1, sf = zm > 1 ? 0.2 : 1; tgt.tx = f[0] * sf; tgt.ty = 6.3 + (f[1] - 6.3) * sf; tgt.tz = f[2] * sf; tgt.zoom = f[3] * zm; tgt.yaw = id === "roof" ? 0.55 : 0.32; tgt.pitch = id === "lobby" || id === "services" ? 0.2 : 0.26; }
      lbls.forEach(function (b) { var on = b.dataset.zone === active; b.classList.toggle("on", on); b.setAttribute("aria-pressed", on); });
      root.dataset.zone = active || "";
      root.dispatchEvent(new CustomEvent("zone", { detail: active }));
      if (reduced) frame(performance.now());
    }

    lbls.forEach(function (b) { b.addEventListener("click", function (e) { e.stopPropagation(); if (J.on && J.onChip) { J.onChip(b.dataset.zone); return; } focus(b.dataset.zone); }); });
    var u = {};
    function U(p, n) { return gl.getUniformLocation(p, n); }
    ["uVP", "uLVP", "uT", "uSh", "uSun", "uSunC", "uCam", "uSky", "uGrd", "uFog", "uGlow", "uLP", "uLC", "uNL", "uHi", "uHiB", "uAmbG", "uPlG"].forEach(function (n) { u[n] = U(P, n); });
    var uLVPs = U(PS, "uLVP");
    var LP = new Float32Array(48), LCc = new Float32Array(48);
    function lights(t) { world.lights.forEach(function (l, i) { var fl = 1 + Math.sin(t * 1.3 + i * 2.1) * 0.04; LP[i * 3] = l[0]; LP[i * 3 + 1] = l[1]; LP[i * 3 + 2] = l[2]; LCc[i * 3] = l[3] * fl; LCc[i * 3 + 1] = l[4] * fl; LCc[i * 3 + 2] = l[5] * fl; }); }

    function drawAll(shadowPass) {
      ["cube", "cyl", "sph"].forEach(function (k) { var p = G[k].passes.o; if (p) { gl.bindVertexArray(p.vao); gl.drawElementsInstanced(gl.TRIANGLES, G[k].idx, gl.UNSIGNED_SHORT, 0, p.n); } });
      if (!shadowPass) { gl.enable(gl.BLEND); gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA); gl.depthMask(false); gl.disable(gl.CULL_FACE);
        ["cube", "cyl", "sph"].forEach(function (k) { var p = G[k].passes.g; if (p) { gl.bindVertexArray(p.vao); gl.drawElementsInstanced(gl.TRIANGLES, G[k].idx, gl.UNSIGNED_SHORT, 0, p.n); } });
        gl.depthMask(true); gl.disable(gl.BLEND); }
    }
    var shadowDone = false;
    function frame(now) {
      var dt = Math.min(0.05, (now - last) / 1000); last = now; if (!reduced) clock += dt;
      var k = Math.min(1, dt * (flyK || 3.2));
      cam.yaw = lerp(cam.yaw, tgt.yaw, k); cam.pitch = lerp(cam.pitch, tgt.pitch, k); cam.tx = lerp(cam.tx, tgt.tx, k); cam.ty = lerp(cam.ty, tgt.ty, k); cam.tz = lerp(cam.tz, tgt.tz, k); cam.zoom = lerp(cam.zoom, tgt.zoom, k);
      glow = lerp(glow, 1, Math.min(1, dt * 1.2));
      var idle = reduced || drag || active ? 0 : Math.sin(clock * 0.18) * 0.05;
      px = lerp(px, (drag ? 0 : root._px || 0) + idle, Math.min(1, dt * 3)); py = lerp(py, drag ? 0 : root._py || 0, Math.min(1, dt * 3));
      var asp = W / Hh, e, at = [cam.tx, cam.ty, cam.tz], fov = 0.52, near = 4, sx = 0, sy = 0, ambG = 1, plG = 1, pose = null;
      if (J.on && J.hook) pose = J.hook(dt, clock);
      if (pose) {
        e = pose.eye; at = pose.at; fov = pose.fov || 0.52; sx = pose.sx || 0; sy = pose.sy || 0; ambG = pose.amb || 1; plG = pose.pl || 1;
        var dx = e[0], dy = e[1] - 5, dz = e[2]; near = Math.min(3.5, Math.max(0.2, Math.sqrt(dx * dx + dy * dy + dz * dz) * 0.04));
      } else e = eye();
      var V = look(e, at, [0, 1, 0]), VP = mul(perspS(fov, asp, near, 220, sx, sy), V);
      gl.bindFramebuffer(gl.FRAMEBUFFER, null);
      if (!shadowDone) { /* static world: shadow map is rendered once */
        gl.bindFramebuffer(gl.FRAMEBUFFER, sfb); gl.viewport(0, 0, SM, SM); gl.enable(gl.DEPTH_TEST); gl.depthMask(true); gl.clear(gl.DEPTH_BUFFER_BIT); gl.enable(gl.CULL_FACE); gl.cullFace(gl.FRONT);
        gl.useProgram(PS); gl.uniformMatrix4fv(uLVPs, false, LVP); drawAll(true); gl.cullFace(gl.BACK); gl.bindFramebuffer(gl.FRAMEBUFFER, null); shadowDone = true;
      }
      gl.viewport(0, 0, cv.width, cv.height); gl.clearColor(0, 0, 0, 0); gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT); gl.enable(gl.DEPTH_TEST); gl.enable(gl.CULL_FACE); gl.cullFace(gl.BACK);
      gl.useProgram(P); lights(clock);
      gl.uniformMatrix4fv(u.uVP, false, VP); gl.uniformMatrix4fv(u.uLVP, false, LVP); gl.uniform1f(u.uT, clock); gl.uniform3fv(u.uSun, sunDir); gl.uniform3f(u.uSunC, 0.62, 0.58, 0.92); gl.uniform3fv(u.uCam, e);
      gl.uniform3f(u.uSky, 0.36, 0.38, 0.66); gl.uniform3f(u.uGrd, 0.24, 0.2, 0.38); gl.uniform3f(u.uFog, 0.03, 0.04, 0.11); gl.uniform1f(u.uGlow, glow);
      gl.uniform1f(u.uAmbG, ambG); gl.uniform1f(u.uPlG, plG); gl.uniform3fv(u.uLP, LP); gl.uniform3fv(u.uLC, LCc); gl.uniform1i(u.uNL, world.lights.length); gl.uniform3f(u.uHi, 0, 0, 0); gl.uniform4f(u.uHiB, 0, 0, 0, 0);
      gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, stex); gl.uniform1i(u.uSh, 0);
      drawAll(false);
      /* chips follow their room */
      lbls.forEach(function (b) {
        var zn = b.dataset.zone, a = (J.on && J.anchors === "in" ? ZI[zn] : ZP[zn]); if (!a) return;
        var cs = J.on && J.chips ? J.chips[zn] || "hide" : "show";
        b.classList.toggle("on", J.on ? cs === "on" : b.classList.contains("on"));
        if (J.on) b.setAttribute("aria-pressed", cs === "on");
        if (cs === "hide") { b.style.visibility = "hidden"; b.style.opacity = "0"; b.style.pointerEvents = "none"; return; }
        b.style.visibility = "";
        var x = a[0], y = a[1], z = a[2], cx = VP[0] * x + VP[4] * y + VP[8] * z + VP[12], cy = VP[1] * x + VP[5] * y + VP[9] * z + VP[13], cw = VP[3] * x + VP[7] * y + VP[11] * z + VP[15];
        var sx = (cx / cw * 0.5 + 0.5) * W, sy = (1 - (cy / cw * 0.5 + 0.5)) * Hh, off = sx < 24 || sx > W - 24 || sy < 10 || sy > Hh - 10 || cw <= 0;
        b.style.opacity = off ? "0" : ""; b.style.pointerEvents = off ? "none" : "";
        b.style.transform = "translate(" + sx.toFixed(1) + "px," + sy.toFixed(1) + "px) translate(-50%,-50%)";
      });
      if (!reduced && running) raf = requestAnimationFrame(frame);
    }
    function start() { cancelAnimationFrame(raf); last = performance.now(); raf = requestAnimationFrame(frame); }

    /* ---------- interaction ---------- */
    cv.style.touchAction = "pan-y";
    root.addEventListener("pointerdown", function (e) { if (e.target.closest("[data-zone]") || (J.on && !J.canDrag())) return; drag = true; moved = 0; lx = e.clientX; ly = e.clientY; root.classList.add("grab"); try { root.setPointerCapture(e.pointerId); } catch (x) {} });
    root.addEventListener("pointermove", function (e) {
      var r = root.getBoundingClientRect();
      if (drag) { var dx = e.clientX - lx, dy = e.clientY - ly; lx = e.clientX; ly = e.clientY; moved += Math.abs(dx) + Math.abs(dy); tgt.yaw = Math.max(-0.35, Math.min(1.25, tgt.yaw + dx * 0.006)); tgt.pitch = Math.max(0.1, Math.min(0.62, tgt.pitch + dy * 0.004)); base.yaw = active ? base.yaw : tgt.yaw; base.pitch = active ? base.pitch : tgt.pitch; if (reduced) frame(performance.now()); }
      else if (!reduced && !(J.on && !J.canDrag())) { root._px = ((e.clientX - r.left) / r.width - 0.5) * 0.12; root._py = -((e.clientY - r.top) / r.height - 0.5) * 0.05; }
    });
    function up() { drag = false; root.classList.remove("grab"); }
    root.addEventListener("pointerup", up); root.addEventListener("pointercancel", up);
    root.addEventListener("pointerleave", function () { root._px = 0; root._py = 0; });
    root.addEventListener("keydown", function (e) { if (e.key === "Escape" && active) focus(active); });
    new ResizeObserver(resize).observe(root);
    new IntersectionObserver(function (es) { vis = es[0].isIntersecting; var was = running; running = vis && !document.hidden; if (running && !was && !reduced) start(); }).observe(root);
    document.addEventListener("visibilitychange", function () { var was = running; running = vis && !document.hidden; if (running && !was && !reduced) start(); });
    resize(); root.classList.add("ready");
    if (reduced) frame(performance.now()); else start();
    function fly() { flyK = 2.6; active = "fly"; tgt.tx = 0; tgt.ty = 2.1; tgt.tz = -1; tgt.zoom = 0.085; tgt.yaw = 0.04; tgt.pitch = 0.05; root.classList.add("flying"); if (reduced) frame(performance.now()); }
    return { J: J, orbitPose: orbitPose, resize: resize, setJourney: function (on) { J.on = !!on; root.classList.toggle("journey-3d", !!on); resize(); if (reduced) frame(performance.now()); }, fly: fly, focus: focus, destroy: function () { running = false; cancelAnimationFrame(raf); }, frame: function () { frame(performance.now()); } };
  }
  NXr.Hero3D = { mount: mount };
})();
