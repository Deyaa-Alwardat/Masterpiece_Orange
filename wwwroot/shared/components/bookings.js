/* NEXUS — shared component: member/company bookings list (desk bookings + expert sessions).
   NX.BookingsView.mount(root, { company: true|false }) — needs account.js (feedback) and wallet.js (invoice). */
(function () {
  "use strict";
  const NX = window.NX;
  const esc = NX.esc;

  NX.BookingsView = {
    async mount(root, o) {
      o = o || {};
      let tab = NX.qs("tab") === "sessions" ? "sessions" : "spaces";
      let status = "";
      let q = "";
      let data = null;
      let bookingGroup = "upcoming";

      async function load() {
        const [bookingsResult, consultsResult, reviewsResult] = await Promise.allSettled([
          NX.Api.bookings(),
          NX.Api.consults(),
          NX.Api.pendingReviews(),
        ]);
        if (bookingsResult.status === "rejected") throw bookingsResult.reason;
        data = {
          bookings: bookingsResult.value,
          consults: consultsResult.status === "fulfilled" ? consultsResult.value : [],
          reviewIds: reviewsResult.status === "fulfilled" ? reviewsResult.value.map((r) => r.refId) : [],
          sessionsError:
            consultsResult.status === "rejected"
              ? consultsResult.reason
              : reviewsResult.status === "rejected"
                ? reviewsResult.reason
                : null,
        };
        draw();
      }

      function draw() {
        const B = data.bookings,
          C = data.consults;
        const bookingGroups = {
          upcoming: B.filter(
            (booking) =>
              booking.status !== "cancelled" &&
              booking.status !== "completed" &&
              booking.date >= NX.todayISO,
          ),
          past: B.filter(
            (booking) =>
              booking.status !== "cancelled" &&
              (booking.status === "completed" || booking.date < NX.todayISO),
          ),
          cancelled: B.filter((booking) => booking.status === "cancelled"),
        };
        const visibleBookings = o.company ? B : bookingGroups[bookingGroup];
        const sourceList = tab === "spaces" ? visibleBookings : C;
        const list = sourceList.filter((x) => {
          const hay =
            tab === "spaces"
              ? [
                  x.spaceName,
                  x.spaceArea,
                  x.spaceCity,
                  (x.deskIds || []).join(" "),
                  x.bookedBy,
                  x.id,
                ].join(" ")
              : x.expertName + " " + x.bookedBy + " " + x.topic + " " + x.id;
          return (!status || x.status === status) && (!q || hay.toLowerCase().includes(q));
        });
        const statuses =
          tab === "spaces"
            ? ["pending", "approved", "confirmed", "completed", "cancelled"]
            : ["requested", "approved", "confirmed", "completed", "declined", "cancelled"];
        root.innerHTML = `
          <div class="tabs" role="tablist">
            <button class="tab" role="tab" data-tab="spaces" aria-selected="${tab === "spaces"}">${NX.ic("desk")} Space bookings <span class="n">${B.length}</span></button>
            <button class="tab" role="tab" data-tab="sessions" aria-selected="${tab === "sessions"}">${NX.ic("briefcase")} Expert sessions <span class="n">${C.length}</span></button>
          </div>
          ${!o.company && tab === "spaces" ? `<nav class="booking-groups" aria-label="Filter desk bookings">
            ${[
              ["upcoming", "Upcoming"],
              ["past", "Past"],
              ["cancelled", "Cancelled"],
            ]
              .map(
                ([key, label]) =>
                  `<button class="booking-group" type="button" data-booking-group="${key}" aria-pressed="${bookingGroup === key}">${label}<span>${bookingGroups[key].length}</span></button>`,
              )
              .join("")}
          </nav>` : ""}
          ${data.sessionsError ? `<div class="banner" role="status">${NX.ic("alert")}<span>Some related booking details could not be loaded. Your desk bookings are still available. ${esc(data.sessionsError.message || "Please try again later.")}</span></div>` : ""}
          <div class="toolbar">
            <div class="grow"><label class="sr" for="bvQ">Search</label>${NX.ic("search")}<input id="bvQ" type="search" placeholder="Search by name, person or ID…" value="${esc(q)}"></div>
            <label class="sr" for="bvS">Status</label>
            <select id="bvS"><option value="">All statuses</option>${statuses.map((s) => `<option value="${s}"${s === status ? " selected" : ""}>${{ requested: "Awaiting approval", pending: "Awaiting approval", approved: "Approved · awaiting payment", confirmed: "Paid & confirmed" }[s] || s[0].toUpperCase() + s.slice(1)}</option>`).join("")}</select>
            <button class="btn btn-ghost" id="bvCsv" type="button">${NX.ic("download")}<span>Export CSV</span></button>
          </div>
          <div class="panel card">${list.length ? (tab === "spaces" ? spaceTable(list) : sessionTable(list)) : empty(list, bookingGroups)}</div>`;
        NX.$$(".tab", root).forEach((b) =>
          b.addEventListener("click", () => {
            tab = b.dataset.tab;
            status = "";
            draw();
          }),
        );
        NX.$$("[data-booking-group]", root).forEach((b) =>
          b.addEventListener("click", () => {
            bookingGroup = b.dataset.bookingGroup;
            status = "";
            draw();
          }),
        );
        NX.$("#bvQ", root).addEventListener("input", (e) => {
          q = e.target.value.trim().toLowerCase();
          draw();
          const i = NX.$("#bvQ", root);
          i.focus();
          i.setSelectionRange(q.length, q.length);
        });
        NX.$("#bvS", root).addEventListener("change", (e) => {
          status = e.target.value;
          draw();
        });
        NX.$("#bvCsv", root).addEventListener("click", () => exportCsv(list));
        bind();
      }

      const empty = (list, bookingGroups) => {
        if (tab === "sessions" && data.sessionsError)
          return NX.empty(
            "briefcase",
            "Expert sessions are unavailable",
            "We couldn't load your expert-session data. Please try again later.",
          );
        if (tab === "spaces" && !o.company && bookingGroup && !data.bookings.length)
          return NX.empty(
            "desk",
            "No desk bookings yet",
            "Pick a space and reserve your first desk.",
            `<a class="btn btn-primary" href="${NX.page("spaces")}">Browse spaces</a>`,
          );
        if (
          tab === "spaces" &&
          !o.company &&
          !status &&
          !q &&
          bookingGroups[bookingGroup].length === 0
        ) {
          const labels = { upcoming: "upcoming", past: "past", cancelled: "cancelled" };
          return NX.empty(
            "desk",
            `No ${labels[bookingGroup]} bookings`,
            bookingGroup === "upcoming"
              ? "Your next desk reservation will appear here."
              : bookingGroup === "past"
                ? "Completed and previous desk reservations will appear here."
                : "Bookings you cancel will appear here.",
            bookingGroup === "upcoming"
              ? `<a class="btn btn-primary" href="${NX.page("spaces")}">Browse spaces</a>`
              : "",
          );
        }
        return list.length === 0 &&
          (tab === "spaces" ? data.bookings.length === 0 : data.consults.length === 0)
          ? NX.empty(
              tab === "spaces" ? "desk" : "briefcase",
              tab === "spaces" ? "No desk bookings yet" : "No expert sessions yet",
              tab === "spaces"
                ? "Pick a space and reserve your first desk."
                : "Describe your problem and book an expert.",
              `<a class="btn btn-primary" href="${tab === "spaces" ? NX.page(o.company ? "company-booking" : "spaces") : NX.page(o.company ? "company-booking" : "experts")}">${tab === "spaces" ? "Book a desk" : "Find an expert"}</a>`,
            )
          : NX.empty(
              "filter",
              "Nothing matches your filters",
              "Clear the search or choose another status.",
            );
      };

      function spaceTable(list) {
        return `<div class="tbl-wrap"><table class="tbl"><thead><tr><th>Booking</th><th>Date</th>${o.company ? "<th>Booked for</th>" : ""}<th>Booked</th><th>Status</th><th class="num">Total</th><th></th></tr></thead><tbody>
          ${list
            .map((b) => {
              const canCancel = ["confirmed", "pending", "approved"].includes(b.status);
              const canPay = b.status === "approved";
              const canReview = b.status === "completed" && data.reviewIds.includes(b.id);
              const deskLabel = b.unitType && b.unitType !== "desk"
                ? NX.unitText(b)
                : (b.deskIds || []).map((id) => (b.deskZones?.[id] ? `${id} (${b.deskZones[id]})` : id)).join(", ") +
                  (b.services && b.services.length ? " · + " + NX.serviceNames(b.services).join(", ") : "");
              const timeLabel =
                b.durationType === "hourly"
                  ? ` · Hourly: ${esc(NX.fmtTime(b.startTime))}–${esc(NX.fmtTime(b.endTime))}`
                  : " · Full day";
              const hasPriceBreakdown =
                Number.isFinite(b.baseFee) &&
                (Number.isFinite(b.commission) || Number.isFinite(b.cut));
              const commission = Number.isFinite(b.commission)
                ? b.commission
                : Number.isFinite(b.cut) && hasPriceBreakdown
                  ? b.cut
                  : 0;
              const basePrice = hasPriceBreakdown ? b.baseFee : b.fee;
              const priceCell = o.company
                ? `<td class="num">${NX.jod(b.fee)}</td>`
                : `<td class="booking-price"><span>Base ${NX.jod(basePrice)}</span>${hasPriceBreakdown ? `<small>Service fee${Number.isFinite(b.rate) ? ` (${b.rate}%)` : ""} ${NX.jod(commission)}</small>` : '<small>Commission was not itemized on this older booking</small>'}<strong>Total ${NX.jod(b.fee)}</strong></td>`;
              return `<tr><td><b>${esc(b.spaceName)}</b><small class="cell-sub">${esc(b.id)} · ${esc([b.spaceArea, b.spaceCity].filter(Boolean).join(", "))}</small></td><td>${NX.dateShort(b.date)}<small class="cell-sub">${esc(timeLabel)}</small></td>${o.company ? `<td>${esc(b.bookedBy)}</td>` : ""}<td>${esc(deskLabel || "—")}</td><td>${NX.status(b.status)}<small class="cell-sub">Fees · ${(b.paymentStatus || (b.method === "wallet" ? "paid" : "pending")) === "paid" ? '<span class="sts sts-confirmed">Paid</span>' : b.status === "cancelled" ? "—" : '<span class="sts sts-pending">Not paid yet</span>'}</small></td>${priceCell}
            <td><div class="acts"><a class="btn btn-ghost btn-sm" href="${NX.page("booking-summary", { id: b.id })}">Details</a>
              ${canPay ? `<a class="btn btn-primary btn-sm btn-pulse" href="${NX.page("checkout", { pay: b.id })}"><span>Pay</span> ${NX.jod(b.fee)}</a>` : ""}
              ${canReview ? `<button class="btn btn-primary btn-sm" data-rev="${b.id}" type="button">Review</button>` : ""}
              ${canCancel ? `<button class="btn btn-danger btn-sm" data-cancel="${b.id}" type="button">Cancel</button>` : ""}</div></td></tr>`;
            })
            .join("")}</tbody></table></div>`;
      }
      function sessionTable(list) {
        const bookingStatus = (c) =>
          c.status === "requested"
            ? '<span class="sts sts-requested">Pending Approval</span>'
            : c.status === "approved"
              ? '<span class="sts sts-approved">Approved · awaiting payment</span>'
              : NX.status(c.status);
        return `<div class="tbl-wrap"><table class="tbl"><thead><tr><th>Expert</th><th>When</th>${o.company ? "<th>Booked for</th>" : ""}<th>Type</th><th>Booking / payment</th><th class="num">Fee</th><th></th></tr></thead><tbody>
          ${list
            .map((c) => {
              const canCancel = ["requested", "approved", "confirmed"].includes(c.status);
              const canReview = c.status === "completed" && data.reviewIds.includes(c.id);
              const payLabel = NX.status(c.paymentStatus || "not_started");
              const stateNote =
                c.status === "approved"
                  ? ["Request approved", "The expert has approved your request. Complete your payment from My Bookings to confirm the session."]
                  : c.status === "declined"
                    ? ["Request declined", "Your consultation request was declined. You can choose another expert or select a different time."]
                    : null;
              return `<tr><td><b>${esc(c.expertName)}</b><small class="cell-sub">${esc(c.topic)}</small></td><td>${NX.dateShort(c.date)} · ${esc(c.time)}</td>${o.company ? `<td>${esc(c.bookedBy)}</td>` : ""}<td>${esc((MODES[c.mode] && MODES[c.mode].en) || c.mode || "Session")}</td><td>${bookingStatus(c)}<small class="cell-sub">${payLabel}</small>${stateNote ? `<small class="cell-sub"><b>${stateNote[0]}</b><br>${stateNote[1]}</small>` : ""}</td><td class="num"><b>${NX.jod(c.fee)}</b><small class="cell-sub">Base ${NX.jod(c.baseFee ?? c.fee)} + ${NX.jod(c.commission ?? c.cut ?? 0)} commission</small></td>
            <td><div class="acts"><button class="btn btn-ghost btn-sm" data-cinv="${c.id}" type="button">Invoice</button>
              ${c.status === "approved" ? `<button class="btn btn-primary btn-sm" data-pay-consult="${c.id}" type="button">Pay now</button>` : ""}
              ${c.mode === "online" && c.status === "confirmed" ? `<a class="btn btn-primary btn-sm" href="${NX.jitsiUrl("S-" + c.id)}" data-jitsi="S-${c.id}" data-title="Session with ${esc(c.expertName)}">${NX.ic("video")}<span>Join meeting</span></a>` : ""}
              ${canReview ? `<button class="btn btn-primary btn-sm" data-rev="${c.id}" type="button">Review</button>` : ""}
              ${canCancel ? `<button class="btn btn-danger btn-sm" data-ccancel="${c.id}" type="button">Cancel</button>` : ""}</div></td></tr>`;
            })
            .join("")}</tbody></table></div>`;
      }

      async function payConsultation(rec) {
        const wallet = o.company ? { balance: 0 } : await NX.Api.wallet();
        const walletInsufficient = !o.company && wallet.balance < rec.fee;
        const fundsLink = NX.page(
          o.company ? "company-settings" : "user-wallet",
          o.company ? { tab: "billing" } : { topup: 1 },
        );
        NX.dlg.open(`${NX.dlg.head("Complete consultation payment", esc(rec.expertName))}
          <form class="dlg-b" id="consultPayForm" novalidate>
            <div class="panel card">
              <div class="row"><span>Expert</span><b>${esc(rec.expertName)}</b></div>
              <div class="row"><span>Date &amp; time</span><b>${NX.fmtDate(rec.date, { weekday: "long", day: "numeric", month: "long" })} · ${esc(rec.time)}</b></div>
              <div class="row"><span>Session type</span><b>${esc(MODES[rec.mode].en)}</b></div>
              <div class="row"><span>Base session price</span><b>${NX.jod(rec.baseFee ?? rec.fee)}</b></div>
              <div class="row"><span>Service fee (${Number.isFinite(rec.rate) ? rec.rate : 5}%)</span><b>${NX.jod(rec.commission ?? rec.cut ?? 0)}</b></div>
              <div class="row"><span>Total</span><b>${NX.jod(rec.fee)}</b></div>
            </div>
            ${!o.company ? `<div class="field cpn-box"><label class="lb" for="consultCoupon">Discount code <small>(optional)</small></label><div class="cpn-row"><input id="consultCoupon" type="text" autocomplete="off" spellcheck="false" maxlength="24" placeholder="Enter a code"><button class="btn btn-ghost" type="button" id="consultCouponApply">Apply</button></div><div class="cpn-msg" id="consultCouponMsg" role="status" aria-live="polite"></div></div>` : ""}
            <div class="field"><span class="lb">Payment method</span><div class="pay-opts">
              ${o.company ? `<label class="pay"><input type="radio" name="consultPayMethod" value="invoice" checked><span><b>Company invoice · month-end billing</b><small>Company accounts have no wallet</small></span></label>` : `
              <label class="pay"><input type="radio" name="consultPayMethod" value="wallet"${walletInsufficient ? " disabled" : " checked"}><span><b>NEXUS wallet</b><small>Available balance: ${NX.jod(wallet.balance)}</small></span></label>`}            </div></div>
            ${walletInsufficient && !o.company ? `<div class="banner" role="status"><span>Insufficient wallet balance. You need ${NX.jod(rec.fee - wallet.balance)} more. <a href="${fundsLink}">Add funds</a></span></div>` : ""}
            <p class="hint">${o.company ? "Added to your month-end invoice. Card details are never requested or stored." : "Wallet transactions are simulated. Card details are never requested or stored."}</p>
            <div class="note" id="consultPayError" role="alert" hidden></div>
            <button class="btn btn-primary btn-lg btn-block" type="submit"${walletInsufficient && !o.company ? " disabled" : ""}>${o.company ? "Confirm and bill " + NX.jod(rec.fee) : "Pay " + NX.jod(rec.fee) + " from wallet"}</button>
          </form>`);
        const form = NX.$("#consultPayForm");
        const errorBox = NX.$("#consultPayError", form);
        let couponApplied = null;
        NX.$("#consultCouponApply", form)?.addEventListener("click", async () => {
          const msg = NX.$("#consultCouponMsg", form), code = NX.$("#consultCoupon", form).value.trim();
          try {
            const r = await NX.Api.passValidate(code, { kind: "consult", expertId: rec.expertId, amount: rec.fee });
            couponApplied = r.ok ? r : null;
            msg.className = "cpn-msg " + (r.ok ? "ok" : "bad");
            msg.textContent = r.ok ? `${r.title} applied · you save ${NX.jod(r.discount)} · total ${NX.jod(r.fee)}` : r.reason;
          } catch (e) { couponApplied = null; msg.className = "cpn-msg bad"; msg.textContent = e.message; }
        });
        form.addEventListener("submit", async (event) => {
          event.preventDefault();
          const method = (form.querySelector('[name="consultPayMethod"]:checked') || {}).value || "wallet";
          if (walletInsufficient && method === "wallet") return;
          const submit = event.submitter || form.querySelector('button[type="submit"]');
          await NX.run(submit, async () => {
            const paid = await NX.Api.payConsult(rec.id, { method, coupon: couponApplied ? couponApplied.code : undefined });
            NX.dlg.open(
              `${NX.dlg.head("Wallet payment recorded", "No real funds were transferred")}
              <div class="dlg-b done-box"><span class="ok-ic">${NX.ic("check")}</span><h3>Your consultation is confirmed.</h3>
              <div class="row"><span>Expert</span><b>${esc(paid.expertName)}</b></div>
              <div class="row"><span>Date &amp; time</span><b>${NX.fmtDate(paid.date, { weekday: "long", day: "numeric", month: "long" })} · ${esc(paid.time)}</b></div>
              <div class="row"><span>Base price</span><b>${NX.jod(paid.baseFee ?? paid.fee)}</b></div>
              <div class="row"><span>Service fee (${Number.isFinite(paid.rate) ? paid.rate : 5}%)</span><b>${NX.jod(paid.commission ?? paid.cut ?? 0)}</b></div>
              ${paid.discount ? `<div class="row"><span>Discount · ${esc(paid.couponCode)}</span><b>− ${NX.jod(paid.discount)}</b></div>` : ""}<div class="row"><span>${paid.method === "invoice" ? "Added to company invoice" : "Wallet total"}</span><b>${NX.jod(paid.fee)}</b></div>
              <p class="hint">${paid.method === "invoice" ? "Added to your open company invoices." : "The wallet balance is sample data; this is not a real payment."}</p>
              <a class="btn btn-primary" href="${NX.page(o.company ? "company-bookings" : "user-bookings", { tab: "sessions" })}">View my sessions</a></div>`,
            );
            await load();
          }, "Recording wallet payment…");
        });
      }

      function exportCsv(list) {
        if (tab === "spaces")
          NX.csv(
            "nexus-bookings.csv",
            [["ID", "Space", "Area", "Date", "Duration", "Type", "Units", "People", "Booked for", "Status", "Base price (JOD)", "Service fee (JOD)", "Service fee rate", "Total (JOD)"]].concat(
              list.map((b) => [
                b.id,
                b.spaceName,
                [b.spaceArea, b.spaceCity].filter(Boolean).join(", "),
                b.date,
                b.durationType === "hourly"
                  ? `${NX.fmtTime(b.startTime)}–${NX.fmtTime(b.endTime)}`
                  : "Full day",
                NX.unitLabel(b),
                (b.deskIds || []).join(" "),
                b.people || (b.deskIds || []).length,
                b.bookedBy,
                b.status,
                Number.isFinite(b.baseFee) ? b.baseFee : b.fee,
                Number.isFinite(b.commission) ? b.commission : Number.isFinite(b.baseFee) && Number.isFinite(b.cut) ? b.cut : "Not itemized",
                Number.isFinite(b.rate) ? `${b.rate}%` : "Not itemized",
                b.fee,
              ]),
            ),
          );
        else
          NX.csv(
            "nexus-sessions.csv",
            [["ID", "Expert", "Date", "Time", "Topic", "Booking status", "Payment status", "Fee (JOD)"]].concat(
              list.map((c) => [c.id, c.expertName, c.date, c.time, c.topic, c.status, c.paymentStatus, c.fee]),
            ),
          );
      }

      function bind() {
        NX.$$("[data-pay-consult]", root).forEach((b) =>
          b.addEventListener("click", async () => {
            const rec = data.consults.find((x) => x.id === b.dataset.payConsult);
            if (!rec) return;
            await NX.run(b, () => payConsultation(rec));
          }),
        );
        NX.$$("[data-cancel]", root).forEach((b) =>
          b.addEventListener("click", async () => {
            const rec = data.bookings.find((x) => x.id === b.dataset.cancel);
            const cfg = await NX.Api.publicSettings();
            const hrs = (new Date(rec.date + "T09:00:00").getTime() - Date.now()) / 3600000;
            const unpaid = ["pending", "approved"].includes(rec.status);
            const refund = !unpaid && hrs > cfg.cancelHours;
            if (
              !(await NX.confirm(
                "Cancel this booking?",
                unpaid
                  ? "Nothing has been paid for this request, so there is no charge. The request is withdrawn."
                  : refund
                  ? "You will be refunded " + NX.jod(rec.fee) + " to your original payment method."
                  : "This booking is inside the " +
                      cfg.cancelHours +
                      "-hour window. 50% (" + NX.jod(rec.fee / 2) + ") is kept as a late-cancellation fee and " + NX.jod(rec.fee / 2) + " is refunded.",
                "Cancel booking",
                true,
              ))
            )
              return;
            await NX.run(b, async () => {
              const r = await NX.Api.cancelBooking(rec.id);
              NX.toast(r.penalty ? "Booking cancelled. 50% was refunded." : r.refunded ? "Booking cancelled and refunded." : "Booking cancelled.");
              await load();
            });
          }),
        );
        NX.$$("[data-ccancel]", root).forEach((b) =>
          b.addEventListener("click", async () => {
            const rec = data.consults.find((x) => x.id === b.dataset.ccancel);
            const paidFromWallet = rec.paymentStatus === "paid" && rec.method === "wallet";
            const wasPaid = ["paid", "demo_success"].includes(rec.paymentStatus);
            const cfgC = await NX.Api.publicSettings();
            const lateC = paidFromWallet && rec.status === "confirmed" && new Date(rec.date + "T" + (rec.time || "09:00") + ":00").getTime() - Date.now() < cfgC.cancelHours * 3600000;
            if (
              !(await NX.confirm(
                "Cancel this session?",
                lateC
                  ? "This session starts in less than " + cfgC.cancelHours + " hours. 50% (" + NX.jod(rec.fee / 2) + ") is kept as a late-cancellation fee and " + NX.jod(rec.fee / 2) + " is refunded to your NEXUS wallet."
                  : paidFromWallet
                  ? "The session fee of " + NX.jod(rec.fee) + " will be refunded to your NEXUS wallet."
                  : wasPaid
                    ? "This card payment did not charge real money. The session will be cancelled."
                    : "No payment has been taken for this session.",
                "Cancel session",
                true,
              ))
            )
              return;
            await NX.run(b, async () => {
              await NX.Api.setConsultStatus(rec.id, "cancelled");
              NX.toast(lateC ? "Session cancelled. 50% was refunded to your wallet." : paidFromWallet ? "Session cancelled and wallet payment refunded." : "Session cancelled.");
              await load();
            });
          }),
        );
        NX.$$("[data-rev]", root).forEach((b) =>
          b.addEventListener("click", () => {
            const rec =
              tab === "spaces"
                ? data.bookings.find((x) => x.id === b.dataset.rev)
                : data.consults.find((x) => x.id === b.dataset.rev);
            NX.Feedback.open(
              tab === "spaces"
                ? {
                    kind: "space",
                    refId: rec.id,
                    targetId: rec.spaceId,
                    title: rec.spaceName,
                    bookedBy: rec.bookedBy,
                  }
                : {
                    kind: "expert",
                    refId: rec.id,
                    targetId: rec.expertId,
                    title: rec.expertName,
                    bookedBy: rec.bookedBy,
                  },
              load,
            );
          }),
        );
        NX.$$("[data-cinv]", root).forEach((b) =>
          b.addEventListener("click", () => NX.openInvoice(b.dataset.cinv)),
        );
      }

      try {
        await load();
        /* arriving from a notification: open the payment dialog for an approved session */
        const pc = NX.qs("payConsult");
        const target = pc && data.consults.find((x) => x.id === pc && x.status === "approved");
        if (target) payConsultation(target);
      } catch (e) {
        root.innerHTML = NX.errorBox(e.message);
      }
    },
  };
})();
