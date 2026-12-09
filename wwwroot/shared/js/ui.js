/* NEXUS — shared UI helpers: icons, theme, nav, footer, toasts, dialog, reveal, counters, confetti */
(function () {
  "use strict";
  const NX = (window.NX = window.NX || {});

  NX.$ = (s, r = document) => r.querySelector(s);
  NX.$$ = (s, r = document) => [...r.querySelectorAll(s)];
  NX.esc = (s) =>
    String(s == null ? "" : s).replace(
      /[&<>"']/g,
      (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c],
    );
  NX.sleep = (ms) => new Promise((r) => setTimeout(r, ms));
  NX.norm = (s) => String(s).toLowerCase().replace(/[â€‘–—]/g, "-").replace(/\s+/g, " ");
  NX.reduced = matchMedia("(prefers-reduced-motion: reduce)").matches;
  const now = new Date();
  NX.todayISO = new Date(now.getTime() - now.getTimezoneOffset() * 60000)
    .toISOString()
    .slice(0, 10);
  NX.addDays = (iso, n) => {
    const d = new Date(iso + "T12:00:00");
    d.setDate(d.getDate() + n);
    return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 10);
  };
  NX.fmtDate = (iso, o) => {
    try {
      return new Intl.DateTimeFormat(
        "en-GB",
        o || { weekday: "long", day: "numeric", month: "long" },
      ).format(new Date(iso + "T12:00:00"));
    } catch (e) {
      return iso;
    }
  };
  NX.initials = (n) =>
    String(n)
      .replace(/[â€‘-]/g, " ")
      .split(" ")
      .filter(Boolean)
      .slice(0, 2)
      .map((w) => [...w][0])
      .join("")
      .toUpperCase();
  NX.hue = (s) => {
    let h = 0;
    for (const c of String(s)) h = (h * 31 + c.charCodeAt(0)) % 360;
    return h;
  };
  /** Avatar of a user record: the uploaded photo when there is one, otherwise the coloured initial. */
  NX.userAvatar = (u, size) => {
    const px = size ? `--s:${size}px;` : "";
    if (u && u.avatar)
      return `<span class="avatar has-img" style="--h:${NX.hue(u.name)};${px}"><img src="${NX.esc(u.avatar)}" alt=""></span>`;
    return NX.avatar ? NX.avatar(u ? u.name : "?", size) : "";
  };
  NX.ic = (n, c) => `<svg class="i ${c || ""}" aria-hidden="true"><use href="#i-${n}"/></svg>`;

  /* ---------- Icon sprite ---------- */
  const P = {
    translate: '<path d="M3 5h9M7.5 3v2M5 5c.6 3.2 2.8 6.2 6 8M10.5 5c-.6 3-3 6.4-7.5 8.5M14 21l4-9 4 9M15.3 18h5.4"/>',
    globe: '<circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3c2.6 2.4 4 5.6 4 9s-1.4 6.6-4 9c-2.6-2.4-4-5.6-4-9s1.4-6.6 4-9z"/>',
    wifi: '<path d="M2 9a15 15 0 0 1 20 0M5 12.5a10 10 0 0 1 14 0M8.5 16a5 5 0 0 1 7 0"/><path d="M12 19.5h.01"/>',
    screen: '<rect x="3" y="4" width="18" height="12" rx="2"/><path d="M8 20h8M12 16v4"/>',
    tools:
      '<path d="M14.7 6.3a4 4 0 0 0-5.4 5.1L3 17.7 6.3 21l6.3-6.3a4 4 0 0 0 5.1-5.4l-2.6 2.6-2.4-.6-.6-2.4z"/>',
    coffee:
      '<path d="M4 8h13v6a5 5 0 0 1-5 5H9a5 5 0 0 1-5-5zM17 10h1.5a2.5 2.5 0 0 1 0 5H17M8 2v3M12 2v3"/>',
    printer: '<path d="M6 9V3h12v6M6 18H4v-7h16v7h-2M7 14h10v7H7z"/>',
    pin: '<path d="M12 21s7-6.2 7-11.5A7 7 0 0 0 5 9.5C5 14.8 12 21 12 21z"/><circle cx="12" cy="9.5" r="2.5"/>',
    star: '<path d="M12 3.5l2.6 5.3 5.9.9-4.3 4.1 1 5.8L12 16.9 6.8 19.6l1-5.8L3.5 9.7l5.9-.9z"/>',
    "arrow-l": '<path d="M19 12H5M11 6l-6 6 6 6"/>',
    "arrow-r": '<path d="M5 12h14M13 6l6 6-6 6"/>',
    "arrow-up": '<path d="M12 19V5M6 11l6-6 6 6"/>',
    "chev-d": '<path d="M6 9l6 6 6-6"/>',
    check: '<path d="M5 12.5l4.5 4.5L19 7.5"/>',
    "check-c": '<circle cx="12" cy="12" r="9"/><path d="M8 12.5l3 3 5-6"/>',
    close: '<path d="M6 6l12 12M18 6L6 18"/>',
    plus: '<path d="M12 5v14M5 12h14"/>',
    user: '<circle cx="12" cy="8" r="4"/><path d="M4 21c.8-4 4-6 8-6s7.2 2 8 6"/>',
    users:
      '<circle cx="9" cy="8" r="3.5"/><path d="M2.5 20c.6-3.6 3.2-5.5 6.5-5.5s5.9 1.9 6.5 5.5"/><circle cx="17.5" cy="9" r="2.5"/><path d="M17 14.5c2.4.2 4 1.7 4.5 4.5"/>',
    building:
      '<rect x="5" y="3" width="14" height="18" rx="1.5"/><path d="M9 7h2M13 7h2M9 11h2M13 11h2M10 21v-4h4v4"/>',
    briefcase:
      '<rect x="3" y="7" width="18" height="13" rx="2"/><path d="M9 7V5a2 2 0 0 1 2-2h2a2 2 0 0 1 2 2v2"/>',
    search: '<circle cx="11" cy="11" r="6.5"/><path d="M20 20l-4.2-4.2"/>',
    spark:
      '<path d="M12 3l1.8 5.2L19 10l-5.2 1.8L12 17l-1.8-5.2L5 10l5.2-1.8zM19 16l.8 2.2L22 19l-2.2.8L19 22l-.8-2.2L16 19l2.2-.8z"/>',
    clock: '<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/>',
    video: '<rect x="3" y="6" width="13" height="12" rx="2"/><path d="M16 10l5-3v10l-5-3z"/>',
    menu: '<path d="M4 7h16M4 12h16M4 17h16"/>',
    grid: '<rect x="4" y="4" width="7" height="7" rx="1.5"/><rect x="13" y="4" width="7" height="7" rx="1.5"/><rect x="4" y="13" width="7" height="7" rx="1.5"/><rect x="13" y="13" width="7" height="7" rx="1.5"/>',
    sun: '<circle cx="12" cy="12" r="4"/><path d="M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4"/>',
    moon: '<path d="M20 14.5A8 8 0 0 1 9.5 4a8 8 0 1 0 10.5 10.5z"/>',
    alert: '<circle cx="12" cy="12" r="9"/><path d="M12 8v5M12 16.5h.01"/>',
    lock: '<rect x="5" y="11" width="14" height="9" rx="2"/><path d="M8 11V8a4 4 0 0 1 8 0v3"/>',
    eye: '<path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12z"/><circle cx="12" cy="12" r="3"/>',
    "eye-off":
      '<path d="M3 3l18 18M10.6 6.1A9.8 9.8 0 0 1 12 6c6.5 0 10 6 10 6a17 17 0 0 1-3.2 3.9M6.6 7.7C3.9 9.5 2 12 2 12s3.5 6 10 6c1.6 0 3-.4 4.3-1"/><path d="M9.9 9.9a3 3 0 0 0 4.2 4.2"/>',
    mail: '<rect x="3" y="5" width="18" height="14" rx="2"/><path d="M3 7l9 6 9-6"/>',
    phone:
      '<path d="M5 4h4l2 5-2.5 1.5a11 11 0 0 0 5 5L15 13l5 2v4a2 2 0 0 1-2 2A15 15 0 0 1 3 6a2 2 0 0 1 2-2z"/>',
    calendar: '<rect x="3" y="5" width="18" height="16" rx="2"/><path d="M3 10h18M8 3v4M16 3v4"/>',
    download: '<path d="M12 4v11M7 11l5 5 5-5M5 20h14"/>',
    upload: '<path d="M12 16V5M7 9l5-5 5 5M5 20h14"/>',
    file: '<path d="M7 3h7l5 5v13H7zM14 3v5h5M10 13h6M10 17h6"/>',
    zap: '<path d="M13 2L4 14h7l-1 8 9-12h-7z"/>',
    shield: '<path d="M12 3l8 3v6c0 5-3.5 8-8 9-4.5-1-8-4-8-9V6z"/><path d="M9 12l2 2 4-4"/>',
    trend: '<path d="M3 17l6-6 4 4 8-8M15 7h6v6"/>',
    layers: '<path d="M12 3l9 5-9 5-9-5zM3 13l9 5 9-5"/>',
    desk: '<rect x="3" y="9" width="18" height="3" rx="1"/><path d="M6 12v7M18 12v7M9 9V5h6v4"/>',
    chart: '<path d="M4 20V10M10 20V4M16 20v-7M22 20H2"/>',
    send: '<path d="M21 3L10 14M21 3l-7 18-4-7-7-4z"/>',
    linkedin:
      '<rect x="3" y="3" width="18" height="18" rx="3"/><path d="M8 11v6M8 7.5v.01M12 17v-6M12 13a3 3 0 0 1 6 0v4"/>',
    instagram:
      '<rect x="3" y="3" width="18" height="18" rx="5"/><circle cx="12" cy="12" r="4"/><path d="M17.5 6.5v.01"/>',
    xsoc: '<path d="M4 4l16 16M20 4L4 20"/>',
    wallet:
      '<path d="M3 7a2 2 0 0 1 2-2h13v4"/><path d="M3 7v11a2 2 0 0 0 2 2h15a1 1 0 0 0 1-1V10a1 1 0 0 0-1-1H5a2 2 0 0 1-2-2z"/><circle cx="16.5" cy="14.5" r="1.2"/>',
    settings:
      '<circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.7 1.7 0 0 0 .3 1.8l.1.1a2 2 0 1 1-2.8 2.8l-.1-.1a1.7 1.7 0 0 0-1.8-.3 1.7 1.7 0 0 0-1 1.5V21a2 2 0 1 1-4 0v-.1a1.7 1.7 0 0 0-1.1-1.5 1.7 1.7 0 0 0-1.8.3l-.1.1a2 2 0 1 1-2.8-2.8l.1-.1a1.7 1.7 0 0 0 .3-1.8 1.7 1.7 0 0 0-1.5-1H3a2 2 0 1 1 0-4h.1a1.7 1.7 0 0 0 1.5-1.1 1.7 1.7 0 0 0-.3-1.8l-.1-.1a2 2 0 1 1 2.8-2.8l.1.1a1.7 1.7 0 0 0 1.8.3H9a1.7 1.7 0 0 0 1-1.5V3a2 2 0 1 1 4 0v.1a1.7 1.7 0 0 0 1 1.5 1.7 1.7 0 0 0 1.8-.3l.1-.1a2 2 0 1 1 2.8 2.8l-.1.1a1.7 1.7 0 0 0-.3 1.8V9a1.7 1.7 0 0 0 1.5 1H21a2 2 0 1 1 0 4h-.1a1.7 1.7 0 0 0-1.5 1z"/>',
    heart:
      '<path d="M20.8 4.6a5.5 5.5 0 0 0-7.8 0L12 5.7l-1-1.1a5.5 5.5 0 0 0-7.8 7.8l1 1.1L12 21l7.8-7.5 1-1.1a5.5 5.5 0 0 0 0-7.8z"/>',
    logout: '<path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4M16 17l5-5-5-5M21 12H9"/>',
    edit: '<path d="M12 20h9"/><path d="M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4z"/>',
    trash: '<path d="M3 6h18M8 6V4h8v2M19 6l-1 14H6L5 6M10 11v6M14 11v6"/>',
    receipt: '<path d="M5 3h14v18l-3-2-2 2-2-2-2 2-2-2-3 2z"/><path d="M9 8h6M9 12h6"/>',
    bell: '<path d="M18 8a6 6 0 0 0-12 0c0 7-3 9-3 9h18s-3-2-3-9M10.3 21a1.9 1.9 0 0 0 3.4 0"/>',
    help: '<circle cx="12" cy="12" r="9"/><path d="M9.5 9a2.6 2.6 0 0 1 5 .9c0 1.7-2.5 2.3-2.5 2.3M12 17h.01"/>',
    filter: '<path d="M3 5h18l-7 8v6l-4-2v-4z"/>',
    home: '<path d="M3 11l9-8 9 8M5 10v10h14V10"/>',
    inbox:
      '<path d="M22 12h-6l-2 3h-4l-2-3H2"/><path d="M5.5 5h13L22 12v6a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2v-6z"/>',
    chat: '<path d="M20 11.5a7.5 7.5 0 0 1-8 7.5 8.8 8.8 0 0 1-3.3-.6L4 20l1.2-3.7A7.2 7.2 0 0 1 4 12C4 7.9 7.6 5 12 5s8 2.9 8 6.5z"/><path d="M8 12h.01M12 12h.01M16 12h.01"/>',
    key: '<circle cx="8" cy="15" r="4"/><path d="M10.9 12.1L20 3M17 6l3 3M14 9l2 2"/>',
    clipboard:
      '<rect x="6" y="4" width="12" height="17" rx="2"/><path d="M9 4h6v3H9zM9 12h6M9 16h4"/>',
    refresh:
      '<path d="M21 12a9 9 0 0 1-15.4 6.4L3 16M3 12a9 9 0 0 1 15.4-6.4L21 8M21 3v5h-5M3 21v-5h5"/>',
    more: '<path d="M5 12h.01M12 12h.01M19 12h.01"/>',
    external:
      '<path d="M14 4h6v6M20 4l-9 9M18 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1h5"/>',
    printer2: '<path d="M6 9V3h12v6"/>',
    github:
      '<path d="M9 19c-5 1.5-5-2.5-7-3m14 6v-3.87a3.37 3.37 0 0 0-.94-2.61c3.14-.35 6.44-1.54 6.44-7A5.44 5.44 0 0 0 20 4.77 5.07 5.07 0 0 0 19.91 1S18.73.65 16 2.48a13.38 13.38 0 0 0-7 0C6.27.65 5.09 1 5.09 1A5.07 5.07 0 0 0 5 4.77a5.44 5.44 0 0 0-1.5 3.78c0 5.42 3.3 6.61 6.44 7A3.37 3.37 0 0 0 9 18.13V22"/>',
  };
  const SPRITE =
    '<svg width="0" height="0" style="position:absolute" aria-hidden="true" focusable="false"><defs>' +
    Object.entries(P)
      .map(([k, v]) => `<symbol id="i-${k}" viewBox="0 0 24 24">${v}</symbol>`)
      .join("") +
    "</defs></svg>";

  /* ---------- Theme ---------- */
  NX.isLight = () => document.documentElement.dataset.theme === "light";
  NX.setTheme = (t, save) => {
    const root = document.documentElement;
    const light = t === "light";
    if (light) root.dataset.theme = "light";
    else delete root.dataset.theme;
    const b = NX.$("#themeBtn");
    if (b)
      b.setAttribute("aria-label", light ? "Switch to dark mode" : "Switch to light mode");
    const m = document.querySelector('meta[name="theme-color"]');
    if (m) m.content = light ? "#F3F5FC" : "#060916";
    if (save) {
      try {
        localStorage.setItem("nx-theme", light ? "light" : "dark");
      } catch (_) {}
    }
    document.dispatchEvent(new Event("nx-theme"));
  };

  /* ---------- Toast ---------- */
  NX.toast = (msg, bad) => {
    const box = NX.$("#toasts");
    if (!box) return;
    const el = document.createElement("div");
    el.className = "toast" + (bad ? " bad" : "");
    el.setAttribute("role", "status");
    el.innerHTML = NX.ic(bad ? "alert" : "check") + "<span>" + NX.esc(msg) + "</span>";
    box.append(el);
    setTimeout(() => el.remove(), 3600);
  };

  /* ---------- Dialog ---------- */
  NX.dlg = {
    el: () => NX.$("#dlg"),
    open(html) {
      const d = this.el();
      d.innerHTML = html;
      if (!d.open) {
        try {
          d.showModal();
        } catch (e) {
          d.setAttribute("open", "");
        }
      }
    },
    close() {
      const d = this.el();
      if (d && d.open) {
        try {
          d.close();
        } catch (e) {
          d.removeAttribute("open");
        }
      }
    },
    head: (t, s) =>
      `<div class="dlg-h"><div><h2 id="dlg-t">${t}</h2>${s ? `<p>${s}</p>` : ""}</div><button class="x" type="button" data-close aria-label="Close">${NX.ic("close")}</button></div>`,
  };

  /* ---------- Confetti ---------- */
  NX.confetti = (x, y) => {
    if (NX.reduced) return;
    let cv = NX.$("#confetti");
    if (!cv) {
      cv = document.createElement("canvas");
      cv.id = "confetti";
      document.body.append(cv);
    }
    const ctx = cv.getContext("2d"),
      dpr = Math.min(devicePixelRatio || 1, 2);
    cv.width = innerWidth * dpr;
    cv.height = innerHeight * dpr;
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    const cols = ["#7C5CFF", "#29D6F0", "#FFC24B", "#FF5E9C", "#34D6A0", "#3E8BFF"];
    const ox = x == null ? innerWidth / 2 : x,
      oy = y == null ? innerHeight * 0.4 : y;
    const ps = Array.from({ length: 130 }, () => {
      const a = Math.random() * Math.PI * 2,
        v = 5 + Math.random() * 9;
      return {
        x: ox,
        y: oy,
        vx: Math.cos(a) * v,
        vy: Math.sin(a) * v - 5,
        r: 4 + Math.random() * 5,
        c: cols[(Math.random() * cols.length) | 0],
        rot: Math.random() * 6,
        vr: (Math.random() - 0.5) * 0.35,
        life: 1,
      };
    });
    (function f() {
      ctx.clearRect(0, 0, innerWidth, innerHeight);
      let alive = 0;
      ps.forEach((p) => {
        p.vy += 0.28;
        p.vx *= 0.992;
        p.x += p.vx;
        p.y += p.vy;
        p.rot += p.vr;
        p.life -= 0.009;
        if (p.life > 0 && p.y < innerHeight + 30) {
          alive++;
          ctx.save();
          ctx.globalAlpha = Math.min(1, p.life * 1.6);
          ctx.translate(p.x, p.y);
          ctx.rotate(p.rot);
          ctx.fillStyle = p.c;
          ctx.fillRect(-p.r, -p.r / 2, p.r * 2, p.r);
          ctx.restore();
        }
      });
      if (alive) requestAnimationFrame(f);
      else cv.remove();
    })();
  };

  /* ---------- Calendar file (.ics) ---------- */
  NX.downloadICS = ({ title, date, location, desc, durationType, startTime, endTime }) => {
    const d = date.replace(/-/g, ""),
      nx = NX.addDays(date, 1).replace(/-/g, "");
    const lines = [
      "BEGIN:VCALENDAR",
      "VERSION:2.0",
      "PRODID:-//NEXUS//Booking//EN",
      "BEGIN:VEVENT",
      "UID:" + Date.now() + "@nexus.jo",
      "DTSTAMP:" + new Date().toISOString().replace(/[-:]|\.\d{3}/g, ""),
      ...(durationType === "hourly" && startTime && endTime
        ? [
            "DTSTART:" + d + "T" + startTime.replace(":", "") + "00",
            "DTEND:" + (endTime === "24:00" ? nx + "T000000" : d + "T" + endTime.replace(":", "") + "00"),
          ]
        : ["DTSTART;VALUE=DATE:" + d, "DTEND;VALUE=DATE:" + nx]),
      "SUMMARY:" + title,
      "LOCATION:" + (location || ""),
      "DESCRIPTION:" + (desc || ""),
      "END:VEVENT",
      "END:VCALENDAR",
    ];
    const a = document.createElement("a");
    a.href = URL.createObjectURL(new Blob([lines.join("\r\n")], { type: "text/calendar" }));
    a.download = "nexus-booking.ics";
    document.body.append(a);
    a.click();
    a.remove();
  };

  /* ---------- Count-up numbers: <b data-count="1200" data-suffix="+"> ---------- */
  function countUp(el) {
    const to = parseFloat(el.dataset.count),
      dec = +(el.dataset.dec || 0),
      suf = el.dataset.suffix || "",
      pre = el.dataset.prefix || "";
    const fmt = (v) =>
      pre +
      v.toLocaleString("en-US", { minimumFractionDigits: dec, maximumFractionDigits: dec }) +
      suf;
    if (NX.reduced) {
      el.textContent = fmt(to);
      return;
    }
    const t0 = performance.now(),
      dur = +(el.dataset.dur || 1400);
    (function f(t) {
      const k = Math.min(1, (t - t0) / dur),
        e = 1 - Math.pow(1 - k, 3);
      el.textContent = fmt(to * e);
      if (k < 1) requestAnimationFrame(f);
    })(t0);
  }
  NX.countUp = countUp;
  NX.observe = () => {
    const io = new IntersectionObserver(
      (es) =>
        es.forEach((e) => {
          if (!e.isIntersecting) return;
          const el = e.target;
          el.classList.add("in");
          if (el.hasAttribute("data-count")) countUp(el);
          io.unobserve(el);
        }),
      { threshold: 0.15, rootMargin: "0px 0px -40px 0px" },
    );
    NX.$$(".rv:not(.in), [data-count]:not([data-seen])").forEach((el) => {
      el.dataset.seen = 1;
      io.observe(el);
    });
  };

  document.addEventListener("DOMContentLoaded", () => {
    document.body.insertAdjacentHTML("afterbegin", SPRITE);
    let savedTheme = "";
    try {
      savedTheme = localStorage.getItem("nx-theme") || "";
    } catch (_) {}
    NX.setTheme(savedTheme === "light" ? "light" : savedTheme === "dark" ? "dark" : NX.isLight() ? "light" : "dark", false);
    document.addEventListener("click", (event) => {
      if (!(event.target instanceof Element) || !event.target.closest("#themeBtn")) return;
      NX.setTheme(NX.isLight() ? "dark" : "light", true);
    });
    document.addEventListener("click", (e) => {
      const d = NX.dlg.el(),
        target = e.target;
      if (!(target instanceof Element) || !d) return;
      if (target === d || target.closest("#dlg [data-close]")) NX.dlg.close();
    });

    /* mobile menu + scrolled nav */
    const mb = NX.$("#menuBtn"),
      links = NX.$("#navLinks"),
      nav = NX.$(".nav");
    if (mb)
      mb.addEventListener("click", () => {
        const o = links.classList.toggle("open");
        mb.setAttribute("aria-expanded", o);
      });
    const onScroll = () => nav && nav.classList.toggle("scrolled", scrollY > 12);
    onScroll();
    addEventListener("scroll", onScroll, { passive: true });

    /* language switch (public navbar and portal top bar share one handler) */
    document.addEventListener("click", (e) => {
      if (e.target instanceof Element && e.target.closest("#langBtn") && NX.i18n) NX.i18n.toggle();
    });

    /* Shared SQL notification inbox for every authenticated role. */
    NX.bellHTML = () => `<div class="bell-wrap"><button class="icon-btn bell" id="bellBtn" type="button" aria-label="Notifications" aria-expanded="false" aria-controls="bellPop">${NX.ic("bell")}<b class="bell-n" id="bellN" data-no-i18n hidden></b></button><div class="bell-pop" id="bellPop" role="dialog" aria-label="Notifications" hidden></div></div>`;
    NX.mountBell = () => {
      const btn = document.getElementById("bellBtn"), pop = document.getElementById("bellPop"), badge = document.getElementById("bellN");
      if (!btn || !pop || btn.dataset.ready) return;
      btn.dataset.ready = "1";
      const T = text => NX.i18n?.t ? NX.i18n.t(text) : text, E = NX.esc;
      const icons = { approved: "check", paid: "wallet", request: "inbox", declined: "alert", cancelled: "alert", expired: "clock" };
      let items = [], unread = 0, token = "", filter = "all", loading = false, loaded = false, error = "", writing = false;
      const closed = () => { pop.hidden = true; btn.setAttribute("aria-expanded", "false"); document.body.classList.remove("notifications-open"); };
      const updateBadge = () => { badge.textContent = unread > 99 ? "99+" : unread; badge.hidden = !unread; btn.classList.toggle("has", unread > 0); };
      const localLink = href => { if (typeof href !== "string" || !href.startsWith("/") || href.startsWith("//")) return ""; try { const url = new URL(href, location.origin); return url.origin === location.origin && url.protocol === location.protocol ? url.pathname + url.search + url.hash : ""; } catch (_) { return ""; } };
      const time = at => new Intl.DateTimeFormat(NX.i18n?.rtl ? "ar-JO" : "en-GB", { timeZone: "Asia/Amman", month: "short", day: "numeric", hour: "2-digit", minute: "2-digit" }).format(new Date(at));
      const render = () => {
        updateBadge();
        const header = `<div class="bell-h"><b>${E(T("Notifications"))}</b><button class="link" type="button" data-bell-close aria-label="${E(T("Close notifications"))}">×</button></div>`;
        const tabs = `<div class="bell-tabs" role="group" aria-label="${E(T("Filter notifications"))}"><button type="button" data-filter="all" aria-pressed="${filter === "all"}">${E(T("All"))}</button><button type="button" data-filter="unread" aria-pressed="${filter === "unread"}">${E(T("Unread"))}${unread ? ` <i data-no-i18n>${unread}</i>` : ""}</button>${unread ? `<button class="link" type="button" data-bell-all>${E(T("Mark all as read"))}</button>` : ""}</div>`;
        const rows = items.map(n => {
          const href = localLink(n.href);
          return `<li class="bell-i${n.read ? "" : " unread"}"><span class="bell-ic" aria-hidden="true">${NX.ic(icons[n.type] || "bell")}</span><div class="bell-t"><b>${E(T(n.title))}</b><p>${E(T(n.body))}</p><small>${E(time(n.at))}</small><div class="bell-item-actions">${href ? `<a class="link" href="${E(href)}" data-bell-open="${n.id}">${E(T("Open details"))}</a>` : ""}${n.read ? "" : `<button class="link" type="button" data-bell-read="${n.id}">${E(T("Mark as read"))}</button>`}</div></div>${n.read ? "" : `<i class="bell-dot" aria-label="${E(T("Unread"))}"></i>`}</li>`;
        }).join("");
        const content = error ? `<div class="bell-empty" role="alert"><p>${E(T(error))}</p><button class="btn btn-secondary btn-sm" type="button" data-bell-retry>${E(T("Try again"))}</button></div>` : !loaded ? `<div class="bell-empty" role="status">${E(T("Loading notifications…"))}</div>` : rows ? `<ul class="bell-list">${rows}</ul>` : `<div class="bell-empty">${NX.ic("bell")}<p>${E(T(filter === "unread" ? "No unread notifications." : "You are all caught up."))}</p></div>`;
        pop.innerHTML = header + tabs + content;
      };
      const load = async (force = false) => {
        if (loading || !btn.isConnected || document.hidden) return;
        loading = true;
        const requestedFilter = filter;
        try {
          const response = await fetch("/Common/Notifications/Feed?unreadOnly=" + (requestedFilter === "unread"), { credentials: "same-origin", cache: "no-store", headers: { Accept: "application/json" } });
          if (!response.ok) throw Error(response.status === 401 ? "Sign in again to view notifications." : "Notifications are temporarily unavailable. Please try again.");
          const result = await response.json();
          if (requestedFilter === filter) { items = result.items; unread = result.unread; token = result.token; loaded = true; error = ""; }
        } catch (failure) { error = failure.message === "Sign in again to view notifications." ? failure.message : "Notifications are temporarily unavailable. Please try again."; }
        finally { loading = false; updateBadge(); if (force || pop.hidden) render(); if (requestedFilter !== filter) load(true); }
      };
      const mark = async id => {
        if (writing || !token) return false;
        writing = true;
        pop.setAttribute("aria-busy", "true");
        pop.querySelectorAll("button").forEach(button => button.disabled = true);
        try {
          const form = new URLSearchParams({ __RequestVerificationToken: token });
          if (id) form.set("id", id); else form.set("all", "true");
          const response = await fetch("/Common/Notifications/Read", { method: "POST", credentials: "same-origin", cache: "no-store", body: form, headers: { Accept: "application/json" } });
          if (!response.ok) throw Error();
          await load(true); return true;
        } catch (_) { error = "Couldn't update notifications. Please try again."; render(); return false; }
        finally { writing = false; pop.removeAttribute("aria-busy"); pop.querySelectorAll("button").forEach(button => button.disabled = false); }
      };
      btn.addEventListener("click", () => { if (!pop.hidden) { closed(); return; } pop.hidden = false; document.body.classList.add("notifications-open"); btn.setAttribute("aria-expanded", "true"); render(); load(true); });
      pop.addEventListener("click", async event => {
        event.stopPropagation();
        if (!(event.target instanceof Element)) return;
        const target = event.target.closest("button,a"); if (!target) return;
        if (target.hasAttribute("data-bell-close")) { closed(); btn.focus(); }
        if (target.hasAttribute("data-bell-retry")) await load(true);
        if (target.dataset.filter) { filter = target.dataset.filter; loaded = false; items = []; render(); await load(true); }
        if (target.hasAttribute("data-bell-all")) await mark(null);
        if (target.dataset.bellRead) await mark(target.dataset.bellRead);
        if (target.dataset.bellOpen) { event.preventDefault(); const item = items.find(n => String(n.id) === target.dataset.bellOpen); const href = localLink(target.getAttribute("href")); if (href && (item?.read || await mark(target.dataset.bellOpen))) location.assign(href); }
      });
      document.addEventListener("click", event => { if (!btn.parentElement.contains(event.target)) closed(); });
      document.addEventListener("keydown", event => { if (event.key === "Escape" && !pop.hidden) { closed(); btn.focus(); } });
      const timer = setInterval(() => { if (!btn.isConnected) clearInterval(timer); else load(); }, 30000);
      document.addEventListener("visibilitychange", () => { if (!document.hidden) load(!pop.hidden); });
      window.addEventListener("pagehide", () => { clearInterval(timer); closed(); items = []; unread = 0; token = ""; loaded = false; render(); });
      window.addEventListener("pageshow", () => load(!pop.hidden));
      window.addEventListener("focus", () => load(!pop.hidden));
      NX.refreshNotifications = () => load(true);
      render(); load(true);
    };

    /* A single, role-aware directory for public and member navigation. */
    NX.exploreHTML = (role = "guest") => {
      const accounts = {
        user: [["user-dashboard","Dashboard"],["user-planner","Plan my day"],["user-bookings","My bookings"],["user-messages","Messages"],["user-saved","Saved"],["user-pass","Offers & rewards"],["user-wallet","Wallet & payments"],["user-feedback","My reviews"],["user-profile","My profile"],["user-settings","Settings"],["user-hub","All pages"]],
        expert: [["expert-dashboard","Dashboard"],["expert-calendar","Calendar"],["expert-meetings","Sessions"],["expert-messages","Messages"],["expert-saved","Saved"],["expert-wallet","Wallet & payments"],["expert-feedback","My reviews"],["expert-profile","My profile"],["expert-settings","Settings"]],
        owner: [["owner-dashboard","Dashboard"],["owner-inventory","My spaces"],["owner-bookings","Reservations"],["owner-messages","Messages"],["owner-financials","Financials"],["owner-feedback","Reviews"],["owner-profile","My profile"],["owner-settings","Settings"]],
        company: [["company-dashboard","Dashboard"],["company-booking","Book for your team"],["company-bookings","My bookings"],["company-meetings","Sessions"],["company-messages","Messages"],["company-saved","Saved"],["company-reports","Reports"],["company-experts","Experts"],["company-feedback","Reviews"],["company-profile","My profile"],["company-settings","Settings"]],
        admin: [["admin-dashboard","Dashboard"],["admin-approvals","Approvals"],["admin-management","Management"],["admin-financials","Financials"],["admin-feedback","Feedback"],["admin-profile","My profile"],["admin-settings","Settings"]]
      };
      const icon = key => key === 'services' ? 'tools' : /planner/.test(key) ? 'spark' : /saved/.test(key) ? 'heart' : /pass|feedback/.test(key) ? 'star' : /wallet|financials/.test(key) ? 'wallet' : /profile/.test(key) ? 'user' : /settings/.test(key) ? 'settings' : /messages/.test(key) ? 'chat' : /calendar|bookings|meetings|booking/.test(key) ? 'calendar' : /inventory|spaces/.test(key) ? 'building' : /experts/.test(key) ? 'briefcase' : /reports/.test(key) ? 'file' : 'grid';
      const group = (title, entries) => '<section><h2>'+title+'</h2>'+entries.map(([key,label]) => '<a href="'+NX.page(key)+'">'+NX.ic(icon(key))+'<span>'+label+'</span></a>').join('')+'</section>';
      const entries = accounts[role] || [];
      const account = entries.filter(([key]) => /profile|settings|wallet|financials|hub/.test(key));
      const work = entries.filter(([key]) => !/profile|settings|wallet|financials|hub/.test(key));
      if(role === 'user' || role === 'company') work.splice(2,0,['services','Desk services']);
      return '<div class="nx-explore"><button class="nx-explore-toggle" type="button" aria-expanded="false" aria-controls="nxExplorePanel">'+NX.ic('grid')+'<span>All pages</span></button><div class="nx-explore-panel" id="nxExplorePanel" hidden>'+group('Your workday',work)+group('Your account',account)+'</div></div>';

    };
    const closeExplore = (returnFocus = false) => document.querySelectorAll('.nx-explore-toggle[aria-expanded="true"]').forEach(button => {
      button.setAttribute('aria-expanded','false'); button.nextElementSibling.hidden = true;
      if(returnFocus) button.focus();
    });
    document.addEventListener('click', event => {
      const button = event.target.closest?.('.nx-explore-toggle');
      if(button){const opening = button.getAttribute('aria-expanded') !== 'true'; closeExplore(); button.setAttribute('aria-expanded',String(opening)); button.nextElementSibling.hidden=!opening;}
      else if(!event.target.closest?.('.nx-explore-panel') || event.target.closest?.('.nx-explore-panel a')) closeExplore();
    });
    document.addEventListener('keydown', event => {if(event.key==='Escape')closeExplore(true);});
    document.addEventListener('focusin', event => {if(!event.target.closest?.('.nx-explore'))closeExplore();});

    /* Account navigation: each signed-in role gets its own destinations. */
    NX.memberBarHTML = (user, active) => {
      const P = NX.page, role = user.role, profile = NX.PROFILE_PAGE[role], cur = (id) => (active === id ? ' aria-current="page"' : "");
      const primary = {
        user: [["spaces","Spaces"],["experts","Experts"],["user-bookings","My bookings"]],
        expert: [["expert-dashboard","Dashboard"],["expert-calendar","Calendar"],["expert-meetings","Sessions"]],
        owner: [["owner-dashboard","Dashboard"],["owner-inventory","My spaces"],["owner-bookings","Reservations"]],
        company: [["company-dashboard","Dashboard"],["company-booking","Book for your team"],["company-bookings","My bookings"]],
        admin: [["admin-dashboard","Dashboard"],["admin-approvals","Approvals"],["admin-management","Management"]]
      };
      const tip = NX.i18n && NX.i18n.rtl ? "Switch language: English" : "\u062a\u063a\u064a\u064a\u0631 \u0627\u0644\u0644\u063a\u0629: \u0627\u0644\u0639\u0631\u0628\u064a\u0629";
      const lk = (id, href, label, badge) => `<a class="mbar-link" href="${href}"${cur(id)}>${label}${badge ? `<b class="side-badge" data-badge="${badge}" hidden></b>` : ""}</a>`;
      return `<header class="mbar" id="mbar"><div class="mbar-in">
        <a class="brand mbar-brand" href="${NX.home()}" aria-label="NEXUS — public site">${NX.LOGO}<span class="wordmark">NEXUS</span></a>
        <button class="icon-btn mbar-burger" id="mbarBtn" type="button" aria-label="Open menu" aria-expanded="false" aria-controls="mbarNav">${NX.ic("menu")}</button>
        <nav class="mbar-nav" id="mbarNav" aria-label="Account navigation">
          ${primary[role].map(([key,label]) => lk(key,P(key),label)).join("")}
          ${NX.exploreHTML(role)}
        </nav>
        <div class="mbar-end">${NX.bellHTML()}
          <button class="lang-btn" id="langBtn" type="button" data-no-i18n title="${tip}" data-tip="${tip}" aria-label="${tip}">${NX.ic("translate")}</button>
          <button class="theme-btn" id="themeBtn" type="button" aria-label="Switch theme"><svg class="i i-sun" aria-hidden="true"><use href="#i-sun"/></svg><svg class="i i-moon" aria-hidden="true"><use href="#i-moon"/></svg></button>
          <a class="mbar-me" href="${P(profile)}" aria-label="My profile — ${NX.esc(user.name)}"${cur(profile)}>${NX.userAvatar(user, 34)}</a>
          <button class="side-logout mbar-out" id="signOut" type="button" aria-label="Log out">${NX.ic("logout")}<span>Log out</span></button>
        </div></div></header>`;
    };

    /* guests who click a booking / service action are sent to sign in first, then brought back to that page */
    const GATED = /\/pages\/(space|services|booking-summary|checkout|company-booking)\.html/;
    document.addEventListener("click", (e) => {
      if (e.defaultPrevented || e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey) return;
      const a = e.target instanceof Element && e.target.closest("a[href]");
      if (!a || !NX.Auth || NX.Auth.user()) return;
      let url; try { url = new URL(a.href, location.href); } catch (err) { return; }
      const path = url.pathname.replace(/\\/g, "/");
      if (!GATED.test(path) || path === location.pathname.replace(/\\/g, "/")) return;
      e.preventDefault();
      location.href = NX.page("login", { role: "user", mode: "login", next: path.split("/pages/")[1] + url.search });
    }, true);

    /* signed-in state of the navbar — one place, every public page.
       Signed in: dashboard link + "My profile" + "Log out"; signed out: Sign in / Get started. */
    const u = NX.Auth && NX.Auth.user();
    document.body.dataset.cardRole = u?.role || "guest";
    const pubNav = NX.$("header.nav");
    if (pubNav && u && NX.ROLES[u.role]) {
      const f = document.body.dataset.page || location.pathname.split("/").pop().replace(".html", "");
      const css = (href) => { const l = document.createElement("link"); l.rel = "stylesheet"; l.href = href; document.head.appendChild(l); };
      css(NX.root + "shared/components/portal" + (NX.i18n && NX.i18n.rtl ? ".rtl" : "") + ".css?v=20261203-wallet2");
      pubNav.outerHTML = NX.memberBarHTML(u, f === "space" ? "spaces" : f);
      const mb = NX.$("#mbarBtn"), mn = NX.$("#mbarNav");
      mb.addEventListener("click", () => { const o = mn.classList.toggle("open"); mb.setAttribute("aria-expanded", String(o)); });
      NX.$("#signOut").addEventListener("click", () => NX.Auth.logout());
      NX.mountBell(u.role);
      if (NX.Api && NX.Api.unread) NX.Api.unread().then((n) => document.querySelectorAll('[data-badge="msg"]').forEach((b) => { b.textContent = n > 9 ? "9+" : n; b.hidden = !n; }));
    }

    /* one-time message left by a redirect (e.g. guard) */
    NX.showFlash = () => {
      if (!NX.Store) return;
      const flash = NX.Store.get("flash", null);
      if (flash && NX.$("#toasts")) {
        NX.Store.del("flash");
        NX.toast(flash.msg, flash.bad);
      }
    };
    NX.showFlash();

    /* Floating help and AI shortcut, shared by every page that loads ui.js. */
    const chatUser = NX.Auth && NX.Auth.user();
    const aiMatchPage = NX.page("experts");
    const chatSupport = chatUser && NX.Api?.addSupport
      ? `<form class="nx-chat-form" id="nxChatForm"><label for="nxChatMessage">How can we help?</label><textarea id="nxChatMessage" name="message" rows="3" maxlength="1200" minlength="10" placeholder="Write your question or describe the issue…" required></textarea><small>10–1,200 characters. Your message goes to the support inbox.</small><button class="btn btn-primary" type="submit">Send to support</button><p class="nx-chat-status" id="nxChatStatus" role="status" aria-live="polite"></p></form>`
      : `<p class="nx-chat-copy">Need help with NEXUS? Send us a message and we’ll help you find the right next step.</p><a class="nx-chat-action" href="${NX.page("contact")}">${NX.ic("inbox")}<span>Contact support</span>${NX.ic("arrow-r")}</a>`;
    document.body.insertAdjacentHTML("beforeend", `
      <div class="nx-chat-widget" id="nxChatWidget">
        <section class="nx-chat-panel" id="nxChatPanel" aria-labelledby="nxChatTitle" hidden>
          <header class="nx-chat-head"><span class="nx-chat-head-icon">${NX.ic("chat")}</span><div><h2 id="nxChatTitle">NEXUS Support</h2><p>General help and guidance</p></div><button class="nx-chat-close" id="nxChatClose" type="button" aria-label="Close chat">${NX.ic("close")}</button></header>
          <div class="nx-chat-body"><p class="nx-chat-copy">Hi${chatUser ? `, ${NX.esc(chatUser.name.split(" ")[0])}` : ""}. What can we help you with?</p><a class="nx-chat-action" href="${aiMatchPage}">${NX.ic("spark")}<span>Find an expert with AI</span>${NX.ic("arrow-r")}</a>${chatSupport}</div>
        </section>
        <button class="nx-chat-launcher" id="nxChatOpen" type="button" aria-label="Chat" aria-expanded="false" aria-controls="nxChatPanel"><span class="bot"><svg class="bot-svg" viewBox="0 0 100 112" aria-hidden="true"><defs><linearGradient id="bH" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#ffffff"/><stop offset="1" stop-color="#c9d3ff"/></linearGradient><linearGradient id="bV" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#2a2f8f"/><stop offset="1" stop-color="#0d1040"/></linearGradient><linearGradient id="bB" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#9a82ff"/><stop offset="1" stop-color="#4b3be0"/></linearGradient></defs><ellipse class="bot-sh" cx="50" cy="106" rx="24" ry="4" fill="rgba(10,8,60,.35)"/><line x1="50" y1="14" x2="50" y2="22" stroke="#9aa7e8" stroke-width="3" stroke-linecap="round"/><circle class="bot-tip" cx="50" cy="10" r="5.5" fill="#29d6f0"/><rect x="30" y="76" width="40" height="26" rx="13" fill="url(#bB)"/><circle cx="50" cy="89" r="4.5" fill="#ffc24b" class="bot-core"/><g class="bot-arm"><rect x="68" y="78" width="10" height="20" rx="5" fill="#dfe5ff" transform="rotate(-28 73 80)"/><circle cx="82" cy="76" r="6" fill="#fff"/></g><rect x="22" y="80" width="10" height="20" rx="5" fill="#dfe5ff" transform="rotate(18 27 82)"/><rect x="3" y="38" width="12" height="22" rx="6" fill="url(#bB)"/><rect x="85" y="38" width="12" height="22" rx="6" fill="url(#bB)"/><rect x="10" y="20" width="80" height="62" rx="28" fill="url(#bH)" stroke="rgba(120,130,220,.5)" stroke-width="1.5"/><rect x="19" y="30" width="62" height="42" rx="20" fill="url(#bV)"/><path d="M26 38 Q36 33 50 34" stroke="rgba(255,255,255,.35)" stroke-width="3" fill="none" stroke-linecap="round"/><g class="bot-eyes"><ellipse class="bot-eye" cx="37" cy="50" rx="6" ry="8" fill="#29f0e0"/><ellipse class="bot-eye" cx="63" cy="50" rx="6" ry="8" fill="#29f0e0"/></g><path d="M43 62 Q50 68 57 62" stroke="#29f0e0" stroke-width="3" fill="none" stroke-linecap="round"/><circle cx="29" cy="60" r="3.2" fill="#ff5e9c" opacity=".55"/><circle cx="71" cy="60" r="3.2" fill="#ff5e9c" opacity=".55"/></svg></span><span class="orb-tip">Hi! Need help?</span><i aria-hidden="true"></i></button>
      </div>`);
    const chatOpen = NX.$("#nxChatOpen");
    const chatPanel = NX.$("#nxChatPanel");
    const setChatOpen = (open) => {
      chatPanel.hidden = !open;
      chatOpen.setAttribute("aria-expanded", String(open));
      if (open) (NX.$("#paPrompt") || NX.$("#nxChatMessage") || NX.$("#nxChatClose")).focus({ preventScroll: true });
      else chatOpen.focus();
    };
    document.addEventListener("pointermove", (e) => { const r = chatOpen.getBoundingClientRect(), dx = e.clientX - (r.left + r.width / 2), dy = e.clientY - (r.top + r.height / 2), d = Math.hypot(dx, dy) || 1, k = Math.min(1, d / 260) * 3; chatOpen.style.setProperty("--ex", (dx / d * k).toFixed(2) + "px"); chatOpen.style.setProperty("--ey", (dy / d * k).toFixed(2) + "px"); }, { passive: true });
    chatOpen.addEventListener("click", () => setChatOpen(chatPanel.hidden));
    NX.$("#nxChatClose").addEventListener("click", () => setChatOpen(false));
    document.addEventListener("keydown", (event) => {
      if (event.key === "Escape" && !chatPanel.hidden) setChatOpen(false);
    });
    NX.$("#nxChatForm")?.addEventListener("submit", async (event) => {
      event.preventDefault();
      const form = event.currentTarget;
      const field = NX.$("#nxChatMessage", form);
      const status = NX.$("#nxChatStatus", form);
      const submit = form.querySelector('button[type="submit"]');
      const message = field.value.trim();
      if (message.length < 10) {
        status.textContent = "Please enter at least 10 characters.";
        field.focus();
        return;
      }
      submit.disabled = true;
      status.textContent = "Sending your support request…";
      try {
        await NX.Api.addSupport({ category: "General", subject: "Chat support request", message });
        form.reset();
        status.textContent = "Your message was added to the support inbox.";
      } catch (error) {
        status.textContent = error.message || "We could not send your message. Please try again.";
      } finally {
        submit.disabled = false;
      }
    });

    // Upgrade the existing robot in place; keep human support separate.
    const assistantScript=document.createElement("script");
    assistantScript.src=NX.root+"js/platform-assistant.js?v=20261209-home2";
    document.head.appendChild(assistantScript);

    /* footer: newsletter and back to top */
    const newsForm = NX.$("#newsForm");
    if (newsForm)
      newsForm.addEventListener("submit", (event) => {
        event.preventDefault();
        const message = NX.$("#newsMsg");
        if (message) {
          message.textContent = "Thanks for trying it — sign-ups are not saved.";
        }
      });

    const tt = NX.$("#toTop");
    if (tt)
      tt.addEventListener("click", () =>
        scrollTo({ top: 0, behavior: NX.reduced ? "auto" : "smooth" }),
      );
    /* cursor spotlight for [data-spot] cards */
    document.addEventListener(
      "pointermove",
      (e) => {
        const c = e.target.closest && e.target.closest("[data-spot]");
        if (!c) return;
        const r = c.getBoundingClientRect();
        c.style.setProperty("--mx", e.clientX - r.left + "px");
        c.style.setProperty("--my", e.clientY - r.top + "px");
      },
      { passive: true },
    );

    NX.observe();
  });
})();

/* ======================================================================
   Motion system (v12): cards rise in with depth, tilt in 3D under the pointer with a moving glare,
   and the hero artwork on inner pages leans toward the cursor. Pure CSS vars + one delegated listener;
   skipped for reduced motion and for touch screens (tilt only).
   ====================================================================== */
(() => {
  const NX = window.NX;
  if (!NX || NX.reduced) return;
  const fine = matchMedia("(hover:hover) and (pointer:fine)").matches;
  const CARD = ".card, .sp-card, .num, .day .hw, .ex-row, .hub-card, .svc, [data-tilt]";
  const SKIP = ".tilt, .note, dialog, .dlg, .auth-card, .cta2, .bento-ai, .tk, .no-tilt, form, table";

  /* ---- entrance: one pop per card, staggered by its place in the row ---- */
  const seen = new WeakSet();
  const io = "IntersectionObserver" in window ? new IntersectionObserver((es) => {
    es.forEach((e) => {
      if (!e.isIntersecting) return;
      io.unobserve(e.target);
      const el = e.target, sib = el._nxI || 0;
      el.style.setProperty("--sd", Math.min(sib, 8) * 0.06 + "s");
      el.classList.remove("nx-pre");
      el.classList.add("nx-pop");
      setTimeout(() => el.classList.remove("nx-pop"), 1100 + sib * 60);
    });
  }, { threshold: 0.08, rootMargin: "0px 0px -6% 0px" }) : null;
  function prep(root) {
    if (!io) return;
    const list = root.matches && root.matches(CARD) ? [root] : [];
    root.querySelectorAll && root.querySelectorAll(CARD).forEach((n) => list.push(n));
    let i = 0;
    list.forEach((el) => {
      if (seen.has(el) || el.closest(SKIP) || el.classList.contains("rv") || el.classList.contains("nx-pop") || el.closest("[hidden]")) return;
      seen.add(el);
      if (i > 40) return;
      el._nxI = i++ % 6;
      el.classList.add("nx-pre");
      io.observe(el);
    });
  }
  const start = () => {
    prep(document.body);
    new MutationObserver((ms) => ms.forEach((m) => m.addedNodes.forEach((n) => n.nodeType === 1 && prep(n)))).observe(document.body, { childList: true, subtree: true });
    /* safety net: never leave a card invisible */
    setTimeout(() => document.querySelectorAll(".nx-pre").forEach((el) => { if (el.getBoundingClientRect().top < innerHeight * 1.2) { el.classList.remove("nx-pre"); } }), 2600);
  };
  document.readyState === "loading" ? document.addEventListener("DOMContentLoaded", start) : start();

  if (!fine) return;

  /* ---- 3D tilt + glare ---- */
  let cur = null, raf = 0, ev = null;
  const ok = (el) => {
    if (el._nxT !== undefined) return el._nxT;
    const r = el.getBoundingClientRect();
    return (el._nxT = !el.closest(SKIP) && r.width < 620 && r.height < 520 && r.width > 90 && !el.querySelector("input,textarea,select,table"));
  };
  function reset(el) {
    if (!el) return;
    el.style.setProperty("--trx", "0deg"); el.style.setProperty("--try", "0deg");
    el.classList.remove("tilt-on"); el.classList.add("tilt-rel");
    setTimeout(() => el.classList.remove("tilt-rel"), 500);
  }
  function apply() {
    raf = 0;
    if (!cur || !ev) return;
    const r = cur.getBoundingClientRect(), x = (ev.clientX - r.left) / r.width, y = (ev.clientY - r.top) / r.height;
    cur.style.setProperty("--try", ((x - 0.5) * 12).toFixed(2) + "deg");
    cur.style.setProperty("--trx", ((0.5 - y) * 10).toFixed(2) + "deg");
    cur.style.setProperty("--gx", (x * 100).toFixed(1) + "%"); cur.style.setProperty("--gy", (y * 100).toFixed(1) + "%");
  }
  document.addEventListener("pointermove", (e) => {
    const el = e.target.closest && e.target.closest(CARD);
    if (el !== cur) {
      if (cur) reset(cur);
      cur = el && ok(el) ? el : null;
      if (cur) {
        if (getComputedStyle(cur).position === "static") cur.style.position = "relative";
        if (!cur.querySelector(":scope > .tilt-glare")) { const g = document.createElement("i"); g.className = "tilt-glare"; g.setAttribute("aria-hidden", "true"); cur.appendChild(g); }
        cur.classList.add("tilt-on");
      }
    }
    ev = e;
    if (cur && !raf) raf = requestAnimationFrame(apply);
  }, { passive: true });
  document.addEventListener("pointerleave", () => { if (cur) reset(cur); cur = null; });

  /* ---- hero artwork on inner pages leans toward the cursor ---- */
  const ART = document.querySelectorAll(".radar, .about-orbit, .contact-mark, .match-orbit, .ai-orb");
  ART.forEach((art) => {
    const host = art.closest("section, header") || document.body;
    host.addEventListener("pointermove", (e) => {
      const r = host.getBoundingClientRect();
      art.style.setProperty("--arx", ((0.5 - (e.clientY - r.top) / r.height) * 16).toFixed(1) + "deg");
      art.style.setProperty("--ary", (((e.clientX - r.left) / r.width - 0.5) * 22).toFixed(1) + "deg");
    }, { passive: true });
    host.addEventListener("pointerleave", () => { art.style.setProperty("--arx", "0deg"); art.style.setProperty("--ary", "0deg"); });
    art.classList.add("art-3d");
  });
})();

/* ===== Verification documents: picker, dialog, viewer and status bar ===== */
(function () {
  "use strict";
  const NX = window.NX;
  const esc = NX.esc;
  NX.DOC_TYPES = {
    expert: ["National ID or passport", "Professional certificate", "Licence or portfolio", "Other"],
    owner: ["Property ownership deed", "Lease contract", "Business licence", "Other"],
    company: ["Commercial registration", "Tax certificate", "Chamber of commerce card", "Other"],
  };
  const OKMIME = ["application/pdf", "image/jpeg", "image/png"];
  const KEEP = 600 * 1024;
  const MAXB = 5 * 1024 * 1024;
  const kb = (n) => (n >= 1048576 ? (n / 1048576).toFixed(1) + " MB" : Math.max(1, Math.round(n / 1024)) + " KB");

  /* A drag-and-drop picker inside `host`. Returns { docType(), files(), check() }. */
  NX.docPicker = function (host, role) {
    const types = NX.DOC_TYPES[role] || NX.DOC_TYPES.company;
    const files = [];
    host.innerHTML = `<div class="vf-pick">
      <label class="vf-lbl" for="vfType">Document type</label>
      <select id="vfType" class="vf-type">${types.map((t) => `<option>${esc(t)}</option>`).join("")}</select>
      <div class="vf-drop" tabindex="0" role="button" aria-label="Upload documents">
        <span class="vf-ic">${NX.ic("upload")}</span>
        <b>Drop files here or <u>browse</u></b>
        <small>PDF, JPG or PNG · up to 3 files · 5 MB each</small>
        <input type="file" class="vf-file" accept=".pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png" multiple hidden>
      </div>
      <ul class="vf-list" aria-live="polite"></ul>
      <div class="err vf-err" role="alert"></div></div>`;
    const drop = host.querySelector(".vf-drop"), input = host.querySelector(".vf-file"), list = host.querySelector(".vf-list"), err = host.querySelector(".vf-err");
    const paint = () => {
      list.innerHTML = files.map((f, i) => `<li class="vf-item"><span class="vf-th">${f.mime.startsWith("image/") && f.data ? `<img src="${f.data}" alt="">` : NX.ic("file")}</span><span class="vf-nm"><b>${esc(f.name)}</b><small>${kb(f.size)}</small><i class="vf-prog"><i></i></i></span><button type="button" class="vf-x" data-i="${i}" aria-label="Remove ${esc(f.name)}">${NX.ic("close")}</button></li>`).join("");
      drop.classList.toggle("has", files.length > 0);
    };
    const add = (fl) => {
      err.textContent = "";
      Array.from(fl).forEach((f) => {
        if (files.length >= 3) { err.textContent = "You can upload up to 3 documents."; return; }
        if (!OKMIME.includes(f.type)) { err.textContent = f.name + " is not a PDF, JPG or PNG file."; return; }
        if (f.size > MAXB) { err.textContent = f.name + " is larger than 5 MB."; return; }
        const rec = { name: f.name, size: f.size, mime: f.type, data: null, file: f };
        files.push(rec);
        if (f.size <= KEEP) {
          const r = new FileReader();
          r.onload = () => { rec.data = r.result; paint(); };
          r.readAsDataURL(f);
        }
      });
      paint();
    };
    drop.addEventListener("click", (e) => { if (!e.target.closest("input")) input.click(); });
    drop.addEventListener("keydown", (e) => { if (e.key === "Enter" || e.key === " ") { e.preventDefault(); input.click(); } });
    input.addEventListener("change", () => { add(input.files); input.value = ""; });
    ["dragenter", "dragover"].forEach((n) => drop.addEventListener(n, (e) => { e.preventDefault(); drop.classList.add("over"); }));
    ["dragleave", "drop"].forEach((n) => drop.addEventListener(n, (e) => { e.preventDefault(); drop.classList.remove("over"); }));
    drop.addEventListener("drop", (e) => add(e.dataTransfer.files));
    list.addEventListener("click", (e) => { const b = e.target.closest(".vf-x"); if (b) { files.splice(+b.dataset.i, 1); paint(); } });
    return {
      docType: () => host.querySelector(".vf-type").value,
      files: () => files.slice(),
      uploadFiles: () => files.map((file) => file.file),
      check() {
        err.textContent = files.length ? "" : "Upload at least one document to continue.";
        drop.classList.toggle("bad", !files.length);
        return files.length > 0;
      },
    };
  };

  /* "View" a stored file: image, PDF, or just its details when the sample has no preview */
  NX.docViewer = function (doc) {
    const body = doc.data
      ? doc.mime.startsWith("image/") ? `<img class="vf-view" src="${doc.data}" alt="${esc(doc.name)}">` : `<iframe class="vf-view" src="${doc.data}" title="${esc(doc.name)}"></iframe>`
      : `<div class="vf-nopv">${NX.ic("file")}<p>This file is stored with the request, but its preview is not kept in this browser.</p></div>`;
    NX.dlg.open(`${NX.dlg.head(esc(doc.name), kb(doc.size) + " · " + esc(doc.mime || "file"))}<div class="dlg-b">${body}<div class="dlg-actions"><button class="btn btn-ghost" type="button" data-close>Close</button></div></div>`);
  };

  NX.verifyDialog = function (role, done) {
    const label = { expert: "an expert", owner: "a space owner", company: "a company" }[role] || "a partner";
    NX.dlg.open(`${NX.dlg.head("Verify your account", "Upload a document that shows you are " + label + ". The NEXUS team reviews it.")}<form class="dlg-b" id="vfForm" novalidate><div id="vfPick"></div>
      ${NX.field ? NX.field("vfNote", "Note for the reviewer (optional)", '<textarea id="vfNote" rows="2" maxlength="300"></textarea>') : ""}
      <div class="dlg-actions"><button class="btn btn-ghost" type="button" data-close>Cancel</button><button class="btn btn-primary" type="submit">Send for review</button></div></form>`);
    const pick = NX.docPicker(NX.$("#vfPick"), role);
    NX.$("#vfForm").addEventListener("submit", async (e) => {
      e.preventDefault();
      if (!pick.check()) return;
      await NX.run(e.submitter, async () => {
        await NX.Api.submitVerification({ docType: pick.docType(), files: pick.files(), note: (NX.$("#vfNote") || {}).value });
        NX.dlg.close();
        NX.toast("Documents sent. We will notify you after the review.");
        if (done) done();
      });
    });
  };

  /* status bar at the top of an expert, owner or company portal page */
  NX.verifyBar = async function (role, pg) {
    if (!["expert", "owner", "company"].includes(role) || !pg || !NX.Api?.myVerification) return;
    let v = null;
    try { v = await NX.Api.myVerification(); } catch (e) { return; }
    const old = document.getElementById("vfBar");
    if (old) old.remove();
    const who = { expert: "expert", owner: "space owner", company: "company" }[role];
    const st = !v ? "none" : v.status;
    const msg = {
      none: [`${NX.ic("shield")}`, `<b>Verify your account.</b> Upload a document so guests can see you are a real ${who}.`, `<button class="btn btn-primary btn-sm" type="button" id="vfGo">Upload documents</button>`],
      pending: [`${NX.ic("clock")}`, `<b>Documents under review.</b> The NEXUS team is checking them. You will get a notification.`, ""],
      rejected: [`${NX.ic("alert")}`, `<b>Documents not accepted.</b> ${esc(v && v.note ? v.note : "Please upload them again.")}`, `<button class="btn btn-primary btn-sm" type="button" id="vfGo">Upload again</button>`],
      approved: [`${NX.ic("check-c")}`, `<b>Verified ${who}.</b> Your documents were approved.`, ""],
    }[st];
    const bar = document.createElement("div");
    bar.id = "vfBar";
    bar.className = "vf-bar vf-" + st;
    bar.setAttribute("role", "status");
    bar.innerHTML = `<span class="vf-bi">${msg[0]}</span><span class="vf-bt">${msg[1]}</span>${msg[2]}`;
    pg.parentNode.insertBefore(bar, pg);
    const go = bar.querySelector("#vfGo");
    if (go) go.addEventListener("click", () => NX.verifyDialog(role, () => NX.verifyBar(role, pg)));
  };
})();

/* ===== Video meetings: Jitsi Meet embedded in the page (free public server, no account needed) ===== */
(function () {
  "use strict";
  const NX = window.NX;
  const DOMAIN = "meet.jit.si";
  let api = null;
  let loading = null;
  const loadScript = () => {
    if (window.JitsiMeetExternalAPI) return Promise.resolve();
    if (loading) return loading;
    loading = new Promise((res, rej) => {
      const s = document.createElement("script");
      s.src = "https://" + DOMAIN + "/external_api.js";
      s.async = true;
      s.onload = () => res();
      s.onerror = () => { loading = null; rej(new Error("Could not load the meeting tool.")); };
      document.head.appendChild(s);
    });
    return loading;
  };
  const roomFor = (id) => "nexus-" + String(id).toLowerCase().replace(/[^a-z0-9]/g, "") + "-" + (Math.abs(parseInt(NX.hash("room" + id), 10)) || 1).toString(36).slice(0, 6);
  NX.jitsiRoom = roomFor;
  NX.jitsiUrl = (id) => "https://" + DOMAIN + "/" + roomFor(id);

  NX.jitsi = {
    async open(o) {
      const room = o.room || roomFor(o.id);
      const user = NX.Auth && NX.Auth.user ? NX.Auth.user() : null;
      const d = NX.dlg.el();
      d.classList.add("dlg-wide");
      NX.dlg.open(`${NX.dlg.head(NX.esc(o.title || "Video meeting"), "Free video room · camera and microphone work right in this window")}<div class="dlg-b jt-body"><div id="meet" class="jt-host"><div class="jt-load"><span class="spin"></span><p>Starting the meeting…</p></div></div><div class="dlg-actions"><a class="btn btn-ghost btn-sm" href="https://${DOMAIN}/${room}" target="_blank" rel="noopener noreferrer">${NX.ic("arrow-r")}<span>Open in a new tab</span></a><button class="btn btn-primary btn-sm" type="button" data-close>Leave meeting</button></div></div>`);
      const cleanup = () => {
        if (api) { try { api.dispose(); } catch (e) { /* already closed */ } api = null; }
        d.classList.remove("dlg-wide");
        d.removeEventListener("close", cleanup);
      };
      d.addEventListener("close", cleanup);
      try {
        await loadScript();
        const host = document.querySelector("#meet");
        if (!host) return;
        host.innerHTML = "";
        api = new window.JitsiMeetExternalAPI(DOMAIN, {
          roomName: room,
          width: "100%",
          height: "100%",
          parentNode: host,
          userInfo: { displayName: (user && user.name) || "NEXUS guest", email: (user && user.email) || undefined },
          configOverwrite: { prejoinPageEnabled: true, disableDeepLinking: true, subject: o.title || "NEXUS meeting" },
          interfaceConfigOverwrite: { SHOW_JITSI_WATERMARK: false },
        });
        api.addEventListener("readyToClose", () => NX.dlg.close());
      } catch (e) {
        const host = document.querySelector("#meet");
        if (host) host.innerHTML = `<div class="jt-load"><p>${NX.esc(e.message)} Use "Open in a new tab" instead.</p></div>`;
      }
    },
  };
  document.addEventListener("click", (e) => {
    const a = e.target.closest("[data-jitsi]");
    if (!a || e.metaKey || e.ctrlKey || e.shiftKey || e.button === 1) return;
    e.preventDefault();
    NX.jitsi.open({ room: a.dataset.room, id: a.dataset.jitsi, title: a.dataset.title });
  });
})();

/* ---- photo picker + gallery (space photos) ---- */
(function () {
  "use strict";
  const NX = window.NX;
  const esc = NX.esc;
  function shrink(file, maxSide, q) {
    return new Promise((res, rej) => {
      const r = new FileReader();
      r.onerror = () => rej(new Error("Could not read that file."));
      r.onload = () => {
        const im = new Image();
        im.onerror = () => rej(new Error("That file is not a picture we can open."));
        im.onload = () => {
          const k = Math.min(1, maxSide / Math.max(im.width, im.height));
          const c = document.createElement("canvas");
          c.width = Math.round(im.width * k); c.height = Math.round(im.height * k);
          c.getContext("2d").drawImage(im, 0, 0, c.width, c.height);
          res({ url: c.toDataURL("image/jpeg", q), w: c.width, h: c.height });
        };
        im.src = r.result;
      };
      r.readAsDataURL(file);
    });
  }
  NX.photoPicker = function (host, o) {
    const max = (o && o.max) || 5, side = (o && o.side) || 1100, qual = (o && o.q) || 0.7;
    let list = [];
    const draw = () => {
      host.innerHTML = `<div class="ph-drop"><input id="phIn" class="sr-only" type="file" accept="image/*" multiple>
        <label for="phIn" class="ph-btn">${NX.ic("upload")}<span><b>${(o && o.title) || "Add photos"}</b><small>${(o && o.note) || "JPG or PNG, up to " + max + ". The first one is the cover."}</small></span></label></div>
        ${list.length ? `<ul class="ph-grid${max === 1 ? " one" : ""}">${list.map((u, i) => `<li><img src="${u}" alt="Photo ${i + 1}">${i === 0 && max > 1 ? '<em>Cover</em>' : ""}<button type="button" data-rm="${i}" aria-label="Remove photo ${i + 1}">${NX.ic("close")}</button></li>`).join("")}</ul>` : `<p class="hint">${(o && o.empty) || "No photos yet. You can add them later too."}</p>`}
        <p class="err" id="phErr" role="alert"></p>`;
      host.querySelector("#phIn").addEventListener("change", async (e) => {
        const files = Array.from(e.target.files || []);
        const err = host.querySelector("#phErr");
        err.textContent = "";
        for (const f of files) {
          if (list.length >= max) { err.textContent = "You can add up to " + max + " photos."; break; }
          if (!/^image\//.test(f.type)) { err.textContent = "Only picture files are accepted."; continue; }
          try {
            const r = await shrink(f, side, qual);
            const bad = o && o.accept ? o.accept(r.w, r.h) : "";
            if (bad) { err.textContent = bad; continue; }
            list.push(r.url);
          } catch (x) { err.textContent = x.message; }
        }
        draw();
      });
      host.querySelectorAll("[data-rm]").forEach((b) => b.addEventListener("click", () => { list.splice(+b.dataset.rm, 1); draw(); }));
    };
    draw();
    return { get: () => list.slice(), set: (a) => { list = (a || []).slice(); draw(); } };
  };
  /* gallery with a simple lightbox */
  NX.photoGallery = function (host, photos, title, pano) {
    photos = photos || [];
    if (!photos.length && !pano) { host.innerHTML = ""; return; }
    host.innerHTML = `<div class="ph-gal ph-n${Math.min(photos.length + (pano ? 1 : 0), 4)}">${pano ? `<button type="button" class="ph-t ph-360" data-pano aria-label="Open the 360Â° tour"><img src="${pano}" alt=""><span class="ph-360b">${NX.ic("video") || ""}<b>360Â° tour</b><small>Look around inside</small></span></button>` : ""}${photos.slice(0, 5).map((u, i) => `<button type="button" class="ph-t" data-i="${i}" aria-label="Open photo ${i + 1} of ${photos.length}"><img src="${u}" alt="${esc(title || "Space")} photo ${i + 1}" loading="lazy"></button>`).join("")}</div>`;
    host.querySelectorAll(".ph-t").forEach((b) => b.addEventListener("click", () => {
      if (b.hasAttribute("data-pano")) { NX.pano360(pano, title); return; }
      let i = +b.dataset.i;
      const show = () => { NX.$("#phBig").src = photos[i]; NX.$("#phCnt").textContent = i + 1 + " / " + photos.length; };
      NX.dlg.open(`${NX.dlg.head(esc(title || "Photos"), "")}<div class="dlg-b ph-lb"><button class="ph-nav" id="phPrev" type="button" aria-label="Previous photo">${NX.ic("arrow-l")}</button><img id="phBig" alt=""><button class="ph-nav" id="phNext" type="button" aria-label="Next photo">${NX.ic("arrow-r")}</button><p class="hint" id="phCnt"></p></div>`);
      show();
      NX.$("#phPrev").addEventListener("click", () => { i = (i + photos.length - 1) % photos.length; show(); });
      NX.$("#phNext").addEventListener("click", () => { i = (i + 1) % photos.length; show(); });
    }));
  };
})();

/* ---- 360Â° viewer: looks around inside an equirectangular photo, drawn on a plain canvas ---- */
(function () {
  "use strict";
  const NX = window.NX;
  NX.pano360 = function (url, title) {
    NX.dlg.open(`${NX.dlg.head(NX.esc(title || "360Â° tour"), "Drag to look around.")}<div class="dlg-b pano"><canvas id="pnCv" width="560" height="320" role="img" aria-label="360Â° photo. Drag to look around, or use the arrow keys." tabindex="0"></canvas><div class="pano-ctl"><button type="button" data-pn="l" aria-label="Look left">${NX.ic("arrow-l")}</button><button type="button" data-pn="r" aria-label="Look right">${NX.ic("arrow-r")}</button><button type="button" data-pn="in" aria-label="Zoom in">${NX.ic("plus")}</button><button type="button" data-pn="out" aria-label="Zoom out"><span class="minus"></span></button></div><p class="hint" id="pnMsg">Loading…</p></div>`);
    const cv = NX.$("#pnCv"), ctx = cv.getContext("2d"), msg = NX.$("#pnMsg");
    const im = new Image();
    let sw = 0, sh = 0, src = null, yaw = 0, pitch = 0, fov = 1.25, auto = true, raf = 0, dirty = true, alive = true;
    im.onerror = () => { msg.textContent = "This photo could not be opened."; };
    im.onload = () => {
      sw = 1024; sh = 512;
      const c = document.createElement("canvas"); c.width = sw; c.height = sh;
      c.getContext("2d").drawImage(im, 0, 0, sw, sh);
      src = c.getContext("2d").getImageData(0, 0, sw, sh).data;
      msg.textContent = "Drag to look around.";
      loop();
    };
    im.src = url;
    const out = ctx.createImageData(cv.width, cv.height);
    function render() {
      const w = cv.width, h = cv.height, t = Math.tan(fov / 2), asp = w / h;
      const cp = Math.cos(pitch), sp = Math.sin(pitch), cy = Math.cos(yaw), sy = Math.sin(yaw), o = out.data;
      let k = 0;
      for (let y = 0; y < h; y++) {
        const py = (0.5 - y / h) * 2 * t;
        for (let x = 0; x < w; x++) {
          const px = (x / w - 0.5) * 2 * t * asp;
          /* ray, tilted by pitch then turned by yaw */
          const y1 = py * cp + sp, z1 = -py * sp + cp;
          const dx = px * cy + z1 * sy, dz = -px * sy + z1 * cy;
          const lon = Math.atan2(dx, dz), lat = Math.atan2(y1, Math.hypot(dx, dz));
          let u = ((lon / 6.2831853 + 0.5) * sw) | 0, v = ((0.5 - lat / 3.1415927) * sh) | 0;
          if (u >= sw) u = sw - 1; if (v < 0) v = 0; if (v >= sh) v = sh - 1;
          const i = (v * sw + u) * 4;
          o[k++] = src[i]; o[k++] = src[i + 1]; o[k++] = src[i + 2]; o[k++] = 255;
        }
      }
      ctx.putImageData(out, 0, 0);
    }
    function loop() {
      if (!alive) return;
      if (auto && !(window.matchMedia && matchMedia("(prefers-reduced-motion: reduce)").matches)) { yaw += 0.004; dirty = true; }
      if (dirty && src) { render(); dirty = false; }
      raf = requestAnimationFrame(loop);
    }
    let d = null;
    cv.addEventListener("pointerdown", (e) => { cv.setPointerCapture(e.pointerId); d = { x: e.clientX, y: e.clientY, yaw, pitch }; auto = false; });
    cv.addEventListener("pointermove", (e) => {
      if (!d) return;
      const r = cv.getBoundingClientRect();
      yaw = d.yaw - ((e.clientX - d.x) / r.width) * fov * (cv.width / cv.height);
      pitch = Math.max(-1.2, Math.min(1.2, d.pitch + ((e.clientY - d.y) / r.height) * fov));
      dirty = true;
    });
    const up = () => { d = null; };
    cv.addEventListener("pointerup", up); cv.addEventListener("pointercancel", up);
    cv.addEventListener("keydown", (e) => { const m = { ArrowLeft: [-0.12, 0], ArrowRight: [0.12, 0], ArrowUp: [0, 0.1], ArrowDown: [0, -0.1] }[e.key]; if (!m) return; e.preventDefault(); auto = false; yaw += m[0]; pitch = Math.max(-1.2, Math.min(1.2, pitch + m[1])); dirty = true; });
    NX.$(".pano-ctl").addEventListener("click", (e) => {
      const b = e.target.closest("[data-pn]"); if (!b) return; auto = false;
      if (b.dataset.pn === "l") yaw -= 0.25; if (b.dataset.pn === "r") yaw += 0.25;
      if (b.dataset.pn === "in") fov = Math.max(0.6, fov - 0.15); if (b.dataset.pn === "out") fov = Math.min(1.9, fov + 0.15);
      dirty = true;
    });
    const watch = new MutationObserver(() => { if (!document.body.contains(cv)) { alive = false; cancelAnimationFrame(raf); watch.disconnect(); } });
    watch.observe(document.body, { childList: true, subtree: true });
  };
})();
