/* NEXUS — workspace checkout. Wallet charges are demo-only; card checkout waits for a verified backend session. */
document.addEventListener("DOMContentLoaded", async () => {
  const NX = window.NX;
  const esc = NX.esc;
  const pg = NX.Portal.init({
    role: ["user", "company"],
    page: "{role}-bookings",
    title: NX.qs("pay") ? "Pay for your booking" : "Send booking request",
    sub: NX.qs("pay") ? "The owner approved your request. Pay the fees to confirm it." : "The owner approves first, then you pay. Nothing is charged now.",
    actions: "",
  });
  if (!pg) return;

  const user = NX.Auth.user();
  const paymentId = NX.qs("payment_id");
  if (paymentId) {
    try {
      const result = await NX.Api.paymentStatus(paymentId);
      const copy = {
        pending: ["Payment pending", "The payment provider has not confirmed this transaction yet. Your booking is not marked paid."],
        paid: ["Payment verified", "The server confirmed this payment. Refresh My Bookings to see the latest booking status."],
        failed: ["Payment failed", "The provider did not complete this payment. No booking is confirmed."],
        cancelled: ["Payment cancelled", "The payment was cancelled. No booking is confirmed."],
      }[result.status];
      pg.innerHTML = `<section class="panel card done-box" role="status"><h2>${copy[0]}</h2><p>${copy[1]}</p><p class="hint">Verified with the server · ${esc(result.paymentId)}</p><a class="btn btn-primary" href="${NX.page((user && user.role === "company" ? "company" : "user") + "-bookings")}">View my bookings</a></section>`;
    } catch (error) {
      pg.innerHTML = `<section class="panel card" role="alert"><h2>Payment status not verified</h2><p>${esc(error.message || "The server could not verify this payment.")}</p><p class="hint">A redirect alone does not confirm payment. Contact support before retrying.</p><a class="btn btn-ghost" href="${NX.page((user && user.role === "company" ? "company" : "user") + "-bookings")}">Back to bookings</a></section>`;
    }
    return;
  }

  const payId = NX.qs("pay");
  if (payId) {
    const home = NX.page((user && user.role === "company" ? "company" : "user") + "-bookings");
    const pstep = (n) => `<ol class="steps">${["Choose", "Request", "Pay", "Done"].map((t, i) => `<li class="${i < n ? "done" : i === n ? "now" : ""}"><span>${i < n ? "✓" : i + 1}</span>${t}</li>`).join("")}</ol>`;
    try {
      const b = await NX.Api.booking(payId);
      if (b.status === "confirmed" || b.status === "completed") { pg.innerHTML = `${pstep(4)}<section class="panel card done-box"><h2>Already paid</h2><p>This booking is confirmed.</p><a class="btn btn-primary" href="${home}">View my bookings</a></section>`; return; }
      if (b.status !== "approved") throw new Error(b.status === "pending" ? "The owner has not approved this request yet." : "This request is no longer available.");
      const isCo = user.role === "company";
      const wallet = isCo ? { balance: 0 } : await NX.Api.wallet();
      const passData = !isCo ? await NX.Api.pass().catch(() => null) : null;
      const myCoupons = passData
        ? passData.coupons.filter((c) => c.state === "unused" && (c.applies === "space" || c.applies === "any"))
            .concat([...passData.offers.member, ...passData.offers.everyone].filter((o) => o.state === "available" && o.code && (o.applies === "space" || o.applies === "any")).map((o) => ({ code: o.code, title: o.title })))
        : [];
      const billing = isCo ? await NX.Api.companyBilling() : null;
      const over = !!(billing && billing.budget && billing.monthSpend + b.fee > billing.budget);
      let applied = null;
      const total = () => (applied ? applied.fee : b.fee);
      const left = b.payBy ? Math.max(0, b.payBy - Date.now()) : 0;
      const hrs = Math.floor(left / 3600000), mins = Math.floor((left % 3600000) / 60000);
      pg.innerHTML = `${pstep(2)}<div class="g-main">
        <form class="stack" id="payForm" novalidate>
          ${b.payBy ? `<div class="banner" role="status">${NX.ic("clock")}<span>Approved by the owner. Pay within <b>${hrs}h ${mins}m</b> or the request expires.</span></div>` : ""}
          ${passData ? `<div class="panel card cpn-box"><div class="panel-h"><h3>${NX.ic("star")} Discount code</h3></div><div class="cpn-row"><input id="cpnCode" type="text" autocomplete="off" maxlength="24" placeholder="Enter a code, e.g. NEXUS10" aria-label="Discount code"><button class="btn btn-ghost" type="button" id="cpnApply">Apply</button></div><div class="cpn-msg" id="cpnMsg" role="status" aria-live="polite"></div>${myCoupons.length ? `<div class="cpn-chips">${myCoupons.map((c) => `<button type="button" class="cpn-chip" data-code="${esc(c.code)}"><b>${esc(c.code)}</b><small>${esc(c.title)}</small></button>`).join("")}</div>` : ""}</div>` : ""}
          <div class="panel card"><div class="panel-h"><h3>Payment method</h3></div><div class="pay-opts">
            ${isCo ? `<label class="pay"><input type="radio" name="pm" value="invoice" checked><span><b>Company invoice · month-end billing</b><small>Added to your company's open invoices</small></span></label>` : ""}
            ${!isCo ? `<label class="pay"><input type="radio" name="pm" value="wallet" checked><span><b>NEXUS wallet</b><small>Available ${NX.jod(wallet.balance)}</small></span></label>` : ""}
            <label class="pay payment-unavailable"><input type="radio" name="pm" value="card" disabled><span><b>Bank card · hosted checkout</b><small>Provider integration required · unavailable</small></span></label>
          </div>${!isCo ? `<div class="banner" id="lowBal" role="status" hidden><span>Your wallet balance is ${NX.jod(wallet.balance)}. <a href="${NX.page("user-wallet", { topup: 1 })}">Add funds</a></span></div>` : ""}
          ${over ? `<div class="banner" role="status">${NX.ic("alert")}<span>Paying takes this month's spend to ${NX.jod(billing.monthSpend + b.fee)}, above your monthly budget of ${NX.jod(billing.budget)}.</span></div>` : ""}
          <p class="hint">${isCo ? "Company accounts have no wallet. Confirmed bookings are added to your month-end invoice." : "Wallet activity is simulated sample data. No real funds are transferred."}</p></div>
          <label class="chk"><input type="checkbox" id="agree"> I accept the cancellation policy and terms.</label><div class="err" id="agree-e" role="alert"></div>
          <button class="btn btn-primary btn-lg" id="paySubmit" type="submit"><span>Pay</span> ${NX.jod(b.fee)}</button>
        </form>
        <aside class="stack"><div class="panel card"><div class="panel-h"><h3>Invoice</h3><span class="sts sts-approved">Approved</span></div>
          <div class="row"><span class="muted">Space</span><b>${esc(b.spaceName)}</b></div>
          <div class="row"><span class="muted">Date</span><b>${NX.fmtDate(b.date)}</b></div>
          <div class="row"><span class="muted">Base price</span><b>${NX.jod(b.baseFee)}</b></div>
          <div class="row"><span class="muted"><span>Service fee</span> (${b.rate}%)</span><b>${NX.jod(b.commission)}</b></div>
          ${b.servicesFee ? `<div class="row"><span class="muted">Extra services</span><b>${NX.jod(b.servicesFee)}</b></div>` : ""}
          <div class="row" id="discRow" hidden><span class="muted">Discount</span><b class="disc-val"></b></div>
          <div class="row"><span>Total fees</span><span class="total">${NX.jod(b.fee)}</span></div>
          ${passData && passData.rules && passData.rules.pointsPerJod ? `<div class="pts-note">${NX.ic("spark")}<span>You will earn <b>${Math.floor((b.baseFee || 0) * passData.rules.pointsPerJod)} NEXUS points</b> after your visit.</span></div>` : ""}
          <a class="link" href="${home}">← Back to my bookings</a></div></aside></div>`;
      const form = NX.$("#payForm", pg);
      const refresh = () => {
        NX.$(".total", pg).textContent = NX.jod(total());
        const row = NX.$("#discRow", pg); row.hidden = !applied;
        if (applied) NX.$(".disc-val", row).textContent = "− " + NX.jod(applied.discount) + " · " + applied.code;
        const low = !isCo && wallet.balance < total();
        const lb = NX.$("#lowBal", form); if (lb) lb.hidden = !low;
        const m = (NX.$('[name="pm"]:checked', form) || {}).value;
        NX.$("#paySubmit", form).disabled = m === "wallet" && low;
        NX.$("#paySubmit", form).innerHTML = m === "invoice" ? `<span>Confirm and add to company invoice</span> · ${NX.jod(total())}` : `<span>Pay</span> ${NX.jod(total())}`;
      };
      const applyCode = async (code) => {
        const msg = NX.$("#cpnMsg", form);
        if (!code) { applied = null; msg.textContent = ""; return refresh(); }
        try {
          const r = await NX.Api.passValidate(code, { kind: "space", spaceId: b.spaceId, amount: b.fee });
          if (!r.ok) { applied = null; msg.className = "cpn-msg bad"; msg.textContent = r.reason; }
          else { applied = r; msg.className = "cpn-msg ok"; msg.textContent = `${r.title} applied · you save ${NX.jod(r.discount)}`; }
        } catch (e) { applied = null; msg.className = "cpn-msg bad"; msg.textContent = e.message; }
        refresh();
      };
      NX.$("#cpnApply", form)?.addEventListener("click", () => applyCode(NX.$("#cpnCode", form).value.trim()));
      form.querySelectorAll(".cpn-chip").forEach((c) => c.addEventListener("click", () => { NX.$("#cpnCode", form).value = c.dataset.code; applyCode(c.dataset.code); }));
      form.addEventListener("change", refresh); refresh();
      form.addEventListener("submit", async (e) => {
        e.preventDefault();
        const agree = NX.$("#agree", form);
        NX.$("#agree-e", form).textContent = agree.checked ? "" : "Please accept to continue.";
        if (!agree.checked) return;
        const method = (NX.$('[name="pm"]:checked', form) || {}).value || "wallet";
        await NX.run(e.submitter || NX.$("#paySubmit", form), async () => {
          const r = await NX.Api.payBooking(payId, { method, coupon: applied ? applied.code : undefined });
          pg.innerHTML = `${pstep(4)}<section class="panel card done-box" role="status" style="padding:2.5rem 1.5rem"><span class="ok-ic">${NX.ic("check")}</span><h2>Payment complete · booking confirmed</h2>
            <p>${esc(r.spaceName)} · ${NX.fmtDate(r.date)}</p><div class="row"><span>${r.method === "invoice" ? "Added to company invoice" : "Fees paid from wallet"}</span><b>${NX.jod(r.fee)}</b></div>
            <div class="acts"><a class="btn btn-primary" href="${home}">View my bookings</a></div><p class="hint">Reference ${esc(r.id)}</p></section>`;
        }, "Processing payment…");
      });
    } catch (error) {
      pg.innerHTML = NX.empty("alert", "We can't take payment for this booking", error.message, `<a class="btn btn-primary" href="${home}">Back to my bookings</a>`);
    }
    return;
  }

  const spaceId = NX.qs("space");
  const desks = (NX.qs("desks") || "").split(",").filter(Boolean);
  const date = NX.qs("date") || NX.todayISO;
  const durationType = NX.qs("durationType") === "hourly" ? "hourly" : "daily";
  const startTime = NX.qs("startTime") || "";
  const endTime = NX.qs("endTime") || "";
  const unitType = ["private", "team"].includes(NX.qs("type")) ? NX.qs("type") : "desk";
  const people = Math.floor(Number(NX.qs("people"))) || 0;
  const services = (NX.qs("services") || "").split(",").filter(Boolean);
  const slot = { durationType, startTime, endTime, unitType, people, services };
  const typeParams = Object.assign(unitType === "desk" ? {} : { type: unitType, people }, services.length ? { services: services.join(",") } : {});
  const steps = (n) =>
    `<ol class="steps">${[unitType === "desk" ? "Choose desk" : "Choose room", "Review", "Send request", "Pay after approval"].map((s, i) => `<li class="${i < n ? "done" : i === n ? "now" : ""}"><span>${i < n ? "✓" : i + 1}</span>${s}</li>`).join("")}</ol>`;

  if (!spaceId || !desks.length) {
    pg.innerHTML = NX.empty("desk", "Nothing to request", "Choose your desks first.", `<a class="btn btn-primary" href="${NX.page("spaces")}">Browse spaces</a>`);
    return;
  }

  try {
    const quote = await NX.Api.quote(spaceId, desks, date, slot);
    const isCo = user.role === "company";
    const company = isCo ? await NX.Api.myCompany() : null;
    const blocked = company && company.status !== "approved";
    const billing = isCo ? await NX.Api.companyBilling() : null;
    const overBudget = billing && billing.budget && billing.monthSpend + quote.fee > billing.budget;
    const instant = quote.space.instant !== false;
    let submitting = false;
    const attemptStorageKey = `nexus-checkout:${user.email}:${spaceId}:${desks.join(",")}:${unitType}:${people}:${services.join("+")}:${date}:${durationType}:${startTime}:${endTime}`;
    let idempotencyKey = sessionStorage.getItem(attemptStorageKey);
    if (!idempotencyKey) {
      idempotencyKey = window.crypto?.randomUUID?.() || `checkout-${Date.now()}-${Math.random().toString(36).slice(2)}`;
      sessionStorage.setItem(attemptStorageKey, idempotencyKey);
    }

    pg.innerHTML = `${steps(2)}
      <div class="g-main">
        <form class="stack" id="payForm" novalidate>
          ${blocked ? `<div class="banner" role="alert">Your company account is waiting for admin approval, so booking is locked.</div>` : ""}
          ${company ? `<div class="panel card"><div class="panel-h"><h3>Who is this for?</h3></div><div class="field"><label class="sr" for="who">Team member</label><select id="who">${company.team.map((member) => `<option>${esc(member.name)}</option>`).join("")}</select></div></div>` : ""}
          <div class="panel card">
            <div class="panel-h"><h3>How it works</h3></div>
            <ol class="how">
              <li><span>1</span><div><b>Send your request</b><small>Nothing is charged now.</small></div></li>
              <li><span>2</span><div><b>${instant ? "Instant approval" : "The owner approves"}</b><small>${instant ? "This space approves requests automatically." : "You are notified as soon as they respond."}</small></div></li>
              <li><span>3</span><div><b>You pay the fees</b><small>Pay from My bookings to confirm your spot.</small></div></li>
            </ol>
            ${overBudget ? `<div class="banner" role="status">${NX.ic("alert")}<span>Once paid, this takes this month's spend to ${NX.jod(billing.monthSpend + quote.fee)}, above your monthly budget of ${NX.jod(billing.budget)}.</span></div>` : ""}
          </div>
          <label class="chk"><input type="checkbox" id="agree"> I accept the cancellation policy and terms.</label>
          <div class="err" id="agree-e" role="alert"></div>
          <button class="btn btn-primary btn-lg" id="paySubmit" type="submit"${blocked ? " disabled" : ""}><span>Send request</span> · ${NX.jod(quote.fee)} <span>fees due after approval</span></button>
        </form>
        <aside class="stack"><div class="panel card">
          <div class="panel-h"><h3>Request summary</h3><span class="sts sts-pending">JOD</span></div>
          <div class="row"><span class="muted">Space</span><b>${esc(quote.space.name)}</b></div>
          <div class="row"><span class="muted">Date</span><b>${NX.fmtDate(date, { weekday: "short", day: "numeric", month: "short", year: "numeric" })}</b></div>
          <div class="row"><span class="muted">Duration</span><b>${durationType === "hourly" ? `${esc(NX.fmtTime(startTime))}–${esc(NX.fmtTime(endTime))} · ${quote.durationHours} ${quote.durationHours === 1 ? "hour" : "hours"}` : "Full day"}</b></div>
          <div class="row"><span class="muted">Booking type</span><b>${esc(NX.UNIT_TYPES[quote.unitType].label)}</b></div>
          ${quote.unitType === "desk" ? `<div class="row"><span class="muted">Desks</span><b>${esc(desks.join(", "))}</b></div>` : `<div class="row"><span class="muted">Room</span><b>${esc(quote.desks[0].name)}</b></div><div class="row"><span class="muted">Capacity</span><b>${quote.people} of ${quote.capacity} people</b></div>`}
          ${quote.serviceLines.length ? `<div class="row"><span class="muted">Services</span><b>${quote.serviceLines.map((l) => esc(l.name) + (l.price ? " (" + NX.jod(l.price) + ")" : " (included)")).join(", ")}</b></div>` : ""}
          <div class="row"><span class="muted">Base price</span><b>${NX.jod(quote.baseFee)}</b></div>
          <div class="row"><span class="muted"><span>Service fee</span> (${quote.rate}%)</span><b>${NX.jod(quote.commission)}</b></div>
          ${quote.servicesFee ? `<div class="row"><span class="muted">Extra services</span><b>${NX.jod(quote.servicesFee)}</b></div>` : ""}
          <div class="row"><span>Total fees</span><span class="total">${NX.jod(quote.fee)}</span></div>
          <p class="hint"><span>A service fee is added to the base price only.</span> <span>Fees are paid after the owner approves.</span></p>
          <a class="link" href="${NX.page("booking-summary", { space: spaceId, desks: desks.join(","), date, durationType, ...typeParams, ...(durationType === "hourly" ? { startTime, endTime } : {}) })}">← Back to summary</a>
        </div></aside>
      </div>`;

    const form = NX.$("#payForm", pg);
    form.addEventListener("submit", async (event) => {
      event.preventDefault();
      if (submitting) return;
      const agree = NX.$("#agree", form);
      NX.$("#agree-e", form).textContent = agree.checked ? "" : "Please accept to continue.";
      if (!agree.checked || blocked) return;
      submitting = true;
      const submit = event.submitter || NX.$("#paySubmit", form);
      await NX.run(submit, async () => {
        const booking = await NX.Api.bookSpace({ spaceId, deskIds: desks, unitType, people, services, date, durationType, startTime, endTime, idempotencyKey, bookedBy: NX.$("#who", form)?.value });
        sessionStorage.removeItem(attemptStorageKey);
        const ok = booking.status === "approved";
        pg.innerHTML = `${steps(ok ? 3 : 2)}<section class="panel card done-box" role="status" style="padding:2.5rem 1.5rem">
          <span class="ok-ic">${NX.ic("check")}</span><h2>${ok ? "Request approved" : "Request sent"}</h2><p class="hint">${ok ? "This space approves instantly. Pay the fees to confirm your booking." : "Waiting for the owner's approval. You pay only after they approve. Nothing was charged."}</p>
          <p>${esc(booking.spaceName)} · ${NX.fmtDate(booking.date)} · ${booking.durationType === "hourly" ? `${esc(NX.fmtTime(booking.startTime))}–${esc(NX.fmtTime(booking.endTime))}` : "Full day"} · ${booking.unitType !== "desk" ? `${esc(NX.unitLabel(booking))} ${esc(booking.deskIds.join(", "))} · ${booking.people} of ${booking.capacity} people` : `desks ${esc(booking.deskIds.join(", "))}`}${booking.services && booking.services.length ? ` · + ${esc(NX.serviceNames(booking.services).join(", "))}` : ""}</p>
          <div class="row"><span>Base price</span><b>${NX.jod(booking.baseFee)}</b></div><div class="row"><span><span>Service fee</span> (${booking.rate}%)</span><b>${NX.jod(booking.commission)}</b></div>${booking.servicesFee ? `<div class="row"><span>Extra services</span><b>${NX.jod(booking.servicesFee)}</b></div>` : ""}<div class="row"><span>Total fees due after approval</span><b>${NX.jod(booking.fee)}</b></div>
          <div class="acts">${ok ? `<a class="btn btn-primary" href="${NX.page("checkout", { pay: booking.id })}"><span>Pay</span> ${NX.jod(booking.fee)} <span>now</span></a>` : ""}<a class="btn ${ok ? "btn-ghost" : "btn-primary"}" href="${NX.page(user.role + "-bookings")}">View my bookings</a></div><p class="hint">Reference ${esc(booking.id)}</p></section>`;
      }, "Sending request…");
      submitting = false;
    });
  } catch (error) {
    pg.innerHTML = NX.empty("alert", "We can't continue with this booking", error.message, `<a class="btn btn-primary" href="${NX.page("space", { id: spaceId })}">Back to space</a>`);
  }
});
