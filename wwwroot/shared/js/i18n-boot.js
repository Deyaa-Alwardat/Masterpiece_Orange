/* NEXUS i18n engine (English / Arabic). Loads first in the head.
   - language: ?lang=ar|en  >  localStorage "nx-lang"  >  en
   - Arabic: dir="rtl", every stylesheet swapped for its generated *.rtl.css (scripts/rtl/generate.js),
     Local Arabic font, dates/numbers formatted for ar-JO with Latin digits, text/attributes translated from NX.AR.
   - Dynamic content is translated by a MutationObserver. Unknown strings (names, user text) pass through. */
(function () {
  var NX = (window.NX = window.NX || {});
  var KEY = "nx-lang", lang = "en";
  try {
    var q = new URLSearchParams(location.search).get("lang");
    if (q === "ar" || q === "en") localStorage.setItem(KEY, q);
    lang = localStorage.getItem(KEY) === "ar" ? "ar" : "en";
  } catch (e) {}
  var de = document.documentElement;
  de.lang = lang;
  de.dir = lang === "ar" ? "rtl" : "ltr";
  var me = document.currentScript;
  var base = me.src.replace(/i18n-boot\.js.*$/, "");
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
    var h = l.getAttribute("href") || "";
    if (/^https?:/.test(h) || /\.rtl\.css/.test(h) || !/\.css(\?|$)/.test(h)) return;
    l.setAttribute("href", h.replace(/\.css/, ".rtl.css"));
  }
  new MutationObserver(function (ms) {
    ms.forEach(function (m) { m.addedNodes.forEach(fixLink); });
  }).observe(de, { childList: true, subtree: true });
  [].forEach.call(document.querySelectorAll("link"), fixLink);
  document.write(
    '<link rel="stylesheet" href="' + base + '../css/rtl-extra.css?v=20261212-brand3">' +
    '<script src="' + base + 'i18n-ar.js?v=20261223-calendar6"><\/script>'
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
    if (n.nodeType !== 1 || SKIP.test(n.nodeName) || n.hasAttribute("data-no-i18n")) return;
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
  window.addEventListener("load", function () { walk(document.body); });
})();
