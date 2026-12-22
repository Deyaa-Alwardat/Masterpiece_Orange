/* NEXUS — Portal animation and account-type selector. */
(function () {
  "use strict";

  const COLORS = {
    user: [41, 214, 240],
    expert: [153, 126, 255],
    owner: [68, 220, 173],
    company: [86, 151, 255],
    admin: [255, 194, 75],
  };

  function create(root, options) {
    const canvas = root.querySelector("canvas");
    const ctx = canvas.getContext("2d");
    const nav = root.querySelector(".portals") || document.getElementById("orbitNav");
    const reduced = !!(window.NX && NX.reduced);
    const loginMode = document.body.dataset.authPage === "login";
    const roles = options.roles;
    const network = window.NX.LoginNetwork?.create(root, { reduced });
    const registration = window.NX.RegisterScene?.create(root, { reduced });
    let width = 1, height = 1, pixelRatio = 1, role = roles[0], visible = true, frameId = 0, lastDraw = 0, surgeAt = -1;

    function rgba(value, alpha) {
      return "rgba(" + value[0] + "," + value[1] + "," + value[2] + "," + alpha + ")";
    }
    function focalPoint() {
      return { x: width / 2, y: Math.max(1, height - 72) * 0.48 };
    }
    function resize() {
      const bounds = canvas.getBoundingClientRect();
      width = Math.max(1, bounds.width);
      height = Math.max(1, bounds.height);
      pixelRatio = Math.min(window.devicePixelRatio || 1, 2);
      canvas.width = Math.round(width * pixelRatio);
      canvas.height = Math.round(height * pixelRatio);
      ctx.setTransform(pixelRatio, 0, 0, pixelRatio, 0, 0);
      draw(performance.now());
    }
    function draw(now) {
      const t = reduced ? 0 : now / 1000;
      const center = focalPoint();
      const lightTheme = document.documentElement.dataset.theme === "light";
      const lightColors = { user:[8,123,151], expert:[105,64,197], owner:[9,134,102], company:[36,96,187], admin:[157,105,14] };
      const accent = lightTheme && (loginMode || document.body.classList.contains("register-arranged")) ? lightColors[role] || lightColors.user : COLORS[role] || COLORS.user;
      const sceneHeight = Math.max(1, height - 72);
      const baseRadius = Math.min(width * 0.38, sceneHeight * 0.42, 240);
      ctx.clearRect(0, 0, width, height);
      if (network) { network.draw(ctx, width, height, now, role, lightTheme, accent);return; }
      if (registration) return;

      // A soft spotlight gives the glass portal depth without a busy grid.
      const glow = ctx.createRadialGradient(center.x, center.y, 4, center.x, center.y, baseRadius * 1.65);
      glow.addColorStop(0, rgba(accent, lightTheme ? 0.11 : 0.18));
      glow.addColorStop(0.45, lightTheme ? "rgba(95,111,255,.045)" : "rgba(95,111,255,.07)");
      glow.addColorStop(1, lightTheme ? "rgba(41,214,240,0)" : "rgba(41,214,240,0)");
      ctx.fillStyle = glow;
      ctx.fillRect(0, 0, width, sceneHeight);

      if (loginMode) {
        // Sign-in draws a flowing network; registration keeps its separate glass gateway.
        const spreadX = Math.min(width * 0.38, 255);
        const spreadY = Math.min(sceneHeight * 0.36, 150);
        const paths = [
          { name: "user", x: -0.85, y: -0.52, bend: -0.2, phase: 0.12 },
          { name: "expert", x: 0.85, y: -0.68, bend: 0.16, phase: 0.42 },
          { name: "owner", x: -0.66, y: 0.72, bend: 0.12, phase: 0.67 },
          { name: "company", x: 0.7, y: 0.66, bend: -0.15, phase: 0.86 },
        ];
        const surgeProgress = surgeAt >= 0 ? Math.max(0, 1 - (now - surgeAt) / 900) : 0;

        paths.forEach(function (path) {
          const end = { x: center.x + spreadX * path.x, y: center.y + spreadY * path.y };
          const dx = end.x - center.x, dy = end.y - center.y;
          const bendX = -dy * path.bend, bendY = dx * path.bend;
          const c1 = { x: center.x + dx * 0.32 + bendX, y: center.y + dy * 0.32 + bendY };
          const c2 = { x: center.x + dx * 0.72 + bendX, y: center.y + dy * 0.72 + bendY };

          ctx.beginPath();
          ctx.moveTo(center.x, center.y);
          ctx.bezierCurveTo(c1.x, c1.y, c2.x, c2.y, end.x, end.y);
          ctx.setLineDash([3, 8]);
          ctx.lineDashOffset = reduced ? 0 : -t * 5;
          ctx.strokeStyle = rgba(accent, (lightTheme ? 0.58 : 0.2) + surgeProgress * 0.22);
          ctx.lineWidth = lightTheme ? 1.6 : 1.25;
          ctx.stroke();
          ctx.setLineDash([]);

          const progress = reduced ? path.phase : (t * 0.075 + path.phase) % 1;
          const inverse = 1 - progress;
          const point = {
            x: inverse ** 3 * center.x + 3 * inverse ** 2 * progress * c1.x + 3 * inverse * progress ** 2 * c2.x + progress ** 3 * end.x,
            y: inverse ** 3 * center.y + 3 * inverse ** 2 * progress * c1.y + 3 * inverse * progress ** 2 * c2.y + progress ** 3 * end.y,
          };
          ctx.beginPath();
          ctx.arc(point.x, point.y, 2.1 + surgeProgress * 1.2, 0, Math.PI * 2);
          ctx.fillStyle = rgba(accent, lightTheme ? 0.92 : 0.82);
          ctx.shadowColor = rgba(accent, 0.5);
          ctx.shadowBlur = 10;
          ctx.fill();
          ctx.shadowBlur = 0;
        });
        return;
      }

      // Draw three slow orbital paths around the portal.
      [1, 0.76, 0.52].forEach(function (ratio, index) {
        ctx.save();
        ctx.translate(center.x, center.y);
        ctx.rotate((reduced ? 0 : t * (index % 2 ? -0.035 : 0.026)) + index * 0.36);
        ctx.beginPath();
        ctx.ellipse(0, 0, baseRadius * ratio, baseRadius * ratio * 0.43, 0, 0, Math.PI * 2);
        ctx.strokeStyle = lightTheme
          ? (index === 0 ? "rgba(73,73,145,.25)" : rgba(accent, index === 1 ? 0.24 : 0.17))
          : (index === 0 ? "rgba(190,205,255,.11)" : rgba(accent, index === 1 ? 0.12 : 0.09));
        ctx.lineWidth = 1;
        ctx.stroke();

        // A short highlight travels around each orbit like a quiet signal.
        ctx.beginPath();
        ctx.ellipse(0, 0, baseRadius * ratio, baseRadius * ratio * 0.43, 0, t * (index % 2 ? -0.16 : 0.16), t * (index % 2 ? -0.16 : 0.16) + 0.55);
        ctx.strokeStyle = rgba(accent, lightTheme ? (index === 0 ? 0.8 : 0.62) : (index === 0 ? 0.72 : 0.46));
        ctx.lineWidth = index === 0 ? 2 : 1.4;
        ctx.lineCap = "round";
        ctx.shadowColor = rgba(accent, 0.5);
        ctx.shadowBlur = 12;
        ctx.stroke();
        ctx.restore();
      });

      // Small particles drift along the outer orbit and gather near the NEXUS gate.
      for (let index = 0; index < 22; index++) {
        const baseAngle = (index / 22) * Math.PI * 2;
        const angle = baseAngle + (reduced ? 0 : t * (index % 2 ? 0.11 : -0.08));
        const radius = baseRadius * (0.62 + (index % 4) * 0.105);
        const x = center.x + Math.cos(angle) * radius;
        const y = center.y + Math.sin(angle) * radius * 0.41;
        const size = index % 6 === 0 ? 2 : 1.25;
        ctx.beginPath();
        ctx.arc(x, y, size, 0, Math.PI * 2);
        ctx.fillStyle = rgba(index % 3 === 0 ? accent : lightTheme ? [8, 139, 166] : [96, 220, 235], lightTheme ? (index % 6 === 0 ? 0.78 : 0.5) : (index % 6 === 0 ? 0.8 : 0.48));
        ctx.shadowColor = rgba(accent, 0.5);
        ctx.shadowBlur = index % 6 === 0 ? 10 : 5;
        ctx.fill();
        ctx.shadowBlur = 0;
      }

      // Successful sign-in sends one expanding ring out from the gateway.
      if (surgeAt >= 0 && now - surgeAt < 1100) {
        const progress = reduced ? 1 : Math.max(0, (now - surgeAt) / 1100);
        ctx.beginPath();
        ctx.ellipse(center.x, center.y, 26 + progress * baseRadius, 18 + progress * baseRadius * 0.43, 0, 0, Math.PI * 2);
        ctx.strokeStyle = rgba(accent, (1 - progress) * 0.48);
        ctx.lineWidth = 2;
        ctx.stroke();
      }
    }
    function animate(now) {
      frameId = 0;
      if (!visible || document.hidden) return;
      if (!reduced && now - lastDraw < 32) {
        frameId = requestAnimationFrame(animate);
        return;
      }
      lastDraw = now;
      draw(now);
      if (!reduced) frameId = requestAnimationFrame(animate);
    }
    function requestFrame() {
      if (registration) return;
      if (reduced) draw(performance.now());
      else if (visible && !document.hidden && !frameId) frameId = requestAnimationFrame(animate);
    }

    // Create a compact, keyboard-friendly selector for all account types.
    nav.innerHTML = "";
    nav.setAttribute("role", "radiogroup");
    nav.setAttribute("aria-label", loginMode
      ? NX.i18n.t("Choose an account type to sign in")
      : NX.i18n.t("Choose your portal"));
    roles.forEach(function (name) {
      const button = document.createElement("button");
      button.type = "button";
      button.className = "pt";
      button.dataset.r = name;
      button.setAttribute("role", "radio");
      button.setAttribute("aria-checked", "false");
      const adminSignIn = !loginMode && name === "admin";
      const action = loginMode
        ? NX.i18n.t("Sign in as")
        : NX.i18n.t(adminSignIn ? "Open admin sign-in" : "Register as");
      const isSignInAction = loginMode || adminSignIn;
      const actionIcon = isSignInAction
        ? '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M10 17l5-5-5-5M15 12H4"/><path d="M13 4h5a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-5"/></svg>'
        : '<svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="9" cy="8" r="3.2"/><path d="M3.5 19a5.5 5.5 0 0 1 11 0M18 8v6m-3-3h6"/></svg>';
      button.setAttribute("aria-label", action + " " + options.labels[name]);
      if (!document.body.matches(".login-arranged,.register-arranged")) button.title = action + " " + options.labels[name];
      button.innerHTML = '<span class="pt-dot">' + options.icons[name] + '</span><span class="pt-lbl">' + options.labels[name] + '</span><span class="pt-action ' + (isSignInAction ? 'pt-action-signin' : 'pt-action-register') + '" aria-hidden="true">' + actionIcon + '</span>';
      button.addEventListener("click", function () { options.onPick(name); });
      nav.appendChild(button);
    });
    nav.addEventListener("keydown", function (event) {
      const step = { ArrowRight: 1, ArrowDown: 1, ArrowLeft: -1, ArrowUp: -1 }[event.key];
      if (step === undefined && event.key !== "Home" && event.key !== "End") return;
      const current = roles.indexOf(role);
      const next = event.key === "Home" ? 0 : event.key === "End" ? roles.length - 1 : (current + step + roles.length) % roles.length;
      event.preventDefault();
      options.onPick(roles[next]);
      nav.querySelector('[data-r="' + roles[next] + '"]').focus();
    });

    function setRole(nextRole) {
      if (!roles.includes(nextRole)) return;
      role = nextRole;
      network?.setRole(role);
      registration?.setRole(role);
      root.style.setProperty("--role-color", rgba(COLORS[role], 1));
      root.style.setProperty("--role-rgb", COLORS[role].join(","));
      nav.querySelectorAll(".pt").forEach(function (button) {
        const selected = button.dataset.r === role;
        button.classList.toggle("on", selected);
        button.setAttribute("aria-checked", String(selected));
        button.tabIndex = selected ? 0 : -1;
      });
      root.querySelectorAll("[data-login-node]").forEach(function (node) {
        node.classList.toggle("is-current", node.dataset.loginNode === role);
      });
      requestFrame();
    }
    function surge() { surgeAt = performance.now(); requestFrame(); }

    new ResizeObserver(resize).observe(root);
    if ("IntersectionObserver" in window) {
      new IntersectionObserver(function (entries) {
        visible = entries[0].isIntersecting;
        if (registration) root.dataset.sceneVisible = String(visible);
        if (visible) requestFrame();
        else if (frameId) { cancelAnimationFrame(frameId); frameId = 0; }
      }).observe(root);
    }
    document.addEventListener("visibilitychange", requestFrame);
    new MutationObserver(requestFrame).observe(document.documentElement, { attributes:true, attributeFilter:["data-theme"] });
    resize();
    setRole(role);
    root.classList.add("ready");
    root.classList.toggle("login-scene", loginMode);
    requestFrame();
    return { setRole: setRole, surge: surge };
  }

  (window.NX = window.NX || {}).LoginScene = { create: create };
})();
