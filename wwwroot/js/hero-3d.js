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
    for (var y2 = 0; y2 < b; y2++) for (var x2 = 0; x2 < a; x2++) { var i0 = y2 * (a + 1) + x2, i1 = i0 + a + 1; I.push(i0, i0 + 1, i1, i1, i0 + 1, i1 + 1); }
    return { p: P, n: N, i: I };
  }

  // Rounded upholstery shares one superellipsoid mesh across the building.
  function cushionMesh() {
    var m = sphMesh(20, 12);
    for (var i = 0; i < m.p.length; i += 3) {
      var normal = [];
      for (var j = 0; j < 3; j++) {
        var a = m.n[i + j];
        if (Math.abs(a) < 1e-6) a = 0;
        m.p[i + j] = 0.5 * Math.sign(a) * Math.pow(Math.abs(a), 0.38);
        normal.push(Math.sign(a) * Math.pow(Math.abs(a), 1.62));
      }
      var n = norm(normal);
      for (var k = 0; k < 3; k++) m.n[i + k] = n[k];
    }
    return m;
  }

  /* ---------- people: a small skeleton that is posed every frame ----------
     Each person has a pelvis, torso, neck/head, two arms and two legs.
     Arms and legs use two-bone IK (the hand or foot goes to a target, the elbow or knee follows),
     so walking, typing and gesturing look like a real body instead of sliding boxes.
     Heads blink, glance around (eyes first, the head follows) and speak.
     Everything is analytic in time, so there is no state to drift or to reset. */
  var Rig = (function () {
    var PI = Math.PI, sin = Math.sin, cos = Math.cos, sqrt = Math.sqrt, abs = Math.abs;
    function sstep(x) { x = x < 0 ? 0 : x > 1 ? 1 : x; return x * x * (3 - 2 * x); }
    function mix(a, b, k) { return a + (b - a) * k; }
    function hash(n) { var s = Math.sin(n * 127.1 + 311.7) * 43758.5453; return s - Math.floor(s); }
    function add(a, b) { return [a[0] + b[0], a[1] + b[1], a[2] + b[2]]; }
    function sub(a, b) { return [a[0] - b[0], a[1] - b[1], a[2] - b[2]]; }
    function mul(a, k) { return [a[0] * k, a[1] * k, a[2] * k]; }
    function dot(a, b) { return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]; }
    function len(a) { return sqrt(dot(a, a)); }
    function shade(c, k) { return [c[0] * k, c[1] * k, c[2] * k]; }
    function tint(a, b, k) { return [mix(a[0], b[0], k), mix(a[1], b[1], k), mix(a[2], b[2], k)]; }
    /* rotation matrices, row-major, in the same order as the vertex shader (Ry * Rx * Rz) */
    function R(rx, ry, rz) {
      var cx = cos(rx), sx = sin(rx), cy = cos(ry), sy = sin(ry), cz = cos(rz), sz = sin(rz);
      return [cy * cz + sy * sx * sz, -cy * sz + sy * sx * cz, sy * cx, cx * sz, cx * cz, -sx, -sy * cz + cy * sx * sz, sy * sz + cy * sx * cz, cy * cx];
    }
    function mm(A, B) { var o = [], r, c; for (r = 0; r < 3; r++) for (c = 0; c < 3; c++) o.push(A[r * 3] * B[c] + A[r * 3 + 1] * B[3 + c] + A[r * 3 + 2] * B[6 + c]); return o; }
    function mv(M, v) { return [M[0] * v[0] + M[1] * v[1] + M[2] * v[2], M[3] * v[0] + M[4] * v[1] + M[5] * v[2], M[6] * v[0] + M[7] * v[1] + M[8] * v[2]]; }
    function eul(M) { return [Math.asin(Math.max(-1, Math.min(1, -M[5]))), Math.atan2(M[2], M[8]), Math.atan2(M[3], M[4])]; }
    /* a frame = position + rotation; children are placed relative to it */
    function fr(p, M) { return { p: p, R: M, e: null }; }
    function at(f, o) { return add(f.p, mv(f.R, o)); }
    function kid(f, o, M) { return fr(at(f, o), M ? mm(f.R, M) : f.R); }
    /* instance buffers */
    function Buf(cap) { return { a: new Float32Array(cap * 16), n: 0 }; }
    function put(b, p, rx, ry, rz, w, h, d, c, e) {
      var i = b.n * 16, a = b.a; if (i + 16 > a.length) return;
      a[i] = p[0]; a[i + 1] = p[1]; a[i + 2] = p[2]; a[i + 3] = w; a[i + 4] = h; a[i + 5] = d; a[i + 6] = rx; a[i + 7] = ry; a[i + 8] = rz;
      a[i + 9] = c[0]; a[i + 10] = c[1]; a[i + 11] = c[2]; a[i + 12] = e || 0; a[i + 13] = 0; a[i + 14] = 0; a[i + 15] = 0; b.n++;
    }
    function ell(b, f, o, w, h, d, c, e) { var E = f.e || (f.e = eul(f.R)); put(b, at(f, o), E[0], E[1], E[2], w, h, d, c, e); }
    function seg(b, A, B, w, c, k) {           /* an ellipsoid stretched from A to B (arms, legs, hands) */
      var d = sub(B, A), l = len(d); if (l < 1e-5) return;
      var hz = sqrt(d[0] * d[0] + d[2] * d[2]);
      put(b, mul(add(A, B), 0.5), Math.atan2(hz, d[1]), Math.atan2(d[0], d[2]), 0, w, l * (k || 1.1), w, c);
    }
    /* two-bone IK: joint between a and t, with the bend towards "pole" */
    function ik(a, t, l1, l2, pole) {
      var d = sub(t, a), dist = Math.max(0.05, Math.min(l1 + l2 - 0.002, len(d))), u = mul(d, 1 / (len(d) || 1));
      var al = (l1 * l1 - l2 * l2 + dist * dist) / (2 * dist), h = sqrt(Math.max(l1 * l1 - al * al, 0));
      var pp = sub(pole, mul(u, dot(pole, u))), pl = len(pp) || 1;
      return [add(add(a, mul(u, al)), mul(pp, h / pl)), add(a, mul(u, dist))];
    }
    /* distance walked after angle a of x = amp * sin(a): the integral of |cos| */
    function walked(a) { var m = Math.floor((a + PI / 2) / PI); return 2 * m + sin(a - m * PI); }

    var DARK = hex("#281d27");
    var LOOK = { seated: [0.32, 0.1, 0.2], stand: [0.55, 0.14, 0.0], walk: [0.12, 0.05, 0.0] };

    /* ---------- continuous skinned meshes: one smooth surface per body part, no separate balls or blocks ---------- */
    var K = 0.88;                                   /* head scale */
    var CT = {}, ST = {}, OUT = null;
    function tabs(n) { if (CT[n]) return; CT[n] = []; ST[n] = []; for (var i = 0; i < n; i++) { CT[n].push(cos(i / n * 2 * PI)); ST[n].push(sin(i / n * 2 * PI)); } }
    function sstp(a, b, x) { x = (x - a) / (b - a); x = x < 0 ? 0 : x > 1 ? 1 : x; return x * x * (3 - 2 * x); }
    function setV(i, x, y, z, c) { var o = i * 9; OUT[o] = x; OUT[o + 1] = y; OUT[o + 2] = z; OUT[o + 6] = c[0]; OUT[o + 7] = c[1]; OUT[o + 8] = c[2]; }
    /* normals of a rows x cols grid (columns wrap round): cross of the two central differences */
    function gridNormals(Pa, ps, po, Na, ns, no, o, rows, cols) {
      var r, c, k, bad = [];
      for (r = 0; r < rows; r++) {
        var r0 = r > 0 ? r - 1 : 0, r1 = r < rows - 1 ? r + 1 : r;
        for (c = 0; c < cols; c++) {
          var ca = (c + cols - 1) % cols, cb = (c + 1) % cols, i = (o + r * cols + c), ia = (o + r1 * cols + c) * ps + po, ib = (o + r0 * cols + c) * ps + po, ic = (o + r * cols + cb) * ps + po, id = (o + r * cols + ca) * ps + po;
          var rx = Pa[ia] - Pa[ib], ry = Pa[ia + 1] - Pa[ib + 1], rz = Pa[ia + 2] - Pa[ib + 2];
          var tx = Pa[ic] - Pa[id], ty = Pa[ic + 1] - Pa[id + 1], tz = Pa[ic + 2] - Pa[id + 2];
          var nx = ty * rz - tz * ry, ny = tz * rx - tx * rz, nz = tx * ry - ty * rx, l = sqrt(nx * nx + ny * ny + nz * nz), j = i * ns + no;
          if (l < 1e-12) { Na[j] = 0; Na[j + 1] = 0; Na[j + 2] = 0; bad.push(r, c); } else { Na[j] = nx / l; Na[j + 1] = ny / l; Na[j + 2] = nz / l; }
        }
      }
      for (k = 0; k < bad.length; k += 2) {                       /* pole / cap rows: borrow the normal of the nearest healthy row */
        r = bad[k]; c = bad[k + 1]; var rr = r === 0 ? 1 : r - 1, jj = (o + rr * cols + c) * ns + no, j2 = (o + r * cols + c) * ns + no;
        if (rr >= 0 && rr < rows) { Na[j2] = Na[jj]; Na[j2 + 1] = Na[jj + 1]; Na[j2 + 2] = Na[jj + 2]; }
      }
    }
    /* a rounded tube along a centre line (limbs); rings keep their orientation by parallel transport so they never twist */
    function tube(g, ctr, rad, col, n0) {
      var rows = ctr.length, cols = g.cols, i, c, nx = n0[0], ny = n0[1], nz = n0[2]; tabs(cols);
      for (i = 0; i < rows; i++) {
        var a = ctr[i > 0 ? i - 1 : 0], b = ctr[i < rows - 1 ? i + 1 : i];
        var tx = b[0] - a[0], ty = b[1] - a[1], tz = b[2] - a[2], tl = sqrt(tx * tx + ty * ty + tz * tz) || 1; tx /= tl; ty /= tl; tz /= tl;
        var d = nx * tx + ny * ty + nz * tz; nx -= d * tx; ny -= d * ty; nz -= d * tz;
        var nl = sqrt(nx * nx + ny * ny + nz * nz); if (nl < 1e-5) { nx = ty; ny = tz; nz = tx; nl = sqrt(nx * nx + ny * ny + nz * nz) || 1; } nx /= nl; ny /= nl; nz /= nl;
        var bx = ty * nz - tz * ny, by = tz * nx - tx * nz, bz = tx * ny - ty * nx, ce = ctr[i], r = rad[i], cc = col[i];
        for (c = 0; c < cols; c++) { var cs = CT[cols][c] * r, sn = ST[cols][c] * r; setV(g.o + i * cols + c, ce[0] + nx * cs + bx * sn, ce[1] + ny * cs + by * sn, ce[2] + nz * cs + bz * sn, cc); }
      }
      gridNormals(OUT, 9, 0, OUT, 9, 3, g.o, g.rows, g.cols);
    }
    /* a body / scarf / hair loft: elliptical rings placed in skeleton frames, bottom to top */
    function loft(g, rings) {
      var cols = g.cols, i, c; tabs(cols);
      for (i = 0; i < rings.length; i++) {
        var q = rings[i], f = q[0], Rm = f.R, cen = at(f, [0, q[1], q[2]]), rx = q[3], rz = q[4], col = q[5];
        for (c = 0; c < cols; c++) { var cs = CT[cols][c] * rz, sn = ST[cols][c] * rx; setV(g.o + i * cols + c, cen[0] + Rm[2] * cs + Rm[0] * sn, cen[1] + Rm[5] * cs + Rm[3] * sn, cen[2] + Rm[8] * cs + Rm[6] * sn, col); }
      }
      gridNormals(OUT, 9, 0, OUT, 9, 3, g.o, g.rows, g.cols);
    }
    function rigid(M, f, o) {                      /* rigid parts (head, shoes, bun): a fixed shape moved by one skeleton frame */
      var Rm = f.R, px = f.p[0], py = f.p[1], pz = f.p[2], P = M.P, N = M.N, i, j, q;
      for (i = 0; i < M.n; i++) {
        j = i * 3; q = (o + i) * 9; var x = P[j], y = P[j + 1], z = P[j + 2], a = N[j], b = N[j + 1], c = N[j + 2];
        OUT[q] = px + Rm[0] * x + Rm[1] * y + Rm[2] * z; OUT[q + 1] = py + Rm[3] * x + Rm[4] * y + Rm[5] * z; OUT[q + 2] = pz + Rm[6] * x + Rm[7] * y + Rm[8] * z;
        OUT[q + 3] = Rm[0] * a + Rm[1] * b + Rm[2] * c; OUT[q + 4] = Rm[3] * a + Rm[4] * b + Rm[5] * c; OUT[q + 5] = Rm[6] * a + Rm[7] * b + Rm[8] * c;
      }
    }
    function lerp3(a, b, u) { return [a[0] + (b[0] - a[0]) * u, a[1] + (b[1] - a[1]) * u, a[2] + (b[2] - a[2]) * u]; }
    function bez3(a, m, c, t) { var s = 1 - t; return [s * s * a[0] + 2 * s * t * m[0] + t * t * c[0], s * s * a[1] + 2 * s * t * m[1] + t * t * c[1], s * s * a[2] + 2 * s * t * m[2] + t * t * c[2]]; }
    function unit(a) { var l = len(a) || 1; return [a[0] / l, a[1] / l, a[2] / l]; }

    /* the head: one sculpted surface; the hair is the upper part of the same surface (thickened, strand-coloured), so there are no gaps */
    function buildHead(p) {
      var rows = 49, cols = 56, n = rows * cols, P = new Float32Array(n * 3), N = new Float32Array(n * 3), C = new Float32Array(n * 3), r, c;
      var s = p.style, ph = p.ph, skin = p.skin, hair = p.hair, top = p.top, cheek = tint(skin, [0.95, 0.5, 0.5], 0.14);
      var longH = s === 1, scarf = s === 3, cap = s === 4;
      for (r = 0; r < rows; r++) {
        var a = r / (rows - 1) * PI, cp = cos(a), sp = sin(a), low = cp < 0 ? -cp : 0;
        for (c = 0; c < cols; c++) {
          var th = c / cols * 2 * PI, dx = -sp * sin(th), dz = sp * cos(th), dy = cp;
          var wx = 0.115 * (1 - 0.3 * Math.pow(low, 1.1)) * (1 + 0.05 * Math.exp(-Math.pow((cp + 0.15) / 0.25, 2))), wz = 0.134 * (1 - 0.1 * low);
          var x = dx * wx, y = 0.01 + 0.15 * cp, z = dz * wz;
          // Shape the face directly in the head mesh so it stays connected in profile.
          if (dz > 0) {
            var bridge = Math.exp(-Math.pow(x / 0.017, 2));
            var tip = Math.exp(-Math.pow((y + 0.028) / 0.021, 2));
            z += bridge * (0.021 * tip + 0.013 * Math.exp(-Math.pow(y / 0.051, 2)));
            z += 0.018 * low * dz + 0.007 * dz * Math.exp(-Math.pow((y - 0.036) / 0.018, 2));
            z += 0.017 * dz * Math.exp(-Math.pow((y + 0.103) / 0.041, 2));
          }
          var col = skin, thk = 0, fz = (1 - dz) / 2, h = 0, hl;
          if (cap) {                                                                      /* cap on top, hair below it at the back */
            var cl = 0.5 - 0.45 * Math.pow(fz, 0.8); h = sstp(cl - 0.03, cl + 0.05, dy);
            if (h > 0.02) { thk = h * (0.02 + 0.01 * (dy > 0 ? dy : 0)); col = h > 0.5 ? shade(top, 0.92 + 0.08 * dy) : tint(skin, top, h); }
            var hh = 0.62 - 0.9 * Math.pow(fz, 0.8), h2 = sstp(hh - 0.03, hh + 0.05, dy) * (1 - h);
            if (h2 > 0.4) { thk = 0.014; col = shade(hair, 0.85 + 0.3 * hash(c * 3.7 + ph * 11.3)); }
          } else if (scarf) {                                                              /* headscarf: everything except the face oval */
            var e = (dx / 0.62) * (dx / 0.62) + ((dy + 0.05) / 0.78) * ((dy + 0.05) / 0.78), inFace = dz > 0.05 ? sstp(1.18, 0.98, e) : 0;
            h = 1 - inFace; thk = 0.03 * h * (1 - 0.3 * (dz > 0 ? dz : 0)); col = h > 0.5 ? shade(top, 0.9 + 0.12 * hash(c * 5.1 + r * 0.7 + ph)) : skin;
          } else {
            // Swept fringe and tapered temples. Keep the crown asymmetric.
            var front = sstp(-0.3, 0.88, dz);
            var part = 0.09 * sin(4 * dx + ph) - 0.14 * Math.abs(dx);
            hl = mix(longH ? -0.95 : -0.46, 0.52 + part, front);
            if (!longH) hl += 0.28 * sstp(0.6, 0.95, Math.abs(dx));
            h = sstp(hl - 0.07, hl + 0.09, dy);
            if (h > 0.02) {
              var wave = 0.5 + 0.5 * sin(11 * dx + 4 * dy + ph);
              thk = h * ((longH ? 0.02 : 0.013) + 0.012 * (dy > 0 ? dy : 0) + 0.006 * wave);
              if (s === 0 || s === 5) thk += h * 0.016 * sstp(0.48, 0.96, dy) * (1 + dx);                                    /* a little lift on top */
              if (h > 0.0) {
                var sr = 0.5 + 0.1 * sin(th * 5 + cp * 4 + ph * 2.3) + 0.22 * (hash(c * 3.7 + r * 0.9 + ph * 11.3) - 0.5), sheen = Math.max(0, dy) * Math.max(0, dz + 0.3) * 0.5;
                col = tint(shade(hair, 0.72 + 0.14 * sr), [1, 0.92, 0.85], 0.045 * sheen + 0.006 * wave); col = shade(col, 0.82 + 0.18 * sstp(hl, hl + 0.3, dy)); col = tint(skin, col, sstp(0.25, 0.75, h));
              }
            }
            if (s === 5 && h < 0.3) {                                                      /* short beard */
              var mouth = Math.abs(dx) < 0.32 && dz > 0.7 && dy > -0.72 && dy < -0.45;
              if (!mouth && dz > -0.3 && (dy < -0.62 || (dy < -0.28 && Math.abs(dx) > 0.5))) { thk = 0.008; col = shade(hair, 0.9 + 0.1 * hash(c * 2.3 + r)); }
            }
          }
          if (thk === 0 && dz > 0.45 && dy < 0.05 && dy > -0.45 && Math.abs(dx) > 0.35 && Math.abs(dx) < 0.85) col = cheek;
          var ul = sqrt(dx * dx + dy * dy + dz * dz) || 1, j = (r * cols + c) * 3;
          P[j] = (x + dx / ul * thk) * K; P[j + 1] = (y + dy / ul * thk) * K; P[j + 2] = (z + dz / ul * thk) * K; C[j] = col[0]; C[j + 1] = col[1]; C[j + 2] = col[2];
        }
      }
      gridNormals(P, 3, 0, N, 3, 0, 0, rows, cols);
      return { n: n, rows: rows, cols: cols, P: P, N: N, C: C };
    }
    function buildBun(p) {                          /* a hair bun: a small sphere on the crown */
      var rows = 9, cols = 14, n = rows * cols, P = new Float32Array(n * 3), N = new Float32Array(n * 3), C = new Float32Array(n * 3), r, c;
      for (r = 0; r < rows; r++) {
        var a = r / (rows - 1) * PI, cp = cos(a), sp = sin(a);
        for (c = 0; c < cols; c++) {
          var th = c / cols * 2 * PI, j = (r * cols + c) * 3, k = shade(p.hair, 0.88 + 0.22 * hash(c * 2.9 + r * 1.3 + p.ph));
          P[j] = (-sp * sin(th) * 0.068) * K; P[j + 1] = (0.205 + cp * 0.06) * K; P[j + 2] = (-0.075 + sp * cos(th) * 0.068) * K; C[j] = k[0]; C[j + 1] = k[1]; C[j + 2] = k[2];
        }
      }
      gridNormals(P, 3, 0, N, 3, 0, 0, rows, cols);
      return { n: n, rows: rows, cols: cols, P: P, N: N, C: C };
    }
    function buildShoe(p) {                         /* a shoe: rings from heel to toe, darker sole underneath */
      var zs = [-0.085, -0.07, -0.03, 0.03, 0.09, 0.15, 0.195, 0.22, 0.232], tp = [-0.03, 0.02, 0.035, 0.0, -0.02, -0.04, -0.05, -0.058, -0.07], rx = [0.01, 0.044, 0.05, 0.053, 0.054, 0.05, 0.04, 0.025, 0.006];
      var rows = zs.length, cols = 14, n = rows * cols, P = new Float32Array(n * 3), N = new Float32Array(n * 3), C = new Float32Array(n * 3), r, c; tabs(cols);
      for (r = 0; r < rows; r++) {
        var bt = -0.08, cy = (tp[r] + bt) / 2, ry = (tp[r] - bt) / 2;
        for (c = 0; c < cols; c++) {
          var j = (r * cols + c) * 3, sn = ST[cols][c], k = sn < -0.35 ? shade(p.shoe, 0.35) : tint(p.shoe, [1, 1, 1], 0.08 * (sn > 0.6 ? 1 : 0));
          P[j] = CT[cols][c] * rx[r]; P[j + 1] = cy + sn * ry; P[j + 2] = zs[r]; C[j] = k[0]; C[j + 1] = k[1]; C[j + 2] = k[2];
        }
      }
      gridNormals(P, 3, 0, N, 3, 0, 0, rows, cols);
      return { n: n, rows: rows, cols: cols, P: P, N: N, C: C };
    }
    /* give every person their vertex ranges; returns the shared vertex array and the (never changing) index list */
    function layout(people) {
      var total = 0, grids = [];
      function grid(rows, cols) { var g = { o: total, rows: rows, cols: cols }; total += rows * cols; grids.push(g); return g; }
      people.forEach(function (p) {
        p.head = buildHead(p); p.hg = grid(p.head.rows, p.head.cols);
        p.shoeM = buildShoe(p); p.shoeG = [grid(p.shoeM.rows, p.shoeM.cols), grid(p.shoeM.rows, p.shoeM.cols)];
        p.bun = p.style === 2 ? buildBun(p) : null; p.bunG = p.bun ? grid(p.bun.rows, p.bun.cols) : null;
        p.torsoG = grid(18, 18); p.armG = [grid(19, 10), grid(19, 10)]; p.legG = [grid(15, 12), grid(15, 12)];
        p.curtG = p.style === 1 ? grid(8, 14) : null; p.drapeG = p.style === 3 ? grid(5, 16) : null;
      });
      OUT = new Float32Array(total * 9);
      var idx = [];
      grids.forEach(function (g) {
        for (var r = 0; r < g.rows - 1; r++) for (var c = 0; c < g.cols; c++) {
          var a = g.o + r * g.cols + c, b = g.o + r * g.cols + (c + 1) % g.cols, c2 = g.o + (r + 1) * g.cols + c, d = g.o + (r + 1) * g.cols + (c + 1) % g.cols;
          idx.push(a, b, c2, b, d, c2);
        }
      });
      people.forEach(function (p) {                  /* colours of the rigid parts never change: write them once */
        [[p.head, p.hg], [p.shoeM, p.shoeG[0]], [p.shoeM, p.shoeG[1]], [p.bun, p.bunG]].forEach(function (q) {
          if (!q[0]) return; for (var i = 0; i < q[0].n; i++) { var o = (q[1].o + i) * 9; OUT[o + 6] = q[0].C[i * 3]; OUT[o + 7] = q[0].C[i * 3 + 1]; OUT[o + 8] = q[0].C[i * 3 + 2]; }
        });
      });
      return { V: OUT, I: new Uint32Array(idx), n: total };
    }

    function make(o) {
      var fem = o.style === 1 || o.style === 2 || o.style === 3;
      o.fem = fem; o.ht = (fem ? 0.91 : 0.96) + (o.n % 5) * 0.015; o.bw = fem ? 0.93 : 1.06;
      o.relaxed = !!o.relaxed; o.counterWork = !!o.counterWork; o.boardPresenter = !!o.boardPresenter;
      o.brow = shade(o.hair, 0.7);
      o.sleeve = true; o.glasses = false; o.talk = !o.seated && !o.walk && (o.ph === 1 || o.ph % 2 === 0);
      return o;
    }

    // Retarget the desk, walking and greeting IK to the Rocketbox bind pose.
    // Matrices are uploaded column-major. Joint order is shared with the asset packer.
    function bone(p, i, rotation, target, scale) {
      var pivot = p.actor.pivots[i], m = p.palette, j = 16 * i;
      var offset = sub(target, mul(mv(rotation, pivot), scale));
      for (var k = 0; k < 3; k++) {
        m[j+k] = rotation[k*3]*scale;
        m[j+4+k] = rotation[k*3+1]*scale;
        m[j+8+k] = rotation[k*3+2]*scale;
        m[j+12+k] = offset[k];
      }
      m[j+15] = 1;
    }
    function segment(p, i, root, a, b) {
      var rest = sub(p.actor.pivots[i+1], p.actor.pivots[i]);
      var from = mv(root.R, unit(rest)), to = unit(sub(b,a));
      var axis = cross(from,to), x = axis[0], y = axis[1], z = axis[2];
      var skew = [0,-z,y,z,0,-x,-y,x,0], square = mm(skew,skew);
      var d = Math.max(0.0001, 1 + dot(from,to));
      for (var k = 0; k < 9; k++) skew[k] += (k%4 === 0 ? 1 : 0) + square[k]/d;
      var rotation = mm(skew, root.R);
      bone(p,i,rotation,a,len(sub(b,a))/len(rest));
      return rotation;
    }
    function pose(p, t, HS, SM, greeting) {
      var ht = p.ht, bw = p.bw, tt = t + p.ph * 1.7, seated = p.seated, walk = p.walk, ph = p.ph;
      var yaw = p.ry, x = p.x, wk = 0, phi = 0, cs = 0;
      if (walk) { var a = p.w * t + ph; cs = cos(a); x = p.x + p.amp * sin(a); yaw = PI / 2 * Math.max(-1, Math.min(1, cs * 6)); wk = Math.min(1, abs(cs) * 3); phi = 2 * PI * (p.amp * walked(a)) / 1.4; }
      var root = fr([x, p.y, p.z], R(0, yaw, 0));
      var breathe = sin(tt * 1.5), roll = walk ? 0.045 * sin(phi) * wk : 0.02 * sin(tt * 0.45 + ph);
      var bob = walk ? 0.03 * (1 - cos(2 * phi)) * 0.5 * wk : 0.004 * breathe;
      var sway = walk ? 0.025 * sin(phi) * wk : 0.012 * sin(tt * 0.45 + ph);
      var pelvY = seated ? 0.61 : 0.13 + 0.77 * ht - bob, L = 0.4 * ht;
      function hell(b, f, o, w, h, d, c, e) { ell(b, f, [o[0] * K, o[1] * K, o[2] * K], w * K, h * K, d * K, c, e); }
      var P0 = kid(root, [sway, pelvY, 0], R(0, walk ? 0.1 * sin(phi) * wk : 0, roll));
      /* torso: leans when seated, twists against the hips when walking, breathes */
      var lean = seated ? 0.13 + 0.024 * sin(tt * 0.4) : 0.03 + 0.05 * wk;
      var talkT = p.talk ? 0.05 * sin(tt * 0.9) : 0;
      var T = kid(P0, [0, 0.07 * ht, 0], R(lean + breathe * 0.006, (walk ? -0.14 * sin(phi) * wk : 0) + talkT, -roll * 0.8));
      /* gaze: eyes jump first (saccade), the head follows a moment later */
      var rg = LOOK[walk ? "walk" : seated ? "seated" : "stand"], hold = seated ? 3.4 : 2.6, u = t / hold + ph * 0.37, k0 = Math.floor(u), fu = u - k0;
      function g(k, kk) { return [(hash(k + ph) - 0.5) * 2 * rg[0], rg[2] + (hash(k * 3.1 + ph + kk) - 0.5) * 2 * rg[1]]; }
      var ga = g(k0, 0), gb = g(k0 - 1, 0), ek = sstep(fu * hold / 0.16), hk = sstep(fu * hold / 0.9);
      var eyeY = mix(gb[0], ga[0], ek), eyeP = mix(gb[1], ga[1], ek), headY = mix(gb[0], ga[0], hk) * 0.55, headP = mix(gb[1], ga[1], hk) * 0.55;
      if (walk) headY *= 0.5;
      if (seated) {
        headP = 0.08 + 0.045 * sin(tt * 0.72);
        headY *= 0.6;
      }
      if (p.boardPresenter) {
        // Turn from the client toward the chart while pointing at the next bar.
        headY = 0.66 * sin(tt * 0.82) - 0.06;
        eyeY = headY;
        headP = 0.08 + 0.045 * sin(tt);
      }
      /* blink: every 3–5 s, sometimes twice */
      var bp = 3.2 + hash(ph) * 2.2, bt = (t + ph * 0.83) % bp, blink = bt < 0.16 ? sin(bt / 0.16 * PI) : (hash(Math.floor((t + ph * 0.83) / bp) + ph) > 0.7 && bt > 0.3 && bt < 0.46 ? sin((bt - 0.3) / 0.16 * PI) : 0);
      var open = 1 - blink * 0.97 - Math.max(0, eyeP) * 0.25;
      var speak = p.talk ? Math.max(0, sin(tt * 1.3 + 1)) * (0.5 + 0.5 * abs(sin(tt * 9.3))) : 0;
      var smile = 0.35 + 0.25 * sin(tt * 0.31 + ph) + (p.talk ? 0.2 : 0);

      /* ----- body: continuous meshes on the skeleton ----- */
      var top = p.top, bot = p.bot, skin = p.skin, skinD = shade(skin, 0.92), fm = p.fem, hs = fm ? 1.1 : 1, bz = fm ? 0.012 : 0;
      var neckF = kid(T, [0, 0.495, 0], R(headP * 0.4, headY * 0.4, 0)), hd = kid(neckF, [0, 0.146, 0.014], R(headP * 0.6 + (seated ? 0.07 : 0.0), headY * 0.6, 0.03 * sin(tt * 0.5)));
      var brz = 1 + 0.012 * breathe;
      if (p.actor) {
        var bind = p.actor.pivots;
        var hip = at(P0,[0,seated ? -0.055 : 0,0]);
        var scale = (p.fem ? 0.645 : 0.68)/(bind[1][1]-bind[0][1]);
        var chestPoint = function(i) { return add(hip,mv(T.R,mul(sub(bind[i],bind[0]),scale))); };
        bone(p,0,T.R,hip,scale);
        bone(p,1,hd.R,chestPoint(1),scale);
      } else loft(p.torsoG, [
        [P0, -0.2, 0, 0.004, 0.004, bot], [P0, -0.17, 0, 0.115, 0.095, bot], [P0, -0.1, 0, 0.165 * bw * hs, 0.125, bot], [P0, -0.05, 0, 0.18 * bw * hs, 0.133, bot],
        [P0, -0.044, 0, 0.18 * bw * hs, 0.134, top], [P0, 0.05, 0, 0.168 * bw * hs, 0.126, top],
        [T, 0.04, 0, 0.15 * bw, 0.11, top], [T, 0.14, 0, 0.158 * bw, 0.115, top], [T, 0.26, 0.005, 0.2 * bw * brz, 0.13 + bz, top], [T, 0.36, 0.005, 0.212 * bw * brz, 0.125 + bz, top],
        [T, 0.42, 0, 0.21 * bw, 0.105, top], [T, 0.47, 0, 0.112, 0.087, top],
        [T, 0.489, 0, 0.081, 0.072, shade(top, 0.68)], [neckF, 0.03, 0, 0.062, 0.062, skinD], [neckF, 0.09, 0.004, 0.058, 0.058, skinD], [neckF, 0.12, 0.004, 0.02, 0.02, skinD],
        [neckF, 0.125, 0.004, 0.005, 0.005, skinD], [neckF, 0.13, 0.004, 0.001, 0.001, skinD]]);
      // A shirt collar follows the chest, independent of the head turn.
      if (!p.actor && p.style !== 3 && !p.phones && p.sleeve) {
        [-1, 1].forEach(function (side) {
          var collar = kid(T, [side * 0.055, 0.448, 0.077], R(0.4, side * 0.35, -side * 0.54));
          ell(SM, collar, [0, 0, 0], 0.064, 0.09, 0.019, tint(top, C.white, 0.2));
        });
      }
      var kk;
      for (kk = -1; kk <= 1; kk += 2) {
        var side = kk, gi = side > 0 ? 1 : 0;
        /* arm */
        var sh = at(T, [side * 0.196 * bw, 0.39, 0]), wr, pole;
        if (seated && p.counterWork) {
          wr = at(root, [side * 0.12, 0.974 + 0.006 * sin(tt * 2 + side), 0.5]); pole = mv(root.R, [side * 0.7, -1, -0.3]);
        } else if (seated && p.relaxed) {
          wr = at(root, [side * 0.12, 0.48 + 0.006 * sin(tt * 2 + side), 0.16]); pole = mv(root.R, [side * 0.65, -0.8, 0.2]);
        } else if (seated) {
          wr = at(root, [side * 0.12 + 0.018 * sin(tt * 2 + side), 0.842 + 0.012 * abs(sin(tt * 7 + side * 2 + ph)) * sstp(-0.5, 0.2, sin(tt * 1.2)), 0.51 + 0.012 * sin(tt * 3 + side)]); pole = mv(root.R, [side * 0.7, -1, -0.3]);
        } else if (walk) {
          var sw = -side * 0.24 * cos(phi) * wk; wr = at(root, [side * 0.27, pelvY - 0.08 + 0.05 * Math.max(0, sw) / 0.24, 0.02 + sw]); pole = mv(root.R, [side * 0.4, -0.2, -1]);
        } else if (p.boardPresenter && side > 0) {
          var point = 0.5 + 0.5 * sin(tt * 0.82);
          wr = at(T, [0.31 + 0.055 * point, 0.27 + 0.31 * point, 0.22 + 0.23 * point]);
          pole = mv(root.R, [0.8, -0.5, -0.4]);
        } else if (p.talk && side > 0) {
          wr = at(T, [0.2 + 0.09 * sin(tt * 1.7), 0.18 + 0.08 * sin(tt * 2.3 + 1), 0.3 + 0.09 * sin(tt * 1.3)]); pole = mv(root.R, [0.7, -0.8, -0.2]);
        } else {
          wr = at(P0, [side * 0.27 + 0.01 * sin(tt * 0.7 + side), -0.1 + 0.006 * breathe, 0.03 + 0.012 * sin(tt * 0.6 + side)]); pole = mv(root.R, [side * 0.5, -0.3, -0.8]);
        }
        if (ph === 1 && side > 0 && greeting > 0) {
          var wave = greeting * sstp(0.03, 0.24, cos(tt * 0.85));
          wr = lerp3(wr, at(T, [0.41 + 0.055 * sin(tt * 6), 0.56, 0.26]), wave);
        }
        var joint = 2 + gi * 6;
        if (p.actor) sh = chestPoint(joint);
        var ar = ik(sh, wr, 0.3, 0.28, pole), el = ar[0], wp = ar[1], fd = unit(sub(wp, el)), d1 = unit(sub(el, sh));
        if (p.actor) {
          segment(p,joint,root,sh,el);
          var palm = segment(p,joint+1,root,el,wp);
          bone(p,joint+2,palm,wp,scale);
        } else {
          var sl = p.sleeve ? top : skin, sk = skin, tp = top;
          var ac = [sub(sh, mul(d1, 0.08)), sub(sh, mul(d1, 0.045)), sh, lerp3(sh, el, 0.27), lerp3(sh, el, 0.55), lerp3(sh, el, 0.76), lerp3(sh, el, 0.765),
            sub(el, mul(d1, 0.07)), bez3(sub(el, mul(d1, 0.07)), el, add(el, mul(fd, 0.07)), 0.5), add(el, mul(fd, 0.07)),
            lerp3(el, wp, 0.32), lerp3(el, wp, 0.58), lerp3(el, wp, 0.83), wp, add(wp, mul(fd, 0.006)), add(wp, mul(fd, 0.05)), add(wp, mul(fd, 0.09)), add(wp, mul(fd, 0.125)), add(wp, mul(fd, 0.14))];
          var ar_ = [0.003, 0.04, 0.062, 0.06, 0.056, 0.052, 0.052, 0.048, 0.046, 0.045, 0.044, 0.042, 0.04, 0.036, 0.036, 0.04, 0.038, 0.03, 0.002];
          var acl = [tp, tp, tp, tp, tp, tp, sk, sk, sk, sk, sk, sk, sk, sk, sk, sk, sk, sk, sk];
          if (p.sleeve) acl = [tp, tp, tp, tp, tp, tp, tp, tp, tp, tp, tp, tp, tp, tp, sk, sk, sk, sk, sk];
          if (p.sleeve) acl.fill(sl, 6, 14);
          tube(p.armG[gi], ac, ar_, acl, pole);
        }
        /* leg */
        var hp = at(P0, [side * 0.1 * bw, -0.06, 0]), an, kp, toe = 0;
        if (seated) { an = at(root, [side * 0.13, 0.08, 0.34 + side * 0.045]); kp = mv(root.R, [side * 0.15, 1, 0.4]); }
        else if (walk) {
          var ph2 = phi + (side > 0 ? 0 : PI), uu = (((ph2 / (2 * PI)) % 1) + 1) % 1, fz, fy = 0, AA = 0.385 * wk;
          if (uu < 0.55) { fz = AA * (1 - 2 * uu / 0.55); toe = -0.1 * (1 - uu / 0.55) * wk; } else { var su = (uu - 0.55) / 0.45; fz = -AA + 2 * AA * sstep(su); fy = 0.13 * sin(PI * su) * wk; toe = 0.35 * sin(PI * su) * wk; }
          an = at(root, [side * 0.1, 0.08 + fy, fz + 0.02]); kp = mv(root.R, [0, 0.2, 1]);
        } else { an = at(root, [side * 0.1, 0.08, 0.03 + (side > 0 ? 0.05 : 0)]); kp = mv(root.R, [side * 0.05, 0.1, 1]); }
        if (p.actor) hp = chestPoint(joint+3);
        var lg = ik(hp, an, L, L, kp), kn = lg[0], ak = lg[1], t1 = unit(sub(kn, hp)), t2 = unit(sub(ak, kn));
        if (p.actor) {
          segment(p,joint+3,root,hp,kn);
          segment(p,joint+4,root,kn,ak);
          bone(p,joint+5,R(toe,yaw,0),ak,scale);
          continue;
        }
        var lc = [sub(hp, mul(t1, 0.07)), sub(hp, mul(t1, 0.035)), hp, lerp3(hp, kn, 0.2), lerp3(hp, kn, 0.45), lerp3(hp, kn, 0.7), sub(kn, mul(t1, 0.07)), bez3(sub(kn, mul(t1, 0.07)), kn, add(kn, mul(t2, 0.07)), 0.5), add(kn, mul(t2, 0.07)),
          lerp3(kn, ak, 0.3), lerp3(kn, ak, 0.6), lerp3(kn, ak, 0.85), ak, add(ak, mul(t2, 0.025)), add(ak, mul(t2, 0.035))];
        var lr = [0.003, 0.06, 0.1, 0.092, 0.083, 0.07, 0.06, 0.057, 0.06, 0.062, 0.052, 0.045, 0.042, 0.04, 0.003], lcl = [bot, bot, bot, bot, bot, bot, bot, bot, bot, bot, bot, bot, bot, bot, bot];
        tube(p.legG[gi], lc, lr, lcl, mv(root.R, [0, 0, 1]));
        var foot = kid(fr(ak, R(0, yaw, 0)), [0, 0, 0], R(toe, 0, 0));
        rigid(p.shoeM, foot, p.shoeG[gi].o);
        // Dark lash and iris follow the curvature of the cheek and close as one.
        var gaze = Math.max(-1, Math.min(1, eyeY - headY)) * 0.006;
        var eye = kid(hd, [(side * 0.044 + gaze) * K, 0.004 * K, 0.123 * K],
          R(0, side * 0.43, -side * 0.05));
        hell(SM, eye, [0, 0, 0], 0.039, 0.004 + 0.009 * open, 0.012, DARK);
        hell(SM, eye, [0, -0.002, 0], 0.015, 0.017 * open, 0.013, p.iris);
        var brow = kid(hd, [side * 0.045 * K, (0.03 + 0.004 * speak) * K, 0.126 * K],
          R(0, side * 0.46, -side * 0.105));
        hell(SM, brow, [0, 0, 0], 0.049, fm ? 0.006 : 0.009, 0.011, p.brow);
        if (p.style !== 3) hell(SM, hd, [side * 0.112, -0.007, -0.003], 0.025, 0.051, 0.032, skin);
      }
      if (p.actor) return;
      rigid(p.head, hd, p.hg.o);
      var lip = tint(skin, hex("#6e3436"), 0.74);
      hell(SM, hd, [0, -0.061, 0.119], 0.047 + 0.009 * smile, 0.006 + 0.009 * speak, 0.012, lip);
      var s = p.style;
      if (s === 4) { var br = kid(hd, [0, 0.07 * K, 0.125 * K], R(-0.12, 0, 0)); hell(SM, br, [0, 0, 0], 0.22, 0.022, 0.15, shade(top, 0.9)); }
      if (s === 2) rigid(p.bun, hd, p.bunG.o);
      var hcol = shade(p.hair, 0.95), hcol2 = shade(p.hair, 0.8), sg = 0.012 * sin(tt * 1.1 + ph);
      if (s === 1) loft(p.curtG, [
        [T, 0.27, -0.07, 0.125 + sg, 0.05, hcol2], [T, 0.36, -0.08, 0.128, 0.052, hcol], [T, 0.47, -0.075, 0.125, 0.056, hcol2], [neckF, 0.1, -0.07, 0.13, 0.07, hcol],
        [hd, -0.1 * K, -0.115 * K, 0.135 * K, 0.065 * K, hcol2], [hd, 0, -0.125 * K, 0.145 * K, 0.05 * K, hcol], [hd, 0.08 * K, -0.125 * K, 0.13 * K, 0.04 * K, hcol2], [hd, 0.15 * K, -0.1 * K, 0.06 * K, 0.02 * K, hcol]]);
      if (s === 3) loft(p.drapeG, [[T, 0.26, 0, 0.245 * bw, 0.17, shade(top, 0.95)], [T, 0.38, 0, 0.215 * bw, 0.15, top], [T, 0.47, 0, 0.14, 0.12, shade(top, 1.04)], [neckF, 0.1, 0, 0.125, 0.115, top], [hd, -0.08 * K, -0.02 * K, 0.15 * K, 0.14 * K, top]]);
      if (p.phones) {
        var q2; for (q2 = 0; q2 <= 6; q2++) { var an2 = (q2 / 6 - 0.5) * PI; hell(SM, hd, [sin(an2) * 0.16, 0.012 + cos(an2) * 0.165, -0.015], 0.028, 0.028, 0.028, [0.12, 0.12, 0.22]); }
        hell(SM, hd, [-0.16, 0, 0], 0.05, 0.1, 0.09, [0.45, 0.33, 1]); hell(SM, hd, [0.16, 0, 0], 0.05, 0.1, 0.09, [0.45, 0.33, 1]);
        hell(SM, hd, [0.13, -0.075, 0.09], 0.014, 0.014, 0.11, [0.12, 0.12, 0.22]);
      }
    }
    return { make: make, pose: pose, Buf: Buf, layout: layout };
  })();

  /* ---------- the building (data only) ---------- */
  var C = {
    wall: hex("#e7e4f6"), wall2: hex("#cfcce8"), dark: hex("#141935"), dark2: hex("#222850"), wood: hex("#c99b69"), wood2: hex("#9b6f48"), floor: hex("#a98260"),
    floorL: hex("#d9d4ec"), violet: hex("#7c5cff"), violetD: hex("#4b36b8"), cyan: hex("#36dff2"), mint: hex("#34d6a0"), amber: hex("#ffc24b"), pink: hex("#ff7fb0"),
    green: hex("#518555"), green2: hex("#255741"), pot: hex("#262b55"), sofa: hex("#5a45c9"), sofa2: hex("#39407a"), white: hex("#f6f5ff"), steel: hex("#8f95b8"), skin: hex("#e3b08c"), skin2: hex("#a9704f"),
    ground: hex("#0d1030"), path: hex("#1c2147"), screen: hex("#5ee8ff")
  };
  function build() {
    var S = { cushion: { o: [], g: [] }, cube: { o: [], g: [] }, cyl: { o: [], g: [] }, sph: { o: [], g: [] } }, zones = [], lights = [], people = [];
    function add(mesh, pass, cx, cy, cz, w, h, d, col, o) {
      o = o || {};
      S[mesh][pass].push(cx, cy, cz, w, h, d, o.rx || 0, o.ry || 0, o.rz || 0, col[0], col[1], col[2], o.e || 0, o.g || 0, o.ph || 0, o.a || (col === C.wood || col === C.floor || col === C.wood2 || col === bronze ? 8 : 0));
    }
    function pad(x, y, z, w, h, d, col, ry, rx) {
      add("cushion", "o", x, y, z, w, h, d, col, { ry: ry, rx: rx });
    }
    function contact(x, y, z, w, d, ry, phase) {
      add("cube", "g", x, y + 0.008, z, w, 0.002, d, C.dark, { g: 3, ry: ry, a: phase == null ? 0 : 11, ph: phase });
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
    var stone = hex("#fff3e8"), bronze = hex("#af7348"), lamp = hex("#ffcf86");
    // A continuous podium with recessed stair lighting and individual pavers.
    B(0, -0.36, 1.6, 23.4, 0.26, 15.6, stone);
    for (var tile = -9; tile <= 9; tile++) {
      for (var row = 0; row < 3; row++)
        B(tile * 1.22, -0.19, 6.35 + row * 1.18, 1.2, 0.1, 1.16, row % 2 ? C.steel : hex("#acaebf"));
    }
    B(0, -0.09, 6.22, 5.8, 0.12, 1.24, stone);
    B(0, -0.11, 6.85, 5.66, 0.035, 0.025, lamp, { e: 2 });
    B(0, -0.13, 7.16, 6.1, 0.085, 0.61, stone);
    B(0, -0.155, 7.77, 6.38, 0.065, 0.61, stone);
    /* plinth & structure */
    Bc(X0 - 0.4, -0.3, Z0 - 0.3, X1 + 0.4, -0.03, Z1 + 0.5, C.dark2); /* top kept just below the floor slab: two faces at the same height flickered as stripes */
    // Continuous bullnose corners: the fascia, shadow gap and inlay follow the same radius.
    function fascia(y, height, color, emission) {
      var opts = { e: emission || 0 };
      B(0, y, 5.92, 19.6, height, 1.54, color, opts);
      [-1, 1].forEach(function (side) {
        Cy(side * 9.8, y, 5.59, 1.1, height, color, opts);
        B(side * 10.36, y, -0.14, 1.08, height, 11.46, color, opts);
      });
    }
    function halo(x, y, z, radius) {
      [-1, 1].forEach(function (side) {
        Cy(x + side * radius * 0.72, y + 0.35, z, 0.012, 0.7, C.dark);
      });
      for (var i = 0; i < 36; i++) {
        var a = i * Math.PI / 18, u = x + radius * Math.cos(a), v = z + radius * Math.sin(a);
        B(u, y, v, 0.06, 0.055, radius * 0.18, lamp, { ry: -a, e: 3.5 });
        B(u, y + 0.052, v, 0.064, 0.05, radius * 0.18, bronze, { ry: -a });
      }
    }
    F.forEach(function (fy, fi) {
      /* slab (floor) — wood on floors, lighter in lobby */
      Bc(X0, fy - 0.3, Z0, X1, fy, Z1, fi === 0 ? C.floorL : C.floor);
      // Recessed glazing, pearl slab edges and oak screens on the return wall.
      var top = fy + H;
      fascia(top + 0.15, 0.4, stone);
      fascia(top - 0.085, 0.07, C.violetD, 0.65);
      fascia(top - 0.145, 0.05, C.dark);
      halo([0, 3.4, -6.4][fi], top - 0.71, fi === 1 ? 0.4 : 2.3, 1.26);
      [-1, 1].forEach(function (side) {
        B(side * 10.32, fy + H / 2, -0.15, 0.04, H, 11.3, C.dark);
        for (var n = 0; n < 27; n++) {
          B(side * 10.52, fy + H / 2, -5.55 + n * 0.42, 0.36, H, 0.14, n % 3 ? bronze : C.wood);
        }
      });
      for (var pane = -5; pane <= 5; pane++) {
        if (Math.abs(pane) === 5 || (fi === 0 && Math.abs(pane) === 1)) B(pane * 1.665, fy + H / 2, 5.61, 0.065, H, 0.1, C.dark);
        B(pane * 1.85, top - 0.18, 6.27, 0.23, 0.06, 0.21, lamp, { e: 3 });
      }
      B(0, fy + 3.17, 5.62, 20, 0.09, 0.1, C.dark);
      B(0, fy + 0.04, 5.62, 20, 0.08, 0.1, C.dark);
      // Indirect cove and vertical timber panels along the interior wall.
      B(0, top - 0.16, -5.35, 19.9, 0.08, 0.15, lamp, { e: 2.4 });
      for (var slat = 0; slat < 14; slat++)
        B(5.4 + slat * 0.3, fy + 1.58, -5.44, 0.21, 3.16, 0.14, C.wood2);
      /* side + back walls (opaque cut-away shell) */
      Bc(X0 - 0.3, fy, Z0 - 0.3, X0, fy + H, Z1, C.wall2);
      Bc(X1, fy, Z0 - 0.3, X1 + 0.3, fy + H, Z1, C.wall2);
      Bc(X0, fy, Z0 - 0.3, X1, fy + H, Z0, C.wall);
      // Warm wall washers and inset timber lining.
      [-8.9, -4.6, 0, 4.6, 8.9].forEach(function (x) {
        Cy(x, top - 0.055, 4.65, 0.125, 0.065, lamp, { e: 3 });
      });
      if (fi > 0) B(0, fy + 1.6, -5.48, 19.9, 3.2, 0.03, C.wood);
      /* ceiling strip lights */
      for (var cx = -7.5; cx <= 7.6; cx += 5) Bc(cx - 1.2, fy + H - 0.05, -0.3, cx + 1.2, fy + H, 0.3, lamp, { e: 2.2 });
    });
    /* roof slab */
    var RY = F[2] + H;
    Bc(X0 - 0.4, RY, Z0 - 0.4, X1 + 0.4, RY + 0.35, Z1, C.dark2);
    // Glazed lobby entrance with a slim canopy and brass pulls.
    B(0, 2.95, 6.4, 5.5, 0.16, 1.62, bronze);
    B(0, 2.91, 7.22, 5.35, 0.04, 0.03, lamp, { e: 2.6 });
    [-1, 1].forEach(function (side) {
      var door = { a: 9, ph: side };
      add("cube", "g", side * 0.83, 1.43, 5.66, 1.66, 2.86, 0.035, C.cyan, { a: 9, ph: side, g: 1 });
      B(side * 0.04, 1.43, 5.68, 0.055, 2.86, 0.1, C.dark, door);
      B(side * 0.21, 1.28, 5.78, 0.05, 0.85, 0.06, C.wood, door);
    });
    /* columns + front glass facade */
    [-10, -3.3, 3.3, 10].forEach(function (x) { Bc(x - 0.14, 0, Z1 - 0.14, x + 0.14, RY, Z1 + 0.14, C.dark); });
    G(X0, 0, 5.55, -1.66, H, 5.58, C.cyan);
    G(1.66, 0, 5.55, X1, H, 5.58, C.cyan);
    F.slice(1).forEach(function (fy) { G(X0, fy, 5.55, X1, fy + H, 5.58, C.cyan); });

    /* ---------- helpers: furniture ---------- */
    function desk(x, y, z, w, d, ry, top) { contact(x, y, z, w * 1.54, d * 1.98, ry); var c = Math.cos(ry || 0), s = Math.sin(ry || 0); B(x, y + 0.74, z, w, 0.06, d, top || C.wood, { ry: ry }); [[-1, -1], [1, -1], [1, 1], [-1, 1]].forEach(function (q) { var lx = q[0] * (w / 2 - 0.08), lz = q[1] * (d / 2 - 0.08); B(x + lx * c + lz * s, y + 0.37, z - lx * s + lz * c, 0.05, 0.74, 0.05, C.dark, { ry: ry }); }); }

    function chair(x, y, z, ry, col) {

      var textile = col === C.violetD ? hex("#715d91") : hex("#35405b");
      var back = workstationPoint(x, z, 0, -0.24, ry);
      contact(x, y, z, 1.15, 1.02, ry);
      pad(x, y + 0.45, z, 0.56, 0.13, 0.52, textile, ry);
      pad(back[0], y + 0.78, back[1], 0.54, 0.64, 0.115, textile, ry, -0.12);
      Cy(x, y + 0.26, z, 0.041, 0.34, C.steel);
      for (var i = 0; i < 5; i++) {
        var a = ry + i * Math.PI * 0.4;
        B(x + Math.sin(a) * 0.14, y + 0.095, z + Math.cos(a) * 0.14, 0.04, 0.035, 0.29, C.dark, { ry: a });
        Sp(x + Math.sin(a) * 0.26, y + 0.047, z + Math.cos(a) * 0.26, 0.047, C.dark);
      }
      [-1, 1].forEach(function (side) {
        var p = workstationPoint(x, z, side * 0.275, -0.04, ry);
        B(p[0], y + 0.55, p[1], 0.027, 0.24, 0.035, C.dark, { ry: ry });
        B(p[0], y + 0.67, p[1], 0.056, 0.037, 0.3, C.dark, { ry: ry });
      });
    }
    function workstationPoint(x, z, lx, lz, ry) { return [x + Math.cos(ry) * lx + Math.sin(ry) * lz, z - Math.sin(ry) * lx + Math.cos(ry) * lz]; }
    function stationery(x, y, z, ry, cover, lift) {
      lift = lift || 0;
      var p = workstationPoint(x, z, -0.5, 0.02, ry), pen = workstationPoint(x, z, -0.5, 0.08, ry);
      B(p[0], y + 0.79 + lift, p[1], 0.34, 0.025, 0.25, cover || C.violetD, { ry: ry });
      B(p[0], y + 0.807 + lift, p[1], 0.31, 0.012, 0.22, C.white, { ry: ry });
      B(p[0], y + 0.817 + lift, p[1] - Math.cos(ry) * 0.012, 0.34, 0.008, 0.25, cover || C.cyan, { ry: ry });
      add("cyl", "o", pen[0], y + 0.83 + lift, pen[1], 0.018, 0.24, 0.018, C.amber, { ry: ry, rz: Math.PI / 2 });
      B(pen[0] + Math.cos(ry) * 0.13, y + 0.83 + lift, pen[1] - Math.sin(ry) * 0.13, 0.045, 0.012, 0.025, C.pink, { ry: ry });
    }
    function keyboard(x, y, z, ry) {
      var p = workstationPoint(x, z, 0, 0.1, ry), pad = workstationPoint(x, z, 0.03, 0.1, ry);
      B(p[0], y + 0.79, p[1], 0.58, 0.022, 0.18, C.dark2, { ry: ry });
      B(pad[0], y + 0.805, pad[1], 0.11, 0.006, 0.07, C.steel, { ry: ry });
    }
    function monitor(x, y, z, ry, on) { var s = Math.sin(ry || 0), c = Math.cos(ry || 0); B(x, y + 0.77, z, 0.12, 0.04, 0.1, C.dark); B(x, y + 1.02, z, 0.62, 0.36, 0.03, C.dark, { ry: ry }); B(x + s * 0.02, y + 1.02, z + c * 0.02, 0.56, 0.31, 0.02, on || C.screen, { ry: ry, e: 0.9, a: 10, ph: x * 3 + z }); }
    function drawLaptop(x, y, z, ry, lift) {
      lift = lift || 0;
      var s = Math.sin(ry), c = Math.cos(ry), frontX = x + s * 0.055, frontZ = z + c * 0.055;
      var screenX = x - s * 0.17, screenZ = z - c * 0.17, faceX = screenX + s * 0.022, faceZ = screenZ + c * 0.022;
      B(x, y + 0.79 + lift, z, 0.48, 0.03, 0.36, C.steel, { ry: ry });
      B(frontX, y + 0.811 + lift, frontZ, 0.43, 0.008, 0.245, C.dark2, { ry: ry });
      [-0.045, -0.005, 0.035].forEach(function (row) {
        var keyLine = workstationPoint(x, z, 0, row, ry);
        B(keyLine[0], y + 0.817 + lift, keyLine[1], 0.36, 0.006, 0.012, C.steel, { ry: ry });
      });
      B(x + s * 0.115, y + 0.817 + lift, z + c * 0.115, 0.1, 0.006, 0.065, C.steel, { ry: ry });
      B(screenX, y + 0.946 + lift, screenZ, 0.48, 0.30, 0.028, C.dark, { ry: ry, rx: -0.14 });
      B(faceX, y + 0.946 + lift, faceZ, 0.435, 0.257, 0.012, C.screen, { ry: ry, rx: -0.14, e: 0.7, a: 10, ph: x + z * 2 });
      var badge = workstationPoint(screenX, screenZ, 0, -0.021, ry);
      B(badge[0], y + 0.946 + lift, badge[1], 0.055, 0.055, 0.005, C.steel, { ry: ry, rx: -0.14 });
    }
    // The display faces local +Z. Keep the seat explicit even when its occupant is hidden.
    function laptop(x, y, z, seatYaw, lift, supplies) {
      var screenYaw = seatYaw + Math.PI;
      drawLaptop(x, y, z, screenYaw, lift);
      if (supplies !== false) stationery(x, y, z, screenYaw, C.sofa2, lift);
    }
    function lampDesk(x, y, z, col) { Cy(x, y + 0.78, z, 0.07, 0.03, C.dark); B(x, y + 0.98, z, 0.02, 0.4, 0.02, C.dark); B(x + 0.08, y + 1.18, z, 0.18, 0.04, 0.08, col || C.amber, { e: 1.6 }); }
    function plant(x, y, z, s, o) {
      s = s || 1; contact(x, y, z, s, s, 0); Cy(x, y + 0.22 * s, z, 0.24 * s, 0.44 * s, C.pot); Cy(x, y + 0.46 * s, z, 0.27 * s, 0.05 * s, C.dark2);
      Cy(x, y + 0.72 * s, z, 0.022 * s, 0.54 * s, C.green2);
      for (var leaf = 0; leaf < (o === "s" ? 5 : 10); leaf++) {
        var angle = leaf * 2.4, radius = (0.2 - 0.012 * leaf) * s;
        add("sph", "o", x + Math.sin(angle) * radius, y + (0.67 + leaf * 0.05) * s,
          z + Math.cos(angle) * radius, 0.16 * s, 0.58 * s, 0.075 * s,
          leaf % 3 ? C.green : C.green2, { rx: 0.98 - leaf * 0.085, ry: angle, a: 2, ph: x + z + leaf });
      }
    }
    /* trees: tapered trunk with roots, clustered canopies of several greens; round, olive, pine and cypress kinds */
    var TG = [C.green, C.green2, hex("#8cad56"), hex("#436f42")], OLV = [hex("#708b35"), hex("#537328"), hex("#a0b84e")], BARK = hex("#6d4b33");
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
      Cy(x, y + 0.6 * s, z, 0.12 * s, 1.2 * s, BARK); Cy(x + 0.04 * s, y + 1.6 * s, z, 0.09 * s, 1.1 * s, BARK);
      [-1, 1].forEach(function (k) { add("cyl", "o", x + 0.28 * k * s, y + 2.15 * s, z + 0.05 * s, 0.09 * s, 0.9 * s, 0.09 * s, BARK, { rz: -0.7 * k }); });
      var pal = kind === "olive" ? OLV : TG, n = 8;
      for (var i = 0; i < n; i++) {
        var ang = i / n * 6.283 + r(i) * 0.6, rad = i ? 0.7 + r(i + 9) * 0.35 : 0, hh = 2.7 + (i % 3) * 0.32 + (i ? 0 : 0.5), w = 1.15 - (i % 3) * 0.14 + r(i + 3) * 0.2;
        mk(Math.cos(ang) * rad, hh, Math.sin(ang) * rad, w * 1.15, w * 0.95, w * 1.1, pal[(i + (r(i) > 0.5 ? 1 : 0)) % pal.length]);
      }
      mk(0, 3.35, 0, 1.1, 0.9, 1.1, pal[2 % pal.length]);
      for (var leaf = 0; leaf < 48; leaf++) {
        var az = leaf * 2.4, height = r(leaf + 15) * 2 - 1;
        var reach = Math.sqrt(1 - height * height) * (1.05 + r(leaf + 70) * 0.26);
        mk(Math.sin(az) * reach, 3 + height * 0.97, Math.cos(az) * reach,
          0.53, 0.54, 0.46, pal[leaf % pal.length]);
      }
    }
    function shrub(x, y, z, s, col) { col = col || C.green2; var q = [[0, 0.28, 0, 0.62], [0.36, 0.22, 0.05, 0.46], [-0.34, 0.2, 0.1, 0.44], [0.05, 0.42, -0.1, 0.4]]; q.forEach(function (c, i) { add("sph", "o", x + c[0] * s, y + c[1] * s, z + c[2] * s, c[3] * s * 1.15, c[3] * s * 0.9, c[3] * s * 1.1, i % 2 ? TG[0] : col, { a: 2, ph: x + i }); }); }
    function flowers(x, y, z, n, cols) { for (var i = 0; i < n; i++) Sp(x + (i % 4) * 0.22 - 0.33, y + 0.5 + (i % 2) * 0.05, z + Math.floor(i / 4) * 0.2 - 0.1, 0.07, cols[i % cols.length], { a: 2, ph: i + x }); }
    function sofa(x, y, z, ry, w, col) {
      var fabric = col === C.sofa ? hex("#977fae") : hex("#556382");
      contact(x, y, z, w * 1.45, 1.85, ry);
      pad(x, y + 0.23, z, w, 0.29, 0.99, fabric, ry);
      [-1, 1].forEach(function (side) {
        var arm = workstationPoint(x, z, side * (w / 2 - 0.1), 0, ry);
        pad(arm[0], y + 0.46, arm[1], 0.215, 0.56, 0.97, fabric, ry);
        var seat = workstationPoint(x, z, side * (w - 0.4) / 4, 0.09, ry);
        var back = workstationPoint(x, z, side * (w - 0.4) / 4, -0.37, ry);
        pad(seat[0], y + 0.405, seat[1], (w - 0.4) / 2, 0.18, 0.79, fabric, ry);
        pad(back[0], y + 0.65, back[1], (w - 0.4) / 2, 0.66, 0.24, fabric, ry, -0.13);
        var pillow = workstationPoint(x, z, side * (w / 2 - 0.5), -0.125, ry);
        pad(pillow[0], y + 0.69, pillow[1], 0.42, 0.42, 0.17, side > 0 ? stone : C.wall2, ry - side * 0.24, -0.2);
      });
    }
    // Muted fabrics keep the moving figures distinct from navigation markers.
    var SKINS = [hex("#eec3a5"), hex("#d49d79"), hex("#b47b5b"), hex("#8d5a3b")];
    var HAIRS = [hex("#211c27"), hex("#422f25"), hex("#58382a"), hex("#775138"), hex("#1b1b24")];
    var SHIRTS = [hex("#445e84"), hex("#c29a6b"), hex("#985e77"), hex("#427973"), hex("#74669d"), hex("#e1d9cd"), hex("#617c70")];
    var PANTS = [hex("#343649"), hex("#252638"), hex("#414c60")], SHOE = hex("#221f27");
    /* only a handful of people (by their id) so the building feels calm and every figure can be read clearly */
    var KEEP = [1, 2, 4, 5, 8, 9, 11, 13, 20, 21, 22, 24, 26, 31, 34, 41, 43, 50, 51, 60, 61, 62];
    function figure(x, y, z, ry, shirt, seated, ph, walk, relaxed, counterWork, boardPresenter) {
      if (!walk && KEEP.indexOf(ph) < 0) return;
      var seed = Math.abs(x * 13 + z * 7 + (ph || 0) * 3), n = Math.floor(seed), P = ph || 0;
      var IRIS = [hex("#4a3322"), hex("#2f4a6b"), hex("#3f5f3f"), hex("#5a3b24")];
      if (!seated) contact(x, y, z, 0.96, 0.76, ry, walk ? P : null);
      people.push(Rig.make({
        x: x, y: y, z: z, ry: ry, seated: seated, relaxed: !!relaxed, counterWork: !!counterWork, boardPresenter: !!boardPresenter, walk: !!walk, ph: P, n: n, amp: 3.3, w: 0.3,
        style: P === 26 ? 0 : P === 1 ? 3 : [0, 1, 2, 5, 0, 3, 1, 4, 2, 0, 5, 1][(n * 5 + P) % 12],                                  /* 0 short · 1 long · 2 bun · 3 headscarf · 4 cap · 5 short + beard */
        top: P === 26 ? C.sofa2 : P === 1 ? hex("#4f3d6d") : SHIRTS[(n + 1) % SHIRTS.length], bot: PANTS[n % PANTS.length], skin: SKINS[(n * 3 + 2) % SKINS.length], hair: HAIRS[(n * 7 + 3) % HAIRS.length],
        shoe: SHOE, iris: IRIS[n % IRIS.length], phones: seated && !counterWork && P !== 24 && n % 3 === 0
      }));
    }
    function person(x, y, z, ry, shirt, seated, ph, relaxed, counterWork, boardPresenter) { figure(x, y, z, ry, shirt, seated, ph, false, relaxed, counterWork, boardPresenter); }
    function walker(x, z, shirt, ph) { figure(x, 0, z, 1.57, shirt, false, ph, true); }
    function pendant(x, y, z) {
      B(x, y + 0.35, z, 0.014, 0.7, 0.014, C.dark);
      Cy(x, y + 0.07, z, 0.07, 0.16, bronze);
      Cy(x, y, z, 0.18, 0.12, C.dark);
      Cy(x, y - 0.065, z, 0.163, 0.022, lamp, { e: 3 });
    }
    function shelf(x, y, z) {
      B(x, y, z, 1.65, 0.065, 0.4, bronze);
      B(x, y - 0.045, z + 0.14, 1.55, 0.035, 0.04, lamp, { e: 2 });
      for (var book = 0; book < 5; book++) {
        var h = 0.28 + 0.055 * (book % 3);
        B(x - 0.68 + book * 0.096, y + 0.035 + h / 2, z, 0.086, h, 0.22,
          [C.sofa2, stone, C.wood2, C.wall2, C.green2][book]);
      }
      plant(x + 0.44, y + 0.04, z, 0.4);
    }
    function glassBox(x0, y0, z0, x1, y1, z1, tint, doorSide) { /* thin glass walls with dark frames */
      var t = 0.05;
      G(x0, y0, z0, x1, y1, z0 + t, tint); G(x0, y0, z1 - t, x1, y1, z1, tint); G(x0, y0, z0, x0 + t, y1, z1, tint); G(x1 - t, y0, z0, x1, y1, z1, tint);
      [[x0, z0], [x1, z0], [x0, z1], [x1, z1]].forEach(function (p) { Bc(p[0] - 0.04, y0, p[1] - 0.04, p[0] + 0.04, y1, p[1] + 0.04, C.dark); });
      Bc(x0, y1 - 0.06, z0, x1, y1, z0 + 0.06, C.dark); Bc(x0, y1 - 0.06, z1 - 0.06, x1, y1, z1, C.dark);
    }
    // Extrude the wordmark in horizontal runs once, using the existing instanced mesh.
    function wordmark(cx, base, z, scale, depth) {
      var mask = document.createElement("canvas");
      mask.width = 480; mask.height = 100;
      var ctx = mask.getContext("2d", { willReadFrequently: true });
      ctx.font = "bold 112px Arial, sans-serif";
      ctx.textAlign = "center";
      ctx.fillText("NEXUS", 240, 88);
      var pixels = ctx.getImageData(0, 0, mask.width, mask.height).data;
      var face = depth > 0.1 ? hex("#793e99") : hex("#e4dafa");
      for (var y = 0; y < mask.height; y++) {
        var start = -1;
        for (var x = 0; x <= mask.width; x++) {
          if (x < mask.width && pixels[(y * mask.width + x) * 4 + 3] >= 128) {
            if (start < 0) start = x;
          } else if (start >= 0) {
            B(cx + ((x + start) / 2 - 240) * scale, base + (88 - y) * scale,
              z, (x - start) * scale, scale, depth, face, { e: depth > 0.1 ? 1.15 : 0.95 });
            start = -1;
          }
        }
      }
    }
    /* ================= GROUND FLOOR ================= */
    var y0 = F[0];
    /* lobby (left): reception, sofas, plants, NEXUS wall logo */
    contact(-8.3, y0, -3.4, 5.6, 2.5, 0);
    B(-8.3, y0 + 0.55, -3.4, 3.4, 1.1, 0.9, C.dark2); B(-8.3, y0 + 1.12, -3.4, 3.5, 0.06, 1.0, C.wood);
    for (var rib = 0; rib < 28; rib++)
      B(-9.92 + rib * 0.12, 0.57, -2.92, 0.09, 0.96, 0.08, C.wood);
    B(-8.3, 0.09, -2.9, 3.32, 0.04, 0.04, lamp, { e: 2.5 });
    monitor(-8.8, y0 + 0.36, -3.5, Math.PI, C.screen); keyboard(-8.8, y0 + 0.36, -3.5, Math.PI); stationery(-8.8, y0 + 0.36, -3.5, Math.PI, C.violet); person(-8.4, y0, -4.4, 0, C.violet, false, 1);
    sofa(-6.6, y0, 1.8, 0, 3, C.sofa); sofa(-8.9, y0, 2.6, Math.PI / 2, 2.4, C.sofa2); B(-7.2, y0 + 0.2, 2.8, 1.5, 0.05, 0.9, C.wood2); B(-7.2, y0 + 0.18, 2.8, 1.2, 0.36, 0.7, C.dark);
    plant(-9.4, y0, 4.6, 1.5); plant(-4.1, y0, -4.8, 1.3); plant(-4.1, y0, 3.8, 1);
    person(-7.4, y0, 0.6, 2.6, C.cyan, false, 2); person(-6.2, y0, 0.9, -2.5, C.amber, false, 3);
    B(-6.75, 1.55, -5.43, 6.45, 3.1, 0.12, C.dark2);
    wordmark(-6.9, 2.05, -5.31, 0.007, 0.08);
    for (var trim = 0; trim < 9; trim++) {
      B(-4.85 + trim * 0.15, 1.55, -5.3, 0.09, 3.1, 0.18, bronze);
      B(-9.94, 1.55, -5.2 + trim * 0.15, 0.1, 3.1, 0.09, bronze);
    }
    plant(-5.4, 0, -4.25, 1.42);
    B(-9.91, 1.95, -1.38, 0.08, 1.56, 2.35, C.dark);
    B(-9.86, 1.95, -1.38, 0.04, 1.45, 2.23, stone);
    [C.violetD, C.violet, C.amber, C.dark2].forEach(function (color, index) {
      B(-9.82, 1.95, -2.11 + 0.48 * index, 0.035, 1.04, 0.4, color, { rx: -0.22 });
    });
    light(-7.5, y0 + 3.0, 0, [1, 0.7, 0.42], 1.7);
    /* partition lobby | café */
    G(-3.5, y0, Z0, -3.45, y0 + H, 1.5, C.cyan);
    /* café: counter + stools + pendants */
    B(-0.2, y0 + 0.55, -3.6, 4.6, 1.1, 0.9, C.dark2); B(-0.2, y0 + 1.12, -3.6, 4.7, 0.06, 1.0, C.wood);
    for (var panel = 0; panel < 23; panel++)
      B(-2.4 + panel * 0.2, 0.56, -3.11, 0.18, 0.96, 0.08, bronze);
    B(-0.2, 1.04, -3.06, 4.56, 0.035, 0.04, lamp, { e: 2 });
    for (var s = -2; s <= 2; s++) { Cy(-0.2 + s * 1.0, y0 + 0.7, -2.6, 0.205, 0.09, C.sofa2); Cy(-0.2 + s * 1.0, y0 + 0.35, -2.6, 0.03, 0.7, C.steel); Cy(-0.2 + s * 1.0, y0 + 0.3, -2.6, 0.2, 0.03, C.steel); Cy(-0.2 + s, 0.025, -2.6, 0.21, 0.04, C.dark); contact(-0.2 + s, 0, -2.6, 0.92, 0.9, 0); }
    walker(3.1, 4.38, C.mint, 70); person(-1.2, y0, -4.4, 0, C.amber, false, 4); person(-1.2, y0 + 0.2, -2.6, 3.14, C.pink, true, 5, false, true);
    /* Cafe guest is visibly working at the counter: place a laptop in front of them. */
    laptop(-1.2, y0 + 0.2, -3.44, Math.PI, 0.15);
    [-2.23, 1.87].forEach(function (x) {
      shelf(x, 1.74, -5.24);
      shelf(x, 2.47, -5.24);
    });
    // A clock between the shelves, using the device's local time.
    var now = new Date(), minutes = now.getMinutes();
    var clockX = -0.18, clockY = 2.18;
    Cy(clockX, clockY, -5.39, 0.435, 0.09, bronze, { rx: Math.PI / 2 });
    Cy(clockX, clockY, -5.335, 0.398, 0.035, stone, { rx: Math.PI / 2 });
    for (var tick = 0; tick < 12; tick++) {
      var angle = tick * Math.PI / 6;
      B(clockX + 0.338 * Math.sin(angle), clockY + 0.338 * Math.cos(angle), -5.31,
        0.018, 0.052, 0.01, C.dark, { rz: -angle });
    }
    [now.getHours() / 12 + minutes / 720, minutes / 60].forEach(function (turn, i) {
      var a = turn * Math.PI * 2, len = i ? 0.31 : 0.2;
      B(clockX + len * Math.sin(a) / 2, clockY + len * Math.cos(a) / 2, -5.28,
        0.027, len, 0.02, C.dark, { rz: -a });
    });
    desk(0, y0, 1.8, 2.4, 1.1, 0, C.wood); chair(0, y0, 2.65, Math.PI, C.violetD); chair(0, y0, 0.95, 0, C.violetD); laptop(0, y0, 1.8, Math.PI, 0, false); person(0, y0, 2.65, Math.PI, C.mint, true, 6);
    pendant(-1.5, y0 + 2.7, -1.5, C.amber); pendant(0.5, y0 + 2.7, -1.5, C.amber); pendant(2.2, y0 + 2.7, -1.5, C.amber); plant(2.6, y0, -4.6, 1.2);
    light(-0.5, y0 + 2.6, -0.5, [1, 0.72, 0.4], 1.7);
    /* services: coffee machine + printer on the counter, IT technician, cleaning trolley */
    B(-1.7, y0 + 1.42, -3.7, 0.5, 0.56, 0.4, C.dark); B(-1.7, y0 + 1.3, -3.48, 0.3, 0.06, 0.04, C.amber, { e: 1.8 });
    B(1.4, y0 + 1.27, -3.6, 0.62, 0.22, 0.46, C.white); B(1.4, y0 + 1.4, -3.6, 0.5, 0.03, 0.34, C.cyan, { e: 1.2 }); B(1.4, y0 + 1.16, -3.34, 0.4, 0.02, 0.1, C.white);
    person(0.9, y0, 0.2, 3.14, C.mint, false, 80);

    G(3, y0, Z0, 3.05, y0 + H, 1.5, C.cyan);
    zones.push({ id: "services", pos: [0, 1.9, 0], zoom: 0.55 });
    // Ceramic cup, saucer and slow convection over the service counter.
    Cy(0.56, 1.168, -3.33, 0.16, 0.025, stone);
    Cy(0.56, 1.26, -3.33, 0.093, 0.165, stone);
    Cy(0.56, 1.345, -3.33, 0.081, 0.007, hex("#59301b"));
    [-1, 1].forEach(function (side) {
      add("cube", "g", 0.56 + side * 0.032, 1.563, -3.33, 0.33, 0.43, 0.002, stone, { g: 4, ph: side });
    });
    /* workshop (right): two long tables, laptops, people, wall screen */
    desk(6.6, y0, -1.8, 4.4, 1.2, 0, C.wood); desk(6.6, y0, 2.2, 4.4, 1.2, 0, C.wood);
    [-1.6, 0, 1.6].forEach(function (dx, k) {
      chair(6.6 + dx, y0, -0.7, Math.PI, C.dark2); chair(6.6 + dx, y0, -2.9, 0, C.dark2); laptop(6.6 + dx, y0, -1.54, Math.PI); laptop(6.6 + dx, y0, 1.94, 0);
      chair(6.6 + dx, y0, 3.3, Math.PI, C.violetD); chair(6.6 + dx, y0, 1.1, 0, C.violetD);
    });
    person(5.0, y0, -2.9, 0, C.violet, true, 7); person(8.2, y0, -0.7, Math.PI, C.cyan, true, 8); person(6.6, y0, 1.1, 0, C.pink, true, 9); person(8.2, y0, 3.3, Math.PI, C.amber, true, 10);
    B(6.6, y0 + 2.1, Z0 + 0.05, 4.6, 1.8, 0.05, C.dark); B(6.6, y0 + 2.1, Z0 + 0.09, 4.4, 1.6, 0.03, C.violetD, { e: 0.7 });
    B(5.4, y0 + 2.2, Z0 + 0.12, 1.4, 0.1, 0.02, C.cyan, { e: 1.5 }); B(5.8, y0 + 1.9, Z0 + 0.12, 2.2, 0.1, 0.02, C.white, { e: 1.0 }); B(7.4, y0 + 2.4, Z0 + 0.12, 1.2, 0.5, 0.02, C.mint, { e: 1.2 });
    pendant(5.2, y0 + 2.75, 0, C.cyan); plant(9.5, y0, -4.8, 1.4); plant(9.5, y0, 4.8, 1.1);
    light(6.6, y0 + 2.8, 0.2, [0.7, 0.85, 1], 1.6);
    zones.push({ id: "lobby", pos: [-1, 1.9, 0], zoom: 0.55, y: 1.9 });

    /* ================= FLOOR 1 ================= */
    var y1 = F[1];
    /* individual private offices: 2 x 2 glass pods */
    var pods = [[-10, -5.5, -5.5, 0], [-5.5, -1, -5.5, 0], [-10, -5.5, 0, 5.5], [-5.5, -1, 0, 5.5]];
    pods.forEach(function (p, k) {
      var x0 = p[0], x1 = p[1], z0 = p[2], z1 = p[3], cx = (x0 + x1) / 2, cz = (z0 + z1) / 2, front = z0 >= 0;
      var tint = k % 2 ? C.violet : C.cyan;
      if (k === 1) glassBox(x0 + (k === 1 ? 0 : 0), y1, z0, x1, y1 + 2.6, z1 - 0.01, tint); else glassBox(x0, y1, z0, x1, y1 + 2.6, z1, tint);
      B(cx, y1 + 0.02, cz, x1 - x0 - 0.4, 0.03, z1 - z0 - 0.4, k % 2 ? C.violetD : C.wall2); /* rug */
      var deskZ = front ? z1 - 1.0 : z0 + 1.0, face = front ? 0 : Math.PI;
      desk(cx, y1, deskZ, 1.7, 0.8, 0, C.wood); monitor(cx - 0.2, y1, deskZ, face + Math.PI, C.screen); laptop(cx + 0.49, y1, deskZ, face, 0, false); lampDesk(cx - 0.75, y1, deskZ - 0.1);
      chair(cx, y1, deskZ + (front ? -0.9 : 0.9), front ? 0 : Math.PI, C.dark2);
      plant(x0 + 0.5, y1, front ? z0 + 0.6 : z1 - 0.6, 0.9); B(x1 - 0.35, y1 + 1.0, cz, 0.3, 2.0, 1.6, C.wall2); B(x1 - 0.2, y1 + 1.4, cz, 0.04, 0.04, 1.2, C.amber, { e: 1.3 }); B(x1 - 0.2, y1 + 0.9, cz, 0.04, 0.04, 1.2, C.amber, { e: 1.3 });
      person(cx, y1, deskZ + (front ? -0.9 : 0.9), front ? 0 : Math.PI, [C.violet, C.mint, C.cyan, C.pink][k], true, 11 + k);
      light(cx, y1 + 2.4, cz, [1, 0.74, 0.46], 0.75);
    });
    /* team table zone */
    var tx = 3.4, tz = 0.4;
    contact(tx, y1, tz, 8.8, 3.5, 0);
    B(tx, y1 + 0.74, tz, 6.0, 0.08, 1.7, C.wood); B(tx - 2.2, y1 + 0.36, tz, 0.12, 0.72, 1.2, C.dark); B(tx + 2.2, y1 + 0.36, tz, 0.12, 0.72, 1.2, C.dark);
    B(tx, y1 + 0.776, tz, 5.6, 0.012, 0.08, C.wood2);
    [-2.2, -0.75, 0.75, 2.2].forEach(function (dx, k) {
      chair(tx + dx, y1, tz - 1.22, 0, [C.violetD, C.dark2][k % 2]); chair(tx + dx, y1, tz + 1.22, Math.PI, [C.dark2, C.violetD][k % 2]);
      var nearSide = k % 2 === 1;
      laptop(tx + dx, y1, tz + (nearSide ? 0.54 : -0.54), nearSide ? Math.PI : 0);
    });
    person(tx - 2.2, y1, tz - 1.22, 0, C.cyan, true, 20); person(tx - 0.75, y1, tz + 1.22, Math.PI, C.amber, true, 21); person(tx + 0.75, y1, tz - 1.22, 0, C.violet, true, 22); person(tx + 2.2, y1, tz + 1.22, Math.PI, C.pink, true, 23);
    B(tx, y1 + 2.1, Z0 + 0.05, 3.6, 1.6, 0.05, C.dark); B(tx, y1 + 2.1, Z0 + 0.09, 3.4, 1.4, 0.03, C.wall2);
    [-1.1, 0, 1.1].forEach(function (dx, k) {
      B(tx + dx, y1 + 2.56, Z0 + 0.12, 0.88, 0.115, 0.02, [C.violetD, C.sofa2, C.green2][k]);
      for (var card = 0; card < 3 - k; card++) {
        var cy = y1 + 2.31 - card * 0.29;
        B(tx + dx, cy, Z0 + 0.13, 0.86, 0.22, 0.02, C.white);
        B(tx + dx - 0.1, cy, Z0 + 0.15, 0.43, 0.038, 0.01, C.steel);
        Sp(tx + dx + 0.33, cy, Z0 + 0.15, 0.05, [C.violet, C.amber, C.green][k]);
      }
    });
    plant(5.95, y1, -4.65, 1.6);
    plant(-0.2, y1, 4.8, 1.3); plant(-0.4, y1, -4.8, 1.2);
    light(tx, y1 + 2.7, tz, [1, 0.72, 0.42], 1.2);
    /* meeting room box (back right) */
    glassBox(6.6, y1, Z0 + 0.02, 10, y1 + 2.8, -1.2, C.cyan);
    contact(8.4, y1, -3.5, 3.25, 2.3, 0);
    pad(8.4, y1 + 0.74, -3.5, 2.4, 0.085, 1.1, C.wood); B(8.4, y1 + 0.36, -3.5, 0.2, 0.7, 0.5, C.dark);
    chair(8.0, y1, -4.5, 0, C.violetD);
    plant(6.96, y1, -4.93, 1.18);
    B(8.2, y1 + 2.39, -5.29, 1.74, 0.06, 0.25, bronze);
    B(8.2, y1 + 2.34, -5.19, 1.66, 0.04, 0.03, lamp, { e: 2 });
    plant(7.47, y1 + 0.785, -3.31, 0.31);
    B(9.9, y1 + 1.7, -3.5, 0.04, 1.2, 2.0, C.dark); B(9.86, y1 + 1.7, -3.5, 0.03, 1.1, 1.9, C.dark2, { e: 0.35 });
    person(8.0, y1, -4.5, 0, C.mint, true, 24);
    laptop(8.0, y1, -3.81, 0);
    /* expert room: standing expert presenting a chart, client seated */
    B(9.84, y1 + 1.22, -3.5, 0.02, 0.05, 1.7, C.white, { e: 1.2 }); [0.35, 0.6, 0.45, 0.8, 0.95].forEach(function (h, k) { B(9.84, y1 + 1.2 + h * 0.3, -4.1 + k * 0.32, 0.02, h * 0.6, 0.18, [C.mint, C.cyan, C.amber, C.pink, C.violet][k], { e: 1.5 }); });
    person(9.34, y1, -4.49, 0.22, C.pink, false, 26, false, false, true);
    light(8.4, y1 + 2.5, -3.5, [0.7, 0.9, 1], 0.9);
    zones.push({ id: "offices", pos: [-5.5, 5.2, 0], zoom: 0.5 });

    /* ================= FLOOR 2 ================= */
    var y2 = F[2];
    /* hot-desk row along the back wall */
    for (var d = 0; d < 5; d++) {
      var dx2 = -8.6 + d * 1.7;
      desk(dx2, y2, -4.7, 1.4, 0.75, 0, C.wood); monitor(dx2, y2, -4.85, 0, C.screen); keyboard(dx2, y2, -4.85, 0); stationery(dx2, y2, -4.85, 0); chair(dx2, y2, -3.8, Math.PI, C.dark2);
      if (d !== 2 && d !== 4) person(dx2, y2, -3.8, Math.PI, [C.cyan, C.pink, C.violet, C.mint, C.amber][d], true, 30 + d);
      if (d < 4) B(dx2 + 0.85, y2 + 0.9, -4.7, 0.04, 1.5, 0.75, C.wall2);
    }
    B(-6.2, y2 + 2.1, Z0 + 0.05, 2.6, 0.9, 0.05, C.violet, { e: 0.55 });
    desk(-6.2, y2, 1.2, 4.4, 0.9, 0, C.wood2); [-1.6, -0.55, 0.55, 1.6].forEach(function (dx, k) { chair(-6.2 + dx, y2, 2.0, Math.PI, C.dark2); chair(-6.2 + dx, y2, 0.4, 0, C.dark2); if (k !== 1) laptop(-6.2 + dx, y2, 1.2, k === 2 ? 0 : Math.PI); });
    person(-7.8, y2, 2.0, Math.PI, C.mint, true, 40); person(-5.65, y2, 0.4, 0, C.cyan, true, 41);
    plant(-9.4, y2, 4.6, 1.5); plant(-2.4, y2, 4.6, 1.1);
    pendant(-7.4, y2 + 2.8, 1.2, C.cyan); pendant(-5.0, y2 + 2.8, 1.2, C.cyan);
    light(-6, y2 + 2.6, 0, [1, 0.78, 0.5], 1.1);
    /* two glass meeting rooms (middle) */
    glassBox(-2, y2, Z0 + 0.02, 2.8, y2 + 2.8, -1.4, C.violet); glassBox(-2, y2, 0.2, 2.8, y2 + 2.8, 4.6, C.cyan);
    desk(0.4, y2, -3.4, 2.6, 1.1, 0, C.white); desk(0.4, y2, 2.4, 2.6, 1.1, 0, C.white);
    [-0.9, 0.9].forEach(function (dx) { chair(0.4 + dx, y2, -2.4, Math.PI, C.violetD); chair(0.4 + dx, y2, -4.4, 0, C.violetD); chair(0.4 + dx, y2, 1.4, 0, C.sofa2); chair(0.4 + dx, y2, 3.4, Math.PI, C.sofa2); });
    person(-0.5, y2, -4.4, 0, C.pink, true, 42); person(1.3, y2, -2.4, Math.PI, C.amber, true, 43); person(-0.5, y2, 3.4, Math.PI, C.violet, true, 44);
    laptop(1.3, y2, -3.29, Math.PI, 0, false); laptop(-0.5, y2, 2.51, Math.PI, 0, false);
    B(2.7, y2 + 1.7, -3.4, 0.04, 1.1, 1.8, C.dark); B(2.66, y2 + 1.7, -3.4, 0.03, 1.0, 1.7, C.screen, { e: 0.9 });
    light(0.4, y2 + 2.5, -3.4, [0.75, 0.9, 1], 0.9); light(0.4, y2 + 2.5, 2.4, [1, 0.75, 0.5], 0.9);
    /* lounge (right) */
    sofa(6.6, y2, 3.6, Math.PI, 3.4, C.sofa); sofa(9.0, y2, 0.8, -Math.PI / 2, 2.6, C.sofa2); sofa(6.6, y2, -3.2, 0, 3, C.sofa2);
    B(6.6, y2 + 0.2, 0.6, 1.6, 0.05, 1.1, C.wood2); B(6.6, y2 + 0.18, 0.6, 1.3, 0.34, 0.8, C.dark);
    Sp(4.4, y2 + 0.28, 2.6, 0.38, C.amber); Sp(4.0, y2 + 0.28, 1.6, 0.36, C.pink); Sp(4.8, y2 + 0.28, 0.6, 0.34, C.cyan);
    person(6.2, y2, 3.6, Math.PI, C.cyan, true, 50, true); person(9.0, y2, 0.8, -Math.PI / 2, C.amber, true, 51, true);
    plant(9.5, y2, -4.7, 1.8); plant(9.5, y2, 4.7, 1.4); plant(3.4, y2, 4.8, 1.2);
    B(6.6, y2 + 2.1, Z0 + 0.05, 2.4, 1.2, 0.05, C.amber, { e: 0.5 });
    pendant(5.4, y2 + 2.8, 1.4, C.pink); pendant(7.6, y2 + 2.8, 0.4, C.amber);
    light(6.8, y2 + 2.6, 0.6, [1, 0.62, 0.4], 1.2);
    zones.push({ id: "team", pos: [3.4, 5.2, 0.4], zoom: 0.5 });

    /* ================= ROOF TERRACE ================= */
    var yr = RY + 0.35;
    for (var plank = 0; plank < 25; plank++)
      B(0, yr + 0.04, -4.8 + plank * 0.4, 19.6, 0.08, 0.39, plank % 3 ? C.wood : hex("#b78c64"));
    B(0, yr + 0.14, 5.12, 19.8, 0.28, 0.18, C.dark);
    G(-9.9, yr + 0.28, 5.05, 9.9, yr + 1.15, 5.1, C.cyan);
    B(0, yr + 1.15, 5.09, 19.8, 0.055, 0.08, C.dark);
    for (var post = -5; post <= 5; post++) B(post * 1.97, yr + 0.68, 5.08, 0.05, 0.92, 0.08, C.dark);
    [-7, -2, 3, 7.5].forEach(function (x, k) { Bc(x - 0.9, yr + 0.08, 3.4, x + 0.9, yr + 0.5, 4.4, C.wood2); Sp(x, yr + 0.85, 3.9, 0.6, C.green, { a: 2, ph: k }); Sp(x + 0.45, yr + 0.7, 3.8, 0.38, C.green2, { a: 2, ph: k * 2 }); });
    /* pergola + bench */
    [[-9.15, 0], [-5.15, 0]].forEach(function (p) { Bc(p[0] - 0.08, yr, 0.6, p[0] + 0.08, yr + 2.5, 0.76, C.dark); Bc(p[0] - 0.08, yr, 3.0, p[0] + 0.08, yr + 2.5, 3.16, C.dark); });
    [0.68, 3.08].forEach(function (z) {
      B(-7.15, yr + 2.45, z, 4.42, 0.11, 0.16, bronze);
      B(-7.15, yr + 2.38, z, 4, 0.035, 0.08, lamp, { e: 2 });
    });
    for (var q = 0; q < 6; q++) Bc(-9.35 + q * 0.8, yr + 2.5, 0.5, -9.15 + q * 0.8, yr + 2.58, 3.3, C.wood);
    desk(-7.15, yr - 0.02, 1.8, 2.4, 0.9, 0, C.wood); chair(-7.75, yr, 1.2, 0, C.mint); chair(-6.55, yr, 2.4, Math.PI, C.mint); laptop(-7.75, yr - 0.02, 1.8, 0); person(-7.75, yr, 1.2, 0, C.violet, true, 60);
    B(-7.15, yr + 2.46, 1.8, 4.3, 0.08, 0.1, bronze);
    [-7.95, -6.35].forEach(function (x) {
      B(x, yr + 2.27, 1.8, 0.02, 0.46, 0.02, C.dark);
      Sp(x, yr + 2.04, 1.8, 0.14, lamp, { e: 2.3 });
    }); light(-7.15, yr + 1.6, 1.8, [1, 0.72, 0.42], 0.9);
    tree(9.0, yr, -3.8, 0.8, "olive"); tree(-9.0, yr, -3.6, 0.7, "round"); plant(8.4, yr, 3.2, 1.5);
    person(4.9, yr + 0.08, 2.41, -1.28, C.cyan, false, 61); person(3.62, yr + 0.08, 2.26, 1.1, C.pink, false, 62);
    // A warm festoon draped across the pergola.
    for (var bulb = 0; bulb < 12; bulb++) {
      var t = (bulb + 0.5) / 12, drop = 0.28 * Math.sin(Math.PI * t);
      var bx = -9.15 + 4 * t, by = yr + 2.4 - drop;
      B(bx, by, 3.17, 0.35, 0.018, 0.018, C.dark, { rz: -0.22 * Math.cos(Math.PI * t) });
      Sp(bx, by - 0.065, 3.17, 0.065, lamp, { e: 3.2 });
    }
    add("cube", "g", 0, yr + 2.43, -3.94, 16, 6.25, 0.01, C.violet, { g: 5 });
    wordmark(0, yr + 1.51, -3.6, 0.025, 0.42);
    [-4.12, -2.08, 0, 2.11, 4.15].forEach(function (x) {
      B(x, yr + 0.97, -3.6, 0.11, 1.18, 0.12, C.dark);
    });
    B(0, yr + 1.48, -3.6, 9.68, 0.08, 0.16, C.dark);
    B(0, yr + 0.27, -3.6, 12, 0.39, 1.2, bronze);
    B(0, yr + 0.42, -2.99, 11.8, 0.045, 0.025, lamp, { e: 2 });
    light(0, yr + 2.2, -2.2, [0.55, 0.45, 1], 1.3);



    /* ================= SURROUNDINGS ================= */
    [-1, 1].forEach(function (side) {
      B(side * 10.87, 0.25, 6.55, 1.33, 0.87, 1.35, stone);
      tree(side * 10.87, 0.47, 6.55, 1.14, "olive");
      tree(side * 12.5, -0.18, -6.8, 1.04, "round");
      B(side * 7.1, 0.12, 7.44, 7.4, 0.52, 1.25, stone);
      B(side * 7.1, 0.38, 7.44, 7.18, 0.04, 1.08, C.green2);
      for (var k = 0; k < 9; k++) shrub(side * (3.98 + k * 0.78), 0.4, 7.44, 0.86 + 0.18 * Math.cos(k * 3), TG[k % 4]);
      for (var bloom = 0; bloom < 14; bloom++) {
        var bx = side * (4.08 + bloom * 0.46), bh = 0.84 + 0.13 * Math.cos(bloom * 4);
        Cy(bx, bh - 0.15, 7.88, 0.018, 0.47, C.green2);
        add("sph", "o", bx, bh + 0.09, 7.88, 0.14, 0.32, 0.15, hex("#b497dd"), { a: 2, ph: bloom });
      }
      [3.25, 10.75].forEach(function (x) {
        B(side * x, 0.32, 8.58, 0.18, 0.94, 0.18, C.dark);
        B(side * x, 0.73, 8.58, 0.19, 0.19, 0.19, lamp, { e: 3 });
      });
    });
    return { S: S, zones: zones, lights: lights.slice(0, 16), people: people };
  }

  /* ---------- shaders ---------- */
  var skinShader = `
layout(location=7) in vec2 actorUV;
layout(location=8) in vec4 joints;
uniform mat4 bones[14];
uniform bool actor;
mat4 skinMatrix(){return bones[int(joints.x)]*(1.-joints.z)+bones[int(joints.y)]*joints.z;}
`;
  var VS = `#version 300 es
precision highp float;
${skinShader}
layout(location=0) in vec3 aP; layout(location=1) in vec3 aN;
layout(location=2) in vec3 iPos; layout(location=3) in vec3 iSize; layout(location=4) in vec3 iRot; layout(location=5) in vec3 iCol; layout(location=6) in vec4 iMat;
uniform mat4 uVP; uniform mat4 uLVP; uniform float uT;
uniform float uDoor; out vec3 vLocal; out vec3 vN; out vec3 vW; out vec3 vC; out vec4 vM; out vec4 vSh;
mat3 rotM(vec3 a){float cx=cos(a.x),sx=sin(a.x),cy=cos(a.y),sy=sin(a.y),cz=cos(a.z),sz=sin(a.z);
 mat3 Rx=mat3(1.,0.,0.,0.,cx,sx,0.,-sx,cx);mat3 Ry=mat3(cy,0.,-sy,0.,1.,0.,sy,0.,cy);mat3 Rz=mat3(cz,sz,0.,-sz,cz,0.,0.,0.,1.);return Ry*Rx*Rz;}
void main(){
 if(actor){
   mat4 skin=skinMatrix();
   vec4 w=skin*vec4(aP,1.);
   vLocal=vec3(actorUV,aP.y); vW=w.xyz; vN=normalize(mat3(skin)*aN);
   vC=iCol; vM=vec4(0.,0.,aP.x,12.); vSh=uLVP*w; gl_Position=uVP*w; return;
 }
 mat3 R=rotM(iRot); vec3 w=iPos+R*(aP*iSize);
 if(iMat.w>0.5&&iMat.w<1.5){w.y+=sin(uT*1.7+iMat.z)*0.012;} if(iMat.w>1.5&&iMat.w<2.5){w.x+=sin(uT*0.8+iMat.z+w.y*1.3)*0.025*clamp(aP.y+0.6,0.,1.);} if(iMat.w>2.5&&iMat.w<3.5){w.x+=sin(uT*0.3+iMat.z)*5.0; w.y+=abs(sin(uT*5.0+iMat.z))*0.035;}
 float hh=clamp((mod(iPos.y,3.7)-0.4)/1.4,0.,1.2);
 if(iMat.w>4.5&&iMat.w<5.5){w.x+=sin(uT*0.7+iMat.z)*0.014*hh; w.z+=cos(uT*0.5+iMat.z)*0.01*hh; w.y+=sin(uT*1.6+iMat.z)*0.006*hh;}
 if(iMat.w>5.5&&iMat.w<6.5){w.x+=sin(uT*0.7+iMat.z)*0.014*hh; w.y+=sin(uT*3.2+iMat.z+iPos.x*6.)*0.004; w.z+=sin(uT*1.6+iMat.z+iPos.x*3.)*0.006;}
 if(iMat.w>6.5&&iMat.w<7.5){w.x+=sin(uT*0.7+iMat.z)*0.014*hh+sin(uT*0.42+iMat.z*1.7)*0.03; w.z+=sin(uT*0.35+iMat.z)*0.018; w.y+=sin(uT*1.1+iMat.z)*0.012;}
 vLocal=aP;
 if(iMat.w==11.) w.x+=3.3*sin(0.3*uT+iMat.z);
 if(iMat.w==9.) w.x+=iMat.z*1.57*uDoor;
 vN=normalize(R*(aN/iSize)); vW=w; vC=iCol; vM=iMat; vSh=uLVP*vec4(w,1.); gl_Position=uVP*vec4(w,1.); }`;
  var VSS = "#version 300 es\nprecision highp float;\n" + skinShader + "layout(location=0) in vec3 aP; layout(location=2) in vec3 iPos; layout(location=3) in vec3 iSize; layout(location=4) in vec3 iRot; layout(location=6) in vec4 iMat;\nuniform mat4 uLVP;\nmat3 rotM(vec3 a){float cx=cos(a.x),sx=sin(a.x),cy=cos(a.y),sy=sin(a.y),cz=cos(a.z),sz=sin(a.z);\n mat3 Rx=mat3(1.,0.,0.,0.,cx,sx,0.,-sx,cx);mat3 Ry=mat3(cy,0.,-sy,0.,1.,0.,sy,0.,cy);mat3 Rz=mat3(cz,sz,0.,-sz,cz,0.,0.,0.,1.);return Ry*Rx*Rz;}\nvoid main(){ if(actor){gl_Position=uLVP*skinMatrix()*vec4(aP,1.);return;} gl_Position=uLVP*vec4(iPos+rotM(iRot)*(aP*iSize),1.); }";
  var FSS = "#version 300 es\nprecision mediump float; out vec4 o; void main(){ o=vec4(1.); }";
  var FS = `#version 300 es
precision highp float; precision highp sampler2DShadow;
in vec3 vLocal; in vec3 vN; in vec3 vW; in vec3 vC; in vec4 vM; in vec4 vSh; out vec4 o;
uniform sampler2D portrait; uniform sampler2DShadow uSh; uniform sampler2DShadow uSh2; uniform vec3 uSun; uniform vec3 uSunC; uniform vec3 uCam; uniform vec3 uSky; uniform vec3 uGrd; uniform vec3 uFog; uniform float uT; uniform float uGlow;
uniform vec3 uLP[16]; uniform vec3 uLC[16]; uniform int uNL; uniform vec3 uHi; uniform vec4 uHiB; uniform float uAmbG; uniform float uPlG;
float shadow(){ vec3 p=vSh.xyz/vSh.w*0.5+0.5; if(p.x<0.||p.x>1.||p.y<0.||p.y>1.||p.z>1.) return 1.; float s=0.; float tx=1./2048.;
 for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++) s+=texture(uSh,vec3(p.xy+vec2(float(x),float(y))*tx*1.2,p.z-0.0035)); return s/9.; }
float shadow2(){ vec3 p=vSh.xyz/vSh.w*0.5+0.5; if(p.x<0.||p.x>1.||p.y<0.||p.y>1.||p.z>1.) return 1.; float s=0.; float tx=1./1024.;
 for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++) s+=texture(uSh2,vec3(p.xy+vec2(float(x),float(y))*tx*1.3,p.z-0.0035)); return s/9.; }
void main(){ vec3 N=normalize(vN); vec3 V=normalize(uCam-vW); float glass=vM.y;
 // Transparent effects use the existing blended pass, without extra framebuffers.
 if(glass==5.){
   if(N.z<0.95) discard;
   float halo=max(0.,1.-dot(vLocal.xy,vLocal.xy)*4.);
   o=vec4(0.53,0.34,1.,halo*halo*0.29*uGlow); return;
 }
 if(glass==3.){
   if(N.y<0.95) discard;
   float r=length(vLocal.xz)*2.;
   o=vec4(0.055,0.028,0.09,0.29*(1.-smoothstep(0.05,1.,r))); return;
 }
 if(glass==4.){
   if(N.z<0.95) discard;
   float h=vLocal.y+0.5, phase=uT*1.55+vM.z;
   float x=vLocal.x-0.105*sin(h*7.-phase)-0.052*sin(phase*0.6);
   float mist=exp(-x*x*160.)*sin(h*3.14159)*(0.34+0.16*sin(phase-h*5.));
   o=vec4(1.,0.96,0.94,mist); return;
 }
 if(vM.w==10. && vLocal.z>0.49){
   vec2 uv=vLocal.xy+0.5;
   vec3 screen=mix(vec3(0.09,0.12,0.24),vec3(0.21,0.17,0.43),uv.y);
   if(uv.x<0.22) screen*=0.58;
   float line=floor(uv.y*8.);
   float end=0.47+0.4*fract(sin(line+vM.z)*352.);
   if(uv.x>0.28 && uv.x<end && fract(uv.y*8.)<0.32)
     screen=mix(vec3(0.49,0.42,0.91),vec3(0.5,0.93,0.96),step(0.5,fract(line*0.39)));
   if(abs(uv.y-0.095)<0.018 && uv.x<0.25+0.65*fract(0.09*uT+vM.z)) screen=vec3(0.5,0.94,1.);
   o=vec4(screen,1.); return;
 }
 if(glass>1.5){
   vec2 edge=max(abs(vW.xz-vec2(0.,1.6))-vec2(11.4,7.6),vec2(0.));
   float a=0.42*exp(-length(edge)*0.73);
   o=vec4(0.07,0.045,0.16,a); return;
 }
 if(glass>0.5){ float fr=pow(1.-abs(dot(N,V)),3.); float streak=pow(max(0.,sin(vW.x*1.1-vW.y*0.52)),14.)*0.09; vec3 col=mix(uSky,vec3(0.82,0.91,1.),fr*0.55+streak); float bands=pow(max(0.,cos(vW.x*0.83-vW.y*0.39+V.x*3.)),24.);
 float farPane=smoothstep(5.,20.,length(uCam-vW));
 float al=0.022+0.26*fr+streak*0.42+bands*0.125*farPane; o=vec4(pow(col,vec3(1./2.2)),al); return; }
 float ndl=max(dot(N,uSun),0.); float sh=min(shadow(),shadow2());
 vec3 amb=mix(uGrd,uSky,N.y*0.5+0.5);
 vec3 pl=vec3(0.); for(int i=0;i<16;i++){ if(i>=uNL) break; vec3 d=uLP[i]-vW; float dd=dot(d,d); float att=1./(1.+dd*0.079); att*=1.-smoothstep(14.,53.,dd); float df=max(dot(N,normalize(d)),0.)*0.75+0.25; pl+=uLC[i]*df*att; }
 float ao=0.82+0.18*smoothstep(0.,1.2,mod(vW.y+0.3,3.7));
 float local=1.-smoothstep(4.,12.,length(uCam-vW));
 vec3 pigment=vC;
 if(vM.w==12.){
   vec4 texel=texture(portrait,vLocal.xy);
   if(texel.a<0.46) discard;
   // The lower-left atlas tile contains tailoring. Preserve skin, shoes,
   // white shirts and ties while dyeing the dark jacket above the waist.
   vec3 cloth=texel.rgb;
   if(vLocal.x<0.5 && vLocal.y>0.5){
     float value=dot(cloth,vec3(0.2126,0.7152,0.0722));
     float chroma=max(max(cloth.r,cloth.g),cloth.b)-min(min(cloth.r,cloth.g),cloth.b);
     float jacket=smoothstep(0.78,0.91,vLocal.z)*(1.-smoothstep(0.33,0.57,value))*(1.-smoothstep(0.07,0.17,chroma));
     cloth=mix(cloth,vC*(0.38+value*2.75),jacket);
   }
   if(vLocal.x<0.5){
     // Fill the open blazer with an opaque, high-neck ivory knit. Use the
     // bind-pose centreline so the neckline follows bends and head turns.
     float mid=abs(vM.z);
     float collar=1.451+0.012*smoothstep(0.,0.06,mid);
     if(mid<0.092 && vLocal.z>1.17 && vLocal.z<collar &&
        texel.r>texel.g*1.08 && texel.g>texel.b && texel.r>0.32){
       float weave=0.96+0.022*cos(vLocal.z*410.);
       cloth=vec3(0.96,0.94,0.99)*weave*(0.63+0.35*texel.g);
     }
   }
   pigment=pow(cloth,vec3(2.2));
 }
 vec3 lit=pigment*(amb*uAmbG*ao+uSunC*ndl*sh+pl*uPlG*(0.84+0.27*local));
 if(abs(vW.x)<10. && abs(vW.z)<5.51 && vW.y<10.8){ float h=mod(vW.y,3.7); float edge=min(10.-abs(vW.x),5.51-abs(vW.z)); lit*=0.68+0.32*smoothstep(0.,0.64,edge+h); lit+=pigment*vec3(1.,0.57,0.24)*exp(-2.2*abs(h-3.22))*uPlG*0.68; } if(N.y>0.99 && abs(vW.y)<0.005){vec2 uv=vW.xz*0.72; vec2 grid=abs(fract(uv+0.5)-0.5)/max(fwidth(uv),vec2(0.001)); lit*=0.87+0.13*smoothstep(0.,0.85,min(grid.x,grid.y));}
 // Pools of warm recessed light, balanced against the skylight on the glazing.
 if (abs(vW.x)<10. && abs(vW.z)<5.51 && vW.y>=0. && vW.y<10.8) {
   float h=mod(vW.y,3.7);
   float lampX=abs(vW.x-4.5*round(vW.x/4.5));
   float down=exp(-0.52*lampX*lampX-0.54*(vW.z-4.65)*(vW.z-4.65));
   lit+=pigment*vec3(1.,0.57,0.25)*uPlG*(0.14+down*(0.7+0.65*smoothstep(2.,3.4,h)));
   float wall=min(10.-abs(vW.x),5.5+vW.z);
   lit*=0.6+0.4*smoothstep(0.,0.7,wall+h*0.65);
 }
 if(vM.w==8.){
   float t=abs(N.y)>0.6?vW.z:vW.x;
   float along=abs(N.y)>0.6?vW.x:vW.y;
   float grain=t*64.+1.6*sin(along*2.3+sin(t*10.))+0.55*sin(t*27.+along);
   lit*=1.+(0.048*sin(grain)+0.029*sin(grain*2.4)+0.036*sin(t*8.1+0.64*sin(along*1.7)))*(1.-smoothstep(8.,23.,length(uCam-vW)));
 }
 if(vM.w>1.5 && vM.w<2.5) {
   float dapple=sin(37.*vW.x+vW.z*27.)*cos(51.*vW.y+16.*vW.x);
   lit*=1.24+0.17*dapple+0.19*N.y;
 }
 if (vM.w==12.) {
   // A soft window fill preserves detail in faces and dark jackets.
   float key=max(0.,dot(N,normalize(vec3(-0.5,0.65,0.65))));
   lit=mix(lit,pigment*(0.63+0.64*key),0.52);
 }
 vec3 em=vC*vM.x*uGlow; vec3 col=lit+em;
 float hi=0.; if(uHiB.w>0.){ vec3 q=abs(vW-uHi); hi=step(q.x,uHiB.x)*step(q.y,uHiB.y)*step(q.z,uHiB.z)*uHiB.w; col+=vec3(0.05,0.03,0.12)*hi; }
 float dist=length(uCam-vW); float f=1.-exp(-pow(max(dist-40.,0.)*0.012,2.)); col=mix(col,uFog,clamp(f,0.,1.)*0.7);
 col=col/(1.+col*0.35); o=vec4(pow(col,vec3(1./2.2)),1.); }`;

  function mount(root) {
    var cv = root.querySelector("canvas");
    var gl = cv.getContext("webgl2", { antialias: true, alpha: true, premultipliedAlpha: false, powerPreference: "high-performance" });
    if (!gl || !gl.getExtension) { root.classList.add("no-gl"); return null; }
    function sh(t, s) { var o = gl.createShader(t); gl.shaderSource(o, s); gl.compileShader(o); if (!gl.getShaderParameter(o, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(o)); return o; }
    function prog(v, f) { var p = gl.createProgram(); gl.attachShader(p, sh(gl.VERTEX_SHADER, v)); gl.attachShader(p, sh(gl.FRAGMENT_SHADER, f)); gl.linkProgram(p); if (!gl.getProgramParameter(p, gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(p)); return p; }
    var P, PS;
    try { P = prog(VS, FS); PS = prog(VSS, FSS); } catch (e) { root.classList.add("no-gl"); if (window.console) console.warn("hero-3d:", e.message); return null; }
    var world = build(), meshes = { cushion: cushionMesh(), cube: cubeMesh(), cyl: cylMesh(14), sph: sphMesh(12, 8) }, G = {};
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

    /* ---- people: instances are rebuilt every frame (see Rig), drawn with a smoother sphere ---- */
    var PEOPLE = world.people, dynMesh = { hs: sphMesh(16, 10), ss: sphMesh(8, 6) }, DYN = {};
    function dynInit(name, cap) {
      var m = dynMesh[name], vao = gl.createVertexArray(); gl.bindVertexArray(vao);
      var pb = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, pb); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(m.p), gl.STATIC_DRAW); gl.enableVertexAttribArray(0); gl.vertexAttribPointer(0, 3, gl.FLOAT, false, 0, 0);
      var nb = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, nb); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(m.n), gl.STATIC_DRAW); gl.enableVertexAttribArray(1); gl.vertexAttribPointer(1, 3, gl.FLOAT, false, 0, 0);
      var ib = gl.createBuffer(); gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, ib); gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, new Uint16Array(m.i), gl.STATIC_DRAW);
      var buf = Rig.Buf(cap), gb = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, gb); gl.bufferData(gl.ARRAY_BUFFER, buf.a.byteLength, gl.DYNAMIC_DRAW);
      [[2, 3, 0], [3, 3, 3], [4, 3, 6], [5, 3, 9], [6, 4, 12]].forEach(function (a) { gl.enableVertexAttribArray(a[0]); gl.vertexAttribPointer(a[0], a[1], gl.FLOAT, false, 64, a[2] * 4); gl.vertexAttribDivisor(a[0], 1); });
      gl.bindVertexArray(null);
      DYN[name] = { vao: vao, gb: gb, buf: buf, idx: m.i.length };
    }
    dynInit("hs", Math.max(64, PEOPLE.length * 46)); dynInit("ss", Math.max(64, PEOPLE.length * 90));
    /* the continuous body meshes: one shared vertex array (pos, normal, colour), drawn with the same shaders */
    var SKIN = Rig.layout(PEOPLE), skVao = gl.createVertexArray(), skVb = gl.createBuffer();
    gl.bindVertexArray(skVao);
    gl.bindBuffer(gl.ARRAY_BUFFER, skVb); gl.bufferData(gl.ARRAY_BUFFER, SKIN.V.byteLength, gl.DYNAMIC_DRAW);
    gl.enableVertexAttribArray(0); gl.vertexAttribPointer(0, 3, gl.FLOAT, false, 36, 0);
    gl.enableVertexAttribArray(1); gl.vertexAttribPointer(1, 3, gl.FLOAT, false, 36, 12);
    gl.enableVertexAttribArray(5); gl.vertexAttribPointer(5, 3, gl.FLOAT, false, 36, 24);
    var skIb = gl.createBuffer(); gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, skIb); gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, SKIN.I, gl.STATIC_DRAW);
    gl.bindVertexArray(null);
    // Each file holds two counts, 14 bind pivots, interleaved vertices,
    // triangle indices and a WebP atlas. See assets/tour-people/LICENSE.txt.
    async function loadActor(name) {
      var response = await fetch("/assets/tour-people/" + name + ".bin");
      if (!response.ok) throw Error(name);
      var data = await response.arrayBuffer(), counts = new Uint32Array(data,0,2);
      var start = 8 + 14*12, index = start + counts[0]*4;
      var bitmap = await createImageBitmap(new Blob([data.slice(index+counts[1]*2)], { type:"image/webp" }));
      var model = { pivots:[], vao:gl.createVertexArray(), texture:gl.createTexture(), count:counts[1] };
      for (var i=0;i<14;i++) model.pivots.push(new Float32Array(data,8+i*12,3).slice());
      gl.bindVertexArray(model.vao);
      gl.bindBuffer(gl.ARRAY_BUFFER,gl.createBuffer());
      gl.bufferData(gl.ARRAY_BUFFER,new Float32Array(data,start,counts[0]),gl.STATIC_DRAW);
      [[0,3,0],[1,3,12],[7,2,24],[8,4,32]].forEach(function (a) {
        gl.enableVertexAttribArray(a[0]); gl.vertexAttribPointer(a[0],a[1],gl.FLOAT,false,48,a[2]);
      });
      gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER,gl.createBuffer());
      gl.bufferData(gl.ELEMENT_ARRAY_BUFFER,new Uint16Array(data,index,counts[1]),gl.STATIC_DRAW);
      gl.bindVertexArray(null);
      gl.activeTexture(gl.TEXTURE2);
      gl.bindTexture(gl.TEXTURE_2D,model.texture);
      gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,gl.RGBA,gl.UNSIGNED_BYTE,bitmap);
      gl.generateMipmap(gl.TEXTURE_2D);
      gl.activeTexture(gl.TEXTURE0);
      bitmap.close();
      return model;
    }
    var castReady = false;
    function skinLocations(program) {
      return { actor: U(program,"actor"), bones: U(program,"bones[0]") };
    }
    var mainSkin = skinLocations(P), shadowSkin = skinLocations(PS);
    var portrait = U(P,"portrait");
    Promise.all(["daniel","james_formal","aisha_formal","sophia_formal"].map(loadActor)).then(function(models){
      // Full-length suits and long sleeves for all roles, including seated people.
      var fabrics = [
        [0.19,0.26,0.43], [0.22,0.40,0.40], [0.41,0.30,0.49],
        [0.28,0.31,0.36], [0.45,0.29,0.31], [0.32,0.35,0.54]
      ];
      var men=0, women=0;
      PEOPLE.forEach(function(p){
        p.actor=models[p.fem ? 2 + women++%2 : men++%2];
        p.fabric=fabrics[p.ph % fabrics.length];
        p.palette=new Float32Array(14*16);
      });
      castReady=true;
      if (reduced) frame(performance.now());
    }).catch(function(error){ console.warn("Tour using procedural characters",error); });
    function updatePeople(t, greeting, eye) {
      // Floor slabs occlude other levels on interior shots.
      var indoors = castReady && Math.abs(eye[0]) < 9.8 && Math.abs(eye[2]) < 5.4 && eye[1] < 10.9;
      DYN.hs.buf.n = 0; DYN.ss.buf.n = 0;
      PEOPLE.forEach(function (p) {
        p.occluded = indoors && Math.floor(eye[1]/3.7) !== Math.floor((p.y+0.3)/3.7);
        if (!p.occluded) Rig.pose(p, t, DYN.hs.buf, DYN.ss.buf, greeting);
      });
      if (castReady) return;
      ["hs", "ss"].forEach(function (k) { var d = DYN[k]; gl.bindBuffer(gl.ARRAY_BUFFER, d.gb); gl.bufferSubData(gl.ARRAY_BUFFER, 0, d.buf.a, 0, d.buf.n * 16); });      gl.bindBuffer(gl.ARRAY_BUFFER, skVb); gl.bufferSubData(gl.ARRAY_BUFFER, 0, SKIN.V);
    }
    function drawPeople(shadow) {
      if (castReady) {
        var locations = shadow ? shadowSkin : mainSkin;
        gl.uniform1i(locations.actor,1);
        gl.activeTexture(gl.TEXTURE2);
        PEOPLE.forEach(function(p) {
          if (p.occluded) return;
          gl.bindVertexArray(p.actor.vao);
          if (!shadow) {
            gl.vertexAttrib3fv(5,p.fabric);
            gl.bindTexture(gl.TEXTURE_2D,p.actor.texture);
          }
          gl.uniformMatrix4fv(locations.bones,false,p.palette);
          gl.drawElements(gl.TRIANGLES,p.actor.count,gl.UNSIGNED_SHORT,0);
        });
        gl.activeTexture(gl.TEXTURE0);
        gl.uniform1i(locations.actor,0);
        return;
      }
      gl.bindVertexArray(skVao); gl.vertexAttrib3f(2, 0, 0, 0); gl.vertexAttrib3f(3, 1, 1, 1); gl.vertexAttrib3f(4, 0, 0, 0); gl.vertexAttrib4f(6, 0, 0, 0, 0);
      gl.drawElements(gl.TRIANGLES, SKIN.I.length, gl.UNSIGNED_INT, 0);
      ["hs", "ss"].forEach(function (k) { var d = DYN[k]; if (!d.buf.n) return; gl.bindVertexArray(d.vao); gl.drawElementsInstanced(gl.TRIANGLES, d.idx, gl.UNSIGNED_SHORT, 0, d.buf.n); });
    }

    /* shadow map */
    var SM = 2048, stex = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, stex);
    gl.texStorage2D(gl.TEXTURE_2D, 1, gl.DEPTH_COMPONENT24, SM, SM);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_COMPARE_MODE, gl.COMPARE_REF_TO_TEXTURE); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_COMPARE_FUNC, gl.LEQUAL);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
    var sfb = gl.createFramebuffer(); gl.bindFramebuffer(gl.FRAMEBUFFER, sfb); gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.TEXTURE_2D, stex, 0);
    gl.drawBuffers([gl.NONE]); gl.readBuffer(gl.NONE); gl.bindFramebuffer(gl.FRAMEBUFFER, null);
    var SM2 = 1024, stex2 = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, stex2);
    gl.texStorage2D(gl.TEXTURE_2D, 1, gl.DEPTH_COMPONENT24, SM2, SM2);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_COMPARE_MODE, gl.COMPARE_REF_TO_TEXTURE); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_COMPARE_FUNC, gl.LEQUAL);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
    var sfb2 = gl.createFramebuffer(); gl.bindFramebuffer(gl.FRAMEBUFFER, sfb2); gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.TEXTURE_2D, stex2, 0);
    gl.drawBuffers([gl.NONE]); gl.readBuffer(gl.NONE); gl.bindFramebuffer(gl.FRAMEBUFFER, null);
    var sunDir = norm([-0.55, 0.78, 0.5]), SC = [0, 5, 0];
    var LVP = mul(ortho(-17, 17, -17, 17, 1, 90), look([SC[0] + sunDir[0] * 40, SC[1] + sunDir[1] * 40, SC[2] + sunDir[2] * 40], SC, [0, 1, 0]));

    var reduced = !!(NXr.reduced);
    var cam = { yaw: 0.085, pitch: 0.125, dist: 1, tx: 0, ty: 6.3, tz: 0, zoom: 1 }, tgt = { yaw: 0.085, pitch: 0.125, tx: 0, ty: 6.3, tz: 0, zoom: 1 };
    var drag = false, lx = 0, ly = 0, moved = 0, px = 0, py = 0, W = 1, Hh = 1, running = true, vis = true, t0 = performance.now(), raf = 0, last = t0, clock = 0, glow = 0;
    var base = { yaw: 0.085, pitch: 0.125 };
    /* Journey mode (js/journey.js): the page scroll drives the camera. The hook runs inside this same render loop and
       returns a pose { eye, at, fov, sx, sy, amb, pl } so there is only one animation loop and one source of truth. */
    var J = { on: false, hook: null, chips: null, anchors: "out", canDrag: function () { return true; } };
    var ZI = { lobby: [-6.5, 3.15, -1], services: [0, 3.15, -1], offices: [-5.5, 6.7, -1], team: [3.4, 6.7, 0.4], experts: [8.4, 6.7, -3.5], hot: [-6, 9.4, -3.5], lounge: [7, 9.0, 0.8], roof: [0.5, 11.65, 1.5] };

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
    // Projected screen coordinates are physical pixels, including in RTL layouts.
    lbls.forEach(function (b) { b.style.left = "0"; b.style.right = "auto"; });
    world.zones.forEach(function (z) { zoneBy[z.id] = z; });
    var ZP = { lobby: [-6.5, 0.9, 5.4], services: [0, 0.9, 5.4], offices: [-7.7, 4.6, 5.4], team: [4.4, 4.6, 5.4], experts: [8.4, 4.6, 5.4], hot: [-6, 8.3, 5.4], lounge: [7.2, 8.3, 5.4], roof: [-7.15, 12.6, 4.4] };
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
    ["uVP", "uLVP", "uDoor", "uT", "uSh", "uSh2", "uSun", "uSunC", "uCam", "uSky", "uGrd", "uFog", "uGlow", "uLP", "uLC", "uNL", "uHi", "uHiB", "uAmbG", "uPlG"].forEach(function (n) { u[n] = U(P, n); });
    var uLVPs = U(PS, "uLVP");
    var LP = new Float32Array(48), LCc = new Float32Array(48);
    function lights(t) { world.lights.forEach(function (l, i) { var fl = 1; LP[i * 3] = l[0]; LP[i * 3 + 1] = l[1]; LP[i * 3 + 2] = l[2]; LCc[i * 3] = l[3] * fl; LCc[i * 3 + 1] = l[4] * fl; LCc[i * 3 + 2] = l[5] * fl; }); }

    var meshKeys = Object.keys(meshes);
    function drawAll(shadowPass) {
      meshKeys.forEach(function (k) { var p = G[k].passes.o; if (p) { gl.bindVertexArray(p.vao); gl.drawElementsInstanced(gl.TRIANGLES, G[k].idx, gl.UNSIGNED_SHORT, 0, p.n); } });
      if (!shadowPass) { drawPeople(); gl.enable(gl.BLEND); gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA); gl.depthMask(false); gl.disable(gl.CULL_FACE);
        meshKeys.forEach(function (k) { var p = G[k].passes.g; if (p) { gl.bindVertexArray(p.vao); gl.drawElementsInstanced(gl.TRIANGLES, G[k].idx, gl.UNSIGNED_SHORT, 0, p.n); } });
        gl.depthMask(true); gl.disable(gl.BLEND); }
    }
    var shadowDone = false;
    function frame(now) {
      var dt = Math.min(0.05, (now - last) / 1000); last = now; if (!reduced) clock += dt;
      var k = Math.min(1, dt * (flyK || 3.2));
      cam.yaw = lerp(cam.yaw, tgt.yaw, k); cam.pitch = lerp(cam.pitch, tgt.pitch, k); cam.tx = lerp(cam.tx, tgt.tx, k); cam.ty = lerp(cam.ty, tgt.ty, k); cam.tz = lerp(cam.tz, tgt.tz, k); cam.zoom = lerp(cam.zoom, tgt.zoom, k);
      glow = lerp(glow, 1, Math.min(1, dt * 1.2));
      /* Keep the architecture and glass facade steady. Camera motion only comes from
         an intentional drag, a room selection, or the page's guided camera tour. */
      px = lerp(px, 0, Math.min(1, dt * 3)); py = lerp(py, 0, Math.min(1, dt * 3));
      var asp = W / Hh, e, at = [cam.tx, cam.ty, cam.tz], fov = 0.52, near = 4, sx = 0, sy = 0, ambG = 1, plG = 1, pose = null;
      if (J.on && J.hook) pose = J.hook(dt, clock);
      if (pose) {
        e = pose.eye; at = pose.at; fov = pose.fov || 0.52; sx = pose.sx || 0; sy = pose.sy || 0; ambG = pose.amb || 1; plG = pose.pl || 1;
        near = Math.min(3.5, Math.max(0.09, (Math.abs(e[2]) - 6) * 0.055));
      } else e = eye();
      var V = look(e, at, [0, 1, 0]), VP = mul(perspS(fov, asp, near, 220, sx, sy), V);
      gl.bindFramebuffer(gl.FRAMEBUFFER, null);
      if (!shadowDone) { /* static world: shadow map is rendered once */
        gl.bindFramebuffer(gl.FRAMEBUFFER, sfb); gl.viewport(0, 0, SM, SM); gl.enable(gl.DEPTH_TEST); gl.depthMask(true); gl.clear(gl.DEPTH_BUFFER_BIT); gl.enable(gl.CULL_FACE); gl.cullFace(gl.FRONT);
        gl.useProgram(PS); gl.uniformMatrix4fv(uLVPs, false, LVP); drawAll(true); gl.cullFace(gl.BACK); gl.bindFramebuffer(gl.FRAMEBUFFER, null); shadowDone = true;
      }
      var proximity = Math.hypot(e[0], e[1] - 1.75, e[2] - 5.66);
      var doorOpen = reduced ? 0 : Math.max(0, Math.min(1, (7.5 - proximity) / 5));
      doorOpen = doorOpen * doorOpen * (3 - 2 * doorOpen);
      updatePeople(clock, reduced ? 0 : Math.max(0, 1 - Math.hypot(e[0] + 4.4, e[2] - 5, e[1] - 2.4) / 4), e);                                   /* people move: pose them, then redraw their (small) shadow map */
      gl.bindFramebuffer(gl.FRAMEBUFFER, sfb2); gl.viewport(0, 0, SM2, SM2); gl.enable(gl.DEPTH_TEST); gl.depthMask(true); gl.clear(gl.DEPTH_BUFFER_BIT); gl.enable(gl.CULL_FACE); gl.cullFace(gl.FRONT);
      gl.useProgram(PS); gl.uniformMatrix4fv(uLVPs, false, LVP); drawPeople(true); gl.cullFace(gl.BACK); gl.bindFramebuffer(gl.FRAMEBUFFER, null);
      gl.viewport(0, 0, cv.width, cv.height); gl.clearColor(0, 0, 0, 0); gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT); gl.enable(gl.DEPTH_TEST); gl.enable(gl.CULL_FACE); gl.cullFace(gl.BACK);
      gl.useProgram(P); gl.uniform1f(u.uDoor, doorOpen); lights(clock);
      gl.uniformMatrix4fv(u.uVP, false, VP); gl.uniformMatrix4fv(u.uLVP, false, LVP); gl.uniform1f(u.uT, clock); gl.uniform3fv(u.uSun, sunDir); gl.uniform3fv(u.uCam, e);
      var day = document.documentElement.dataset.theme === "light";
      if (day) {
        gl.uniform3f(u.uSunC, 1.08, 0.94, 0.82);
        gl.uniform3f(u.uSky, 0.64, 0.72, 0.94);
        gl.uniform3f(u.uGrd, 0.34, 0.31, 0.4);
        gl.uniform3f(u.uFog, 0.78, 0.82, 0.97);
      } else {
        gl.uniform3f(u.uSunC, 0.58, 0.5, 0.64);
        gl.uniform3f(u.uSky, 0.32, 0.32, 0.46);
        gl.uniform3f(u.uGrd, 0.18, 0.14, 0.19);
        gl.uniform3f(u.uFog, 0.03, 0.04, 0.11);
      }
      gl.uniform1f(u.uGlow, glow * (day ? 0.28 : 1.15));
      gl.uniform1f(u.uAmbG, ambG); gl.uniform1f(u.uPlG, plG * (day ? 0.75 : 1.2));
      gl.uniform3fv(u.uLP, LP); gl.uniform3fv(u.uLC, LCc); gl.uniform1i(u.uNL, world.lights.length); gl.uniform3f(u.uHi, 0, 0, 0); gl.uniform4f(u.uHiB, 0, 0, 0, 0);
      gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, stex); gl.uniform1i(u.uSh, 0); gl.uniform1i(portrait,2);
      gl.activeTexture(gl.TEXTURE1); gl.bindTexture(gl.TEXTURE_2D, stex2); gl.uniform1i(u.uSh2, 1); gl.activeTexture(gl.TEXTURE0);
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
      if (drag) { var dx = e.clientX - lx, dy = e.clientY - ly; lx = e.clientX; ly = e.clientY; moved += Math.abs(dx) + Math.abs(dy); tgt.yaw = Math.max(-0.35, Math.min(1.25, tgt.yaw + dx * 0.006)); tgt.pitch = Math.max(0.1, Math.min(0.62, tgt.pitch + dy * 0.004)); base.yaw = active ? base.yaw : tgt.yaw; base.pitch = active ? base.pitch : tgt.pitch; if (reduced) frame(performance.now()); }
      /* Hover parallax used to nudge the entire 3D building and made glass edges
         look like they were vibrating. Keep pointer movement visually neutral. */
    });
    function up() { drag = false; root.classList.remove("grab"); }
    root.addEventListener("pointerup", up); root.addEventListener("pointercancel", up);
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
