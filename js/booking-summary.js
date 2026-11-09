/* NEXUS — booking summary: review stage before checkout (?space=&desks=&date=) or booking detail (?id=) */
document.addEventListener("DOMContentLoaded", async () => {
  const NX = window.NX;
  const esc = NX.esc;
  const id = NX.qs("id");
  const pg = NX.Portal.init({
    role: ["user", "company"],
    page: "{role}-bookings",
    title: id ? "Booking details" : "Booking summary",
    sub: id
      ? "Everything about this reservation."
      : "Step 1 of 2 — review your request. You pay after the owner approves.",
    actions: `<button class="btn btn-ghost" id="backBtn" type="button">${NX.ic("arrow-l")}<span>Back</span></button>`,
  });
  if (!pg) return;
  const role = NX.Auth.role();
  NX.$("#backBtn").addEventListener("click", () =>
    history.length > 1 ? history.back() : (location.href = NX.page(role + "-bookings")),
  );

  const steps = (n) =>
    `<ol class="steps" aria-label="Booking steps">${[["private", "team"].includes(NX.qs("type")) ? "Choose room" : "Choose desk", "Review", "Send request", "Pay after approval"].map((s, i) => `<li class="${i < n ? "done" : i === n ? "now" : ""}"><span>${i < n ? "✓" : i + 1}</span>${s}</li>`).join("")}</ol>`;

  try {
    if (id) await detail(id);
    else await review();
  } catch (e) {
    pg.innerHTML = NX.errorBox(e.message);
  }

  /* ---------- review ---------- */
  async function review() {
    const spaceId = NX.qs("space");
    const desks = (NX.qs("desks") || "").split(",").filter(Boolean);
    const date = NX.qs("date") || NX.todayISO;
    const durationType = NX.qs("durationType") === "hourly" ? "hourly" : "daily";
    const startTime = NX.qs("startTime") || "";
    const endTime = NX.qs("endTime") || "";
    const unitType = ["private", "team"].includes(NX.qs("type")) ? NX.qs("type") : "desk";
    const people = Math.floor(Number(NX.qs("people"))) || 0;
    const slot = { durationType, startTime, endTime, unitType, people, services: (NX.qs("services") || "").split(",").filter(Boolean) };
    const services = (NX.qs("services") || "").split(",").filter(Boolean);
    const typeParams = Object.assign(unitType === "desk" ? {} : { type: unitType, people }, services.length ? { services: services.join(",") } : {});
    if (!spaceId || !desks.length) {
      pg.innerHTML = NX.empty(
        "desk",
        unitType === "desk" ? "No desks selected" : "No room selected",
        "Choose a space and pick your desk or room first.",
        `<a class="btn btn-primary" href="${NX.page("spaces")}">Browse spaces</a>`,
      );
      return;
    }
    let q;
    try {
      q = await NX.Api.quote(spaceId, desks, date, slot);
    } catch (e) {
      pg.innerHTML = NX.empty(
        "alert",
        "We can't prepare this booking",
        e.message,
            `<a class="btn btn-primary" href="${NX.page("space", { id: spaceId, date, durationType, ...typeParams, ...(durationType === "hourly" ? { startTime, endTime } : {}) })}">Back to space</a>`,
      );
      return;
    }
    const taken = q.desks.filter((d) => d.busy || d.blocked);
    const cfg = await NX.Api.publicSettings();
    pg.innerHTML = `${steps(1)}
      <div class="g-main">
        <div class="stack">
          <div class="panel card">
            <div class="panel-h"><h2>${esc(q.space.name)}</h2><a class="link" href="${NX.page("space", { id: q.space.id, date, zone: q.desks[0]?.zone, durationType, ...typeParams, ...(durationType === "hourly" ? { startTime, endTime } : {}) })}">${unitType === "desk" ? "Change desks" : "Change room"}</a></div>
            <div class="row"><span class="muted">Location</span><b>${esc(q.space.area)}, ${esc(q.space.city)}</b></div>
            <div class="row"><span class="muted">Date</span><b>${NX.fmtDate(date)}</b></div>
            <div class="row"><span class="muted">Booking length</span><b>${durationType === "hourly" ? `${esc(NX.fmtTime(startTime))}–${esc(NX.fmtTime(endTime))} · ${q.durationHours} ${q.durationHours === 1 ? "hour" : "hours"}` : "Full day"}</b></div>
            <div class="row"><span class="muted">Hours</span><b>${esc(q.space.hours.replace(/\b\d{1,2}:\d{2}\b/g, (time) => NX.fmtTime(time)))}</b></div>
            <div class="row"><span class="muted">Booking type</span><b>${esc(NX.UNIT_TYPES[q.unitType].label)}</b></div>
            ${q.unitType === "desk" ? `<div class="row"><span class="muted">Desks</span><b>${q.desks.map((d) => esc(d.id) + " (" + d.zone + ")").join(", ")}</b></div>` : `<div class="row"><span class="muted">Room</span><b>${esc(q.desks[0].name)}</b></div><div class="row"><span class="muted">Capacity</span><b>${q.people} of ${q.capacity} people</b></div>`}
            ${q.serviceLines.length ? `<div class="row"><span class="muted">Services</span><b>${q.serviceLines.map((l) => esc(l.name) + (l.price ? " (" + NX.jod(l.price) + ")" : " (included)")).join(", ")}</b></div>` : ""}
            <div class="row"><span class="muted">Confirmation</span><b>${q.instant ? "Instant" : "Needs owner approval"}</b></div>
          </div>
          ${taken.length ? `<div class="banner">${NX.ic("alert")}<span>${q.unitType === "desk" ? "Desk " + taken.map((d) => esc(d.id)).join(", ") : esc(taken[0].name)} is no longer available for this time. Go back and pick another.</span></div>` : ""}
          ${q.instant ? "" : `<div class="banner info">${NX.ic("clock")}<span>This space reviews each booking. You are charged now and refunded automatically if the owner declines.</span></div>`}
          <div class="panel card"><div class="panel-h"><h3>Cancellation policy</h3></div>
            <p class="muted">Cancel for free up to ${cfg.cancelHours} hours before the booking. Inside the last ${cfg.cancelHours} hours, or if you do not show up, 50% is kept and 50% is refunded. If the owner declines or cancels, you are always refunded in full.</p></div>
        </div>
        <aside class="stack">
          <div class="panel card">
            <div class="panel-h"><h3>Price</h3></div>
            <div class="row"><span class="muted">Base price</span><b>${NX.jod(q.baseFee)}</b></div>
            <div class="row"><span class="muted">Service fee (${q.rate}%)</span><b>${NX.jod(q.commission)}</b></div>
            ${q.servicesFee ? `<div class="row"><span class="muted">Services (no service fee)</span><b>${NX.jod(q.servicesFee)}</b></div>` : ""}
            <div class="row"><span>Total</span><span class="total">${NX.jod(q.fee)}</span></div>
            <a class="btn btn-primary btn-lg btn-block${taken.length ? " disabled" : ""}" ${taken.length ? 'aria-disabled="true"' : ""} href="${taken.length ? "#" : NX.page("checkout", { space: spaceId, desks: desks.join(","), date, durationType, ...typeParams, ...(durationType === "hourly" ? { startTime, endTime } : {}) })}">Continue to request ${NX.ic("arrow-r")}</a>
            <p class="hint" style="margin-top:.8rem">Nothing is charged until the owner approves your request.</p>
          </div>
        </aside>
      </div>`;
  }

  /* ---------- detail ---------- */
  async function detail(bid) {
    const b = await NX.Api.booking(bid);
    const reviews = await NX.Api.pendingReviews();
    const canReview = reviews.some((r) => r.refId === b.id);
    const canCancel = ["confirmed", "pending", "approved"].includes(b.status);
    const stage = { pending: 1, approved: 2, confirmed: 3, completed: 4, cancelled: -1 }[b.status];
    const tl =
      b.status === "cancelled"
        ? `<div class="banner">${NX.ic("alert")}<span>This booking was cancelled${b.cancelledBy ? " by the " + (b.cancelledBy === "owner" ? "space owner" : "member") : ""}${b.refunded ? " and refunded." : b.voided ? " and the invoice was voided." : b.method === "invoice" ? ". It stays on the invoice because it was inside the late-cancellation window." : "."}</span></div>`
        : `<ol class="steps">${["Request sent", "Owner approval", "Payment", "Confirmed", "Completed"]
            .map((s, i) => {
              const n = { pending: 1, approved: 2, confirmed: 3, completed: 5 }[b.status];
              return `<li class="${i < n ? "done" : i === n ? "now" : ""}"><span>${i < n ? "✓" : i + 1}</span>${s}</li>`;
            })
            .join("")}</ol>`;
    pg.innerHTML = `
      ${tl}
      <div class="g-main">
        <div class="stack">
          <div class="panel card">
            <div class="panel-h"><h2>${esc(b.spaceName)}</h2>${NX.status(b.status)}</div>
            <div class="row"><span class="muted">Booking ID</span><b>${esc(b.id)}</b></div>
            <div class="row"><span class="muted">Date</span><b>${NX.fmtDate(b.date)}</b></div>
            ${b.durationType === "hourly" ? `<div class="row"><span class="muted">Time</span><b>${esc(NX.fmtTime(b.startTime))}–${esc(NX.fmtTime(b.endTime))} (${b.durationHours} ${b.durationHours === 1 ? "hour" : "hours"})</b></div>` : `<div class="row"><span class="muted">Booking length</span><b>Full day</b></div>`}
            <div class="row"><span class="muted">Booking type</span><b>${esc(NX.unitLabel(b))}</b></div>
            ${b.unitType && b.unitType !== "desk" ? `<div class="row"><span class="muted">Room</span><b>${esc(b.deskIds.join(", "))}</b></div><div class="row"><span class="muted">People / capacity</span><b>${b.people} of ${b.capacity}</b></div>` : `<div class="row"><span class="muted">Desks</span><b>${esc(b.deskIds.map((deskId) => b.deskZones?.[deskId] ? `${deskId} (${b.deskZones[deskId]})` : deskId).join(", "))}</b></div>`}
            <div class="row"><span class="muted">Location</span><b>${esc(b.spaceArea)}, ${esc(b.spaceCity)}</b></div>
            ${b.services && b.services.length ? `<div class="row"><span class="muted">Services</span><b>${esc(NX.serviceNames(b.services).join(", "))}</b></div>` : ""}
            ${b.bookedBy ? `<div class="row"><span class="muted">Booked for</span><b>${esc(b.bookedBy)}</b></div>` : ""}
            <div class="row"><span class="muted">Fees paid with</span><b>${!b.method ? "Not paid yet" : b.method === "wallet" ? "NEXUS wallet" : b.method === "invoice" ? "Company invoice (month-end)" : "Legacy simulated card payment"}</b></div>
            ${Number.isFinite(b.baseFee) ? `<div class="row"><span class="muted">Base price</span><b>${NX.jod(b.baseFee)}</b></div><div class="row"><span class="muted">Service fee (${b.rate}%)</span><b>${NX.jod(b.commission || b.cut)}</b></div>` : ""}
            ${b.servicesFee ? `<div class="row"><span class="muted">Services</span><b>${NX.jod(b.servicesFee)}</b></div>` : ""}
            <div class="row"><span>Total fees</span><span class="total">${NX.jod(b.fee)}</span></div>
          </div>
        </div>
        <aside class="stack">
          <div class="panel card"><div class="panel-h"><h3>Actions</h3></div>
            <div class="stack">
              <a class="btn btn-ghost btn-block" href="${NX.page("space", { id: b.spaceId, date: b.date, durationType: b.durationType || "daily", ...(b.durationType === "hourly" ? { startTime: b.startTime, endTime: b.endTime } : {}) })}">${NX.ic("building")}<span>View space</span></a>
              ${b.status !== "cancelled" ? `<button class="btn btn-ghost btn-block" id="ics" type="button">${NX.ic("calendar")}<span>Add to calendar</span></button>` : ""}
              ${b.status === "approved" ? `<a class="btn btn-primary btn-block btn-pulse" href="${NX.page("checkout", { pay: b.id })}"><span>Pay</span> ${NX.jod(b.fee)} <span>now</span></a>` : ""}
              ${["confirmed", "completed"].includes(b.status) || b.paymentStatus === "paid" ? `<button class="btn btn-ghost btn-block" id="inv" type="button">${NX.ic("receipt")}<span>View invoice</span></button>` : ""}
              ${b.ownerEmail ? `<a class="btn btn-ghost btn-block" href="${NX.page(role + "-messages", { to: b.ownerEmail, subject: "Booking " + b.id })}">${NX.ic("inbox")}<span>Message the owner</span></a>` : ""}
              ${["confirmed"].includes(b.status) && b.date <= NX.todayISO ? `<a class="btn btn-ghost btn-block" href="${NX.page("services")}">${NX.ic("zap")}<span>Request a desk service</span></a>` : ""}
              ${canReview ? `<button class="btn btn-primary btn-block" id="rev" type="button">${NX.ic("star")}<span>Leave feedback</span></button>` : ""}
              ${canCancel ? `<button class="btn btn-danger btn-block" id="cx" type="button">Cancel booking</button>` : ""}
            </div></div>
        </aside>
      </div>`;
    const on = (sel, fn) => {
      const el = NX.$(sel, pg);
      if (el) el.addEventListener("click", fn);
    };
    on("#ics", () =>
      NX.downloadICS({
        title: "NEXUS " + NX.unitLabel(b).toLowerCase() + " · " + b.spaceName,
        date: b.date,
        startTime: b.startTime,
        endTime: b.endTime,
        durationType: b.durationType,
        location: b.spaceArea + ", " + b.spaceCity,
        desc: (b.unitType && b.unitType !== "desk" ? "Room: " : "Desks: ") + b.deskIds.join(", ") + (b.durationType === "hourly" ? " · " + NX.fmtTime(b.startTime) + "–" + NX.fmtTime(b.endTime) : " · Full day") + (b.services && b.services.length ? " · Services: " + NX.serviceNames(b.services).join(", ") : ""),
      }),
    );
    on("#inv", () => NX.openInvoice(b.id));
    on("#rev", () =>
      NX.Feedback.open(
        {
          kind: "space",
          refId: b.id,
          targetId: b.spaceId,
          title: b.spaceName,
          bookedBy: b.bookedBy,
        },
        () => location.reload(),
      ),
    );
    on("#cx", async (e) => {
      const cfg = await NX.Api.publicSettings();
      const refund =
        b.status === "pending" || (new Date(b.date + "T09:00:00").getTime() - Date.now()) / 3600000 > cfg.cancelHours;
      if (
        !(await NX.confirm(
          "Cancel this booking?",
          ["pending", "approved"].includes(b.status)
            ? "Nothing has been paid for this request, so there is no charge. The request is withdrawn."
            : refund
            ? "You will be refunded " + NX.jod(b.fee) + "."
            : "This is inside the " + cfg.cancelHours + "-hour window: 50% (" + NX.jod(b.fee / 2) + ") is kept and 50% is refunded.",
          "Cancel booking",
          true,
        ))
      )
        return;
      await NX.run(e.currentTarget, async () => {
        await NX.Api.cancelBooking(b.id);
        NX.toast("Booking cancelled.");
        location.reload();
      });
    });
  }
});
