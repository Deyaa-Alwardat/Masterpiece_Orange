/* NEXUS — member: NEXUS Pass (points, rewards & discounts, bookings and activity in one place).
   Reads everything through NX.Api.pass(); the Pass never edits balances itself. */
document.addEventListener("DOMContentLoaded", async () => {
  const NX = window.NX, esc = NX.esc;
  const pg = NX.Portal.init({ role: "user", page: "user-pass", title: "NEXUS Pass", sub: "Your points, rewards, discounts and booking activity in one place." });
  if (!pg) return;
  const TABS = [["overview", "Overview", "grid"], ["bookings", "My bookings", "calendar"], ["points", "NEXUS points", "spark"], ["rewards", "Rewards & discounts", "star"], ["activity", "Activity", "clock"]];
  let tab = TABS.some((t) => t[0] === NX.qs("tab")) ? NX.qs("tab") : "overview";
  let bkFilter = "all";
  const T = (x) => (NX.i18n && NX.i18n.t ? NX.i18n.t(x) : x);
  const fmtAt = (ms) => new Intl.DateTimeFormat(NX.i18n && NX.i18n.rtl ? "ar" : "en-GB", { day: "numeric", month: "short", year: "numeric" }).format(new Date(ms));
  const fmtDay = (iso) => NX.fmtDate(iso, { day: "numeric", month: "short", year: "numeric" });
  const COLOR = { nexus: "#7C5CFF", owner: "#FFC24B", reward: "#FF5E9C", member: "#29D6F0" };
  const value = (o) => (o.type === "percent" ? o.value + "%" : NX.jod(o.value).replace(" JOD", ""));
  const unit = (o) => (o.type === "percent" ? "OFF" : "JOD OFF");
  const appliesText = { space: "Workspace bookings", consult: "Expert sessions", any: "Bookings & expert sessions" };
  const STS = { confirmed: "sts-ok", completed: "sts-ok", pending: "sts-pending", requested: "sts-pending", approved: "sts-ok", cancelled: "sts-bad", declined: "sts-bad" };

  const skeleton = () => (pg.innerHTML = `<div class="pass"><div class="ps-skel"></div><div class="ps-skel s2"></div></div>`);
  skeleton();
  let D;
  const load = async () => {
    try { D = await NX.Api.pass(); render(); }
    catch (e) { pg.innerHTML = `<div class="pass">${NX.empty("alert", "We couldn't load your Pass", e.message, `<button class="btn btn-primary" id="psRetry">Try again</button>`)}</div>`; NX.$("#psRetry", pg)?.addEventListener("click", () => { skeleton(); load(); }); }
  };

  /* ---------- pieces ---------- */
  const card = () => {
    const s = D.stats, nx = D.next, pct = nx ? Math.min(100, Math.round((s.balance / nx.pointsCost) * 100)) : 100;
    return `<section class="ps-hero" aria-label="Pass overview">
      <div class="ps-card" id="psCard"><div class="ps-shine"></div>
        <div class="ps-ctop"><span class="ps-brand"><img src="${NX.root || "../"}assets/favicon.svg" alt="" width="22" height="22" onerror="this.remove()">NEXUS <b>PASS</b></span><span class="ps-chip">${NX.ic("shield")} Member</span></div>
        <div class="ps-pts"><span class="ps-pts-n" data-count="${s.balance}">${s.balance}</span><span class="ps-pts-l">NEXUS points</span></div>
        <div class="ps-cbot"><div><small>Member</small><b>${esc(D.user.name)}</b></div><div><small>Completed bookings</small><b>${s.completed}</b></div></div>
      </div>
      <div class="ps-side">
        <div class="ps-next">${nx ? `<div class="ps-next-h"><span>${NX.ic("star")}</span><div><small>Next reward</small><b>${esc(T(nx.title))}</b></div><em>${nx.pointsCost - s.balance} ${T("pts to go")}</em></div>
          <div class="ps-bar" role="progressbar" aria-valuemin="0" aria-valuemax="${nx.pointsCost}" aria-valuenow="${Math.min(s.balance, nx.pointsCost)}"><i style="--w:${pct}%"></i></div><small class="ps-hint">${s.balance} / ${nx.pointsCost} ${T("points")}</small>`
          : `<div class="ps-next-h"><span>${NX.ic("check-c")}</span><div><small>Rewards</small><b>${D.offers.rewards.some((o) => o.state === "available") ? "You can redeem a reward now" : D.offers.rewards.length ? "Earn points to unlock rewards" : "No rewards are open right now"}</b></div></div>`}</div>
        <div class="ps-kpis">
          ${[["Available rewards", D.offers.rewards.filter((o) => o.state === "available").length, "star", "#FF5E9C"], ["Active coupons", D.coupons.filter((c) => c.state === "unused").length, "wallet", "#29D6F0"], ["Points earned", s.earned, "spark", "#FFC24B"], ["Points redeemed", s.redeemed, "check-c", "#7C5CFF"]].map((k) => `<div class="ps-k" style="--c:${k[3]}"><span>${NX.ic(k[2])}</span><b>${k[1]}</b><small>${k[0]}</small></div>`).join("")}
        </div>
      </div></section>`;
  };
  const tabsBar = () => `<div class="ps-tabs" role="tablist" aria-label="NEXUS Pass sections">${TABS.map((t) => `<button role="tab" type="button" class="${t[0] === tab ? "on" : ""}" aria-selected="${t[0] === tab}" data-tab="${t[0]}">${NX.ic(t[2])}<span>${t[1]}</span></button>`).join("")}</div>`;
  const offerCard = (o) => {
    const col = o.audience === "reward" ? COLOR.reward : o.providerType === "owner" ? COLOR.owner : o.audience === "member" ? COLOR.member : COLOR.nexus;
    const tags = [appliesText[o.applies], o.spaceId ? "One workspace" : "", o.minSpend ? "Min " + NX.jod(o.minSpend) : "", o.maxDiscount ? "Up to " + NX.jod(o.maxDiscount) : "", o.expires ? "Until " + fmtDay(o.expires) : "No expiry", o.perUser ? "Limit " + o.perUser + " per member" : ""].filter(Boolean);
    let act = "";
    if (o.state === "available" && o.audience === "reward") act = `<button class="btn btn-primary btn-sm" data-redeem="${o.id}">Redeem · ${o.pointsCost} pts</button>`;
    else if (o.state === "available") act = `<button class="ps-code" data-copy="${esc(o.code)}" title="Copy code">${NX.ic("clipboard")}<b>${esc(o.code)}</b></button><a class="link" href="${NX.page(o.applies === "consult" ? "experts" : "spaces")}">Use it ${NX.ic("arrow-r")}</a>`;
    else act = `<span class="ps-lock">${NX.ic(o.state === "locked" ? "lock" : "alert")}<span>${esc(o.state === "expired" ? "Expired on " + fmtDay(o.expires) : o.reason || "")}</span></span>`;
    const meta = [appliesText[o.applies], o.spaceId ? "One workspace" : "", o.maxDiscount ? "Up to " + NX.jod(o.maxDiscount) : "", o.expires ? "Until " + fmtDay(o.expires) : "No expiry"].filter(Boolean).map((t) => esc(T(t))).join(" · ");
    return `<article class="cp cp-${o.state}" style="--c:${col}"${o.perUser ? ` title="${esc("Limit " + o.perUser + " per member")}"` : ""}><div class="cp-top"><div class="cp-v"><b class="cp-val">${value(o)}</b><small>${unit(o)}</small></div><div class="cp-main"><span class="cp-prov">${o.audience === "reward" ? "Reward · " : o.audience === "member" ? "Members · " : ""}${esc(o.provider)}</span><h4>${esc(T(o.title))}</h4><p>${esc(T(o.desc))}</p></div></div><div class="cp-foot"><span class="cp-meta">${meta}</span><div class="cp-act">${act}</div></div></article>`;
  };
  const couponCard = (c) => `<article class="cp cp-${c.state === "unused" ? "available" : c.state}" style="--c:${COLOR.reward}"><div class="cp-top"><div class="cp-v"><b class="cp-val">${value(c)}</b><small>${unit(c)}</small></div><div class="cp-main"><span class="cp-prov">Your coupon</span><h4>${esc(T(c.title))}</h4><p>${esc(T(c.desc || ""))}</p></div></div><div class="cp-foot"><span class="cp-meta">${esc(T(appliesText[c.applies] || ""))} · ${esc(c.state === "used" ? "Used" : c.state === "expired" ? "Expired " + fmtDay(c.expires) : "Valid until " + fmtDay(c.expires))}</span><div class="cp-act">${c.state === "unused" ? `<button class="ps-code" data-copy="${esc(c.code)}" title="Copy code">${NX.ic("clipboard")}<b>${esc(c.code)}</b></button><a class="link" href="${NX.page("spaces")}">Use it ${NX.ic("arrow-r")}</a>` : `<span class="ps-lock">${NX.ic(c.state === "used" ? "check-c" : "alert")}<span>${c.state === "used" ? "Already used" : "Expired"}</span></span>`}</div></div></article>`;
  const section = (title, sub, body, empty) => `<section class="ps-sec"><div class="ps-sec-h"><h3>${title}</h3>${sub ? `<p>${sub}</p>` : ""}</div>${body || `<p class="ps-empty-s">${empty}</p>`}</section>`;
  const bookingRow = (b) => `<article class="ps-bk"><div class="ps-bk-ic">${NX.ic(b._k === "space" ? "building" : "users")}</div><div class="ps-bk-m"><b>${esc(b.title)}</b><small>${esc(b.provider || "")}</small><small>${esc(b.id)} · ${esc(b._k === "space" ? fmtDay(b.date) + (b.durationType === "hourly" ? " · " + NX.fmtTime(b.startTime) + "–" + NX.fmtTime(b.endTime) : "") : fmtDay(b.date) + " · " + b.time)}</small></div>
      <div class="ps-bk-r"><b>${NX.jod(b.fee)}</b>${b.discount ? `<small class="ps-disc">− ${NX.jod(b.discount)} · ${esc(b.couponCode || "")}</small>` : ""}<span class="sts ${STS[b.status] || "sts-pending"}">${esc(b.status)}</span>${b.pointsEarned ? `<small class="ps-pe">+${b.pointsEarned} pts</small>` : b.pointsReversed ? `<small class="ps-pr">pts reversed</small>` : b.group === "upcoming" ? `<small class="ps-pp">Points after completion</small>` : ""}</div></article>`;

  const panels = {
    overview: () => `<div class="ps-grid">
        ${section("Recent activity", "", D.activity.length ? `<ol class="ps-tl">${D.activity.slice(0, 5).map(actRow).join("")}</ol><button class="link" data-tab="activity">All activity ${NX.ic("arrow-r")}</button>` : "", emptyBlock("No activity yet", "Book a desk or an expert session to get started.", true))}
        ${section("Offers for you", "", [...D.offers.rewards.filter((o) => o.state === "available"), ...D.offers.member.filter((o) => o.state === "available"), ...D.offers.everyone.filter((o) => o.state === "available")].slice(0, 3).map(offerCard).join("") + `<button class="link" data-tab="rewards">All rewards &amp; discounts ${NX.ic("arrow-r")}</button>`, "No offers at the moment.")}
      </div>${howItWorks()}`,
    bookings: () => {
      const list = D.bookings.filter((b) => bkFilter === "all" || b.group === bkFilter);
      return `<div class="ps-filter" role="group" aria-label="Filter bookings">${[["all", "All"], ["upcoming", "Upcoming"], ["completed", "Completed"], ["cancelled", "Cancelled"]].map((f) => `<button type="button" class="${bkFilter === f[0] ? "on" : ""}" data-bk="${f[0]}">${f[1]} <b>${D.bookings.filter((b) => f[0] === "all" || b.group === f[0]).length}</b></button>`).join("")}</div>
        ${list.length ? `<div class="ps-bks">${list.map(bookingRow).join("")}</div>` : emptyBlock(bkFilter === "all" ? "No bookings yet" : "Nothing in this view", "Find a desk or meet an expert and your bookings will appear here.", true)}`;
    },
    points: () => {
      const s = D.stats;
      return `<div class="ps-pstats">${[["Available", s.balance, "#7C5CFF"], ["Earned", s.earned, "#34D6A0"], ["Redeemed", s.redeemed, "#FF5E9C"], ["Reversed", s.reversed, "#FFC24B"]].map((k) => `<div style="--c:${k[2]}"><b>${k[1]}</b><small>${k[0]}</small></div>`).join("")}</div>
        <div class="ps-grid">${section("Points history", "Newest first", D.ledger.length ? `<ol class="ps-led">${D.ledger.map((x) => `<li class="${x.points > 0 ? "up" : "down"}"><span class="ps-led-p">${x.points > 0 ? "+" : "−"}${Math.abs(x.points)}</span><div><b>${esc(x.note)}</b><small>${fmtAt(x.at)} · ${esc(x.ref)}</small></div></li>`).join("")}</ol>` : "", emptyBlock("No points yet", "Points are added after a booking or session is completed and paid.", true))}
        ${rules()}</div>`;
    },
    rewards: () => `${section("Redeem with points", "Spend points on a single-use coupon. Redeeming deducts the points right away.", `<div class="cp-list">${D.offers.rewards.map(offerCard).join("")}</div>`, "No rewards are available right now.")}
      ${section("My coupons", "Coupons you redeemed. Enter the code at checkout.", D.coupons.length ? `<div class="cp-list">${D.coupons.map(couponCard).join("")}</div>` : "", "You haven't redeemed a reward yet.")}
      ${section("For everyone", "Public codes — type one at checkout.", D.offers.everyone.length ? `<div class="cp-list">${D.offers.everyone.map(offerCard).join("")}</div>` : "", "No public offers right now.")}
      ${section("For members", "Unlocked by your completed bookings.", D.offers.member.length ? `<div class="cp-list">${D.offers.member.map(offerCard).join("")}</div>` : "", "No member offers right now.")}
      ${D.offers.unavailable.length ? section("Expired or unavailable", "Kept here for reference. These can't be used.", `<div class="cp-list">${D.offers.unavailable.map(offerCard).join("")}</div>`) : ""}`,
    activity: () => D.activity.length ? `<ol class="ps-tl big">${D.activity.map(actRow).join("")}</ol>` : emptyBlock("No activity yet", "Everything you book, earn and redeem will show up here.", true),
  };
  function actRow(a) { return `<li class="ps-ev ${a.type}"><span>${NX.ic(a.icon)}</span><div><b>${esc(a.title)}</b><small>${fmtAt(a.at)}${a.ref ? " · " + esc(a.ref) : ""}</small></div></li>`; }
  function emptyBlock(title, text, withActions) { return `<div class="ps-empty"><span>${NX.ic("star")}</span><h4>${title}</h4><p>${text}</p>${withActions ? `<div class="ps-empty-a"><a class="btn btn-primary btn-sm" href="${NX.page("spaces")}">Browse spaces</a><a class="btn btn-ghost btn-sm" href="${NX.page("experts")}">Find an expert</a></div>` : ""}</div>`; }
  function rules() {
    const r = D.rules || {};
    return `<aside class="ps-rules"><h3>How points work</h3><ul>
      <li>${NX.ic("check-c")}<span>You earn <b>${r.pointsPerJod} points</b> for every 1 JOD of the base price, once a booking or session is <b>completed and paid</b>.</span></li>
      <li>${NX.ic("check-c")}<span>Pending, cancelled, declined, refunded or unpaid items earn nothing.</span></li>
      <li>${NX.ic("check-c")}<span>If a rewarded booking is later cancelled or refunded, its points are reversed once.</span></li>
      <li>${NX.ic("check-c")}<span>Each booking pays points only once. Rescheduling never pays again.</span></li>
      <li>${NX.ic("check-c")}<span>A coupon returns to you only if the booking is refunded. Late cancellations keep it used.</span></li>
      <li>${NX.ic("alert")}<span>This runs in your browser. A live platform must verify points and coupons on a server.</span></li></ul></aside>`;
  }
  const howItWorks = () => `<section class="ps-how">${[["calendar", "Book", "Reserve a desk or an expert session."], ["check-c", "Complete", "Points arrive when it is completed and paid."], ["star", "Redeem", "Turn points into a single-use coupon."], ["wallet", "Save", "Enter the code at checkout."]].map((x, i) => `<div><span>${NX.ic(x[0])}</span><b>${i + 1}. ${x[1]}</b><small>${x[2]}</small></div>`).join("")}</section>`;

  /* every code the member can type at checkout, always visible under the card */
  const codesStrip = () => {
    const list = [
      ...D.coupons.filter((c) => c.state === "unused").map((c) => ({ code: c.code, label: value(c) + " " + unit(c).toLowerCase() + " · your coupon" })),
      ...[...D.offers.member, ...D.offers.everyone].filter((o) => o.state === "available" && o.code).map((o) => ({ code: o.code, label: value(o) + " " + unit(o).toLowerCase() })),
    ];
    if (!list.length) return "";
    return `<section class="ps-codes" aria-label="Your discount codes"><div class="ps-codes-h">${NX.ic("wallet")}<div><b>Your discount codes</b><small>Tap a code to copy it, then paste it at checkout.</small></div></div><div class="ps-codes-l">${list.map((c) => `<button type="button" class="ps-chipcode" data-copy="${esc(c.code)}" title="Copy code"><b>${esc(c.code)}</b><small>${esc(c.label)}</small>${NX.ic("clipboard")}</button>`).join("")}</div></section>`;
  };
  const render = () => {
    pg.innerHTML = `<div class="pass">${card()}${codesStrip()}${tabsBar()}<div class="ps-panel" role="tabpanel">${panels[tab]()}</div></div>`;
    tiltAndCount();
    if (NX.i18n && NX.i18n.walk) NX.i18n.walk(pg);
  };
  function tiltAndCount() {
    const n = NX.$(".ps-pts-n", pg);
    if (n && !NX.reduced) { const to = Number(n.dataset.count) || 0, t0 = performance.now(); const step = (t) => { const k = Math.min(1, (t - t0) / 900); n.textContent = Math.round(to * (1 - Math.pow(1 - k, 3))); if (k < 1) requestAnimationFrame(step); }; requestAnimationFrame(step); }
    const c = NX.$("#psCard", pg);
    if (c && !NX.reduced) {
      c.addEventListener("pointermove", (e) => { const r = c.getBoundingClientRect(), x = (e.clientX - r.left) / r.width - 0.5, y = (e.clientY - r.top) / r.height - 0.5; c.style.transform = `perspective(900px) rotateY(${x * 10}deg) rotateX(${-y * 8}deg)`; c.style.setProperty("--sx", x * 100 + 50 + "%"); });
      c.addEventListener("pointerleave", () => { c.style.transform = ""; });
    }
  }

  pg.addEventListener("click", async (e) => {
    const t = e.target.closest("[data-tab]");
    if (t) { tab = t.dataset.tab; history.replaceState(null, "", "?tab=" + tab); render(); return; }
    const f = e.target.closest("[data-bk]");
    if (f) { bkFilter = f.dataset.bk; render(); return; }
    const cp = e.target.closest("[data-copy]");
    if (cp) { try { await navigator.clipboard.writeText(cp.dataset.copy); NX.toast("Code copied"); } catch (er) { NX.toast("Select the code and copy it: " + cp.dataset.copy); } return; }
    const r = e.target.closest("[data-redeem]");
    if (r) {
      const o = [...D.offers.rewards].find((x) => x.id === r.dataset.redeem);
      if (!o) return;
      NX.dlg.open(`${NX.dlg.head("Redeem this reward?", esc(T(o.title)))}<div class="dlg-b"><div class="panel card"><div class="row"><span>Cost</span><b>${o.pointsCost} points</b></div><div class="row"><span>Your balance</span><b>${D.stats.balance} points</b></div><div class="row"><span>Balance after</span><b>${D.stats.balance - o.pointsCost} points</b></div></div><p class="hint">You get a single-use coupon. Points are deducted now and are returned only if the redemption fails.</p><div class="acts"><button class="btn btn-primary" id="psConfirm">Redeem for ${o.pointsCost} pts</button><button class="btn btn-ghost" data-close>Cancel</button></div></div>`);
      NX.$("#psConfirm").addEventListener("click", async (ev) => {
        await NX.run(ev.currentTarget, async () => {
          try { const cp2 = await NX.Api.passRedeem(o.id); NX.dlg.close(); NX.toast("Reward redeemed · code " + cp2.code); if (NX.confetti) NX.confetti(innerWidth / 2, innerHeight / 3); tab = "rewards"; await load(); }
          catch (er) { NX.dlg.close(); NX.toast(er.message, true); await load(); }
        }, "Redeeming…");
      });
    }
  });
  await load();
});
