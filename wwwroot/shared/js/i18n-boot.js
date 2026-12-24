/* NEXUS i18n engine (English / Arabic). Loads first in the head.
   - language: ?lang=ar|en  >  localStorage "nx-lang"  >  en
   - Arabic: dir="rtl", every stylesheet swapped for its generated *.rtl.css (scripts/rtl/generate.js),
     Local Arabic font, dates/numbers formatted for ar-JO with Latin digits, text/attributes translated from NX.AR.
   - Dynamic content is translated by a MutationObserver. Unknown strings (names, user text) pass through. */
(function () {
  var NX = (window.NX = window.NX || {});
  var assetVersions = {};
  try { assetVersions = JSON.parse(document.getElementById("nx-asset-versions")?.textContent || "{}"); } catch (e) {}
  NX.versionedAsset = function (url) {
    var path = url.split(/[?#]/)[0];
    return assetVersions[path] || url;
  };
  var KEY = "nx-lang", lang = "en";
  try {
    var q = new URLSearchParams(location.search).get("lang");
    if (q === "ar" || q === "en") localStorage.setItem(KEY, q);
    lang = localStorage.getItem(KEY) === "ar" ? "ar" : "en";
  } catch (e) {}
  var de = document.documentElement;
  de.lang = lang;
  de.dir = lang === "ar" ? "rtl" : "ltr";
  // This sheet contains logical properties for both directions. Discover it
  // in the head to reserve directory space before the first paint.
  var appearance=document.createElement("link");
  appearance.rel="stylesheet";
  appearance.href=NX.versionedAsset("/shared/css/appearance.css?v=layout-20261224-4");
  appearance.setAttribute("blocking","render");
  appearance.setAttribute("data-nx-logical","");
  document.head.appendChild(appearance);
  // Apply the saved theme before the first paint, then reveal portal content
  // only after the original server markup has been mounted into its final UI.
  // This does not delay public-page hero or expert motion.
  try {
    var earlyTheme=localStorage.getItem("nx-theme");
    if(earlyTheme==="light")de.dataset.theme="light";
    else if(earlyTheme==="dark")delete de.dataset.theme;
  } catch(e){}
  de.classList.add("nx-portal-booting");
  var portalBootStyle=document.createElement("style");
  portalBootStyle.id="nx-portal-first-paint";
  portalBootStyle.textContent=
    "html.nx-portal-booting body[data-portal][data-server-page]{animation:nx-portal-reveal .25s step-end forwards}"+
    "html.nx-portal-booting:has(body[data-portal][data-server-page])::before{content:'';position:fixed;z-index:9999;top:0;left:0;right:0;height:3px;background:linear-gradient(90deg,transparent,#6540ac,transparent);background-size:220% 100%;animation:nx-portal-wait .9s linear infinite;pointer-events:none}"+
    "@keyframes nx-portal-wait{from{background-position:140% 0}to{background-position:-80% 0}}"+
    "@keyframes nx-portal-reveal{from{visibility:hidden}to{visibility:visible}}"+
    "@media(prefers-reduced-motion:reduce){html.nx-portal-booting:has(body[data-portal][data-server-page])::before{animation:none;background:#6540ac}}";
  document.head.appendChild(portalBootStyle);
  var portalReleased=false,portalFailsafe=0;
  function portalRelease(){
    if(portalReleased)return;
    portalReleased=true;clearTimeout(portalFailsafe);
    de.classList.remove("nx-portal-booting");
    if(document.body?.matches("[data-portal][data-server-page]"))performance.mark("nx:portal-revealed");
    if(document.body?.matches("[data-portal][data-server-page]")){
      // Cross-document snapshots showed the preceding page while the portal
      // was mounting. Disable just that navigation effect in portal pages.
      var stableNavigation=document.createElement("style");
      stableNavigation.id="nx-portal-stable-navigation";
      stableNavigation.textContent="@view-transition{navigation:none}";
      document.head.appendChild(stableNavigation);
    }
  }
  function portalPaintReady(){
    // All synchronous DOMContentLoaded handlers (including view refinements)
    // finish before the next frame; the second frame avoids partial paint.
    requestAnimationFrame(function(){requestAnimationFrame(portalRelease);});
    if(document.body?.matches("[data-portal][data-server-page]")) {
      performance.mark("nx:portal-dom-ready");
      // Diagnostic only: do not delay visible content for fonts or late styles.
      var styles=[].map.call(document.querySelectorAll('link[rel="stylesheet"]'),function(link){
        if(link.sheet)return Promise.resolve();
        return new Promise(function(resolve){link.addEventListener('load',resolve,{once:true});link.addEventListener('error',resolve,{once:true});});
      });
      if(document.fonts)styles.push(document.fonts.ready);
      Promise.all(styles).then(function(){requestAnimationFrame(function(){requestAnimationFrame(function(){performance.mark("nx:portal-styles-settled");});});});
    }
  }
  document.addEventListener("DOMContentLoaded",portalPaintReady,{once:true});
  // If a resource stalls or page initialization fails, never leave a blank screen.
  // CSS also releases at 250ms if a synchronous script blocks the main thread.
  portalFailsafe=setTimeout(portalRelease,250);
  window.addEventListener("pageshow",function(event){if(event.persisted){portalRelease();de.classList.remove("nx-portal-booting");}});
  function skipPortalCrossFade(event){
    if(!document.body?.matches("[data-portal][data-server-page]") || !event.viewTransition)return;
    // Skipping intentionally rejects ready; consume that expected rejection.
    event.viewTransition.ready.catch(function(){});
    event.viewTransition.skipTransition();
  }
  window.addEventListener("pageswap",skipPortalCrossFade);
  window.addEventListener("pagereveal",skipPortalCrossFade);
  var i18n = (NX.i18n = { lang: lang, rtl: lang === "ar", missing: {}, dict: {} });

  i18n.set = function (l) {
    try { localStorage.setItem(KEY, l); } catch (e) {}
    var u = new URL(location.href);
    u.searchParams.delete("lang");
    // Fragment-only navigation does not reload the document or apply the new locale.
    if (u.href === location.href) location.reload();
    else location.href = u.href;
  };
  i18n.toggle = function () { i18n.set(lang === "ar" ? "en" : "ar"); };
  i18n.t = function (s) { return lang === "ar" ? tr(String(s)) : String(s); };
  if (lang !== "ar") return;

  /* ---- stylesheets -> rtl copies, Arabic font ---- */
  function fixLink(l) {
    if (l.tagName !== "LINK" || l.rel !== "stylesheet") return;
    if (l.hasAttribute("data-nx-logical")) return;
    var h = l.getAttribute("href") || "";
    if (/^(?:https?:|\/\/)/.test(h) || /(?:\.rtl|rtl-extra)\.css/.test(h) || !/\.css(\?|$)/.test(h)) return;
    l.setAttribute("href", l.dataset.nxRtlHref || NX.versionedAsset(h.replace(/\.css/, ".rtl.css")));
  }
  new MutationObserver(function (ms) {
    ms.forEach(function (m) { m.addedNodes.forEach(fixLink); });
  }).observe(de, { childList: true, subtree: true });
  [].forEach.call(document.querySelectorAll("link"), fixLink);
  document.write(
    '<link rel="stylesheet" href="' + NX.versionedAsset('/shared/css/rtl-extra.css?v=20261212-brand3') + '">' +
    '<script src="' + NX.versionedAsset('/shared/js/i18n-ar.js?v=20261224-venueflow15') + '"><\/script>'
  );

  /* ---- Intl / dates: Arabic words, Latin digits ---- */
  var LOC = "ar-JO-u-nu-latn";
  function loc(l) { return typeof l === "string" && /^en/.test(l) ? LOC : l; }
  var DTF = Intl.DateTimeFormat, NF = Intl.NumberFormat;
  Intl.DateTimeFormat = function (l, o) { return new DTF(loc(l), o); };
  Intl.DateTimeFormat.prototype = DTF.prototype;
  Intl.DateTimeFormat.supportedLocalesOf = DTF.supportedLocalesOf;
  Intl.NumberFormat = function (l, o) { return new NF(loc(l), o); };
  Intl.NumberFormat.prototype = NF.prototype;
  ["toLocaleDateString", "toLocaleTimeString", "toLocaleString"].forEach(function (n) {
    [Date.prototype, Number.prototype].forEach(function (p) {
      var f = p[n]; if (!f) return;
      p[n] = function (l, o) { return f.call(this, loc(l), o); };
    });
  });
  var AD = /[\u0660-\u0669]/g;
  function latin(s) { return s.replace(AD, function (c) { return c.charCodeAt(0) - 1632; }); }

  /* ---- translator ---- */
  var cache = Object.create(null), NUM = /\d[\d,]*(?:\.\d+)?/g;
  function lookup(s) {
    var D = i18n.dict;
    if (D[s] != null) return D[s];
    var R = i18n.rules || [];
    for (var r = 0; r < R.length; r++) { var mm = s.match(R[r][0]); if (mm) return s.replace(R[r][0], R[r][1]); }
    var nums = [], key = s.replace(NUM, function (m) { nums.push(m); return "{n}"; });
    if (nums.length && D[key] != null) {
      var i = 0;
      return D[key].replace(/\{n\}/g, function () { return nums[i++] != null ? nums[i - 1] : ""; });
    }
    return null;
  }
  var SEPS = [" \u00b7 ", " \u2014 ", " - "];
  function deep(core) {
    var r = lookup(core);
    if (r != null) return r;
    for (var i = 0; i < SEPS.length; i++) {
      var sep = SEPS[i];
      if (core.indexOf(sep) > 0) {
        var any = false;
        var out = core.split(sep).map(function (p) {
          var q = deep(p); if (q != null) any = true; else track(p); return q != null ? q : p;
        }).join(sep);
        return any ? out : null;
      }
    }
    return null;
  }
  function tr(raw) {
    var m = raw.match(/^(\s*)([\s\S]*?)(\s*)$/);
    var core = m[2].replace(/\s+/g, " ");
    if (!core || !/[A-Za-z]/.test(core)) return raw;
    var out = cache[core];
    if (out === undefined) {
      out = deep(core);
      if (out == null) { track(core); out = null; }
      cache[core] = out;
    }
    return out == null ? raw : m[1] + out + m[3];
  }
  function track(s) { if (/[A-Za-z]{2}/.test(s) && !/[\u0600-\u06FF]/.test(s) && !/^[\w.+-]+@[\w.-]+$/.test(s)) i18n.missing[s] = 1; }
  var ATTR = ["placeholder", "title", "aria-label", "alt", "data-tip", "data-label"];
  var SKIP = /^(SCRIPT|STYLE|CODE|PRE|TEXTAREA|NOSCRIPT|SVG)$/i;
  function walk(n) {
    if (n.nodeType === 3) {
      var p = n.parentNode; if (p && (SKIP.test(p.nodeName) || p.closest && p.closest("[data-no-i18n]"))) return;
      var v = n.nodeValue, t = tr(v);
      if (t !== v) n.nodeValue = t;
      return;
    }
    if (n.nodeType !== 1 || n.hasAttribute("data-no-i18n")) return;
    if (n.nodeName === "TEXTAREA") {
      // Localize hints only. Text content and draft values belong to the user.
      if(n.placeholder)n.placeholder=tr(n.placeholder);
      return;
    }
    if (SKIP.test(n.nodeName)) return;
    ATTR.forEach(function (a) {
      var v = n.getAttribute(a);
      if (v) { var t = tr(v); if (t !== v) n.setAttribute(a, t); }
    });
    if (n.tagName === "INPUT" && /^(button|submit)$/.test(n.type) && n.value) { var tv = tr(n.value); if (tv !== n.value) n.value = tv; }
    for (var c = n.firstChild; c; c = c.nextSibling) walk(c);
  }
  var busy = false, mo = new MutationObserver(function (ms) {
    if (busy) return; busy = true;
    try {
      ms.forEach(function (m) {
        if (m.type === "characterData") walk(m.target);
        else if (m.type === "attributes") { var v = m.target.getAttribute(m.attributeName); if (v) { var t = tr(v); if (t !== v) m.target.setAttribute(m.attributeName, t); } }
        else m.addedNodes.forEach(walk);
      });
    } finally { busy = false; }
    mo.takeRecords();
  });
  function start() {
    document.title = tr(document.title);
    var md = document.querySelector('meta[name="description"]');
    if (md) md.content = tr(md.content);
    walk(document.body);
    mo.observe(document.body, { childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: ATTR });
  }
  i18n.walk = function (n) { walk(n || document.body); };
  if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", start); else start();
})();
