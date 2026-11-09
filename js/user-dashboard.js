/* NEXUS — user dashboard */
document.addEventListener("DOMContentLoaded", async () => {
  const NX = window.NX;
  const esc = NX.esc;
  const user = NX.Auth.user();
  const pg = NX.Portal.init({
    role: "user",
    page: "user-dashboard",
    title: "Dashboard",
    sub: user ? `Welcome back, ${user.name.split(" ")[0]}. Here's what's coming up.` : "",
    actions: `<a class="btn btn-primary" href="${NX.page("spaces")}">${NX.ic("search")}<span>Find a desk</span></a>`,
  });
  if (!pg) return;

  try {
    const [bookings, consults, wallet, unread, reviews] = await Promise.all([
      NX.Api.bookings(),
      NX.Api.consults(),
      NX.Api.wallet(),
      NX.Api.unread(),
      NX.Api.pendingReviews(),
    ]);
    const upB = bookings
      .filter(NX.isUpcoming)
      .sort((a, b) => a.date.localeCompare(b.date));
    const isActiveConsult = (consult) =>
      ["confirmed", "pending", "requested"].includes(consult.status) ||
      (consult.status === "approved" && consult.paymentStatus !== "paid");
    const upC = consults
      .filter((consult) => {
        if (!isActiveConsult(consult) || consult.date < NX.todayISO) return false;
        if (consult.date > NX.todayISO || !consult.time) return true;
        const start = Date.parse(`${consult.date}T${consult.time}:00`);
        return Number.isFinite(start) && start >= Date.now();
      })
      .sort((a, b) => (a.date + (a.time || "")).localeCompare(b.date + (b.time || "")));
    const next = Array.from(
      new Map([
        ...upB.map((booking) => [`space:${booking.id}`, { ...booking, kind: "space" }]),
        ...upC.map((consult) => [
          `consultation:${consult.id}`,
          { ...consult, kind: "consultation" },
        ]),
      ]).values(),
    )
      .sort((a, b) => (a.date + (a.time || "")).localeCompare(b.date + (b.time || "")))
      .slice(0, 5);
    const completed = bookings
      .filter((b) => b.status === "completed")
      .reduce((days, booking) => days + (Number(booking.days) || 1), 0);
    const bookingById = new Map(bookings.map((booking) => [booking.id, booking]));
    const consultById = new Map(consults.map((consult) => [consult.id, consult]));
    const topicLabel = (topic) => {
      const clean = String(topic || "").trim().replace(/\s+/g, " ");
      if (!clean || /^any way$/i.test(clean) || /(.)\1{4,}/i.test(clean))
        return "No topic provided";
      return clean;
    };
    const statusLabel = (record) => {
      if (record.status === "approved" && record.paymentStatus !== "paid")
        return ["Approved · awaiting payment", "progress"];
      const labels = {
        requested: ["Awaiting approval", "requested"],
        pending: ["Awaiting approval", "pending"],
        confirmed: ["Confirmed", "confirmed"],
        declined: ["Declined", "declined"],
        cancelled: ["Cancelled", "cancelled"],
      };
      return labels[record.status] || [record.status, "pending"];
    };
    const bookingItem = (record, index) => {
      const isConsult = record.kind === "consultation";
      const title = isConsult ? record.expertName : record.spaceName;
      const detail = isConsult
        ? `${NX.esc(record.time || "Time not specified")} · ${NX.esc(MODES[record.mode]?.en || record.mode || "Session")} · ${NX.esc(topicLabel(record.topic))}`
        : `${record.time ? `${NX.esc(record.time)} · ` : ""}${NX.esc(NX.unitText(record))}`;
      const [label, state] = statusLabel(record);
      const date = new Date(record.date + "T12:00:00");
      const day = date.getDate();
      const month = new Intl.DateTimeFormat("en-GB", { month: "short" }).format(date);
      const href = isConsult ? "" : NX.page("booking-summary", { id: record.id });
      return `<article class="dashboard-booking${index === 0 ? " is-next" : ""}">
        <time class="dashboard-date" datetime="${NX.esc(record.date)}"><b>${day}</b><span>${month}</span></time>
        <div class="dashboard-booking-main">
          <h3>${esc(title)}</h3>
          <p>${detail}</p>
          <div class="dashboard-booking-foot"><span class="sts sts-${state}">${esc(label)}</span>${href ? `<a class="dashboard-details" href="${href}">View details</a>` : ""}</div>
        </div>
      </article>`;
    };
    const transactionItem = (transaction) => {
      const related = bookingById.get(transaction.ref) || consultById.get(transaction.ref);
      const relatedDate = related
        ? `${NX.dateShort(related.date)}${related.time ? ` · ${esc(related.time)}` : ""}`
        : "";
      return `<article class="dashboard-transaction">
        <div class="dashboard-transaction-main">
          <h3>${esc(transaction.desc)}</h3>
          <time datetime="${new Date(transaction.at).toISOString()}">${esc(NX.dt(transaction.at))}</time>
          ${relatedDate ? `<p>Booking date · ${relatedDate}</p>` : ""}
        </div>
        <b class="dashboard-amount ${transaction.amount < 0 ? "neg" : "pos"}">${NX.jodSigned(transaction.amount)}</b>
      </article>`;
    };
    const metric = (label, value, icon, sub, href) => {
      const content = `<span class="dashboard-metric-icon" aria-hidden="true">${NX.ic(icon)}</span><span class="dashboard-metric-copy"><span class="dashboard-metric-label">${esc(label)}</span><span class="dashboard-metric-value">${esc(value)}</span><span class="dashboard-metric-sub">${esc(sub)}</span></span><span class="dashboard-metric-arrow" aria-hidden="true">${href ? NX.ic("arrow-r") : ""}</span>`;
      return href
        ? `<a class="dashboard-metric" href="${href}">${content}</a>`
        : `<div class="dashboard-metric">${content}</div>`;
    };

    const monthBuckets = Array.from({ length: 6 }, (_, index) => {
      const date = new Date();
      date.setDate(1);
      date.setHours(0, 0, 0, 0);
      date.setMonth(date.getMonth() - (5 - index));
      return {
        key: `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, "0")}`,
        label: new Intl.DateTimeFormat("en", { month: "short" }).format(date),
        bookings: 0,
        spending: 0,
      };
    });
    const monthByKey = new Map(monthBuckets.map((month) => [month.key, month]));
    const monthKey = (value) => {
      if (!value) return "";
      if (typeof value === "string" && /^\d{4}-\d{2}-\d{2}$/.test(value)) return value.slice(0, 7);
      const date = new Date(value);
      if (!Number.isFinite(date.getTime())) return "";
      return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, "0")}`;
    };
    bookings.forEach((booking) => {
      const month = monthByKey.get(monthKey(booking.date));
      if (month) month.bookings += 1;
    });
    consults.forEach((consult) => {
      const month = monthByKey.get(monthKey(consult.date));
      if (month) month.bookings += 1;
    });
    wallet.transactions.forEach((transaction) => {
      if (transaction.type === "topup" || transaction.type === "refund") return;
      const month = monthByKey.get(monthKey(transaction.at));
      if (month && Number(transaction.amount) < 0) month.spending += Math.abs(Number(transaction.amount));
    });

    const firstName = user ? user.name.split(" ")[0] : "there";
    const pageHead = document.querySelector(".pg-head");
    pageHead.classList.add("dashboard-hero");
    pageHead.innerHTML = `
      <div class="dashboard-hero-copy">
        <span class="dashboard-eyebrow">${NX.ic("spark")} Member dashboard</span>
        <h1>Your workspace.<br /><span class="dashboard-title-accent">Your momentum.</span></h1>
        <p class="dashboard-welcome">Welcome back, ${esc(firstName)}. Here's what's coming up.</p>
        <p class="dashboard-hero-note">${next.length ? `${next.length} upcoming ${next.length === 1 ? "booking" : "bookings"} in your preview` : "Your next booking will appear here."}</p>
      </div>
      <a class="btn btn-primary dashboard-find-desk" href="${NX.page("spaces")}">${NX.ic("search")}<span>Find a desk</span></a>`;
    const stLbl = { confirmed: "Confirmed", completed: "Completed", pending: "Pending", requested: "Requested", approved: "Awaiting payment", cancelled: "Cancelled", declined: "Declined" };
    const stCount = {};
    bookings.concat(consults).forEach((r) => (stCount[r.status] = (stCount[r.status] || 0) + 1));
    const statusItems = Object.keys(stCount).map((k) => ({ label: stLbl[k] || k, value: stCount[k] }));
    pg.innerHTML = `
      <section class="dashboard-stats" aria-label="Account summary">
        <a class="dashboard-feature-stat" href="${NX.page("user-bookings")}" aria-label="Upcoming bookings: ${upB.length + upC.length}">
          <span class="dashboard-feature-icon" aria-hidden="true">${NX.ic("calendar")}</span>
          <span class="dashboard-feature-label">Upcoming bookings</span>
          <strong class="dashboard-feature-value">${upB.length + upC.length}</strong>
          <span class="dashboard-feature-foot">${upB.length} desk${upB.length === 1 ? "" : "s"} <span aria-hidden="true">·</span> ${upC.length} session${upC.length === 1 ? "" : "s"} <span class="dashboard-feature-arrow" aria-hidden="true">${NX.ic("arrow-r")}</span></span>
        </a>
        <div class="dashboard-support-stats" aria-label="More account details">
          ${metric("Wallet balance", NX.jod(wallet.balance), "wallet", "Available to spend", NX.page("user-wallet"))}
          ${metric("Completed desk days", completed, "desk", "Completed so far")}
          ${metric("Unread messages", unread, "inbox", unread ? "Waiting for you" : "All caught up", NX.page("user-messages"))}
        </div>
      </section>
      <section class="panel card dashboard-panel dashboard-quick-panel" aria-labelledby="quick-actions-heading">
        <div class="panel-h"><h2 id="quick-actions-heading">Quick actions</h2></div>
        <div class="dashboard-actions">
          <a class="btn btn-ghost btn-block" href="${NX.page("spaces")}">${NX.ic("desk")}<span>Book a desk</span></a>
          <a class="btn btn-ghost btn-block" href="${NX.page("user-matchmaking")}">${NX.ic("spark")}<span>Find an expert with AI</span></a>
          <a class="btn btn-ghost btn-block" href="${NX.page("services")}">${NX.ic("zap")}<span>Request a desk service</span></a>
          <a class="btn btn-ghost btn-block" href="${NX.page("user-wallet", { topup: 1 })}">${NX.ic("plus")}<span>Top up wallet</span></a>
        </div>
      </section>
      <section class="dashboard-charts" aria-label="Activity and spending charts">
        <article class="panel card dashboard-panel dashboard-chart-card" aria-labelledby="booking-chart-heading">
          <div class="panel-h"><div><h2 id="booking-chart-heading">Booking activity</h2><p class="dashboard-chart-caption">Desk bookings and expert sessions · last 6 months</p></div></div>
          <div class="dashboard-chart-wrap">${NX.bars(monthBuckets.map((m) => ({ label: m.label, value: m.bookings })), { label: "Bookings by month for the last six months", fmt: (v) => String(v) })}</div>
        </article>
        <article class="panel card dashboard-panel dashboard-chart-card" aria-labelledby="spending-chart-heading">
          <div class="panel-h"><div><h2 id="spending-chart-heading">Monthly spending</h2><p class="dashboard-chart-caption">Wallet payments · JOD · last 6 months</p></div></div>
          <div class="dashboard-chart-wrap">${NX.area(monthBuckets.map((m) => ({ label: m.label, value: Number(m.spending.toFixed(2)) })), { label: "Wallet spending by month in Jordanian dinars", fmt: NX.jod, color: "#29d6f0", empty: "No wallet spending in the last 6 months." })}</div>
        </article>
      </section>
      <div class="dashboard-layout">
        <div class="stack dashboard-main">
          <section class="panel card dashboard-booking-panel" aria-labelledby="next-up-heading">
            <div class="panel-h"><h2 id="next-up-heading">Next up</h2><a class="link" href="${NX.page("user-bookings")}">All bookings ${NX.ic("arrow-r")}</a></div>
            <div class="dashboard-bookings">
              ${next.length ? next.map(bookingItem).join("") : NX.empty("calendar", "Nothing planned", "Book a desk or an expert session to see it here.", `<a class="btn btn-primary" href="${NX.page("spaces")}">Browse spaces</a>`)}
            </div>
          </section>
          <section class="panel card dashboard-panel" id="revBox" aria-labelledby="reviews-heading">
            <div class="panel-h"><h2 id="reviews-heading">How was it?</h2></div>
            ${
              reviews.length
                ? reviews
                    .slice(0, 3)
                    .map(
                      (r, i) =>
                        `<div class="li"><div class="grow"><div class="t">${esc(r.title)}</div><div class="s">${r.kind === "space" ? "Desk booking" : "Expert session"} · ${NX.dateShort(r.date)}</div></div><button class="btn btn-primary btn-sm" data-rev="${i}" type="button">Review</button></div>`,
                    )
                    .join("")
                : '<p class="hint">You are all caught up — no completed bookings are waiting for feedback.</p>'
            }
          </section>
        </div>
        <div class="stack dashboard-side">
          <section class="panel card dashboard-panel" aria-labelledby="status-heading">
            <div class="panel-h"><h2 id="status-heading">Your reservations</h2><span class="sub">By status</span></div>
            ${NX.donut(statusItems, { label: "Your reservations by status", center: { v: String(bookings.length + consults.length), l: "total" }, empty: "Book your first desk to see your activity here.", kind: "desk" })}
          </section>
          <section class="panel card dashboard-panel" aria-labelledby="wallet-activity-heading">
            <div class="panel-h"><h2 id="wallet-activity-heading">Recent wallet activity</h2><a class="link" href="${NX.page("user-wallet")}">Wallet ${NX.ic("arrow-r")}</a></div>
            <div class="dashboard-transactions">
              ${
                wallet.transactions.length
                  ? wallet.transactions.slice(0, 4).map(transactionItem).join("")
                  : '<p class="hint">No transactions yet.</p>'
              }
            </div>
          </section>
        </div>
      </div>
      <p class="dashboard-demo-note">Sample data is shown for this session and is not synchronized across browsers.</p>`;
    NX.observe();
    NX.$$("[data-rev]", pg).forEach((b) =>
      b.addEventListener("click", () => {
        const r = reviews[+b.dataset.rev];
        NX.Feedback.open(r, () => location.reload());
      }),
    );
  } catch (e) {
    pg.innerHTML = NX.errorBox(e.message);
  }
});
