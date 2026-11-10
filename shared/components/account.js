/* NEXUS — shared components: profile form, account settings (notifications, password, support, close account)
   and the feedback modal. Used by every portal. */
(function () {
  "use strict";
  const NX = window.NX;
  const esc = NX.esc;

  /* ---------- profile: view → edit → save / cancel ---------- */
  const CITIES = ["Amman", "Irbid", "Zarqa", "Balqa", "Madaba", "Karak", "Tafilah", "Ma'an", "Aqaba", "Mafraq", "Jerash", "Ajloun", "Other"];
  const PHONE_RE = /^[+\d\s()-]{7,20}$/;
  const MAX_PHOTO_BYTES = 3 * 1024 * 1024;

  /** Reads a chosen image safely: checks type and size, decodes it for real, crops to a square and
      re-encodes it as a small JPEG data URL (so nothing but pixels is ever stored). */
  NX.readAvatar = (file) =>
    new Promise((resolve, reject) => {
      if (!["image/jpeg", "image/png", "image/webp"].includes(file.type))
        return reject(new Error("Choose a JPG, PNG or WebP image."));
      if (file.size > MAX_PHOTO_BYTES) return reject(new Error("Choose an image smaller than 3 MB."));
      const url = URL.createObjectURL(file);
      const img = new Image();
      img.onload = () => {
        try {
          const side = Math.min(img.naturalWidth, img.naturalHeight);
          if (!side) throw new Error("bad");
          const c = document.createElement("canvas");
          c.width = c.height = 256;
          const g = c.getContext("2d");
          g.drawImage(img, (img.naturalWidth - side) / 2, (img.naturalHeight - side) / 2, side, side, 0, 0, 256, 256);
          resolve(c.toDataURL("image/jpeg", 0.86));
        } catch (e) {
          reject(new Error("We could not read that image. Try another one."));
        } finally {
          URL.revokeObjectURL(url);
        }
      };
      img.onerror = () => {
        URL.revokeObjectURL(url);
        reject(new Error("We could not read that image. Try another one."));
      };
      img.src = url;
    });

  NX.Profile = {
    /** o: { nameLabel, bioLabel, bioHint, tag, extras: [{ key, label, placeholder, max }] } */
    async mount(root, o) {
      o = o || {};
      const u = await NX.Api.me(); // saved profile; unsaved typing lives in `draft`
      let draft = null;
      const extras = o.extras || [];
      let photo; // undefined = keep, "" = remove, data URL = new photo (preview until saved)

      const row = (k, v) =>
        `<div class="pf-row"><dt>${k}</dt><dd>${v ? esc(v) : '<span class="pf-empty">Not set</span>'}</dd></div>`;

      function view() {
        root.innerHTML = `
        <section class="pf card" aria-labelledby="pfTitle">
          <header class="pf-head">
            <div class="pf-photo">${NX.userAvatar(u, 88)}</div>
            <div class="pf-id">
              <h2 id="pfTitle">${esc(u.name)}</h2>
              <p class="pf-sub">${esc(u.email)}</p>
              <p class="pf-tags"><span class="tag">${esc(NX.ROLES[u.role].label)}</span>${u.city ? `<span class="tag">${esc(u.city)}</span>` : ""}<span class="pf-since">Member since ${NX.dshort(u.created)}</span></p>
            </div>
            <button class="btn btn-primary" type="button" id="pfEdit">${NX.ic("edit")}<span>Edit profile</span></button>
          </header>
          <dl class="pf-list">
            ${row(o.nameLabel || "Full name", u.name)}
            ${row("Email address", u.email)}
            ${row("Phone number", u.phone)}
            ${row("City", u.city)}
            ${extras.map((x) => row(x.label, u[x.key])).join("")}
            ${row(o.bioLabel || "About you", u.bio)}
          </dl>
        </section>`;
        NX.$("#pfEdit", root).addEventListener("click", () => {
          draft = null;
          photo = undefined;
          edit();
        });
      }

      function edit() {
        const v = draft ? Object.assign({}, u, { name: draft.name, phone: draft.phone, city: draft.city, bio: draft.bio }, draft.extra) : u;
        const shown = photo === undefined ? u : { name: u.name, avatar: photo };
        root.innerHTML = `
        <section class="pf card is-editing" aria-labelledby="pfTitle">
          <header class="pf-head">
            <div class="pf-photo" id="pfPhoto">${NX.userAvatar(shown, 88)}</div>
            <div class="pf-id">
              <h2 id="pfTitle">Edit profile</h2>
              <p class="pf-sub">Changes are saved to this browser session only.</p>
              <div class="pf-photo-actions">
                <label class="btn btn-ghost btn-sm" for="pfFile">${NX.ic("edit")}<span>${u.avatar || photo ? "Replace photo" : "Add photo"}</span></label>
                <input id="pfFile" class="sr" type="file" accept="image/png,image/jpeg,image/webp">
                ${(photo === undefined ? u.avatar : photo) ? '<button class="btn btn-ghost btn-sm" type="button" id="pfRemove">Remove photo</button>' : ""}
              </div>
              <p class="pf-hint">JPG, PNG or WebP · up to 3 MB · cropped to a square</p>
            </div>
          </header>
          <form id="pfForm" novalidate class="pf-form">
            ${NX.field("pfName", (o.nameLabel || "Full name") + " *", `<input id="pfName" value="${esc(v.name)}" autocomplete="name" maxlength="60" required>`)}
            ${NX.field("pfEmail", "Email address", `<input id="pfEmail" value="${esc(u.email)}" disabled>`, "", "Email is linked to your sign-in and cannot be changed here.")}
            ${NX.field("pfPhone", "Phone number", `<input id="pfPhone" value="${esc(v.phone || "")}" autocomplete="tel" inputmode="tel" placeholder="+962 7X XXX XXXX">`)}
            ${NX.field("pfCity", "City", `<select id="pfCity">${(CITIES.includes(v.city) || !v.city ? CITIES : [v.city, ...CITIES]).map((c) => `<option${c === v.city ? " selected" : ""}>${c}</option>`).join("")}</select>`)}
            ${extras.map((x) => NX.field("pfx_" + x.key, x.label, `<input id="pfx_${x.key}" data-extra="${x.key}" value="${esc(v[x.key] || "")}" maxlength="${x.max || 80}" placeholder="${esc(x.placeholder || "")}">`)).join("")}
            ${NX.field("pfBio", o.bioLabel || "About you", `<textarea id="pfBio" rows="4" maxlength="300" placeholder="${esc(o.bioHint || "A short introduction…")}">${esc(v.bio || "")}</textarea><span class="hint" id="pfCount"></span>`, "full")}
            <div class="pf-foot full"><button class="btn btn-ghost" type="button" id="pfCancel">Cancel</button><button class="btn btn-primary" type="submit">Save changes</button></div>
          </form>
        </section>`;
        const bio = NX.$("#pfBio", root);
        const cnt = NX.$("#pfCount", root);
        const upd = () => (cnt.textContent = bio.value.length + " / 300");
        bio.addEventListener("input", upd);
        upd();
        NX.$("#pfName", root).focus();

        NX.$("#pfFile", root).addEventListener("change", async (e) => {
          const f = e.target.files && e.target.files[0];
          if (!f) return;
          try {
            photo = await NX.readAvatar(f);
            keep();
            edit();
          } catch (err) {
            NX.toast(err.message, true);
            e.target.value = "";
          }
        });
        const rm = NX.$("#pfRemove", root);
        if (rm)
          rm.addEventListener("click", () => {
            photo = "";
            keep();
            edit();
          });
        NX.$("#pfCancel", root).addEventListener("click", () => {
          draft = null;
          photo = undefined;
          view();
        });
        NX.$("#pfForm", root).addEventListener("submit", save);
      }

      /* keep what was typed when the photo preview re-draws the form */
      function keep() {
        draft = {
          name: NX.$("#pfName", root).value,
          phone: NX.$("#pfPhone", root).value,
          city: NX.$("#pfCity", root).value,
          bio: NX.$("#pfBio", root).value,
          extra: Object.fromEntries(NX.$$("[data-extra]", root).map((i) => [i.dataset.extra, i.value])),
        };
      }

      async function save(e) {
        e.preventDefault();
        const name = NX.$("#pfName", root);
        const ph = NX.$("#pfPhone", root);
        const okName = NX.fieldErr(name, name.value.trim().length < 2 ? "Enter your full name." : "");
        const okPh = NX.fieldErr(
          ph,
          ph.value.trim() && !PHONE_RE.test(ph.value.trim()) ? "Enter a valid phone number." : "",
        );
        if (!okName || !okPh) return;
        const patch = {
          userId: u.id,
          name: name.value,
          phone: ph.value,
          city: NX.$("#pfCity", root).value,
          bio: NX.$("#pfBio", root).value,
        };
        NX.$$("[data-extra]", root).forEach((i) => (patch[i.dataset.extra] = i.value));
        if (photo !== undefined) patch.avatar = photo;
        await NX.run(e.submitter, async () => {
          try {
            await NX.Api.updateProfile(patch);
          } catch (err) {
            NX.toast(err.message, true);
            return;
          }
          NX.Store.set("flash", { msg: "Profile saved." });
          location.reload(); // the sidebar, navbar and every page read the saved profile
        });
      }

      view();
      return u;
    },
  };

  /* ---------- company details panel (company profile page + settings tab) ---------- */
  NX.CompanyProfile = {
    SIZES: ["1–10", "11–50", "51–200", "200+"],
    INDUSTRIES: ["Software", "Consulting", "Marketing", "Finance", "Education", "Retail", "Other"],
    async mount(root, onSaved) {
      const co = await NX.Api.myCompany();
      const SIZES = NX.CompanyProfile.SIZES;
      const INDUSTRIES = NX.CompanyProfile.INDUSTRIES;
      root.innerHTML = `<div class="panel card"><div class="panel-h"><h2>${esc(co.name)}</h2>${NX.status(co.status === "approved" ? "approved" : co.status)}</div>
      ${co.status === "pending" ? `<div class="banner">${NX.ic("clock")}<span>Waiting for admin approval. Booking unlocks once approved.</span></div>` : ""}
      <form id="coForm" novalidate class="form-grid">
        ${NX.field("coName", "Company name", `<input id="coName" maxlength="60" value="${esc(co.name)}">`)}
        ${NX.field("coInd", "Industry", `<select id="coInd">${INDUSTRIES.map((i) => `<option${i === co.industry ? " selected" : ""}>${i}</option>`).join("")}</select>`)}
        ${NX.field("coSize", "Team size", `<select id="coSize">${SIZES.map((i) => `<option${i === co.size ? " selected" : ""}>${i}</option>`).join("")}</select>`)}
        ${NX.field("coCity", "City", `<input id="coCity" value="${esc(co.city)}">`)}
        ${NX.field("coTax", "Tax / registration number", `<input id="coTax" value="${esc(co.taxId)}" placeholder="e.g. JO‑1234567">`)}
        ${NX.field("coWeb", "Website", `<input id="coWeb" value="${esc(co.website)}" placeholder="company.com">`)}
        ${NX.field("coBud", "Monthly budget (JOD)", `<input id="coBud" type="number" min="0" step="10" value="${co.monthlyBudget}">`, "full")}
        <div class="pf-foot full"><button class="btn btn-ghost" type="reset" id="coCancel">Cancel</button><button class="btn btn-primary" type="submit">Save company profile</button></div>
      </form></div>`;
      NX.$("#coForm", root).addEventListener("submit", async (e) => {
        e.preventDefault();
        const n = NX.$("#coName", root);
        if (!NX.fieldErr(n, n.value.trim().length < 2 ? "Enter the company name." : "")) return;
        await NX.run(e.submitter, async () => {
          try {
            await NX.Api.updateCompany({
              name: n.value,
              industry: NX.$("#coInd", root).value,
              size: NX.$("#coSize", root).value,
              city: NX.$("#coCity", root).value,
              taxId: NX.$("#coTax", root).value,
              website: NX.$("#coWeb", root).value,
              monthlyBudget: NX.$("#coBud", root).value,
            });
          } catch (err) {
            return NX.toast(err.message, true);
          }
          NX.toast("Company profile saved.");
          await NX.CompanyProfile.mount(root, onSaved);
          if (onSaved) onSaved();
        });
      });
    },
  };

  /* ---------- account settings ---------- */
  NX.Settings = {
    async mount(root, o) {
      o = o || {};
      const hidePassword = !!o.hidePassword;
      const u = await NX.Api.me();
      const p = await NX.Api.prefs();
      const sw = (id, title, desc, on) =>
        `<label class="opt" for="${id}"><span><b>${title}</b><span class="d">${desc}</span></span><span class="switch"><input type="checkbox" id="${id}"${on ? " checked" : ""}><i></i></span></label>`;
      root.innerHTML = `
        <div class="g2">
          <div class="stack">
            <div class="panel card"><div class="panel-h"><h2>Notifications</h2></div>
              <div id="prefs">
                ${sw("pEmail", "Email notifications", "Booking confirmations, receipts and messages", p.emailNotif)}
                ${sw("pBook", "Booking & session alerts", "Reminders before your booking or session", p.bookingAlerts)}
                ${sw("pPush", "Browser notifications", "Preference — not connected to a push service", p.pushNotif)}
                ${sw("pMkt", "Product news", "Occasional tips and new features", p.marketing)}
              </div></div>
${hidePassword ? "" : `            <div class="panel card"><div class="panel-h"><h2>Change password</h2></div>
              <form id="pwForm" novalidate class="stack">
                ${NX.field("pwOld", "Current password", '<input id="pwOld" type="password" autocomplete="current-password">')}
                ${NX.field("pwNew", "New password", '<input id="pwNew" type="password" autocomplete="new-password" placeholder="8+ characters, letters and numbers">')}
                ${NX.field("pwNew2", "Repeat new password", '<input id="pwNew2" type="password" autocomplete="new-password">')}
                <div class="form-foot"><button class="btn btn-primary" type="submit">Update password</button></div>
                <p class="hint">Screens only: passwords are not stored or checked. A real backend must hash with bcrypt/argon2.</p>
              </form></div>`}
            ${
              u.role === "admin"
                ? ""
                : `<div class="panel card"><div class="panel-h"><h2>Close account</h2></div>
              <p class="muted">Closing your account signs you out and blocks sign-in. Stored records are not deleted.</p>
              <div class="form-foot"><button class="btn btn-danger" id="closeAcc" type="button">Close my account</button></div></div>`
            }
          </div>
          <div class="stack">
            <div class="panel card"><div class="panel-h"><h2>Contact support</h2><span class="sub">We reply within one business day</span></div>
              <form id="spForm" novalidate class="stack">
                ${NX.field("spCat", "Topic", `<select id="spCat">${["General", "Billing", "Bookings", "Listings", "Account", "Bug report"].map((c) => `<option>${c}</option>`).join("")}</select>`)}
                ${NX.field("spSub", "Subject", '<input id="spSub" maxlength="80" placeholder="Short summary">')}
                ${NX.field("spMsg", "How can we help?", '<textarea id="spMsg" rows="4" maxlength="800" placeholder="Describe the problem…"></textarea>')}
                <div class="form-foot"><button class="btn btn-primary" type="submit">Send to support</button></div>
              </form></div>
            <div class="panel card"><div class="panel-h"><h2>Your requests</h2></div><div id="spList">${NX.skeleton(1)}</div></div>
            <div class="panel card"><div class="panel-h"><h2>Quick help</h2></div>
              <details class="faq"><summary>How do refunds work?</summary><p>Cancel at least the cancellation window before your booking (see Platform rules) for a full refund to the original payment method. Owners cancelling a booking always refund in full.</p></details>
              <details class="faq"><summary>Are payments real?</summary><p>No. Wallet funds and cards are simulated. No money is charged and card numbers are never stored.</p></details>
              <details class="faq"><summary>Where is my data stored?</summary><p>Nowhere. This is a screens-only prototype: sample data is built in memory and resets when you refresh.</p></details>
            </div>
          </div>
        </div>`;

      const savePrefs = async () => {
        await NX.Api.savePrefs({
          emailNotif: NX.$("#pEmail").checked,
          bookingAlerts: NX.$("#pBook").checked,
          pushNotif: NX.$("#pPush").checked,
          marketing: NX.$("#pMkt").checked,
          timezone: p.timezone,
        });
        NX.toast("Preferences saved.");
      };
      NX.$$("#prefs input", root).forEach((i) => i.addEventListener("change", savePrefs));

      const passwordForm = NX.$("#pwForm", root);
      if (passwordForm) passwordForm.addEventListener("submit", async (e) => {
        e.preventDefault();
        const o = NX.$("#pwOld"),
          n = NX.$("#pwNew"),
          n2 = NX.$("#pwNew2");
        const a = NX.fieldErr(o, o.value ? "" : "Enter your current password.");
        const b = NX.fieldErr(
          n,
          n.value.length >= 8 && /\d/.test(n.value) && /[A-Za-z]/.test(n.value)
            ? ""
            : "Use 8+ characters with letters and numbers.",
        );
        const c = NX.fieldErr(n2, n2.value === n.value ? "" : "Passwords do not match.");
        if (!a || !b || !c) return;
        await NX.run(e.submitter, async () => {
          try {
            await NX.Api.changePassword(o.value, n.value);
            e.target.reset();
            NX.toast("Password updated.");
          } catch (er) {
            NX.fieldErr(o, er.message);
          }
        });
      });

      async function drawSupport() {
        const list = await NX.Api.supportList();
        NX.$("#spList", root).innerHTML = list.length
          ? list
              .map(
                (s) =>
                  `<div class="li" style="align-items:flex-start"><div class="grow"><div class="t" style="white-space:normal">${esc(s.subject)}</div><div class="s">${esc(s.category)} · ${NX.dshort(s.at)}</div>${s.reply ? `<div class="banner ok" style="margin:.6rem 0 0">${NX.ic("mail")}<span><b>Support:</b> ${esc(s.reply)}</span></div>` : ""}</div>${NX.status(s.status)}</div>`,
              )
              .join("")
          : '<p class="hint">You have not contacted support yet.</p>';
      }
      NX.$("#spForm", root).addEventListener("submit", async (e) => {
        e.preventDefault();
        const s = NX.$("#spSub"),
          m = NX.$("#spMsg");
        const a = NX.fieldErr(s, s.value.trim().length < 4 ? "Add a short subject." : "");
        const b = NX.fieldErr(
          m,
          m.value.trim().length < 10 ? "Describe the problem in at least 10 characters." : "",
        );
        if (!a || !b) return;
        await NX.run(e.submitter, async () => {
          await NX.Api.addSupport({
            category: NX.$("#spCat").value,
            subject: s.value,
            message: m.value,
          });
          e.target.reset();
          NX.toast("Request sent to support.");
          await drawSupport();
        });
      });
      const close = NX.$("#closeAcc", root);
      if (close)
        close.addEventListener("click", async () => {
          if (
            !(await NX.confirm(
              "Close your account?",
              "You will be signed out and will not be able to sign in again.",
              "Close account",
              true,
            ))
          )
            return;
          await NX.run(close, async () => {
            await NX.Api.closeAccount();
            location.href = NX.home();
          });
        });
      drawSupport();
    },
  };

  /* ---------- feedback modal ---------- */
  const TAGS = {
    space: ["Quiet", "Great Wi‑Fi", "Comfortable", "Friendly staff", "Good value", "Easy to find"],
    expert: ["Clear explanations", "On time", "Practical", "Well prepared", "Friendly"],
    platform: ["Easy to use", "Fast", "Good support", "Needs improvement"],
  };
  NX.Feedback = {
    /** o: {kind: space|expert|platform, refId, targetId, title, bookedBy} · done(): called after a successful submit */
    open(o, done) {
      const tags = TAGS[o.kind] || TAGS.platform;
      let rating = 0;
      NX.dlg
        .open(`${NX.dlg.head("Leave feedback", o.title ? "About " + esc(o.title) : "Tell us how it went")}
        <form class="dlg-b" id="fbForm" novalidate>
          <div class="field"><span class="lb" id="fbRL">Your rating</span>
            <div class="rate-pick" role="radiogroup" aria-labelledby="fbRL">${[1, 2, 3, 4, 5].map((i) => `<button type="button" class="rp" role="radio" aria-checked="false" aria-label="${i} star${i > 1 ? "s" : ""}" data-r="${i}">★</button>`).join("")}</div>
            <div class="err" id="fbRate-e" role="alert"></div></div>
          <div class="field" style="margin-top:1rem"><span class="lb">What stood out? <span class="hint">(optional)</span></span>
            <div class="chips">${tags.map((t) => `<label class="chip"><input type="checkbox" value="${esc(t)}">${esc(t)}</label>`).join("")}</div></div>
          ${NX.field("fbText", "Your feedback", '<textarea id="fbText" rows="4" maxlength="800" placeholder="Share a few details that would help others…"></textarea><span class="hint" id="fbCount">0 / 800</span>', "")}
          <div class="dlg-actions"><button class="btn btn-ghost" type="button" data-close>Cancel</button><button class="btn btn-primary" type="submit">Submit feedback</button></div>
        </form>`);
      const f = NX.$("#fbForm");
      const paint = (hover) =>
        NX.$$(".rp", f).forEach((b) => {
          const on = +b.dataset.r <= (hover || rating);
          b.classList.toggle("on", on);
          b.setAttribute("aria-checked", +b.dataset.r === rating);
        });
      NX.$$(".rp", f).forEach((b) => {
        b.addEventListener("click", () => {
          rating = +b.dataset.r;
          NX.$("#fbRate-e").textContent = "";
          paint();
        });
        b.addEventListener("mouseenter", () => paint(+b.dataset.r));
        b.addEventListener("mouseleave", () => paint());
      });
      const t = NX.$("#fbText");
      t.addEventListener("input", () => (NX.$("#fbCount").textContent = t.value.length + " / 800"));
      f.addEventListener("submit", async (e) => {
        e.preventDefault();
        const okR = rating >= 1;
        NX.$("#fbRate-e").textContent = okR ? "" : "Choose a star rating.";
        const okT = NX.fieldErr(
          t,
          t.value.trim().length < 10 ? "Please write at least 10 characters." : "",
        );
        if (!okR || !okT) return;
        await NX.run(e.submitter, async () => {
          await NX.Api.addFeedback({
            kind: o.kind,
            refId: o.refId,
            targetId: o.targetId,
            bookedBy: o.bookedBy,
            rating,
            text: t.value,
            tags: NX.$$("input:checked", f).map((i) => i.value),
          });
          NX.dlg.close();
          NX.toast("Thank you — feedback submitted.");
          if (done) done();
        });
      });
    },
  };
})();
