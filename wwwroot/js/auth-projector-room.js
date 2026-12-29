// NEXUS login room. Uses the local tour meshes and the character license in assets/tour-people.
// This renderer has no access to the authentication flow or credential input events.
window.NX.mountLoginRoom = function (art, state) {
  "use strict";
  const $ = selector => art.querySelector(selector);
  const reduced = matchMedia("(prefers-reduced-motion: reduce)");
  let role=0;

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
        if(role===1||role===3){
          const lookAcross=sstp(-.25,.65,Math.sin(t*1.05+.34*ph));
          headY+=lookAcross*(p.x<0?.74:p.x>.36?-.74:.64*Math.sin(t*.75));
          headP-=lookAcross*.20;
        }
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
        if(seated&&ph===22&&(role===1||role===3)){
          const gesture=side>0?0:sstp(.1,.95,Math.sin(t*1.05+.34*ph));
          wr=at(root,[side*(.14+.12*gesture),.835+.227*gesture,.54-.09*gesture]);
          pole=mv(root.R,[side*.72,-1,-.3])
        }else if (seated && p.counterWork) {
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
  function build(role) {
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
    // Cutaway studio in metres, front on +Z
    var bronze=hex('#aa7655'),stone=hex('#f0dfcc'),lamp=hex('#ffcf85'), ink=hex('#232245'),rim=hex('#927aff'),ice=hex('#67d5ff'),trim=hex('#433369');
    var r=role,hw=2.12,hd=1.50,h=2.48;
    B(0,-.115,0,4.32,.18,3.08,C.dark);
    B(0,-.065,0,4.34,.025,3.095,rim,{e:1.25});
    B(0,-.027,0,4.3,.048,3.06,trim);
    for(let i=0;i<13;i++)B(-1.964+i*.327,0,0,.325,.022,3.0,i%2?C.floor:hex('#987156'));
    B(0,.017,.09,3.35,.012,2.11,hex('#62587a'));
    B(0,.024,.09,3.24,.006,2.01,hex('#827a94'));
    B(0,.029,.09,3.16,.004,1.93,hex('#575477'));
    G(-hw,0,-hd,hw,h,-hd+.024,ice);
    G(-hw,0,-hd,-hw+.025,h,hd,rim);
    for(let x of [-hw,-.38,hw])B(x,h/2,-hd,.032,h,.032,trim);
    for(let z of [-.58,.4,hd])B(-hw,h/2,z,.028,h,.032,trim);
    B(0,h,-hd,4.28,.024,.034,ice,{e:1.7});
    B(-hw,h,0,.024,.024,3.03,rim,{e:2});
    for(let x of [-hw,hw])B(x,h/2,x<0?hd:-hd,.014,h,.014,x<0?rim:ice,{e:1.45});
    B(-.96,1.21,-1.462,2.18,2.42,.07,ink);
    for(let j=0;j<11;j++)B(-2+j*.045,1.21,-1.409,.022,2.40,.04,bronze);
    wordmark(-.70,1.97,-1.404,.00345,.028);
    shelf(-.92,1.23,-1.225);
    B(-.90,.36,-1.18,1.84,.70,.48,C.wood2);
    for(let j=0;j<3;j++){
      B(-1.50+j*.603,.366,-.935,.586,.63,.02,trim);
      B(-1.50+j*.603,.60,-.912,.15,.015,.02,bronze)
    }
    plant(-1.59,.724,-1.17,.44);
    plant(-1.78,.018,.79,1.15);
    plant(1.75,.018,-1.06,.94);
    if(r===2)plant(1.79,.015,1.11,.54);
    // Keep the pendant clear of the sign at the consultation and team camera angles.
    const pendantZ = (r===0 || r===2) ? .35 : -.77;
    for(let j=0;j<2;j++){
      let x=-1.85+j*.35, y=1.80+j*.26;
      pendant(x,y,pendantZ);Cy(x,y+.047,pendantZ,.155,.042,bronze);
      B(x,2.465,pendantZ,.062,.04,.062,C.dark)
    }
    B(-1.67,2.48,pendantZ,.89,.035,.04,trim);
    light(-1.6,1.67,pendantZ,[1,.59,.27],1.16);light(-.87,1.14,-1.07,[1,.57,.3],.51);
    light(1.85,2.04,.6,[.47,.51,1],1.07);light(-1.76,.72,1.21,[.39,.24,1],.6);
    if(r>0){
      B(.92,1.65,-1.406,1.53,.90,.063,C.dark);
      B(.92,1.65,-1.366,1.45,.82,.016,hex('#292455'),{e:.55});
      for(let j=0;j<7;j++){
        let ht=[.14,.29,.22,.42,.31,.44,.57][(j+r)%7];
        B(.40+j*.17,1.37+ht/2,-1.35,.088,ht,.014,j%2?rim:ice,{e:.85})
      }
    }
    function seat(x,z,yaw,id,gender,actor){
       chair(x,0,z,yaw,gender?C.violetD:C.dark2);
       if(id){person(x,0,z,yaw,C.white,true,id);people[people.length-1].pick=actor}
    }
    if(r===2){
      for(let i=0;i<2;i++){let x=i*1.59-.66;desk(x,0,.4,1.44,.82,0,C.wood);laptop(x,0,.32,0,0,false);seat(x,-.38,0,i?0:11,true,3);plant(x+.51,.78,.48,.28)}
    } else {
      let count=[1,2,1,3,1][r],w=count===3?3.04:count===2?2.64:1.99;
      desk(.1,0,.32,w,.91,0,C.wood);
      B(.1,.732,.781,w,.028,.015,bronze);
      for(let i=0;i<count;i++){
        let x=.10+(i-(count-1)*.5)*(count===2?1.12:.94);
        let yaw=count===2?i?-.24:.24:count===3?(1-i)*.14:.08;
        let actor=[[0],[3,1],[],[1,2,0],[2]][r][i];
        seat(x,-.475,yaw,[20,22,9][i],actor>1,actor);
        if(i===0||count===3&&i===2)laptop(x+yaw*.6,0,.157,yaw,0,count===1);
        else { B(x,.78,.155,.42,.014,.31,stone);B(x+.11,.795,.155,.018,.015,.19,C.violet,{ry:.4}) }
      }
      plant(.1+w*.41,.785,.57,.29);
      Cy(.1-w*.423,.857,.55,.066,.16,stone);Cy(.1-w*.423,.94,.55,.057,.005,C.wood2);
      if(count===1){lampDesk(-.69,0,.136,lamp);light(.13,1.32,.27,[.59,.79,1],.31)}
    }
    if(r===0){
       B(1.15,1.49,-1.35,1.34,1.15,.055,bronze);
       B(1.15,1.49,-1.305,1.25,1.07,.03,ink);
       Cy(1.41,1.73,-1.265,.171,.015,lamp,{rx:Math.PI*.5,e:.88});
       for(let j=0;j<35;j++){
         let x=.55+j*.035,hi=.24+.22*Math.sin(j*.13)+.06*Math.cos(j*.24);
         B(x,1+hi/2,-1.264,.036,hi,.012,rim);
         hi=.15+.105*Math.cos(j*.22);
         B(x,1+hi/2,-1.249,.036,hi,.01,C.sofa2)
       }
    }
    return {S:S,people:people,lights:lights,zones:zones};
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
float shadow(){ vec3 p=vSh.xyz/vSh.w*0.5+0.5; if(p.x<0.||p.x>1.||p.y<0.||p.y>1.||p.z>1.) return 1.; float s=0.; float tx=1./1024.;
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
 float al=0.061+0.30*fr+streak*0.42+bands*0.21*farPane; o=vec4(pow(col,vec3(1./2.2)),al); return; }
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
    var gl = cv.getContext("webgl2", { antialias: true, alpha: true, premultipliedAlpha: false, powerPreference: "default" });
    if (!gl || !gl.getExtension) { root.classList.add("no-gl"); return null; }
    function sh(t, s) { var o = gl.createShader(t); gl.shaderSource(o, s); gl.compileShader(o); if (!gl.getShaderParameter(o, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(o)); return o; }
    function prog(v, f) { var p = gl.createProgram(); gl.attachShader(p, sh(gl.VERTEX_SHADER, v)); gl.attachShader(p, sh(gl.FRAGMENT_SHADER, f)); gl.linkProgram(p); if (!gl.getProgramParameter(p, gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(p)); return p; }
    var P, PS;
    try { P = prog(VS, FS); PS = prog(VSS, FSS); } catch (e) { root.classList.add("no-gl"); if (window.console) console.warn("hero-3d:", e.message); return null; }
    var world = build(0), meshes = { cushion: cushionMesh(), cube: cubeMesh(), cyl: cylMesh(14), sph: sphMesh(12, 8) }, G = {};
    Object.keys(meshes).forEach(function (k) {
      var m = meshes[k], vao = gl.createVertexArray(); gl.bindVertexArray(vao);
      var pb = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, pb); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(m.p), gl.STATIC_DRAW); gl.enableVertexAttribArray(0); gl.vertexAttribPointer(0, 3, gl.FLOAT, false, 0, 0);
      var nb = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, nb); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(m.n), gl.STATIC_DRAW); gl.enableVertexAttribArray(1); gl.vertexAttribPointer(1, 3, gl.FLOAT, false, 0, 0);
      var ib = gl.createBuffer(); gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, ib); gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, new Uint16Array(m.i), gl.STATIC_DRAW);
      var passes = {};
      ["o", "g"].forEach(function (pn) {
        var arr = world.S[k][pn];
        var bv = gl.createVertexArray(); gl.bindVertexArray(bv);
        gl.bindBuffer(gl.ARRAY_BUFFER, pb); gl.enableVertexAttribArray(0); gl.vertexAttribPointer(0, 3, gl.FLOAT, false, 0, 0);
        gl.bindBuffer(gl.ARRAY_BUFFER, nb); gl.enableVertexAttribArray(1); gl.vertexAttribPointer(1, 3, gl.FLOAT, false, 0, 0);
        gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, ib);
        var ibuf = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, ibuf); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(arr), gl.STATIC_DRAW);
        [[2, 3, 0], [3, 3, 3], [4, 3, 6], [5, 3, 9], [6, 4, 12]].forEach(function (a) { gl.enableVertexAttribArray(a[0]); gl.vertexAttribPointer(a[0], a[1], gl.FLOAT, false, 64, a[2] * 4); gl.vertexAttribDivisor(a[0], 1); });
        passes[pn] = { vao: bv, ibuf:ibuf,n: arr.length / 16 };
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
      const response = await fetch("/assets/tour-people/"+name+".bin?v=20261216");
      if (!response.ok) throw new Error("Character unavailable");
      const data = await response.arrayBuffer(), counts = new Uint32Array(data,0,2);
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
    const rooms=[world,build(1),build(2),build(3),build(4)];
    const allPeople=rooms.flatMap(v=>v.people);Rig.layout(allPeople);
        Promise.all(["daniel","james_formal","aisha_formal","sophia_formal"].map(loadActor)).then(function(models){
      // Full-length suits and long sleeves for all roles, including seated people.
      var fabrics = [
        [0.19,0.26,0.43], [0.22,0.40,0.40], [0.41,0.30,0.49],
        [0.28,0.31,0.36], [0.45,0.29,0.31], [0.32,0.35,0.54]
      ];

      allPeople.forEach(function(p){
        p.actor=models[p.pick];
        p.fabric=fabrics[p.ph % fabrics.length];
        p.palette=new Float32Array(14*16);
      });
      castReady=true;
      cv.dataset.cast="ready";start();
    }).catch(function(error){ cv.dataset.cast="unavailable"; });
    function updatePeople(t,greeting,eye){if(!castReady)return;
      // Floor slabs occlude other levels on interior shots.
      var indoors=false;
      DYN.hs.buf.n = 0; DYN.ss.buf.n = 0;
      PEOPLE.forEach(function (p) {
        p.occluded = indoors && Math.floor(eye[1]/3.7) !== Math.floor((p.y+0.3)/3.7);
        if (!p.occluded) Rig.pose(p, t, DYN.hs.buf, DYN.ss.buf, greeting);
      });
      if (castReady) return;
      ["hs", "ss"].forEach(function (k) { var d = DYN[k]; gl.bindBuffer(gl.ARRAY_BUFFER, d.gb); gl.bufferSubData(gl.ARRAY_BUFFER, 0, d.buf.a, 0, d.buf.n * 16); });      gl.bindBuffer(gl.ARRAY_BUFFER, skVb); gl.bufferSubData(gl.ARRAY_BUFFER, 0, SKIN.V);
    }
    function drawPeople(shadow) {if(!castReady)return;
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
    var SM = 1024, stex = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, stex);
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
    var sunDir = norm([-0.55, 0.78, 0.5]), SC = [0, 1, 0];
    var LVP = mul(ortho(-3.3,3.3,-3.3,3.3, 1, 90), look([SC[0] + sunDir[0] * 40, SC[1] + sunDir[1] * 40, SC[2] + sunDir[2] * 40], SC, [0, 1, 0]));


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
    var shadowDone=false,last=0,raf=0,clock=0,glow=1,W=1,Hh=1,drag=null;
    let yaw=.45,pitch=.32,zoom=1,tyaw=.45,tpitch=.32,tzoom=1,auto=true,beat=-1;
    const stop=()=>state.paused||reduced.matches;
    function change(){
      if(world!==rooms[role]){
        world=rooms[role]; PEOPLE=world.people;shadowDone=false;
        for(let k of meshKeys)for(let pn of ['o','g']){
          const p=G[k].passes[pn],arr=world.S[k][pn];
          gl.bindBuffer(gl.ARRAY_BUFFER,p.ibuf);gl.bufferData(gl.ARRAY_BUFFER,new Float32Array(arr),gl.STATIC_DRAW);p.n=arr.length/16;
        }
        home();
      }
      start()
    }
    function home(){auto=true;tyaw=[.44,-.36,.54,.24,-.42][role];tpitch=role===2?.47:.32;tzoom=1;start()}
    function start(){cancelAnimationFrame(raf);last=0;raf=requestAnimationFrame(frame)}
    function resize(){const r=cv.getBoundingClientRect();W=r.width;Hh=r.height;const d=Math.min(Math.max(1.25,devicePixelRatio),1.7);cv.width=Math.round(W*d);cv.height=Math.round(Hh*d);start()}

    function frame(now) {

    raf=0;if(document.hidden||!visible||gl.isContextLost()||!W||!Hh)return;
    const still=stop();if(!still&&last&&now-last<31){raf=requestAnimationFrame(frame);return}
    let dt=last?Math.min(.07,(now-last)*.001):.03;last=now;if(!still)clock+=dt;
    const k=still||drag?1:1-Math.exp(-dt*6);
    yaw=lerp(yaw,tyaw,k);pitch=lerp(pitch,tpitch,k);zoom=lerp(zoom,tzoom,k);
    let a=yaw+(auto?.14*Math.sin(clock*.47):0);
    const asp=W/Hh,fov=.435,near=.17,sx=0,sy=.120,ambG=1.05,plG=1,at=[0,1.15,0];
    const d=Math.max(4.84+2.3*(pitch-.28),5.98/asp)/(2*Math.tan(fov/2))*zoom;
    const e=[d*Math.sin(a)*Math.cos(pitch),1.15+d*Math.sin(pitch),d*Math.cos(a)*Math.cos(pitch)];
    glow=1 + (stop() ? 0 : .42*Math.max(0,1-(now-beat)/425));
          var V = look(e, at, [0, 1, 0]), VP = mul(perspS(fov, asp, near, 220, sx, sy), V);
      gl.bindFramebuffer(gl.FRAMEBUFFER, null);
      if (!shadowDone) { /* static world: shadow map is rendered once */
        gl.bindFramebuffer(gl.FRAMEBUFFER, sfb); gl.viewport(0, 0, SM, SM); gl.enable(gl.DEPTH_TEST); gl.depthMask(true); gl.clear(gl.DEPTH_BUFFER_BIT); gl.enable(gl.CULL_FACE); gl.cullFace(gl.FRONT);
        gl.useProgram(PS); gl.uniformMatrix4fv(uLVPs, false, LVP); drawAll(true); gl.cullFace(gl.BACK); gl.bindFramebuffer(gl.FRAMEBUFFER, null); shadowDone = true;
      }
      var proximity = Math.hypot(e[0], e[1] - 1.75, e[2] - 5.66);
      var doorOpen = reduced ? 0 : Math.max(0, Math.min(1, (7.5 - proximity) / 5));
      doorOpen = doorOpen * doorOpen * (3 - 2 * doorOpen);
      updatePeople(clock,0,e);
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
    if(!still)raf=requestAnimationFrame(frame)
    }
    function turn(dx,dy=0){auto=false;tyaw+=dx;tpitch=Math.max(.07,Math.min(.98,tpitch+dy));start()}
    function scale(n){tzoom=Math.max(.65,Math.min(1.16,tzoom+n));start()}
    cv.onpointerdown=ev=>{drag=[ev.clientX,ev.clientY];cv.setPointerCapture(ev.pointerId)};
    cv.onpointermove=ev=>{if(!drag)return;turn((drag[0]-ev.clientX)*.009,(ev.clientY-drag[1])*.006);drag=[ev.clientX,ev.clientY]};
    cv.onpointerup=cv.onlostpointercapture=cv.onpointercancel=()=>{drag=null};
    cv.onkeydown=ev=>{const controls={ArrowLeft:()=>turn(-.2),ArrowRight:()=>turn(.2),ArrowUp:()=>turn(0,.1),ArrowDown:()=>turn(0,-.1),Home:home,'+':()=>scale(-.12),'-':()=>scale(.12)};if(Object.hasOwn(controls,ev.key)){ev.preventDefault();controls[ev.key]()}};
    $('#orbitReset').onclick=home;$('#closer').onclick=()=>scale(-.14);$('#further').onclick=()=>scale(.14);
    let visible=true;
    new IntersectionObserver(([entry])=>{ visible=entry.isIntersecting; start(); }).observe(cv);
    new ResizeObserver(resize).observe(cv);document.addEventListener('visibilitychange',start);resize();
    return {change(index){role=index;change()},wake:start,pulse(){beat=performance.now()}}
  }
  return mount(art);
};
