/* NEXUS — page mascots. The chat robot, in a different role on each page, so every page explains itself in one look.
   <div data-scene="campus|desk|network|pin" data-label="…"></div>  (About / Services / Experts / Contact) */
(function () {
  "use strict";
  const NX = window.NX || (window.NX = {});
  const tr = (x) => (NX.i18n && NX.i18n.t ? NX.i18n.t(x) : x);
  const esc = (s) => String(s).replace(/&/g, "&amp;").replace(/</g, "&lt;");
  const DEFS = `<defs><linearGradient id="rH" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fff"/><stop offset="1" stop-color="#c9d3ff"/></linearGradient><linearGradient id="rV" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#2a2f8f"/><stop offset="1" stop-color="#0d1040"/></linearGradient><linearGradient id="rB" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#9a82ff"/><stop offset="1" stop-color="#4b3be0"/></linearGradient><radialGradient id="rG"><stop offset="0" stop-color="rgba(124,92,255,.45)"/><stop offset="1" stop-color="rgba(124,92,255,0)"/></radialGradient></defs>`;
  /* the robot, drawn in a 100 x 112 box */
  const ROBOT = (arm) => `<ellipse cx="50" cy="106" rx="26" ry="4.5" fill="rgba(10,8,60,.35)"/>
    <line x1="50" y1="14" x2="50" y2="22" stroke="#9aa7e8" stroke-width="3" stroke-linecap="round"/><circle class="bot-tip" cx="50" cy="10" r="5.5" fill="#29d6f0"/>
    <rect x="30" y="76" width="40" height="26" rx="13" fill="url(#rB)"/><circle class="bot-core" cx="50" cy="89" r="4.5" fill="#ffc24b"/>
    ${arm || '<rect x="22" y="80" width="10" height="20" rx="5" fill="#dfe5ff" transform="rotate(18 27 82)"/><g class="bot-arm"><rect x="68" y="78" width="10" height="20" rx="5" fill="#dfe5ff" transform="rotate(-28 73 80)"/><circle cx="82" cy="76" r="6" fill="#fff"/></g>'}
    <rect x="3" y="38" width="12" height="22" rx="6" fill="url(#rB)"/><rect x="85" y="38" width="12" height="22" rx="6" fill="url(#rB)"/>
    <rect x="10" y="20" width="80" height="62" rx="28" fill="url(#rH)" stroke="rgba(120,130,220,.5)" stroke-width="1.5"/>
    <rect x="19" y="30" width="62" height="42" rx="20" fill="url(#rV)"/><path d="M26 38 Q36 33 50 34" stroke="rgba(255,255,255,.35)" stroke-width="3" fill="none" stroke-linecap="round"/>
    <g class="bot-eyes"><ellipse class="bot-eye" cx="37" cy="50" rx="6" ry="8" fill="#29f0e0"/><ellipse class="bot-eye" cx="63" cy="50" rx="6" ry="8" fill="#29f0e0"/></g>
    <path d="M42 62 Q50 70 58 62" stroke="#29f0e0" stroke-width="3" fill="none" stroke-linecap="round"/><circle cx="29" cy="60" r="3.2" fill="#ff5e9c" opacity=".55"/><circle cx="71" cy="60" r="3.2" fill="#ff5e9c" opacity=".55"/>`;
  const hands = '<circle cx="14" cy="93" r="6" fill="#fff"/><circle cx="86" cy="93" r="6" fill="#fff"/>';
  const pill = (x, y, t, c, w) => { const s = tr(t), ww = w || Math.max(70, s.length * 7.4 + 34); return `<g class="rb-pill" transform="translate(${x} ${y})"><rect x="${-ww / 2}" y="-15" width="${ww}" height="30" rx="15" class="rb-pb" stroke="${c}"/><circle cx="${-ww / 2 + 15}" cy="0" r="4.5" fill="${c}"/><text x="${-ww / 2 + 26}" y="4.5" class="rb-pt">${esc(s)}</text></g>`; };
  const badge = (x, y, c, icon, label, d) => `<g class="rb-fl" style="--d:${d}s" transform="translate(${x} ${y})"><circle r="27" class="rb-bg" stroke="${c}"/><g fill="none" stroke="${c}" stroke-width="3" stroke-linecap="round" stroke-linejoin="round" transform="translate(-14 -14) scale(1.17)">${icon}</g>${pill(0, 46, label, c, 0)}</g>`;
  const ICON = { desk: '<rect x="3" y="9" width="18" height="3" rx="1"/><path d="M5 12v8M19 12v8M8 9V5h8v4"/>', cup: '<path d="M5 9h12v6a5 5 0 0 1-5 5h-2a5 5 0 0 1-5-5zM17 11h2a2 2 0 0 1 0 4h-2"/>', star: '<path d="M12 3l2.7 5.6 6.1.9-4.4 4.3 1 6.1-5.4-2.9-5.4 2.9 1-6.1-4.4-4.3 6.1-.9z"/>', wifi: '<path d="M3 9a14 14 0 0 1 18 0M6 13a9 9 0 0 1 12 0M9.5 16.5a4 4 0 0 1 5 0"/><circle cx="12" cy="20" r=".8"/>', print: '<path d="M7 9V3h10v6M7 17H4v-7h16v7h-3M7 14h10v7H7z"/>' };
  ICON.building = '<path d="M4 21V5l8-3 8 3v16M9 9h2M13 9h2M9 13h2M13 13h2M10 21v-4h4v4"/>'; ICON.user = '<circle cx="12" cy="8" r="4"/><path d="M4 21a8 8 0 0 1 16 0"/>'; ICON.brief = '<rect x="3" y="7" width="18" height="13" rx="2"/><path d="M9 7V4h6v3M3 13h18"/>'; ICON.tool = '<path d="M14 6a4 4 0 0 0 5 5l-9 9a2.5 2.5 0 0 1-4-4l9-9a4 4 0 0 0-1-1z"/>'; ICON.screen = '<rect x="3" y="4" width="18" height="12" rx="2"/><path d="M8 21h8M12 16v5"/>'; ICON.mail = '<rect x="3" y="5" width="18" height="14" rx="2"/><path d="M3 7l9 6 9-6"/>';
  const RM = window.matchMedia && matchMedia("(prefers-reduced-motion: reduce)").matches;
  const pulse = (path, c, dur, begin) => RM ? "" : `<circle r="5.5" fill="${c}" opacity="0"><animateMotion dur="${dur}s" begin="${begin}s" repeatCount="indefinite" path="${path}"/><animate attributeName="opacity" values="0;1;1;0" keyTimes="0;.1;.85;1" dur="${dur}s" begin="${begin}s" repeatCount="indefinite"/></circle>`;
  const STAGE = (inner, cap, W) => `<svg class="rb-svg" viewBox="0 0 440 360" role="img" aria-label="${esc(tr(cap))}">${DEFS}<ellipse cx="220" cy="300" rx="190" ry="40" fill="url(#rG)"/><ellipse cx="220" cy="304" rx="120" ry="22" class="rb-plate"/>${inner}${pill(220, 336, cap, "#7c5cff", 0)}</svg>`;
  const R = (x, y, k, arm, extra) => `<g class="rb-fl rb-main" transform="translate(${x} ${y}) scale(${k})">${ROBOT(arm)}${extra || ""}</g>`;

  const S = {
    /* About — what NEXUS is: one hub that connects spaces, services, experts and businesses */
    campus: () => { const N = [[80, 92, "#29d6f0", ICON.building, "Workspaces"], [360, 92, "#ffc24b", ICON.cup, "Desk services"], [80, 252, "#ff5e9c", ICON.star, "Experts"], [360, 252, "#34d6a0", ICON.brief, "Business accounts"]];
      return STAGE(`
      ${N.map((n, i) => `<path d="M220 172 L${n[0]} ${n[1]}" class="rb-dash" fill="none" stroke="${n[2]}" stroke-opacity=".55" stroke-width="2.4" stroke-dasharray="6 7"/>${pulse(`M${n[0]} ${n[1]} L220 172`, n[2], 2.6, i * 0.65)}${pulse(`M220 172 L${n[0]} ${n[1]}`, "#fff", 2.6, i * 0.65 + 1.3)}`).join("")}
      <circle cx="220" cy="172" r="64" fill="none" stroke="rgba(124,92,255,.5)" stroke-width="2" stroke-dasharray="3 9" class="rb-spin"/>
      <g class="rb-fl"><circle cx="220" cy="172" r="46" fill="url(#rB)"/><circle cx="220" cy="172" r="46" fill="none" stroke="rgba(255,255,255,.45)" stroke-width="2"/><text x="220" y="177" text-anchor="middle" class="rb-word">NEXUS</text></g>
      ${N.map((n, i) => badge(n[0], n[1] - 8, n[2], n[3], n[4], i * 0.6)).join("")}`, "One platform: spaces, services, experts and business"); },
    /* Services — what you can ask for at your desk, one service lights up at a time */
    desk: () => { const SV = [["Wi‑Fi", "#29d6f0", ICON.wifi, "Fixed in about 2 min"], ["Coffee & snacks", "#ffc24b", ICON.cup, "Brought to your seat"], ["Printing", "#ff5e9c", ICON.print, "Printed and delivered"], ["Maintenance", "#34d6a0", ICON.tool, "Chair, light or A/C"], ["Display screen", "#7c5cff", ICON.screen, "Set up at your desk"]];
      const pos = (i) => { const a = (-90 + i * 72) * Math.PI / 180; return [220 + Math.cos(a) * 150, 132 + Math.sin(a) * 78]; };
      return STAGE(`
      ${SV.map((v, i) => { const [x, y] = pos(i); return `<path d="M220 132 L${x} ${y}" fill="none" stroke="${v[1]}" stroke-opacity=".4" stroke-width="2" stroke-dasharray="5 6" class="rb-dash"/>${pulse(`M220 132 L${x} ${y}`, v[1], 2.4, i * 0.5)}`; }).join("")}
      <g transform="translate(220 132)"><ellipse cx="0" cy="38" rx="62" ry="10" fill="rgba(10,8,60,.3)"/><rect x="-50" y="14" width="100" height="10" rx="4" fill="#e2cda0"/><rect x="-42" y="24" width="7" height="22" rx="2" fill="#8d97d9"/><rect x="35" y="24" width="7" height="22" rx="2" fill="#8d97d9"/>
        <rect x="-28" y="-34" width="56" height="40" rx="5" fill="#1a1f5c" stroke="#8d97d9" stroke-width="2"/><rect x="-36" y="6" width="72" height="8" rx="3" fill="#c9d0f5"/>
        <g fill="none" stroke="#29d6f0" stroke-width="3" stroke-linecap="round"><path class="rb-pop" d="M-12 -14a16 16 0 0 1 24 0"/><path d="M-7 -8a9 9 0 0 1 14 0"/></g><circle cx="0" cy="-1" r="2.4" fill="#29d6f0"/></g>
      ${SV.map((v, i) => { const [x, y] = pos(i); return `<g class="rb-slot" style="--i:${i}" transform="translate(${x} ${y})"><circle r="29" class="rb-bg" stroke="${v[1]}"/><g fill="none" stroke="${v[1]}" stroke-width="3" stroke-linecap="round" stroke-linejoin="round" transform="translate(-14 -14) scale(1.17)">${v[2]}</g></g>`; }).join("")}
      ${SV.map((v, i) => `<g class="rb-show" style="--i:${i}">${pill(220, 276, v[0], v[1], 0)}<text x="220" y="304" text-anchor="middle" class="rb-sub">${esc(tr(v[3]))}</text></g>`).join("")}`, "Everything you need, requested from your desk"); },
    /* Experts — the AI matchmaker sits in the middle; experts around it light up with their match score */
    network: () => { const E = [["R", "#29d6f0", "94%", -90], ["O", "#ffc24b", "81%", 30], ["L", "#ff5e9c", "67%", 150]]; const pos = (d) => [220 + Math.cos(d * Math.PI / 180) * 142, 165 + Math.sin(d * Math.PI / 180) * 112];
      return STAGE(`
      <ellipse cx="220" cy="165" rx="142" ry="112" fill="none" stroke="rgba(124,92,255,.35)" stroke-width="2" stroke-dasharray="4 8" class="rb-dash"/>
      ${E.map((e, i) => { const [x, y] = pos(e[3]); return `<path d="M220 165 L${x} ${y}" fill="none" stroke="${e[1]}" stroke-opacity=".6" stroke-width="2.4" stroke-dasharray="6 7" class="rb-dash"/>${pulse(`M220 165 L${x} ${y}`, e[1], 3, i * 1.0)}`; }).join("")}
      ${E.map((e, i) => { const [x, y] = pos(e[3]); return `<g class="rb-ex" style="--d:${i * 2}s" transform="translate(${x} ${y})"><circle r="26" class="rb-bg" stroke="${e[1]}"/><circle r="16" fill="${e[1]}"/><text y="5.5" text-anchor="middle" class="rb-av">${e[0]}</text><g transform="translate(26 -22)"><rect x="-23" y="-11" width="46" height="22" rx="11" fill="${e[1]}"/><text y="5" text-anchor="middle" class="rb-pct">${e[2]}</text></g></g>`; }).join("")}
      ${R(172, 112, 0.96, null, "")}${pill(220, 262, "Tell us your challenge", "#7c5cff", 0)}`, "We match you with the right expert"); },
    /* Contact — write to us, it travels to our Amman office, a reply comes back */
    pin: () => STAGE(`
      <g transform="translate(24 78)"><rect width="150" height="170" rx="16" class="rb-bg" stroke="#7c5cff"/><rect x="16" y="18" width="70" height="8" rx="4" fill="#7c5cff" opacity=".75"/><rect x="16" y="44" width="118" height="12" rx="6" class="rb-line"/><rect x="16" y="68" width="118" height="12" rx="6" class="rb-line"/><rect x="16" y="92" width="118" height="12" rx="6" class="rb-line l3"/><rect x="16" y="124" width="64" height="28" rx="14" fill="url(#rB)"/><text x="48" y="143" text-anchor="middle" class="rb-send">${esc(tr("Send"))}</text><rect class="rb-caret" x="104" y="92" width="2" height="12" fill="#7c5cff"/></g>${pill(99, 276, "Write your message", "#7c5cff", 0)}
      <path id="rbArc" d="M176 150 Q245 70 320 120" fill="none" stroke="rgba(124,92,255,.55)" stroke-width="2.4" stroke-dasharray="6 8" class="rb-dash"/>
      <g class="rb-plane"><path d="M0 0 L38 -14 L14 6 L10 22 L0 10 Z" fill="#7c5cff"/><path d="M38 -14 L10 6" stroke="#fff" stroke-width="2" fill="none"/></g>
      <g transform="translate(266 90)"><rect width="150" height="170" rx="16" class="rb-bg" stroke="#29d6f0"/>
        <g transform="translate(75 58)"><circle class="rb-ping" r="30" fill="#29d6f0"/><g class="rb-fl"><circle cx="-34" cy="8" r="17" fill="#ff5e9c"/><circle cx="34" cy="8" r="17" fill="#ffc24b"/><circle r="22" fill="url(#rB)" stroke="#fff" stroke-width="3"/><circle cy="-6" r="7" fill="#fff"/><path d="M-12 14a12 9 0 0 1 24 0z" fill="#fff"/></g></g>
        <rect x="22" y="104" width="106" height="9" rx="4.5" class="rb-line"/><rect x="22" y="120" width="70" height="9" rx="4.5" class="rb-line"/><g transform="translate(22 138)"><circle cx="6" cy="8" r="5" fill="#34d6a0"/><text x="18" y="12" class="rb-pt">${esc(tr("Online now"))}</text></g></g>${pill(341, 276, "NEXUS team", "#29d6f0", 0)}
      <g transform="translate(180 200)" class="rb-reply"><rect x="-4" y="-18" width="76" height="34" rx="14" fill="#34d6a0"/><path d="M12 -2 l6 6 11 -12" fill="none" stroke="#fff" stroke-width="3.2" stroke-linecap="round" stroke-linejoin="round"/><text x="44" y="4" text-anchor="middle" class="rb-send">${esc(tr("Reply"))}</text></g>`, "Write to us — a real person replies within a day"),
  };
  const mount = () => document.querySelectorAll("[data-scene]").forEach(el => {
    if (el.dataset.rb || el.firstChild) return;
    if (document.body.dataset.page === "services" && el.matches(".sv-head .sv-scene[data-scene='desk']")) return;
    const scene = S[el.dataset.scene];
    if (!scene) return;
    el.dataset.rb = "1";
    el.classList.add("rb");
    el.innerHTML = scene();
  });
  NX.mountScenes = mount;
  document.readyState === "loading" ? document.addEventListener("DOMContentLoaded", mount) : mount();
  let t = 0; new MutationObserver(() => { clearTimeout(t); t = setTimeout(mount, 60); }).observe(document.documentElement, { childList: true, subtree: true });
})();
