/* NEXUS — domain API (sample-data implementation on top of the in-memory NX.DB).
   Every method is async and throws Error(message) on failure, exactly like a fetch-based client would,
   so pages never touch storage directly. Replace the bodies with HTTP calls for production. */
(function () {
  "use strict";
  const NX = window.NX;
  const DB = NX.DB;
  const money = (n) => Math.round(n * 100) / 100;
  const DAY = 86400000;
  const clone = (x) => JSON.parse(JSON.stringify(x));
  const DEMO_THREADS_KEY = "nexus.example.threads.v1";
  /* Fee model: the MEMBER pays base price + a small service fee; the OWNER / EXPERT is charged a commission
     out of their base price. NEXUS keeps both (record.cut). Provider net = fee - cut = base - commission. */
  const WORKSPACE_USER_FEE_RATE = 6;   // % added on top for the member (desk / room bookings)
  const WORKSPACE_COMMISSION_RATE = 8; // % deducted from the owner's base price
  const EXPERT_USER_FEE_RATE = 5;      // % added on top for the member (expert sessions)
  const EXPERT_COMMISSION_RATE = 10;   // % deducted from the expert's rate
  const PAYMENT_STATUSES = new Set(["pending", "paid", "failed", "cancelled"]);

  /* ---------- helpers ---------- */
  function restoreDemoThreads() {
    return; /* data is shared between tabs (localStorage), nothing to restore */
    const saved = sessionStorage.getItem(DEMO_THREADS_KEY);
    if (saved === null) return;
    let threads;
    try {
      threads = JSON.parse(saved);
    } catch (error) {
      throw new Error("Your conversations could not be restored. Clear this tab's site data and try again.");
    }
    if (
      !Array.isArray(threads) ||
      threads.some(
        (thread) =>
          !thread ||
          typeof thread.id !== "string" ||
          !Array.isArray(thread.participants) ||
          !Array.isArray(thread.messages),
      )
    )
      throw new Error("Your conversations are invalid. Clear this tab's site data and try again.");
    DB.save("threads", threads);
  }
  function saveDemoThreads() {
    /* threads already live in the shared store */
  }
  function me() {
    const u = NX.Auth.user();
    if (!u) throw new Error("Please sign in to continue.");
    return u;
  }
  function need(roles) {
    const u = me();
    if (![].concat(roles).includes(u.role))
      throw new Error("You do not have access to this action.");
    return u;
  }
  const settings = () => DB.obj("settings");
  const workspaceCommissionRate = () => Number(settings().workspaceCommission ?? WORKSPACE_COMMISSION_RATE);
  const expertCommissionRate = () => Number(settings().expertCommission ?? EXPERT_COMMISSION_RATE);
  const workspaceUserFeeRate = () => Number(settings().workspaceUserFee ?? WORKSPACE_USER_FEE_RATE);
  const expertUserFeeRate = () => Number(settings().expertUserFee ?? EXPERT_USER_FEE_RATE);
  const spaceName = (id) => (DB.find("spaces", id) || { name: "Space" }).name;
  /* a request that was approved but never paid stops holding its desks once its payment window has passed */
  const isLive = (b) => b.status !== "cancelled" && !(b.status === "approved" && b.payBy && b.payBy < Date.now());
  const payWindowMs = () => (Number(settings().payHours) || 24) * 3600000;
  function sweepUnpaid() {
    const t = Date.now();
    sweepDone();
    DB.all("bookings").filter((b) => b.status === "approved" && b.payBy && b.payBy < t).forEach((b) => notify(b.userEmail, { type: "expired", tone: "warn", title: "Request expired", body: ["You did not pay in time, so the request for ", spaceName(b.spaceId), " was cancelled."], href: "spaces" }));
    DB.all("consultations").filter((c) => c.status === "approved" && c.payBy && c.payBy < t).forEach((c) => notify(c.userEmail, { type: "expired", tone: "warn", title: "Session request expired", body: "You did not pay in time, so your session request was cancelled.", href: "experts" }));
    DB.all("bookings").filter((b) => b.status === "approved" && b.payBy && b.payBy < t).forEach((b) => DB.patch("bookings", b.id, { status: "cancelled", paymentStatus: "cancelled", cancelledBy: "system", expired: true }));
    DB.all("consultations").filter((c) => c.status === "approved" && c.payBy && c.payBy < t).forEach((c) => DB.patch("consultations", c.id, { status: "cancelled", paymentStatus: "cancelled", cancelledBy: "system", expired: true }));
  }
  /* a paid booking or session whose day has passed is completed by itself, so points are earned without anyone clicking */
  function sweepDone() {
    const today = NX.todayISO;
    DB.all("bookings").filter((b) => b.status === "confirmed" && b.date && b.date < today).forEach((b) => DB.patch("bookings", b.id, { status: "completed", autoCompleted: true }));
    DB.all("consultations").filter((c) => c.status === "confirmed" && c.date && c.date < today).forEach((c) => DB.patch("consultations", c.id, { status: "completed", autoCompleted: true }));
  }
  const isWallet = (t) => t.method === "wallet" || t.type === "topup";
  const nowMs = () => Date.now();
  const stamp = (date, time) => new Date(date + "T" + (time || "09:00") + ":00").getTime();

  function enrichBooking(b) {
    const sp = DB.find("spaces", b.spaceId) || {};
    return Object.assign({}, b, {
      spaceName: sp.name || "Space",
      spaceArea: sp.area || "",
      spaceCity: sp.city || "",
      hue: sp.hue == null ? NX.hue(sp.name || b.spaceId) : sp.hue,
      ownerEmail: sp.ownerEmail,
      days: 1,
    });
  }
  function enrichConsult(c) {
    const e = DB.find("experts", c.expertId) || {};
    return Object.assign({}, c, {
      expertName: e.name || "Expert",
      expertTitle: e.title || "",
      expertEmail: e.email,
      spaceName: c.spaceId ? spaceName(c.spaceId) : "",
    });
  }
  function ownedSpaceIds(email) {
    return DB.all("spaces")
      .filter((s) => s.ownerEmail === email)
      .map((s) => s.id);
  }
  function walletBalance(email) {
    return money(
      DB.all("transactions")
        .filter((t) => t.email === email && isWallet(t))
        .reduce((a, t) => a + t.amount, 0),
    );
  }
  /* in-app notifications: one record per person, shown by the bell in every portal and as a banner when action is needed */
  function notify(email, n) {
    if (!email) return;
    try {
      const parts = Array.isArray(n.body) ? n.body : null;
      const ctaParts = Array.isArray(n.cta) ? n.cta : null;
      if (parts) n = Object.assign({}, n, { body: parts.join(""), bodyParts: parts });
      if (ctaParts) n = Object.assign({}, n, { cta: ctaParts.join(""), ctaParts });
      DB.add("notifications", Object.assign({ id: "N-" + Date.now().toString(36) + Math.random().toString(36).slice(2, 5), email, at: Date.now(), read: false, tone: "info" }, n));
    } catch (e) {}
  }
  const readRef = (ref) => { try { DB.save("notifications", DB.all("notifications").map((n) => (n.ref === ref && n.type === "approved" ? Object.assign({}, n, { read: true }) : n))); } catch (e) {} };
  const expertEmailOf = (expertId) => {
    const x = DB.all("users").find((q) => q.role === "expert" && q.expertId === expertId);
    return x && x.email;
  };
  const jodText = (n) => Number(n || 0).toFixed(2) + " JOD";
  function addTx(o) {
    return DB.add(
      "transactions",
      Object.assign({ id: DB.nextId("T-", "transactions", 5000), at: nowMs(), ref: "" }, o),
    );
  }

  /* availability for a date. Desks and rooms share one id space (T01… / P1 / M1), so a single
     overlap rule protects every unit: two hourly slots clash only when the times overlap;
     a full-day booking clashes with anything on that date. */
  function takenMap(space, date, slot) {
    const taken = {};
    DB.all("bookings").forEach((b) => {
      if (b.spaceId !== space.id || b.date !== date || !isLive(b)) return;
      const overlaps = !slot || slot.durationType !== "hourly" || b.durationType !== "hourly" ||
        (slot.startTime < b.endTime && b.startTime < slot.endTime);
      if (overlaps) b.deskIds.forEach((d) => (taken[d] = true));
    });
    return taken;
  }
  function deskState(space, date, slot) {
    const taken = takenMap(space, date, slot);
    return space.plan.map((d) => ({
      id: d.id,
      zone: d.zone,
      busy: !!(d.base || taken[d.id]),
      blocked: !!d.blocked,
    }));
  }
  function roomState(space, date, slot) {
    const taken = takenMap(space, date, slot);
    return (space.rooms || []).map((r) => ({
      id: r.id,
      type: r.type,
      name: r.name,
      capacity: Number(r.capacity) || 1,
      price: Number(r.price || 0),
      hourlyPrice: Number(r.hourlyPrice || 0),
      busy: !!(r.base || taken[r.id]),
      blocked: !!r.blocked,
    }));
  }
  const timeMinutes = (value) => {
    const m = /^(\d{2}):(\d{2})$/.exec(String(value || ""));
    return m && Number(m[1]) <= 24 && Number(m[2]) < 60 && (Number(m[1]) < 24 || Number(m[2]) === 0)
      ? Number(m[1]) * 60 + Number(m[2])
      : NaN;
  };
  /* One place that validates a booking request and prices it — used by quote() and bookSpace().
     strict=true also rejects units that are taken or blocked. */
  function priceUnits(space, o, strict) {
    const unitType = ["private", "team"].includes(o.unitType) ? o.unitType : "desk";
    const ids = o.deskIds;
    const hourly = o.durationType === "hourly";
    const durationHours = hourly ? (timeMinutes(o.endTime) - timeMinutes(o.startTime)) / 60 : 0;
    if (hourly && !(durationHours > 0 && durationHours <= 12)) throw new Error("Choose a valid hourly booking period.");
    const slot = { durationType: hourly ? "hourly" : "daily", startTime: o.startTime, endTime: o.endTime };
    let units, people, capacity, perUnit;
    if (unitType === "desk") {
      if (!Array.isArray(ids) || !ids.length || ids.length > 8 || new Set(ids).size !== ids.length) throw new Error("Choose between 1 and 8 different desks.");
      const state = deskState(space, o.date, slot);
      units = ids.map((id) => state.find((d) => d.id === id));
      if (units.some((d) => !d)) throw new Error("Choose at least one desk.");
      people = units.length;
      capacity = 1;
      perUnit = hourly ? Number(space.hourlyPrice || 0) * durationHours : Number(space.price || 0);
      if (strict && units.some((d) => d.busy || d.blocked)) throw new Error("One of the desks is no longer available. Please pick another.");
      perUnit = [perUnit];
    } else {
      if (!Array.isArray(ids) || ids.length !== 1) throw new Error("Choose exactly one " + NX.UNIT_TYPES[unitType].short.toLowerCase() + ".");
      const state = roomState(space, o.date, slot);
      const room = state.find((r) => r.id === ids[0] && r.type === unitType);
      if (!room) throw new Error("This room is not available.");
      people = Math.floor(Number(o.people));
      const min = NX.UNIT_TYPES[unitType].min;
      if (!Number.isFinite(people) || people < min) throw new Error("Tell us how many people will use the room (at least " + min + ").");
      if (people > room.capacity) throw new Error(room.name + " fits up to " + room.capacity + " people. Choose a larger room or fewer people.");
      if (hourly && !room.hourlyPrice) throw new Error("This room is only offered by the day.");
      if (!hourly && !room.price) throw new Error("This room is only offered by the hour.");
      if (strict && (room.busy || room.blocked)) throw new Error("This room is no longer available for that time. Please pick another.");
      units = [room];
      capacity = room.capacity;
      perUnit = [hourly ? room.hourlyPrice * durationHours : room.price];
    }
    const baseFee = money(perUnit[0] * (unitType === "desk" ? units.length : 1));
    return { unitType, units, people, capacity, durationHours, baseFee, slot };
  }
  /* only services this space offers; unknown or unavailable ones are rejected, duplicates dropped */
  function cleanServices(space, unitType, list) {
    const asked = Array.isArray(list) ? list.filter(Boolean) : [];
    const ok = NX.bookableServices(space, unitType);
    if (asked.some((k) => !ok.includes(k))) throw new Error("One of the services is not offered by this space.");
    return Array.from(new Set(asked));
  }
  /* Services are flat owner-set prices, paid in full to the owner: no workspace commission is added on them.
     Only priced services change the total; free ones are listed as included. */
  function serviceCharges(space, list) {
    const lines = (list || []).map((k) => ({ key: k, name: NX.serviceNames([k])[0], price: money(NX.servicePrice(space, k)) }));
    return { serviceLines: lines, servicesFee: money(lines.reduce((a, l) => a + l.price, 0)) };
  }
  function bookingFees(baseFee, servicesFee = 0) {
    const rate = workspaceUserFeeRate();
    const providerRate = workspaceCommissionRate();
    const commission = money((baseFee * rate) / 100); // member service fee
    const providerCommission = money((baseFee * providerRate) / 100); // taken from the owner
    return { rate, commission, providerRate, providerCommission, cut: money(commission + providerCommission), servicesFee, fee: money(baseFee + commission + servicesFee) };
  }
  function spaceView(sp, date, slot) {
    const fb = DB.all("feedback").filter((f) => f.kind === "space" && f.targetId === sp.id);
    const rating = fb.length ? money(fb.reduce((a, f) => a + f.rating, 0) / fb.length) : sp.rating;
    return {
      id: sp.id,
      name: sp.name,
      area: sp.area,
      city: sp.city,
      price: sp.price,
      hourlyPrice: Number(sp.hourlyPrice || 0),
      rating,
      reviews: fb.length,
      am: sp.am,
      hue: sp.hue == null ? NX.hue(sp.name) : sp.hue,
      description: sp.description || "",
      photos: Array.isArray(sp.photos) ? sp.photos : [],
      pano: typeof sp.pano === "string" ? sp.pano : "",
      layout: sp.layout && typeof sp.layout === "object" ? sp.layout : null,
      hours: sp.hours || "",
      address: sp.address || "",
      instant: sp.instant !== false,
      isNew: !!sp.isNew,
      ownerEmail: sp.ownerEmail,
      status: sp.status,
      paused: !!sp.paused,
      desks: deskState(sp, date, slot),
      rooms: roomState(sp, date, slot),
      servicePrices: Object.assign({}, sp.servicePrices || {}),
    };
  }

  /* earnings ledger for experts and owners (derived — nothing is stored twice) */
  /* Late cancellation (inside the free window) or no-show: NEXUS keeps PENALTY_RATE of the paid amount, the rest goes back.
     The record keeps its reduced fee/cut so owner/expert earnings and admin revenue count only what was really kept. */
  const PENALTY_RATE = 0.5;
  function penaltyPatch(rec, reason) {
    const kept = money(rec.fee * PENALTY_RATE);
    const ratio = rec.fee ? kept / rec.fee : 0;
    return { origFee: rec.fee, origCut: rec.cut, fee: kept, cut: money((rec.cut || 0) * ratio), penalty: reason, status: "cancelled", paymentStatus: "paid" };
  }
  const freeCancelMs = () => settings().cancelHours * 3600000;

  function earnings(email, role) {
    let items = [];
    if (role === "owner") {
      const ids = ownedSpaceIds(email);
      items = DB.all("bookings")
        .filter((b) => ids.includes(b.spaceId) && (b.status === "confirmed" || b.status === "completed" || b.penalty))
        .map((b) => ({
          id: b.id,
          kind: b.penalty ? (b.penalty === "noshow" ? "No-show fee" : "Late-cancel fee") : NX.unitLabel(b) + " booking",
          label: spaceName(b.spaceId) + " · " + NX.unitText(b).replace(/ · \+ .*/, ""),
          date: b.date,
          gross: b.fee,
          cut: b.cut,
          net: money(b.fee - b.cut),
          done: b.status === "completed" || !!b.penalty,
          status: b.status,
        }));
    } else {
      const u = DB.all("users").find((x) => x.email === email);
      items = DB.all("consultations")
        .filter(
          (c) =>
            u &&
            c.expertId === u.expertId &&
            (c.status === "completed" || c.status === "confirmed" || c.penalty),
        )
        .map((c) => ({
          id: c.id,
          kind: c.penalty ? (c.penalty === "noshow" ? "No-show fee" : "Late-cancel fee") : "Expert session",
          label: c.topic || "Consultation",
          date: c.date,
          gross: c.fee,
          cut: c.cut,
          net: money(c.fee - c.cut),
          done: c.status === "completed" || !!c.penalty,
          status: c.status,
        }));
    }
    const payouts = DB.all("payouts").filter((p) => p.email === email);
    const earned = money(items.filter((i) => i.done).reduce((a, i) => a + i.net, 0));
    const upcoming = money(
      items.filter((i) => !i.done && i.status !== "pending").reduce((a, i) => a + i.net, 0),
    );
    const paid = money(
      payouts.filter((p) => p.status === "paid").reduce((a, p) => a + p.amount, 0),
    );
    const requested = money(
      payouts.filter((p) => p.status === "requested").reduce((a, p) => a + p.amount, 0),
    );
    return {
      items: items.sort((a, b) => (a.date < b.date ? 1 : -1)),
      payouts: payouts.sort((a, b) => b.at - a.at),
      earned,
      upcoming,
      paid,
      requested,
      available: money(earned - paid - requested),
      gross: money(items.filter((i) => i.done).reduce((a, i) => a + i.gross, 0)),
      fees: money(items.filter((i) => i.done).reduce((a, i) => a + i.cut, 0)),
    };
  }

  /* ---------- NEXUS Pass internals ---------- */
  const PASS = NX.PASS || { rules: { pointsPerJod: 10 } };
  function passOffers() {
    if (!NX.Store.get("pass_seeded", false) || NX.Store.get("c_offers", null) === null) {
      const owner = (DB.find("spaces", "s1") || {}).ownerEmail;
      const d = (n) => NX.isoOffset(n);
      const P0 = { type: "percent", active: true, perUser: 1, totalLimit: 0, minSpend: 0, maxDiscount: 0, provider: "NEXUS", providerType: "nexus" };
      DB.save("offers", [
        Object.assign({}, P0, { id: "O-1", code: "NEXUS10", title: "10% off a desk day pass", desc: "A welcome offer for any desk booking. Up to 5.00 JOD off.", audience: "public", value: 10, maxDiscount: 5, applies: "space", expires: d(60), perUser: 2 }),
        Object.assign({}, P0, { id: "O-2", code: "HIVE2", title: "2 JOD off at Sweifieh Hive", desc: "A workspace offer from the space owner.", audience: "public", type: "fixed", value: 2, applies: "space", spaceId: "s1", provider: "Sweifieh Hive", providerType: "owner", createdBy: owner, expires: d(30), totalLimit: 50 }),
        Object.assign({}, P0, { id: "O-3", code: "FIRSTSESSION", title: "15% off an expert session", desc: "For members who have completed at least one booking. Up to 8.00 JOD off.", audience: "member", minCompleted: 1, value: 15, maxDiscount: 8, applies: "consult", expires: d(45) }),
        Object.assign({}, P0, { id: "O-4", code: "LOYAL15", title: "15% off any booking", desc: "A thank-you for members with 3 or more completed bookings. Up to 6.00 JOD off.", audience: "member", minCompleted: 3, value: 15, maxDiscount: 6, applies: "any", expires: d(90) }),
        Object.assign({}, P0, { id: "O-5", title: "2 JOD off a desk booking", desc: "Redeem points for a single-use coupon, valid for 30 days.", audience: "reward", pointsCost: 200, type: "fixed", value: 2, applies: "space", expires: d(120), validDays: 30, perUser: 5 }),
        Object.assign({}, P0, { id: "O-6", title: "5 JOD off any booking", desc: "Single-use coupon for a desk, room or expert session. Valid for 30 days.", audience: "reward", pointsCost: 450, type: "fixed", value: 5, applies: "any", expires: d(120), validDays: 30, perUser: 3 }),
        Object.assign({}, P0, { id: "O-7", title: "20% off an expert session", desc: "Up to 10.00 JOD off one expert session. Valid for 30 days.", audience: "reward", pointsCost: 600, value: 20, maxDiscount: 10, applies: "consult", expires: d(120), validDays: 30, perUser: 2 }),
        Object.assign({}, P0, { id: "O-8", code: "EARLYBIRD", title: "Early bird 20%", desc: "Launch offer that has ended.", audience: "public", value: 20, maxDiscount: 5, applies: "space", expires: d(-5) }),
        Object.assign({}, P0, { id: "O-9", code: "TEAMDAY", title: "Team room 10%", desc: "Paused by NEXUS for now.", audience: "public", value: 10, applies: "space", active: false, expires: d(60) }),
      ]);
      NX.Store.set("pass_seeded", true);
    }
    return DB.all("offers");
  }
  const passPaid = (r) => !["pending", "cancelled", "refunded", "not_started", "failed", "declined"].includes(r.paymentStatus);
  function passBase(r) {
    if (Number.isFinite(r.baseFee)) return r.baseFee;
    return Math.max(0, money((r.fee || 0) - (r.cut || 0) - (r.servicesFee || 0)));
  }
  function passAddPoints(rec) {
    const list = DB.all("points");
    if (list.some((x) => x.key === rec.key)) return null;
    return DB.add("points", Object.assign({ id: DB.nextId("P-", "points", 1000), at: nowMs() }, rec));
  }
  /* earn once per completed + paid booking/session; reverse once if it is later cancelled or refunded */
  function passSync(u) {
    sweepDone();
    const ppj = Number((PASS.rules || {}).pointsPerJod) || 0;
    const mine = DB.all("bookings").filter((b) => b.userEmail === u.email).map((b) => Object.assign({ _k: "space" }, b))
      .concat(DB.all("consultations").filter((c) => c.userEmail === u.email).map((c) => Object.assign({ _k: "consult" }, c)));
    mine.forEach((r) => {
      const gone = r.status === "cancelled" || r.status === "declined" || r.paymentStatus === "refunded" || r.refunded;
      const earned = DB.all("points").some((x) => x.key === "earn:" + r.id);
      if (r.status === "completed" && passPaid(r) && !gone && ppj > 0) {
        const pts = Math.floor(passBase(r) * ppj);
        if (pts > 0) passAddPoints({ email: u.email, kind: "earn", points: pts, ref: r.id, key: "earn:" + r.id, note: (r._k === "space" ? "Booking " : "Session ") + r.id + " completed", at: Math.min(nowMs(), stamp(r.date, "18:00")) });
      } else if (gone && earned) {
        const e = DB.all("points").find((x) => x.key === "earn:" + r.id);
        passAddPoints({ email: u.email, kind: "reverse", points: -e.points, ref: r.id, key: "rev:" + r.id, note: (r._k === "space" ? "Booking " : "Session ") + r.id + " cancelled or refunded · points reversed" });
      }
    });
  }
  function passStats(u) {
    const pts = DB.all("points").filter((x) => x.email === u.email);
    const sum = (f) => pts.filter(f).reduce((a, x) => a + x.points, 0);
    const completed = DB.all("bookings").filter((b) => b.userEmail === u.email && b.status === "completed" && passPaid(b)).length + DB.all("consultations").filter((c) => c.userEmail === u.email && c.status === "completed" && passPaid(c)).length;
    return { balance: sum(() => true), earned: sum((x) => x.kind === "earn"), redeemed: -sum((x) => x.kind === "redeem"), reversed: -sum((x) => x.kind === "reverse"), completed };
  }
  const isExpired = (iso) => !!iso && iso < NX.todayISO;
  const usesOf = (email, offerId, status) => DB.all("offerUses").filter((x) => x.email === email && x.offerId === offerId && (!status || x.status === status));
  /* where an offer stands for this user: available | locked | owned | expired | inactive | used */
  function offerState(u, o, st) {
    if (!o.active) return { state: "inactive", reason: "This offer is paused." };
    if (isExpired(o.expires)) return { state: "expired", reason: "Expired on " + o.expires + "." };
    if (o.totalLimit && DB.all("offerUses").filter((x) => x.offerId === o.id && x.status === "used").length >= o.totalLimit) return { state: "inactive", reason: "All uses of this offer have been claimed." };
    if (o.audience === "reward") {
      const owned = DB.all("coupons").filter((c) => c.email === u.email && c.offerId === o.id && c.status !== "released-void");
      if (o.perUser && owned.length >= o.perUser) return { state: "locked", reason: "You reached the limit of " + o.perUser + " for this reward." };
      if (st.balance < o.pointsCost) return { state: "locked", reason: "You need " + (o.pointsCost - st.balance) + " more points." };
      return { state: "available" };
    }
    if (o.audience === "member" && st.completed < (o.minCompleted || 0)) return { state: "locked", reason: "Complete " + (o.minCompleted - st.completed) + " more booking" + (o.minCompleted - st.completed > 1 ? "s" : "") + " to unlock." };
    if (o.perUser && usesOf(u.email, o.id, "used").length >= o.perUser) return { state: "used", reason: "You have used this offer." };
    return { state: "available" };
  }
  /* validate a typed code (public/member code or one of the user's reward coupons) for a concrete purchase */
  function passCheck(u, rawCode, ctx) {
    const code = String(rawCode || "").trim().toUpperCase();
    if (!code) return { ok: false, reason: "Enter a code." };
    if (u.role !== "user") return { ok: false, reason: "Codes are available to member accounts." };
    const st = passStats(u);
    const offers = passOffers();
    const coupon = DB.all("coupons").find((c) => c.code === code);
    let offer = null;
    if (coupon) {
      if (coupon.email !== u.email) return { ok: false, reason: "This code is not valid for your account." };
      if (coupon.status === "used") return { ok: false, reason: "This coupon was already used." };
      if (isExpired(coupon.expires)) return { ok: false, reason: "This coupon has expired." };
      offer = offers.find((x) => x.id === coupon.offerId);
    } else {
      offer = offers.find((x) => x.code && x.code.toUpperCase() === code);
      if (!offer) return { ok: false, reason: "We don't recognise this code." };
      const s = offerState(u, offer, st);
      if (s.state !== "available") return { ok: false, reason: s.reason };
    }
    if (!offer) return { ok: false, reason: "This offer is no longer available." };
    if (!offer.active) return { ok: false, reason: "This offer is paused." };
    if (!coupon && isExpired(offer.expires)) return { ok: false, reason: "This offer has expired." };
    if (offer.applies !== "any" && offer.applies !== ctx.kind) return { ok: false, reason: offer.applies === "space" ? "This code is for workspace bookings only." : "This code is for expert sessions only." };
    if (offer.spaceId && offer.spaceId !== ctx.spaceId) return { ok: false, reason: "This code is only valid at " + spaceName(offer.spaceId) + "." };
    if (offer.expertId && offer.expertId !== ctx.expertId) return { ok: false, reason: "This code is only valid for one expert." };
    if (offer.minSpend && ctx.amount < offer.minSpend) return { ok: false, reason: "Spend at least " + NX.jod(offer.minSpend) + " to use this code." };
    let d = offer.type === "percent" ? (ctx.amount * offer.value) / 100 : offer.value;
    if (offer.maxDiscount) d = Math.min(d, offer.maxDiscount);
    d = money(Math.min(d, ctx.amount));
    if (d <= 0) return { ok: false, reason: "This code gives no discount on this purchase." };
    return { ok: true, discount: d, offer, coupon };
  }
  /* record a successful use (called only after the booking exists and was paid) */
  function passUse(u, check, ref, kind) {
    const code = check.coupon ? check.coupon.code : check.offer.code;
    DB.add("offerUses", { id: DB.nextId("OU-", "offerUses", 4000), email: u.email, offerId: check.offer.id, code, couponId: check.coupon ? check.coupon.id : undefined, ref, kind, discount: check.discount, status: "used", at: nowMs() });
    if (check.coupon) DB.patch("coupons", check.coupon.id, { status: "used", usedAt: nowMs(), ref });
  }
  /* cancelling: a coupon is restored only when the money is refunded; a late cancel without refund keeps it spent */
  function passRelease(ref, refunded) {
    DB.all("offerUses").filter((x) => x.ref === ref && x.status === "used").forEach((x) => {
      if (!refunded) return;
      DB.patch("offerUses", x.id, { status: "released", releasedAt: nowMs() });
      if (x.couponId) {
        const cp = DB.find("coupons", x.couponId);
        if (cp && !isExpired(cp.expires)) DB.patch("coupons", cp.id, { status: "unused", ref: undefined, usedAt: undefined });
      }
    });
  }
  function passSnapshot(u) {
    const st = passStats(u), offers = passOffers();
    const label = (o) => o.providerType === "owner" ? "Workspace offer" : "NEXUS";
    const cards = offers.map((o) => Object.assign({}, o, offerState(u, o, st)));
    const coupons = DB.all("coupons").filter((c) => c.email === u.email).map((c) => {
      const o = offers.find((x) => x.id === c.offerId) || {};
      const state = c.status === "used" ? "used" : isExpired(c.expires) ? "expired" : "unused";
      return Object.assign({}, c, { title: o.title, desc: o.desc, type: o.type, value: o.value, maxDiscount: o.maxDiscount, applies: o.applies, state });
    }).sort((a, b) => b.createdAt - a.createdAt);
    const ledger = DB.all("points").filter((x) => x.email === u.email).sort((a, b) => b.at - a.at);
    const bk = DB.all("bookings").filter((b) => b.userEmail === u.email).map((b) => {
      const sp = DB.find("spaces", b.spaceId) || {};
      return Object.assign({}, b, { _k: "space", title: sp.name || "Space", provider: sp.ownerName || sp.area || "", when: b.date + (b.durationType === "hourly" ? " · " + b.startTime + "–" + b.endTime : ""), sortAt: stamp(b.date, b.startTime || "09:00") });
    });
    const cs = DB.all("consultations").filter((c) => c.userEmail === u.email).map((c) => {
      const e = DB.find("experts", c.expertId) || {};
      return Object.assign({}, c, { _k: "consult", title: "Expert session · " + (e.name || "Expert"), provider: e.title || "", when: c.date + " · " + c.time, sortAt: stamp(c.date, c.time) });
    });
    const items = bk.concat(cs).map((r) => {
      const earn = ledger.find((x) => x.key === "earn:" + r.id), rev = ledger.find((x) => x.key === "rev:" + r.id);
      return Object.assign({}, r, { pointsEarned: earn ? earn.points : 0, pointsReversed: rev ? -rev.points : 0, discount: r.discount || 0, group: ["cancelled", "declined"].includes(r.status) ? "cancelled" : r.status === "completed" ? "completed" : "upcoming" });
    }).sort((a, b) => b.sortAt - a.sortAt);
    const uses = DB.all("offerUses").filter((x) => x.email === u.email);
    const act = [];
    items.forEach((r) => {
      act.push({ at: r.createdAt || r.sortAt, type: "booking", icon: "calendar", title: (r._k === "space" ? "Booking created" : "Session requested") + " · " + r.title, ref: r.id });
      if (r.status === "completed") act.push({ at: Math.min(nowMs(), stamp(r.date, "18:00")), type: "done", icon: "check-c", title: (r._k === "space" ? "Booking completed" : "Session completed") + " · " + r.title, ref: r.id });
      if (r.status === "cancelled" || r.status === "declined") act.push({ at: r.createdAt || r.sortAt, type: "cancel", icon: "close", title: (r._k === "space" ? "Booking cancelled" : "Session " + r.status) + " · " + r.title, ref: r.id });
    });
    ledger.forEach((x) => act.push({ at: x.at, type: x.kind, icon: x.kind === "earn" ? "spark" : x.kind === "redeem" ? "star" : "alert", title: (x.points > 0 ? "+" : "") + x.points + " points · " + x.note, ref: x.ref }));
    uses.forEach((x) => act.push({ at: x.at, type: "coupon", icon: "wallet", title: "Code " + x.code + " applied · " + NX.jod(x.discount) + " off" + (x.status === "released" ? " (restored after refund)" : ""), ref: x.ref }));
    const rewards = cards.filter((o) => o.audience === "reward" && ["available", "locked"].includes(o.state));
    const next = rewards.filter((o) => o.pointsCost > st.balance).sort((a, b) => a.pointsCost - b.pointsCost)[0] || null;
    return {
      user: { name: u.name, email: u.email },
      memberSince: (DB.all("users").find((x) => x.email === u.email) || {}).createdAt || null,
      stats: st, rules: PASS.rules, next,
      bookings: items,
      ledger,
      coupons,
      offers: {
        everyone: cards.filter((o) => o.audience === "public" && ["available", "used"].includes(o.state)),
        member: cards.filter((o) => o.audience === "member" && ["available", "locked", "used"].includes(o.state)),
        rewards: cards.filter((o) => o.audience === "reward" && ["available", "locked"].includes(o.state)),
        unavailable: cards.filter((o) => ["expired", "inactive"].includes(o.state)),
      },
      activity: act.sort((a, b) => b.at - a.at).slice(0, 60),
    };
  }

  const Api = {
    async createHostedCheckout(payload) {
      const response = await fetch(NX.root + "api/payments/checkout-sessions", {
        method: "POST",
        credentials: "same-origin",
        headers: { "Content-Type": "application/json", Accept: "application/json" },
        body: JSON.stringify(payload),
      });
      const data = await response.json().catch(() => ({}));
      if (!response.ok) throw new Error(data.message || "Card checkout is not available yet.");
      if (!data.checkoutUrl || !/^https:\/\//i.test(data.checkoutUrl))
        throw new Error("The payment server returned an invalid checkout link.");
      return data;
    },
    async paymentStatus(paymentId) {
      if (!paymentId || !/^[A-Za-z0-9_-]{1,128}$/.test(paymentId)) throw new Error("Invalid payment reference.");
      const response = await fetch(NX.root + "api/payments/" + encodeURIComponent(paymentId), {
        credentials: "same-origin",
        headers: { Accept: "application/json" },
      });
      const data = await response.json().catch(() => ({}));
      if (!response.ok) throw new Error(data.message || "Payment status could not be verified.");
      if (!PAYMENT_STATUSES.has(data.status)) throw new Error("The server returned an unknown payment status.");
      return data;
    },
    /* ================= catalog ================= */
    async spaces(date) {
      return DB.all("spaces")
        .filter((s) => s.status === "approved" && !s.paused)
        .map((s) => spaceView(s, date || NX.todayISO));
    },
    async space(id, date, slot) {
      const s = DB.find("spaces", id);
      if (!s) return null;
      const u = NX.Auth.user();
      const mine = u && (u.role === "admin" || s.ownerEmail === u.email);
      if (s.status !== "approved" && !mine) return null;
      const v = spaceView(s, date || NX.todayISO, slot);
      v.feedback = DB.all("feedback")
        .filter((f) => f.kind === "space" && f.targetId === id)
        .sort((a, b) => b.at - a.at);
      return v;
    },
    async experts() {
      return DB.all("experts")
        .filter((e) => e.status === "approved")
        .map((e) => {
          const list = Api._slotList(e);
          const sp = e.spaceId ? DB.find("spaces", e.spaceId) : null;
          return Object.assign({}, e, {
            slots: Api._slotLabels(e),
            nextSlot: list[0] ? list[0].label : "",
            slotCount: list.length,
            spaceName: sp ? sp.name : "",
            spaceArea: sp ? sp.area || sp.city || "" : "",
            city: e.city || (sp && sp.city) || "",
          });
        });
    },
    async expert(id) {
      const e = DB.find("experts", id);
      if (!e) return null;
      return Object.assign({}, e, {
        slots: Api._slotLabels(e),
        feedback: DB.all("feedback")
          .filter((f) => f.kind === "expert" && f.targetId === id)
          .sort((a, b) => b.at - a.at),
      });
    },
    _slotList(e, withTaken) {
      const out = [];
      const booked = DB.all("consultations").filter(
        (c) => c.expertId === e.id && c.status !== "cancelled" && c.status !== "declined",
      );
      for (let i = 0; i < 8; i++) {
        const date = NX.isoOffset(i);
        const dow = new Date(date + "T12:00:00").getDay();
        if (!e.avail.days.includes(dow)) continue;
        e.avail.times.forEach((time) => {
          if (stamp(date, time) < nowMs() + 3600000) return;
          const taken = booked.some((c) => c.date === date && c.time === time);
          if (taken && !withTaken) return;
          const label =
            i === 0
              ? "Today " + time
              : i === 1
                ? "Tomorrow " + time
                : NX.fmtDate(date, { weekday: "short", day: "numeric", month: "short" }) +
                  " " +
                  time;
          out.push(withTaken ? { date, time, label, taken } : { date, time, label });
        });
      }
      return out;
    },
    _slotLabels(e) {
      return Api._slotList(e)
        .slice(0, 4)
        .map((s) => s.label);
    },
    /* all = true also returns slots that are already requested/approved/booked, flagged taken:true, so the picker can show them disabled */
    async expertSlots(id, all) {
      const e = DB.find("experts", id);
      return e ? Api._slotList(e, !!all) : [];
    },

    /* ================= space bookings ================= */
    async quote(spaceId, deskIds, date, booking = {}) {
      if (!/^\d{4}-\d{2}-\d{2}$/.test(String(date || "")) || Number.isNaN(new Date(date + "T00:00:00").getTime())) throw new Error("Choose a valid booking date.");
      const sp = await Api.space(spaceId, date, booking);
      if (!sp) throw new Error("This space is not available.");
      const raw = DB.find("spaces", spaceId);
      const p = priceUnits(raw, Object.assign({}, booking, { deskIds, date }), false);
      const services = cleanServices(raw, p.unitType, booking.services);
      const charges = serviceCharges(raw, services);
      const fees = bookingFees(p.baseFee, charges.servicesFee);
      return Object.assign({ space: sp, desks: p.units, date, durationType: p.slot.durationType, cut: fees.cut, instant: sp.instant, baseFee: p.baseFee }, fees, {
        unitType: p.unitType,
        people: p.people,
        capacity: p.capacity,
        services,
        serviceLines: charges.serviceLines,
        durationHours: p.durationHours,
      });
    },
    async book(a, b, c) {
      /* backwards-compatible signature: book(spaceId, deskIds, date) pays by wallet/card default */
      if (typeof a === "object") return Api.bookSpace(a);
      return Api.bookSpace({ spaceId: a, deskIds: b, date: c, method: "wallet" });
    },
    async bookSpace(o) {
      const u = need(["user", "company"]);
      const prior = o.idempotencyKey && DB.all("bookings").find((b) => b.idempotencyKey === o.idempotencyKey && b.userEmail === u.email);
      if (prior) return enrichBooking(prior);
      const cfg = settings();
      if (cfg.maintenance)
        throw new Error("Bookings are paused while the platform is under maintenance.");
      const sp = DB.find("spaces", o.spaceId);
      if (!sp || sp.status !== "approved" || sp.paused)
        throw new Error("This space is not available.");
      if (!/^\d{4}-\d{2}-\d{2}$/.test(String(o.date || "")) || Number.isNaN(new Date(o.date + "T00:00:00").getTime())) throw new Error("Choose a valid booking date.");
      if (!Array.isArray(o.deskIds) || !o.deskIds.length || o.deskIds.length > 8 || new Set(o.deskIds).size !== o.deskIds.length) throw new Error("Choose between 1 and 8 different desks.");
      if (o.date < NX.todayISO) throw new Error("Pick today or a future date.");
      if (o.date > NX.addDays(NX.todayISO, cfg.bookingWindow))
        throw new Error("You can book up to " + cfg.bookingWindow + " days ahead.");
      let company = null;
      if (u.role === "company") {
        company = DB.find("companies", u.companyId);
        if (!company || company.status !== "approved")
          throw new Error("Your company account is waiting for admin approval.");
      }
      const p = priceUnits(sp, o, true);
      const services = cleanServices(sp, p.unitType, o.services);
      const hourly = p.slot.durationType === "hourly";
      const baseFee = p.baseFee;
      const charges = serviceCharges(sp, services);
      const feeInfo = bookingFees(baseFee, charges.servicesFee);
      const { rate, commission, servicesFee, providerRate, providerCommission } = feeInfo;
      const fee = feeInfo.fee, passCheckRes = null;
      /* the member only SENDS A REQUEST here. The owner approves it, then the member pays (payBooking). */
      const method = undefined;
      const rec = {
        id: DB.nextId("B-", "bookings", 1000),
        kind: "space",
        userEmail: u.email,
        bookedBy: o.bookedBy || u.name,
        payer: u.role === "company" ? "company" : "user",
        companyId: company ? company.id : undefined,
        spaceId: sp.id,
        deskIds: o.deskIds.slice(),
        unitType: p.unitType,
        people: p.people,
        capacity: p.capacity,
        services,
        serviceLines: charges.serviceLines,
        servicesFee,
        date: o.date,
        durationType: hourly ? "hourly" : "daily",
        startTime: hourly ? o.startTime : undefined,
        endTime: hourly ? o.endTime : undefined,
        fee,
        listFee: passCheckRes ? feeInfo.fee : undefined,
        discount: passCheckRes ? passCheckRes.discount : undefined,
        couponCode: passCheckRes ? (passCheckRes.coupon ? passCheckRes.coupon.code : passCheckRes.offer.code) : undefined,
        offerId: passCheckRes ? passCheckRes.offer.id : undefined,
        baseFee,
        commission,
        providerCommission,
        providerRate,
        cut: feeInfo.cut,
        rate,
        idempotencyKey: o.idempotencyKey,
        method,
        /* spaces that accept requests automatically start at "approved"; all others wait for the owner */
        status: sp.instant !== false ? "approved" : "pending",
        approvedAt: sp.instant !== false ? nowMs() : undefined,
        payBy: sp.instant !== false ? nowMs() + payWindowMs() : undefined,
        paymentStatus: "pending",
        createdAt: nowMs(),
      };
      DB.add("bookings", rec);
      if (rec.status === "approved")
        notify(u.email, { type: "approved", tone: "action", title: "Approved — pay to confirm", body: ["", sp.name, " approved your request instantly. Pay ", jodText(rec.fee), " in fees to confirm it."], ref: rec.id, kind: "space", cta: ["Pay ", jodText(rec.fee)], href: "checkout?pay=" + rec.id });
      notify(sp.ownerEmail, { type: "request", tone: "action", title: "New booking request", body: ["", (rec.bookedBy || u.name), " requested ", sp.name, " on ", rec.date, "."], ref: rec.id, kind: "space", cta: rec.status === "pending" ? "Review request" : "View", href: "owner-bookings" });
      return enrichBooking(rec);
    },
    /* step 3: the member pays an approved request (wallet) or a company confirms it on its month-end invoice */
    async payBooking(id, payment = {}) {
      const u = need(["user", "company"]);
      sweepUnpaid();
      const b = DB.find("bookings", id);
      if (!b || (b.userEmail !== u.email && (!u.companyId || b.companyId !== u.companyId))) throw new Error("Booking not found.");
      if (b.paymentStatus === "paid" || b.status === "confirmed") return enrichBooking(b);
      if (b.status === "cancelled") throw new Error("This request has been cancelled or expired.");
      if (b.status !== "approved") throw new Error("The owner has not approved this request yet.");
      if (u.role === "company") { const co = DB.find("companies", u.companyId); if (!co || co.status !== "approved") throw new Error("Your company account is waiting for admin approval."); }
      const sp = DB.find("spaces", b.spaceId) || {};
      if (payment.method === "invoice" && u.role === "company") {
        const inv = DB.patch("bookings", id, { status: "confirmed", method: "invoice", paymentStatus: "pending", paidAt: nowMs(), payBy: undefined });
        notify(sp.ownerEmail, { type: "paid", tone: "success", title: "Booking confirmed", body: ["", (b.bookedBy || "A member"), " confirmed ", sp.name, " on ", b.date, " (company invoice)."], ref: id, href: "owner-bookings" });
        return enrichBooking(inv);
      }
      if (u.role === "company") throw new Error("Company accounts have no wallet. Confirm the booking on your month-end invoice instead.");
      if (payment.method !== "wallet") throw new Error("Card payments require a verified payment provider and are not available yet.");
      let fee = b.fee, cc = null;
      if (payment.coupon) {
        if (u.role !== "user") throw new Error("Codes are available to member accounts.");
        cc = passCheck(u, payment.coupon, { kind: "space", spaceId: b.spaceId, amount: b.fee });
        if (!cc.ok) throw new Error(cc.reason);
        fee = money(b.fee - cc.discount);
      }
      if (walletBalance(u.email) < fee) throw new Error("Your wallet balance is insufficient.");
      const rec = DB.patch("bookings", id, Object.assign({ status: "confirmed", method: "wallet", paymentStatus: "paid", paidAt: nowMs(), walletEmail: u.email, payBy: undefined, fee },
        cc ? { listFee: b.fee, discount: cc.discount, couponCode: cc.coupon ? cc.coupon.code : cc.offer.code, offerId: cc.offer.id } : {}));
      addTx({ email: u.email, type: "booking", amount: -fee, desc: NX.unitLabel({ unitType: b.unitType }) + " booking · " + sp.name, ref: id, method: "wallet" });
      if (cc) passUse(u, cc, id, "space");
      readRef(id);
      notify(sp.ownerEmail, { type: "paid", tone: "success", title: "Payment received", body: ["", (b.bookedBy || "A member"), " paid ", jodText(fee), " for ", sp.name, " on ", b.date, ". The booking is confirmed."], ref: id, href: "owner-bookings" });
      return enrichBooking(rec);
    },
    async bookings() {
      sweepUnpaid();
      const u = me();
      let list = DB.all("bookings");
      if (u.role === "user") list = list.filter((b) => b.userEmail === u.email);
      else if (u.role === "company") list = list.filter((b) => b.companyId === u.companyId);
      else if (u.role === "owner") {
        const ids = ownedSpaceIds(u.email);
        list = list.filter((b) => ids.includes(b.spaceId));
      } else if (u.role !== "admin") list = [];
      return list
        .map(enrichBooking)
        .sort((a, b) => (a.date < b.date ? 1 : a.date > b.date ? -1 : b.createdAt - a.createdAt));
    },
    async booking(id) {
      const b = (await Api.bookings()).find((x) => x.id === id);
      if (!b) throw new Error("Booking not found.");
      return b;
    },
    async spaceBookings(spaceId, date) {
      return DB.all("bookings")
        .filter((b) => b.spaceId === spaceId && b.date === date && isLive(b))
        .map(enrichBooking);
    },
    _refundable(b, who) {
      if (who === "owner") return true;
      return stamp(b.date, "09:00") - nowMs() > settings().cancelHours * 3600000;
    },
    async cancelBooking(id) {
      const u = need(["user", "company", "owner", "admin"]);
      const b = DB.find("bookings", id);
      if (!b) throw new Error("Booking not found.");
      const mine =
        b.userEmail === u.email ||
        b.companyId === u.companyId ||
        (DB.find("spaces", b.spaceId) || {}).ownerEmail === u.email ||
        u.role === "admin";
      if (!mine) throw new Error("You cannot change this booking.");
      if (b.status === "cancelled" || b.status === "completed")
        throw new Error("This booking can no longer be cancelled.");
      const who = u.role === "owner" || u.role === "admin" ? "owner" : "member";
      /* not yet approved = nothing was delivered, so it is always free */
      const free = b.status === "pending" || b.status === "approved" || Api._refundable(b, who);
      const invoiced = b.method === "invoice";
      if (free) {
        /* wallet bookings are refunded to the wallet; invoiced bookings are voided */
        DB.patch("bookings", id, {
          status: "cancelled",
          paymentStatus: "cancelled",
          cancelledBy: u.role,
          refunded: !invoiced && b.paymentStatus === "paid",
          voided: invoiced,
        });
        if (b.walletEmail && !invoiced && b.paymentStatus === "paid")
          addTx({ email: b.walletEmail, type: "refund", amount: b.fee, desc: "Refund · " + id, ref: id, method: b.method === "wallet" ? "wallet" : "card" });
        passRelease(id, !invoiced);
        if (who === "owner") notify(b.userEmail, { type: "declined", tone: "warn", title: b.status === "pending" ? "Request declined" : "Booking cancelled by the space", body: ["", spaceName(b.spaceId), " on ", b.date, "", (b.paymentStatus === "paid" ? ". Your fees were refunded." : ". Nothing was charged.")], ref: id, href: "user-bookings" });
        else if (who === "member") notify((DB.find("spaces", b.spaceId) || {}).ownerEmail, { type: "cancelled", tone: "info", title: "Booking cancelled", body: ["", (b.bookedBy || "A member"), " cancelled ", spaceName(b.spaceId), " on ", b.date, "."], ref: id, href: "owner-bookings" });
        return { refunded: b.paymentStatus === "paid", kept: 0, refund: b.paymentStatus === "paid" ? b.fee : 0 };
      }
      return Api._penaltyBooking(b, "late", u.role);
    },
    /* inside the free window: keep 50%, refund the rest (invoiced bookings stay billable for 50%) */
    _penaltyBooking(b, reason, by) {
      const patch = penaltyPatch(b, reason);
      const back = money(b.fee - patch.fee);
      const invoiced = b.method === "invoice";
      DB.patch("bookings", b.id, Object.assign(patch, { cancelledBy: by, refunded: !invoiced && back > 0, paymentStatus: invoiced ? "pending" : "paid", noShow: reason === "noshow" }));
      if (back > 0 && b.walletEmail && !invoiced)
        addTx({ email: b.walletEmail, type: "refund", amount: back, desc: "Partial refund (50%) · " + b.id, ref: b.id, method: b.method === "wallet" ? "wallet" : "card" });
      passRelease(b.id, false);
      return { refunded: back > 0, kept: patch.fee, refund: back, penalty: reason };
    },
    async markNoShow(kind, id) {
      const u = need(["owner", "expert", "admin"]);
      const today = NX.todayISO;
      if (kind === "space") {
        const b = DB.find("bookings", id);
        if (!b) throw new Error("Booking not found.");
        const sp = DB.find("spaces", b.spaceId) || {};
        if (u.role === "expert") throw new Error("You cannot change this booking.");
        if (u.role === "owner" && sp.ownerEmail !== u.email) throw new Error("This booking belongs to another space.");
        if (b.status !== "confirmed") throw new Error("Only confirmed bookings can be marked as no-show.");
        if (b.date > today) throw new Error("The booking day has not started yet.");
        const r = Api._penaltyBooking(b, "noshow", u.role);
        NX.Auth.audit(u.email, "No-show", id);
        return r;
      }
      const c = DB.find("consultations", id);
      if (!c) throw new Error("Session not found.");
      if (u.role === "owner") throw new Error("You cannot change this session.");
      if (u.role === "expert" && c.expertId !== u.expertId) throw new Error("This session belongs to another expert.");
      if (!["confirmed", "approved"].includes(c.status)) throw new Error("Only accepted sessions can be marked as no-show.");
      if (c.date > today) throw new Error("The session day has not started yet.");
      const r = Api._penaltyConsult(c, "noshow", u.role);
      NX.Auth.audit(u.email, "No-show", id);
      return r;
    },
    _penaltyConsult(c, reason, by) {
      const paidWallet = c.paymentStatus === "paid" && c.method === "wallet";
      if (!paidWallet) {
        /* nothing was charged yet: close it without a fee */
        DB.patch("consultations", c.id, { status: "cancelled", paymentStatus: "cancelled", cancelledBy: by, noShow: reason === "noshow" });
        passRelease(c.id, false);
        return { refunded: false, kept: 0, refund: 0, penalty: reason };
      }
      const patch = penaltyPatch(c, reason);
      const back = money(c.fee - patch.fee);
      DB.patch("consultations", c.id, Object.assign(patch, { cancelledBy: by, noShow: reason === "noshow" }));
      if (back > 0 && c.walletEmail)
        addTx({ email: c.walletEmail, type: "refund", amount: back, desc: "Partial refund (50%) · " + c.id, ref: c.id, method: "wallet" });
      passRelease(c.id, false);
      return { refunded: back > 0, kept: patch.fee, refund: back, penalty: reason };
    },
    async setBookingStatus(id, status) {
      const u = need(["owner", "admin"]);
      const b = DB.find("bookings", id);
      if (!b) throw new Error("Booking not found.");
      const sp = DB.find("spaces", b.spaceId);
      if (u.role === "owner" && sp.ownerEmail !== u.email)
        throw new Error("This booking belongs to another space.");
      if (status === "cancelled") return Api.cancelBooking(id);
      if (status === "confirmed" || status === "approved") {
        /* the owner's "Approve": the request now waits for the member's payment */
        if (b.status !== "pending") throw new Error("Only requests waiting for approval can be approved.");
        DB.patch("bookings", id, b.paymentStatus === "paid" ? { status: "confirmed", approvedAt: nowMs() } : { status: "approved", approvedAt: nowMs(), payBy: nowMs() + payWindowMs() });
        if (b.paymentStatus !== "paid") notify(b.userEmail, { type: "approved", tone: "action", title: "Approved — pay to confirm", body: ["", sp.name, " approved your request for ", b.date, ". Pay ", jodText(b.fee), " in fees to confirm it."], ref: id, kind: "space", cta: ["Pay ", jodText(b.fee)], href: "checkout?pay=" + id });
        return null;
      }
      if (status !== "completed") throw new Error("Unknown status.");
      if (b.status !== "confirmed") throw new Error("Only paid bookings can be completed.");
      DB.patch("bookings", id, { status });
      return null;
    },

    /* ================= service tickets ================= */
    async tickets(f) {
      const u = me();
      const all = DB.all("tickets");
      if (f && f.mine)
        return all
          .filter((t) => t.userEmail === u.email)
          .map((t) => Object.assign({ mine: true }, t));
      return all.filter((t) => t.spaceId === f.spaceId);
    },
    async addTickets(list) {
      const u = need(["user", "company"]);
      const all = DB.all("tickets");
      let id = Math.max(100, ...all.map((t) => t.id)) + 1;
      const made = list.map((t) => ({
        id: id++,
        spaceId: t.spaceId,
        deskId: t.deskId,
        type: t.type,
        note: t.note || "",
        status: "new",
        userEmail: u.email,
        at: nowMs(),
      }));
      DB.save("tickets", all.concat(made));
      return made;
    },
    async setTicketStatus(id, status) {
      need(["owner", "admin"]);
      DB.patch("tickets", id, { status });
      return null;
    },

    /* ================= consultations ================= */
    async consults() {
      sweepUnpaid();
      const u = me();
      let list = DB.all("consultations");
      if (u.role === "user") list = list.filter((c) => c.userEmail === u.email);
      else if (u.role === "company") list = list.filter((c) => c.companyId === u.companyId);
      else if (u.role === "expert") list = list.filter((c) => c.expertId === u.expertId);
      else if (u.role !== "admin") list = [];
      return list
        .map(enrichConsult)
        .sort((a, b) => (a.date < b.date ? 1 : a.date > b.date ? -1 : a.time < b.time ? 1 : -1));
    },
    async consultQuote(expertId) {
      const e = DB.find("experts", expertId);
      if (!e || e.status !== "approved") throw new Error("This expert is not available.");
      const baseFee = money(e.rate);
      const rate = expertUserFeeRate();
      const providerRate = expertCommissionRate();
      const commission = money((baseFee * rate) / 100);
      const providerCommission = money((baseFee * providerRate) / 100);
      return { expert: e, baseFee, commission, providerCommission, providerRate, fee: money(baseFee + commission), cut: money(commission + providerCommission), rate };
    },
    async addConsult(c) {
      /* backwards-compatible: addConsult({expertId, slot:{date,time}, ...}) */
      return Api.bookConsult(c);
    },
    async bookConsult(o) {
      const u = need(["user", "company"]);
      const cfg = settings();
      if (cfg.maintenance)
        throw new Error("Bookings are paused while the platform is under maintenance.");
      const e = DB.find("experts", o.expertId);
      if (!e || e.status !== "approved") throw new Error("This expert is not available.");
      if (!o.topic || o.topic.trim().length < 5)
        throw new Error("Describe what you need help with (at least a few words).");
      if (!Api._slotList(e).some((s) => s.date === o.date && s.time === o.time))
        throw new Error("That time slot was just taken. Pick another.");
      if (u.role === "company") {
        const co = DB.find("companies", u.companyId);
        if (!co || co.status !== "approved")
          throw new Error("Your company account is waiting for admin approval.");
      }
      const baseFee = money(e.rate);
      const rate = expertUserFeeRate();
      const providerRate = expertCommissionRate();
      const commission = money((baseFee * rate) / 100);
      const providerCommission = money((baseFee * providerRate) / 100);
      const rec = {
        id: DB.nextId("C-", "consultations", 2000),
        expertId: e.id,
        userEmail: u.email,
        bookedBy: o.bookedBy || u.name,
        companyId: u.role === "company" ? u.companyId : undefined,
        payer: u.role === "company" ? "company" : "user",
        walletEmail: u.role === "company" ? undefined : u.email,
        date: o.date,
        time: o.time,
        mode: o.mode || "online",
        spaceId: o.mode === "space" ? o.spaceId || e.spaceId : undefined,
        topic: o.topic.trim(),
        notes: o.notes || "",
        fee: money(baseFee + commission),
        baseFee,
        commission,
        providerCommission,
        providerRate,
        cut: money(commission + providerCommission),
        rate,
        paymentStatus: "not_started",
        status: "requested",
        createdAt: nowMs(),
      };
      DB.add("consultations", rec);
      notify(expertEmailOf(e.id), { type: "request", tone: "action", title: "New session request", body: ["", (rec.bookedBy || u.name), " asked for a session on ", rec.date, " at ", (rec.time || ""), "."], ref: rec.id, cta: "Review request", href: "expert-meetings" });
      return enrichConsult(rec);
    },
    async payConsult(id, payment = {}) {
      const u = need(["user", "company"]);
      const c = DB.find("consultations", id);
      if (!c || (c.userEmail !== u.email && (!u.companyId || c.companyId !== u.companyId))) throw new Error("Session not found.");
      if (c.paymentStatus === "paid") return enrichConsult(c);
      if (c.status !== "approved") throw new Error("The expert must approve this request before payment.");
      if (payment.method === "invoice" && u.role === "company") {
        const billed = DB.patch("consultations", id, { status: "confirmed", method: "invoice", paymentStatus: "pending", paidAt: nowMs(), walletEmail: undefined });
        notify(expertEmailOf(c.expertId), { type: "paid", tone: "success", title: "Session confirmed", body: ["", (c.bookedBy || "A member"), " confirmed the session on ", c.date, "."], ref: id, href: "expert-meetings" });
        return enrichConsult(billed);
      }
      if (u.role === "company") throw new Error("Company accounts have no wallet. Confirm the booking on your month-end invoice instead.");
      if (payment.method !== "wallet") throw new Error("Card payments require a verified payment provider and are not available yet.");
      let cc = null, payFee = c.fee;
      if (payment.coupon) {
        cc = passCheck(u, payment.coupon, { kind: "consult", expertId: c.expertId, amount: c.fee });
        if (!cc.ok) throw new Error(cc.reason);
        payFee = money(c.fee - cc.discount);
      }
      if (walletBalance(u.email) < payFee) throw new Error("Your wallet balance is insufficient.");
      const updated = DB.patch("consultations", id, Object.assign({ status: "confirmed", method: "wallet", paymentStatus: "paid", paidAt: nowMs(), walletEmail: u.email }, cc ? { fee: payFee, listFee: c.fee, discount: cc.discount, couponCode: cc.coupon ? cc.coupon.code : cc.offer.code, offerId: cc.offer.id } : {}));
      addTx({ email: u.email, type: "consultation", amount: -payFee, desc: "Expert session", ref: id, method: "wallet" });
      if (cc) passUse(u, cc, id, "consult");
      readRef(id);
      notify(expertEmailOf(c.expertId), { type: "paid", tone: "success", title: "Payment received", body: ["", (c.bookedBy || "A member"), " paid ", jodText(payFee), " for the session on ", c.date, ". It is confirmed."], ref: id, href: "expert-meetings" });
      return enrichConsult(updated);
    },
    async setConsultStatus(id, status) {
      const u = need(["expert", "user", "company", "admin"]);
      const c = DB.find("consultations", id);
      if (!c) throw new Error("Session not found.");
      if (u.role === "expert" && c.expertId !== u.expertId)
        throw new Error("This session belongs to another expert.");
      if (u.role === "user" && c.userEmail !== u.email)
        throw new Error("You cannot change this session.");
      if (u.role === "company" && c.companyId !== u.companyId)
        throw new Error("You cannot change this session.");
      if (["completed", "declined", "cancelled"].includes(c.status))
        throw new Error("This session is already closed.");
      if ((u.role === "user" || u.role === "company") && status !== "cancelled")
        throw new Error("Members can only cancel sessions.");
      if (u.role === "expert" && !["approved", "confirmed", "declined", "completed"].includes(status))
        throw new Error("Unknown status.");
      if (u.role === "admin" && !["approved", "declined", "completed", "cancelled"].includes(status))
        throw new Error("Unknown status.");
      /* member cancels a PAID session inside the free window -> 50% policy */
      if (status === "cancelled" && (u.role === "user" || u.role === "company") && c.status === "confirmed" && c.paymentStatus === "paid" && stamp(c.date, c.time) - nowMs() < freeCancelMs())
        return Api._penaltyConsult(c, "late", u.role);
      DB.patch("consultations", id, { status, ...(status === "approved" ? { approvedAt: nowMs(), payBy: nowMs() + payWindowMs() } : {}), ...(status === "cancelled" || status === "declined" ? { paymentStatus: "cancelled" } : {}) });
      if (status === "approved") notify(c.userEmail, { type: "approved", tone: "action", title: "Approved — pay to confirm", body: ["Your expert approved the session on ", c.date, ". Pay ", jodText(c.fee), " in fees to confirm it."], ref: id, kind: "session", cta: ["Pay ", jodText(c.fee)], href: "user-bookings?tab=sessions&payConsult=" + id });
      if (status === "declined" && u.role !== "user") notify(c.userEmail, { type: "declined", tone: "warn", title: "Session request declined", body: ["The expert could not take the session on ", c.date, ". Nothing was charged."], ref: id, href: "user-bookings?tab=sessions" });
      if (status === "declined" || status === "cancelled") passRelease(id, c.paymentStatus === "paid" && c.method === "wallet");
      if ((status === "declined" || status === "cancelled") && c.paymentStatus === "paid" && c.method === "wallet" && c.walletEmail)
        addTx({
          email: c.walletEmail,
          type: "refund",
          amount: c.fee,
          desc: "Refund · " + id,
          ref: id,
          method: c.method === "wallet" ? "wallet" : "card",
        });
      return null;
    },

    /* ================= NEXUS Pass: points, offers, coupons (tab-session storage) =================
       One ledger (points), one offers catalogue (offers), reward coupons (coupons) and one usage record per
       applied code (offerUses). Points are DERIVED from real bookings/sessions, never typed in by the UI, and every
       write has a unique key so repeating an event (double completion, double click) cannot pay or redeem twice.
       A front-end cannot make this tamper-proof: production must run these same rules on a server. */
    _pass: null,
    async passSync() {
      return passSync(need("user"));
    },
    async pass() {
      const u = need("user");
      passSync(u);
      return passSnapshot(u);
    },
    async passValidate(code, ctx) {
      const u = need("user");
      const r = passCheck(u, code, ctx);
      return r.ok ? { ok: true, discount: r.discount, title: r.offer.title, code: String(code).trim().toUpperCase(), fee: money(ctx.amount - r.discount) } : { ok: false, reason: r.reason };
    },
    async passRedeem(offerId) {
      const u = need("user");
      passSync(u);
      const o = passOffers().find((x) => x.id === offerId);
      if (!o || o.audience !== "reward") throw new Error("This reward is not available.");
      const st = offerState(u, o, passStats(u));
      if (st.state !== "available") throw new Error(st.reason || "This reward cannot be redeemed right now.");
      const id = DB.nextId("CP-", "coupons", 3000);
      const code = "NXP-" + Math.abs(parseInt(NX.hash(id + u.email), 10)).toString(36).toUpperCase().padStart(6, "0").slice(0, 6);
      const ledger = passAddPoints({ email: u.email, kind: "redeem", points: -o.pointsCost, ref: id, key: "red:" + id, note: "Reward · " + o.title });
      if (!ledger) throw new Error("This redemption was already recorded.");
      const exp = o.validDays ? NX.isoOffset(o.validDays) : o.expires;
      const cp = DB.add("coupons", { id, email: u.email, offerId: o.id, code, status: "unused", createdAt: nowMs(), expires: exp });
      return cp;
    },

    /* ================= wallet, payouts, invoices ================= */
    async wallet() {
      const u = need("user"); /* companies have no wallet: they are billed on the month-end invoice */
      const items = DB.all("transactions")
        .filter((t) => t.email === u.email)
        .map((t) => {
          if (!t.ref || !["booking", "consultation"].includes(t.type)) return t;
          const rec = DB.find(t.type === "booking" ? "bookings" : "consultations", t.ref);
          if (!rec || !Number.isFinite(rec.baseFee)) return t;
          return Object.assign({}, t, { breakdown: { baseFee: rec.baseFee, commission: Number.isFinite(rec.commission) ? rec.commission : rec.cut, rate: Number.isFinite(rec.rate) ? rec.rate : null } });
        })
        .sort((a, b) => b.at - a.at);
      const spent = money(
        -items
          .filter((t) => t.type !== "topup")
          .reduce((a, t) => a + t.amount, 0),
      );
      return {
        balance: walletBalance(u.email),
        transactions: items,
        spent,
        topups: money(items.filter((t) => t.type === "topup").reduce((a, t) => a + t.amount, 0)),
      };
    },
    /* company month-end invoices what is billed and not yet settled, plus what was settled */
    async companyBilling() {
      const u = need("company");
      const rows = DB.all("bookings").filter((b) => b.companyId === u.companyId && b.method === "invoice").map((b) => ({ id: b.id, kind: "space", title: spaceName(b.spaceId), date: b.date, fee: b.fee, status: b.status, paymentStatus: b.paymentStatus }))
        .concat(DB.all("consultations").filter((c) => c.companyId === u.companyId && c.method === "invoice").map((c) => ({ id: c.id, kind: "expert", title: (DB.find("experts", c.expertId) || {}).name || "Expert", date: c.date, fee: c.fee, status: c.status, paymentStatus: c.paymentStatus })));
      const open = rows.filter((r) => r.paymentStatus === "pending");
      const co = DB.find("companies", u.companyId) || {};
      const monthKey = NX.todayISO.slice(0, 7);
      const monthSpend = money(rows.filter((r) => r.paymentStatus !== "cancelled" && r.date.slice(0, 7) === monthKey).reduce((a, r) => a + r.fee, 0));
      return {
        items: rows.sort((a, b) => (a.date < b.date ? 1 : -1)),
        outstanding: money(open.reduce((a, r) => a + r.fee, 0)),
        settled: money(rows.filter((r) => r.paymentStatus === "paid").reduce((a, r) => a + r.fee, 0)),
        openCount: open.length,
        budget: Number(co.monthlyBudget) || 0,
        monthSpend,
      };
    },
    /* only: marks the open invoices as settled outside NEXUS; no money moves */
    async settleInvoices() {
      const u = need("company");
      let n = 0;
      DB.all("bookings").filter((b) => b.companyId === u.companyId && b.method === "invoice" && b.paymentStatus === "pending").forEach((b) => { DB.patch("bookings", b.id, { paymentStatus: "paid" }); n++; });
      DB.all("consultations").filter((c) => c.companyId === u.companyId && c.method === "invoice" && c.paymentStatus === "pending").forEach((c) => { DB.patch("consultations", c.id, { paymentStatus: "paid" }); n++; });
      return n;
    },
    async topUp(amount) {
      const u = need("user");
      const n = Number(amount);
      if (!(n >= 5 && n <= 2000)) throw new Error("Enter an amount between 5 and 2,000 JOD.");
      addTx({ email: u.email, type: "topup", amount: money(n), desc: "Wallet funds added · simulated balance only", method: "wallet" });
      return walletBalance(u.email);
    },
    async earnings() {
      const u = need(["expert", "owner"]);
      return earnings(u.email, u.role);
    },
    async requestPayout(amount, method) {
      const u = need(["expert", "owner"]);
      const e = earnings(u.email, u.role);
      const n = money(Number(amount));
      const min = settings().minPayout;
      if (!(n >= min)) throw new Error("The minimum payout is JOD " + min + ".");
      if (n > e.available)
        throw new Error("You can withdraw up to JOD " + e.available.toFixed(2) + " right now.");
      if (!method || method.trim().length < 4)
        throw new Error("Enter bank details (e.g. IBAN ending).");
      const p = {
        id: DB.nextId("P-", "payouts", 3000),
        email: u.email,
        name: u.name,
        role: u.role,
        amount: n,
        method: method.trim(),
        status: "requested",
        at: nowMs(),
        resolvedAt: null,
        note: "",
      };
      DB.add("payouts", p);
      return p;
    },
    async invoices() {
      const u = need(["user", "company"]);
      const out = [];
      DB.all("bookings")
        .filter((b) => b.userEmail === u.email || (u.companyId && b.companyId === u.companyId))
        .forEach((b) => out.push(Api._invoiceFrom(b, "booking", u)));
      DB.all("consultations")
        .filter((c) => c.userEmail === u.email || (u.companyId && c.companyId === u.companyId))
        .forEach((c) => out.push(Api._invoiceFrom(c, "consultation", u)));
      return out.sort((a, b) => b.at - a.at);
    },
    _invoiceFrom(rec, kind, u) {
      const isB = kind === "booking";
      const who = u || {};
      const company = who.companyId ? DB.find("companies", who.companyId) : null;
      const desc = isB
        ? spaceName(rec.spaceId) +
          " · " +
          rec.deskIds.join(", ") +
          " · " +
          NX.fmtDate(rec.date, { day: "numeric", month: "short", year: "numeric" }) +
          (rec.durationType === "hourly" ? " · " + rec.startTime + "–" + rec.endTime : " · Full day")
        : "Expert session with " +
          ((DB.find("experts", rec.expertId) || {}).name || "expert") +
          " · " +
          NX.fmtDate(rec.date, { day: "numeric", month: "short", year: "numeric" }) +
          " " +
          rec.time;
      const priceLines = Number.isFinite(rec.baseFee) && Number.isFinite(rec.commission ?? rec.cut)
        ? [
            { desc: (isB ? "Workspace" : "Expert") + " base price", qty: 1, unit: rec.baseFee, total: rec.baseFee },
            { desc: "Service fee (" + (Number.isFinite(rec.rate) ? rec.rate : money(((rec.commission ?? rec.cut) / rec.baseFee) * 100)) + "%)", qty: 1, unit: rec.commission ?? rec.cut, total: rec.commission ?? rec.cut },
          ].concat((rec.serviceLines || []).filter((l) => l.price > 0).map((l) => ({ desc: "Service · " + l.name, qty: 1, unit: l.price, total: l.price })))
        : [{ desc, qty: 1, unit: rec.fee, total: rec.fee }];
      const refunded = money(DB.all("transactions").filter((t) => t.ref === rec.id && t.type === "refund").reduce((sum, t) => sum + t.amount, 0));
      if (refunded > 0) priceLines.push({ desc: "Refund", qty: 1, unit: -refunded, total: -refunded });
      return {
        no: "INV-" + rec.id.replace("-", ""),
        ref: rec.id,
        kind,
        at: rec.createdAt,
        status: refunded >= rec.fee && refunded > 0 ? "cancelled" : rec.paymentStatus || rec.status,
        paymentStatus: rec.paymentStatus || (rec.method === "wallet" ? "paid" : "pending"),
        amount: money(rec.fee - refunded),
        method: rec.method,
        billTo: company ? company.name : who.name,
        billEmail: who.email,
        lines: priceLines,
      };
    },
    async invoice(ref) {
      const list = await Api.invoices();
      const i = list.find((x) => x.ref === ref);
      if (!i) throw new Error("Invoice not found.");
      return i;
    },

    /* ================= messaging ================= */
    async threads() {
      restoreDemoThreads();
      const u = me();
      return DB.all("threads")
        .filter((t) => t.participants.some((p) => p.email === u.email))
        .map((t) => {
          const last = t.messages[t.messages.length - 1];
          const other = t.participants.filter((p) => p.email !== u.email);
          const readAt = (t.reads || {})[u.email] || 0;
          const unread = t.messages.filter((m) => m.from !== u.email && m.at > readAt).length;
          return Object.assign({}, t, { other, last, unread });
        })
        .sort((a, b) => b.last.at - a.last.at);
    },
    /* notifications for the signed-in person (newest first) */
    async notifications() {
      const u = NX.Auth.user();
      if (!u) return [];
      sweepUnpaid();
      return DB.all("notifications").filter((n) => n.email === u.email).sort((a, b) => b.at - a.at).slice(0, 40);
    },
    async markNotificationsRead(id) {
      const u = NX.Auth.user();
      if (!u) return;
      DB.save("notifications", DB.all("notifications").map((n) => (n.email === u.email && (!id || n.id === id) ? Object.assign({}, n, { read: true }) : n)));
    },
    async unread() {
      if (!NX.Auth.user()) return 0;
      return (await Api.threads()).reduce((a, t) => a + t.unread, 0);
    },
    async markRead(id) {
      restoreDemoThreads();
      const u = me();
      const t = DB.find("threads", id);
      if (!t) return;
      DB.patch("threads", id, { reads: Object.assign({}, t.reads, { [u.email]: nowMs() }) });
      saveDemoThreads();
    },
    async sendMessage(id, text) {
      restoreDemoThreads();
      const u = me();
      const t = DB.find("threads", id);
      if (!t || !t.participants.some((p) => p.email === u.email))
        throw new Error("Conversation not found.");
      const msg = String(text || "").trim();
      if (!msg) throw new Error("Write a message first.");
      if (msg.length > 1500) throw new Error("Messages can be up to 1,500 characters.");
      const m = { id: "m" + nowMs().toString(36), from: u.email, text: msg, at: nowMs() };
      DB.patch("threads", id, (x) => ({
        messages: x.messages.concat(m),
        reads: Object.assign({}, x.reads, { [u.email]: m.at }),
      }));
      saveDemoThreads();
      return m;
    },
    async contacts() {
      const u = me();
      const list = [];
      const add = (email, name, role, hint) => {
        if (email !== u.email && !list.some((c) => c.email === email))
          list.push({ email, name, role, hint });
      };
      const users = DB.all("users");
      const admin = users.find((x) => x.role === "admin");
      if (u.role === "user" || u.role === "company") {
        DB.all("experts")
          .filter((e) => e.status === "approved")
          .forEach((e) => add(e.email, e.name, "expert", e.title));
        DB.all("spaces")
          .filter((s) => s.status === "approved")
          .forEach((s) => {
            const o = users.find((x) => x.email === s.ownerEmail);
            if (o) add(o.email, o.name, "owner", "Owner · " + s.name);
          });
      } else if (u.role === "expert") {
        DB.all("consultations")
          .filter((c) => c.expertId === u.expertId)
          .forEach((c) => {
            const m = users.find((x) => x.email === c.userEmail);
            if (m)
              add(
                m.email,
                c.companyId ? (DB.find("companies", c.companyId) || m).name : m.name,
                m.role,
                "Client",
              );
          });
      } else if (u.role === "owner") {
        const ids = ownedSpaceIds(u.email);
        DB.all("bookings")
          .filter((b) => ids.includes(b.spaceId))
          .forEach((b) => {
            const m = users.find((x) => x.email === b.userEmail);
            if (m)
              add(
                m.email,
                b.companyId ? (DB.find("companies", b.companyId) || m).name : m.name,
                m.role,
                "Guest",
              );
          });
      } else {
        users.forEach((x) => add(x.email, x.name, x.role, NX.ROLES[x.role].label));
      }
      if (admin && u.role !== "admin") add(admin.email, "NEXUS Support", "admin", "Platform team");
      return list;
    },
    async startThread(o) {
      restoreDemoThreads();
      const u = me();
      const to = (await Api.contacts()).find((c) => c.email === o.to);
      if (!to) throw new Error("You cannot message this person.");
      const msg = String(o.text || "").trim();
      if (!msg) throw new Error("Write a message first.");
      const existing = DB.all("threads").find(
        (t) =>
          t.participants.some((p) => p.email === to.email) &&
          t.participants.some((p) => p.email === u.email) &&
          (t.subject || "") === (o.subject || ""),
      );
      if (existing) {
        await Api.sendMessage(existing.id, msg);
        return existing.id;
      }
      const t = {
        id: DB.nextId("th", "threads", 10),
        subject: (o.subject || "New conversation").slice(0, 80),
        participants: [
          {
            email: u.email,
            name: u.role === "company" ? (DB.find("companies", u.companyId) || u).name : u.name,
            role: u.role,
          },
          { email: to.email, name: to.name, role: to.role },
        ],
        ctx: o.ctx || {},
        reads: { [u.email]: nowMs() },
        messages: [{ id: "m" + nowMs().toString(36), from: u.email, text: msg, at: nowMs() }],
      };
      DB.add("threads", t);
      saveDemoThreads();
      return t.id;
    },

    /* ================= favorites ================= */
    async favorites() {
      const u = need(["user", "company", "expert"]);
      const f = DB.obj("favorites")[u.email] || { spaces: [], experts: [] };
      return { spaces: f.spaces || [], experts: f.experts || [] };
    },
    async toggleFavorite(kind, id) {
      const u = need(["user", "company", "expert"]);
      const all = DB.obj("favorites");
      const f = all[u.email] || { spaces: [], experts: [] };
      const key = kind === "expert" ? "experts" : "spaces";
      const on = !f[key].includes(id);
      f[key] = on ? f[key].concat(id) : f[key].filter((x) => x !== id);
      all[u.email] = f;
      DB.save("favorites", all);
      return on;
    },

    /* ================= feedback ================= */
    async addFeedback(o) {
      const u = me();
      const rating = Number(o.rating);
      if (!(rating >= 1 && rating <= 5)) throw new Error("Choose a star rating.");
      const text = String(o.text || "").trim();
      if (text.length < 10) throw new Error("Please write at least 10 characters.");
      if (text.length > 800) throw new Error("Feedback can be up to 800 characters.");
      if (o.refId && DB.all("feedback").some((f) => f.refId === o.refId && f.from === u.email))
        throw new Error("You already left feedback for this.");
      const f = {
        id: DB.nextId("F-", "feedback", 6000),
        kind: o.kind,
        refId: o.refId || "",
        targetId: o.targetId || "",
        from: u.email,
        fromName: o.bookedBy || u.name,
        role: u.role,
        rating,
        tags: o.tags || [],
        text,
        at: nowMs(),
      };
      DB.add("feedback", f);
      return f;
    },
    async feedbackList() {
      const u = me();
      const all = DB.all("feedback");
      let list = [];
      if (u.role === "company") list = all.filter((f) => f.from === u.email);
      else if (u.role === "user") list = all.filter((f) => f.from === u.email);
      else if (u.role === "owner") {
        const ids = ownedSpaceIds(u.email);
        list = all.filter((f) => f.kind === "space" && ids.includes(f.targetId));
      } else if (u.role === "expert")
        list = all.filter((f) => f.kind === "expert" && f.targetId === u.expertId);
      else list = all;
      return list
        .map((f) =>
          Object.assign({}, f, {
            targetName:
              f.kind === "space"
                ? spaceName(f.targetId)
                : f.kind === "expert"
                  ? (DB.find("experts", f.targetId) || {}).name
                  : "NEXUS platform",
          }),
        )
        .sort((a, b) => b.at - a.at);
    },
    async pendingReviews() {
      const u = need(["user", "company"]);
      const given = DB.all("feedback")
        .filter((f) => f.from === u.email)
        .map((f) => f.refId);
      const mineB = (await Api.bookings())
        .filter((b) => b.status === "completed" && !given.includes(b.id))
        .map((b) => ({
          kind: "space",
          refId: b.id,
          targetId: b.spaceId,
          title: b.spaceName,
          date: b.date,
          bookedBy: b.bookedBy,
        }));
      const mineC = (await Api.consults())
        .filter((c) => c.status === "completed" && !given.includes(c.id))
        .map((c) => ({
          kind: "expert",
          refId: c.id,
          targetId: c.expertId,
          title: c.expertName,
          date: c.date,
          bookedBy: c.bookedBy,
        }));
      return mineB.concat(mineC).sort((a, b) => (a.date < b.date ? 1 : -1));
    },

    /* ================= profile & settings ================= */
    async me() {
      return clone(me());
    },
    /* Partial update of the signed-in user's own profile (name, phone, city, bio, photo + role extras).
       The record to change always comes from the session (me()); a userId that is not yours is refused. */
    async updateProfile(p) {
      const u = me();
      if (p.userId && p.userId !== u.id) throw new Error("You can only edit your own profile.");
      const EXTRA = { owner: ["businessName"], company: ["jobTitle"], admin: ["jobTitle"], expert: [], user: [] };
      const patch = {};
      if ("name" in p) {
        const name = String(p.name || "").trim();
        if (name.length < 2) throw new Error("Enter your full name.");
        patch.name = name.slice(0, 60);
      }
      if ("phone" in p) {
        const ph = String(p.phone || "").trim();
        if (ph && !/^[+\d\s()-]{7,20}$/.test(ph)) throw new Error("Enter a valid phone number.");
        patch.phone = ph;
      }
      if ("city" in p) patch.city = String(p.city || "").slice(0, 40);
      if ("bio" in p) patch.bio = String(p.bio || "").slice(0, 300);
      (EXTRA[u.role] || []).forEach((k) => {
        if (k in p) patch[k] = String(p[k] || "").trim().slice(0, 80);
      });
      if ("avatar" in p) {
        const a = String(p.avatar || "");
        if (a && !/^data:image\/(png|jpe?g|webp);base64,[A-Za-z0-9+/=]+$/.test(a))
          throw new Error("Choose a JPG, PNG or WebP image.");
        if (a.length > 300000) throw new Error("Choose an image smaller than 3 MB.");
        patch.avatar = a;
      }
      DB.patch("users", u.id, patch);
      if (patch.name && u.role === "expert") DB.patch("experts", u.expertId, { name: patch.name });
      return clone(me());
    },
    async updateUserProfile(p) {
      return Api.updateProfile(p);
    },
    async changeUserPassword(oldPass, newPass) {
      return Api.changePassword(oldPass, newPass);
    },
    async changePassword(oldPass, newPass) {
      const u = me();
      if (u.ph !== NX.hash(oldPass)) throw new Error("Your current password is incorrect.");
      if (String(newPass).length < 8 || !/\d/.test(newPass) || !/[A-Za-z]/.test(newPass))
        throw new Error("Use at least 8 characters with letters and numbers.");
      DB.patch("users", u.id, { ph: NX.hash(newPass) });
    },
    async prefs() {
      const u = me();
      return Object.assign(
        {
          emailNotif: true,
          pushNotif: false,
          marketing: false,
          bookingAlerts: true,
          timezone: "Asia/Amman",
        },
        DB.obj("prefs")[u.email] || {},
      );
    },
    async savePrefs(p) {
      const u = me();
      const all = DB.obj("prefs");
      all[u.email] = p;
      DB.save("prefs", all);
    },
    async closeAccount() {
      const u = me();
      if (u.role === "admin") throw new Error("Admin accounts cannot be closed here.");
      DB.patch("users", u.id, { status: "suspended", closedByUser: true });
      NX.Auth.logout();
    },
    async addSupport(o) {
      const u = me();
      if (!o.subject || o.subject.trim().length < 4) throw new Error("Add a short subject.");
      if (!o.message || o.message.trim().length < 10)
        throw new Error("Describe the problem in at least 10 characters.");
      const s = {
        id: DB.nextId("S-", "support", 7000),
        email: u.email,
        name: u.name,
        role: u.role,
        category: o.category || "General",
        subject: o.subject.trim(),
        message: o.message.trim(),
        status: "open",
        at: nowMs(),
        reply: "",
      };
      DB.add("support", s);
      return s;
    },
    async supportList() {
      const u = me();
      const all = DB.all("support");
      return (u.role === "admin" ? all : all.filter((s) => s.email === u.email)).sort(
        (a, b) => b.at - a.at,
      );
    },
    async replySupport(id, reply) {
      need("admin");
      if (!reply || reply.trim().length < 3) throw new Error("Write a reply first.");
      DB.patch("support", id, { reply: reply.trim(), status: "resolved" });
    },

    /* expert */
    async myExpert() {
      const u = need("expert");
      return clone(DB.find("experts", u.expertId));
    },
    async updateExpert(p) {
      const u = need("expert");
      if (!p.title || p.title.trim().length < 4) throw new Error("Add a professional headline.");
      if (!(Number(p.rate) >= 5 && Number(p.rate) <= 300))
        throw new Error("Session rate must be between JOD 5 and JOD 300.");
      if (!p.skills || !p.skills.length) throw new Error("Pick at least one specialty.");
      if (!p.modes || !p.modes.length) throw new Error("Pick at least one session type.");
      return DB.patch("experts", u.expertId, {
        title: p.title.trim(),
        bio: (p.bio || "").slice(0, 600),
        rate: Number(p.rate),
        skills: p.skills,
        modes: p.modes,
        languages: p.languages || ["Arabic", "English"],
        city: p.city || "",
        why: (p.why || "").slice(0, 120) || DB.find("experts", u.expertId).why,
      });
    },
    async saveAvailability(avail) {
      const u = need("expert");
      if (!avail.days.length || !avail.times.length)
        throw new Error("Choose at least one day and one time.");
      DB.patch("experts", u.expertId, { avail });
    },

    /* company */
    async myCompany() {
      const u = need("company");
      return clone(DB.find("companies", u.companyId));
    },
    async updateCompany(p) {
      const u = need("company");
      if (!p.name || p.name.trim().length < 2) throw new Error("Enter the company name.");
      return DB.patch("companies", u.companyId, {
        name: p.name.trim(),
        industry: p.industry,
        size: p.size,
        city: p.city,
        taxId: p.taxId || "",
        website: p.website || "",
        monthlyBudget: Math.max(0, Number(p.monthlyBudget) || 0),
      });
    },
    async addTeamMember(m) {
      const u = need("company");
      if (!m.name || m.name.trim().length < 2) throw new Error("Enter the member's name.");
      if (!/^\S+@\S+\.\S+$/.test(m.email || "")) throw new Error("Enter a valid work email.");
      const co = DB.find("companies", u.companyId);
      if (co.team.some((t) => t.email.toLowerCase() === m.email.toLowerCase()))
        throw new Error("This person is already on your team.");
      co.team.push({
        id: "m" + nowMs().toString(36),
        name: m.name.trim(),
        email: m.email.trim(),
        title: m.title || "Team member",
        admin: false,
      });
      DB.patch("companies", co.id, { team: co.team });
    },
    async removeTeamMember(id) {
      const u = need("company");
      const co = DB.find("companies", u.companyId);
      const t = co.team.find((x) => x.id === id);
      if (t && t.admin) throw new Error("The account admin cannot be removed.");
      DB.patch("companies", co.id, { team: co.team.filter((x) => x.id !== id) });
    },

    /* owner */
    async mySpaces() {
      const u = need("owner");
      return DB.all("spaces")
        .filter((s) => s.ownerEmail === u.email)
        .map((s) => Object.assign(spaceView(s, NX.todayISO), { raw: clone(s) }));
    },
    async addSpace(d) {
      const u = need("owner");
      if (!d.name || d.name.trim().length < 3) throw new Error("Give your space a name.");
      if (!(d.desks >= 1 && d.desks <= 80)) throw new Error("Desk count must be between 1 and 80.");
      if (!(d.price >= 1 && d.price <= 200))
        throw new Error("Daily price must be between JOD 1 and JOD 200.");
      if (!Array.isArray(d.docs) || !d.docs.length) throw new Error("Upload a document that proves you own or manage this space.");
      const id = DB.nextId("s", "spaces", 7);
      const sp = {
        id,
        name: d.name.trim(),
        area: d.area.trim(),
        city: d.city,
        price: Number(d.price),
        desks: Number(d.desks),
        quiet: d.quiet,
        rating: null,
        hue: NX.hue(d.name),
        am: d.am || [],
        load: 0,
        ownerEmail: u.email,
        status: "pending",
        paused: false,
        instant: true,
        isNew: true,
        description: d.description || "",
        photos: (Array.isArray(d.photos) ? d.photos : []).filter((u) => typeof u === "string" && /^data:image\/(jpeg|png|webp);base64,/.test(u) && u.length < 400000).slice(0, 5),
        address: d.area.trim() + ", " + d.city,
        hours: d.hours || "Sun–Thu 09:00–18:00",
        created: nowMs(),
      };
      buildPlan(sp, 90 + DB.all("spaces").length);
      NX.buildRooms(sp);
      DB.add("spaces", sp);
      DB.add("approvals", {
        id: DB.nextId("A-", "approvals", 4000),
        type: "space",
        refId: id,
        title: sp.name,
        subtitle: "New workspace · " + sp.desks + " desks · JOD " + sp.price + "/day",
        docType: d.docType || "Proof of ownership",
        docs: d.docs.slice(0, 3).map((f) => ({ name: String(f.name).slice(0, 80), docType: f.docType || d.docType, size: Number(f.size) || 0, mime: f.mime || "", data: f.data || null })),
        submittedBy: u.name,
        email: u.email,
        at: nowMs(),
        status: "pending",
        decidedAt: null,
        note: "",
      });
      NX.Auth.audit(u.email, "Submitted listing", sp.name);
      return spaceView(sp, NX.todayISO);
    },
    async updateSpace(id, p) {
      const u = need("owner");
      const s = DB.find("spaces", id);
      if (!s || s.ownerEmail !== u.email) throw new Error("This space is not yours.");
      if (p.price !== undefined && !(Number(p.price) >= 1 && Number(p.price) <= 200))
        throw new Error("Daily price must be between JOD 1 and JOD 200.");
      if (p.name !== undefined && p.name.trim().length < 3)
        throw new Error("Give your space a name.");
      const patch = {};
      ["name", "area", "city", "description", "hours", "am", "instant", "paused"].forEach((k) => {
        if (p[k] !== undefined) patch[k] = p[k];
      });
      if (p.price !== undefined) patch.price = Number(p.price);
      if (p.servicePrices !== undefined) {
        const clean = {};
        Object.keys(p.servicePrices).forEach((k) => {
          const v = Number(p.servicePrices[k]);
          if (!NX.SERVICES[k]) return;
          if (!(v >= 0 && v <= 50)) throw new Error("Service prices must be between JOD 0 and JOD 50.");
          clean[k] = money(v);
        });
        patch.servicePrices = clean;
      }
      if (p.hourlyPrice !== undefined) {
        if (!(Number(p.hourlyPrice) >= 0.5 && Number(p.hourlyPrice) <= 50))
          throw new Error("Hourly price must be between JOD 0.5 and JOD 50.");
        patch.hourlyPrice = Number(p.hourlyPrice);
      }
      const img = (v, max) => typeof v === "string" && /^data:image\/(jpeg|png|webp);base64,/.test(v) && v.length < max;
      if (p.photos !== undefined) {
        if (!Array.isArray(p.photos)) throw new Error("Photos must be a list.");
        patch.photos = p.photos.filter((v) => img(v, 400000)).slice(0, 5);
      }
      if (p.pano !== undefined) {
        if (p.pano && !img(p.pano, 900000)) throw new Error("That 360° photo is too large or not a picture.");
        patch.pano = p.pano || "";
      }
      if (p.layout !== undefined) {
        if (p.layout === null) patch.layout = null;
        else {
          const L = p.layout, W = Number(L.w), Dp = Number(L.d);
          if (!(W >= 10 && W <= 80 && Dp >= 8 && Dp <= 60)) throw new Error("Floor size is out of range.");
          const pos = (m, ids) => {
            const out = {};
            Object.keys(m || {}).forEach((k) => {
              const v = m[k];
              if (ids.includes(k) && Array.isArray(v) && v.length === 2 && v.every((n) => typeof n === "number" && n >= 0 && n <= 1)) out[k] = [Math.round(v[0] * 1000) / 1000, Math.round(v[1] * 1000) / 1000];
            });
            return out;
          };
          if (L.plan && !img(L.plan, 500000)) throw new Error("The floor plan picture is too large or not a picture.");
          patch.layout = { w: W, d: Dp, plan: L.plan || "", desks: pos(L.desks, s.plan.map((d) => d.id)), rooms: pos(L.rooms, (s.rooms || []).map((r) => r.id)) };
        }
      }
      if (p.name !== undefined || p.area !== undefined || p.city !== undefined)
        patch.address = (p.area || s.area) + ", " + (p.city || s.city);
      return DB.patch("spaces", id, patch);
    },
    async setDeskBlocked(spaceId, deskId, blocked) {
      const u = need("owner");
      const s = DB.find("spaces", spaceId);
      if (!s || s.ownerEmail !== u.email) throw new Error("This space is not yours.");
      DB.patch("spaces", spaceId, {
        plan: s.plan.map((d) => (d.id === deskId ? Object.assign({}, d, { blocked }) : d)),
      });
    },
    /* owner: change a room's capacity, prices or availability (blocked = closed for booking) */
    async setRoom(spaceId, roomId, p) {
      const u = need("owner");
      const s = DB.find("spaces", spaceId);
      if (!s || s.ownerEmail !== u.email) throw new Error("This space is not yours.");
      const room = (s.rooms || []).find((r) => r.id === roomId);
      if (!room) throw new Error("Room not found.");
      const cap = p.capacity === undefined ? room.capacity : Math.floor(Number(p.capacity));
      const price = p.price === undefined ? room.price : Number(p.price);
      const hourly = p.hourlyPrice === undefined ? room.hourlyPrice : Number(p.hourlyPrice);
      const max = room.type === "team" ? 30 : 8;
      if (!(cap >= NX.UNIT_TYPES[room.type].min && cap <= max))
        throw new Error("Capacity must be between " + NX.UNIT_TYPES[room.type].min + " and " + max + " people.");
      if (!(price >= 1 && price <= 500)) throw new Error("Daily room price must be between JOD 1 and JOD 500.");
      if (!(hourly >= 0.5 && hourly <= 100)) throw new Error("Hourly room price must be between JOD 0.5 and JOD 100.");
      if (
        DB.all("bookings").some(
          (b) => b.spaceId === spaceId && isLive(b) && b.date >= NX.todayISO && b.deskIds.includes(roomId) && (b.people || 0) > cap,
        )
      )
        throw new Error("An upcoming booking has more people than this capacity. Cancel or move it first.");
      DB.patch("spaces", spaceId, {
        rooms: s.rooms.map((r) =>
          r.id === roomId ? Object.assign({}, r, { capacity: cap, price, hourlyPrice: hourly, blocked: p.blocked === undefined ? !!r.blocked : !!p.blocked }) : r,
        ),
      });
    },
    async setDeskCount(spaceId, count) {
      const u = need("owner");
      const s = DB.find("spaces", spaceId);
      if (!s || s.ownerEmail !== u.email) throw new Error("This space is not yours.");
      count = Number(count);
      if (!(count >= 1 && count <= 80)) throw new Error("Desk count must be between 1 and 80.");
      const q = Math.round(count * (s.quiet == null ? 0.5 : s.quiet));
      const plan = [];
      for (let k = 0; k < count; k++) {
        const id = "T" + String(k + 1).padStart(2, "0");
        const old = s.plan.find((d) => d.id === id);
        plan.push(old || { id, zone: k < q ? "quiet" : "social", base: false });
      }
      const used = DB.all("bookings").some(
        (b) =>
          b.spaceId === spaceId &&
          isLive(b) &&
          b.date >= NX.todayISO &&
          b.deskIds.some((d) => !plan.some((p) => p.id === d)),
      );
      if (used)
        throw new Error(
          "Some removed desks have upcoming bookings. Cancel or move those bookings first.",
        );
      DB.patch("spaces", spaceId, { plan, desks: count });
    },

    /* ================= admin ================= */
    async adminStats() {
      const tally = (list) => list.reduce((o, r) => ((o[r.status] = (o[r.status] || 0) + 1), o), {});
      need("admin");
      const bookings = DB.all("bookings");
      const consults = DB.all("consultations");
      const live = bookings.filter((b) => b.status === "completed" || b.status === "confirmed" || b.penalty);
      const liveC = consults.filter((c) => c.status === "completed" || c.status === "confirmed" || c.penalty);
      const gmv = money(live.reduce((a, b) => a + b.fee, 0) + liveC.reduce((a, c) => a + c.fee, 0));
      const revenue = money(
        live.reduce((a, b) => a + b.cut, 0) + liveC.reduce((a, c) => a + c.cut, 0),
      );
      const users = DB.all("users");
      return {
        gmv,
        revenue,
        bookings: bookings.length,
        consults: consults.length,
        members: users.filter((u) => u.role === "user").length,
        owners: users.filter((u) => u.role === "owner").length,
        experts: DB.all("experts").length,
        companies: DB.all("companies").length,
        spaces: DB.all("spaces").filter((s) => s.status === "approved").length,
        pendingApprovals: DB.all("approvals").filter((a) => a.status === "pending").length,
        pendingPayouts: DB.all("payouts").filter((p) => p.status === "requested").length,
        openSupport: DB.all("support").filter((s) => s.status === "open").length,
        audit: DB.all("audit").slice(0, 8),
        bookingsByStatus: tally(bookings),
        consultsByStatus: tally(consults),
      };
    },
    /* Admin decision on any booking or session: approve | reject | complete. Rejecting refunds wallet payments and releases coupons. */
    async adminDecideBooking(kind, id, decision) {
      const admin = need("admin");
      if (kind === "space") {
        const b = DB.find("bookings", id);
        if (!b) throw new Error("Booking not found.");
        if (decision === "approve") {
          if (b.status !== "pending") throw new Error("Only pending bookings can be approved.");
          DB.patch("bookings", id, b.paymentStatus === "paid" ? { status: "confirmed", approvedAt: nowMs() } : { status: "approved", approvedAt: nowMs(), payBy: nowMs() + payWindowMs() });
          if (b.paymentStatus !== "paid") notify(b.userEmail, { type: "approved", tone: "action", title: "Approved — pay to confirm", body: ["", spaceName(b.spaceId), " approved your request for ", b.date, ". Pay ", jodText(b.fee), " in fees to confirm it."], ref: id, kind: "space", cta: ["Pay ", jodText(b.fee)], href: "checkout?pay=" + id });
        } else if (decision === "reject") {
          if (!["pending", "approved", "confirmed"].includes(b.status)) throw new Error("This booking is already closed.");
          await Api.cancelBooking(id);
        } else if (decision === "complete") {
          if (b.status !== "confirmed") throw new Error("Only confirmed bookings can be completed.");
          DB.patch("bookings", id, { status: "completed" });
        } else throw new Error("Unknown decision.");
      } else {
        const c = DB.find("consultations", id);
        if (!c) throw new Error("Session not found.");
        if (decision === "approve") {
          if (c.status !== "requested") throw new Error("Only requested sessions can be approved.");
          await Api.setConsultStatus(id, "approved");
        } else if (decision === "reject") {
          if (!["requested", "approved", "confirmed"].includes(c.status)) throw new Error("This session is already closed.");
          await Api.setConsultStatus(id, c.status === "requested" ? "declined" : "cancelled");
        } else if (decision === "complete") {
          if (!["approved", "confirmed"].includes(c.status)) throw new Error("Only accepted sessions can be completed.");
          if (c.paymentStatus !== "paid" && c.method !== "invoice") throw new Error("The member has not paid for this session yet.");
          await Api.setConsultStatus(id, "completed");
        } else throw new Error("Unknown decision.");
      }
      NX.Auth.audit(admin.email, "Booking " + decision + "d", id);
      return true;
    },
    async adminBookings() {
      need("admin");
      const users = DB.all("users");
      const nameOf = (email, fallback) => (users.find((u) => u.email === email) || {}).name || fallback || email || "—";
      const spaces = DB.all("bookings").map((b) => ({
        id: b.id,
        kind: "space",
        who: b.bookedBy || nameOf(b.userEmail),
        email: b.userEmail,
        what: spaceName(b.spaceId),
        sub: (b.deskIds || []).join(", "),
        date: b.date,
        status: b.status,
        payment: b.paymentStatus || "",
        payer: b.payer || "user",
        fee: b.fee,
        cut: b.cut,
        at: b.createdAt || 0,
      }));
      const sessions = DB.all("consultations").map((c) => ({
        id: c.id,
        kind: "session",
        who: c.bookedBy || nameOf(c.userEmail),
        email: c.userEmail,
        what: (DB.find("experts", c.expertId) || {}).name || "Expert",
        sub: c.topic || "",
        date: c.date,
        status: c.status,
        payment: c.paymentStatus || "",
        payer: c.payer || "user",
        fee: c.fee,
        cut: c.cut,
        at: c.createdAt || 0,
      }));
      return spaces.concat(sessions).sort((a, b) => b.at - a.at);
    },
    async adminAccounts(kind) {
      need("admin");
      const users = DB.all("users");
      if (kind === "experts")
        return DB.all("experts").map((e) => ({
          id: e.id,
          name: e.name,
          email: e.email,
          sub: e.title,
          status: e.status === "approved" ? "active" : e.status,
          created: e.created,
          kind,
        }));
      if (kind === "companies")
        return DB.all("companies").map((c) => ({
          id: c.id,
          name: c.name,
          email: c.email,
          sub: c.industry + " · " + c.city,
          status: c.status === "approved" ? "active" : c.status,
          created: c.created,
          kind,
        }));
      if (kind === "spaces")
        return DB.all("spaces").map((s) => ({
          id: s.id,
          name: s.name,
          email: s.ownerEmail,
          sub: s.area + ", " + s.city + " · " + s.desks + " desks",
          status: s.paused ? "paused" : s.status === "approved" ? "active" : s.status,
          created: s.created,
          kind,
        }));
      const role = kind === "owners" ? "owner" : "user";
      return users
        .filter((u) => u.role === role)
        .map((u) => ({
          id: u.id,
          name: u.name,
          email: u.email,
          sub: u.city || "",
          status: u.status,
          created: u.created,
          kind,
        }));
    },
    async setAccountStatus(kind, id, status) {
      const admin = need("admin");
      if (kind === "experts")
        DB.patch("experts", id, { status: status === "active" ? "approved" : status });
      else if (kind === "companies")
        DB.patch("companies", id, { status: status === "active" ? "approved" : status });
      else if (kind === "spaces")
        DB.patch(
          "spaces",
          id,
          status === "paused"
            ? { paused: true }
            : { paused: false, status: status === "active" ? "approved" : status },
        );
      else DB.patch("users", id, { status });
      NX.Auth.audit(admin.email, "Set " + kind + " " + id, status);
    },
    /* ---- Video meetings for companies, hosted on Jitsi Meet (free public rooms, embedded in the page) ---- */
    _room(id) {
      return { room: NX.jitsiRoom(id), url: NX.jitsiUrl(id) };
    },
    async meetings() {
      const u = need("company");
      const own = DB.all("meetings").filter((m) => m.companyId === u.companyId).map((m) => Object.assign({ kind: "team" }, m, Api._room(m.id)));
      const sessions = DB.all("consultations")
        .filter((c) => c.companyId === u.companyId && c.mode === "online" && ["confirmed", "approved"].includes(c.status))
        .map((c) => {
          const e = DB.find("experts", c.expertId) || {};
          return Object.assign({ id: "S-" + c.id, kind: "expert", title: "Session with " + (e.name || "an expert"), date: c.date, time: c.time || "10:00", duration: 60, attendees: [], agenda: c.note || "", status: c.status === "approved" ? "awaiting payment" : "scheduled", ref: c.id }, Api._room("S-" + c.id));
        });
      return own.concat(sessions).sort((a, b) => (a.date + a.time > b.date + b.time ? 1 : -1));
    },
    async createMeeting(d) {
      const u = need("company");
      const title = String(d.title || "").trim();
      if (title.length < 3) throw new Error("Give the meeting a title (3+ characters).");
      if (!/^\d{4}-\d{2}-\d{2}$/.test(d.date || "") || d.date < NX.todayISO) throw new Error("Pick a date from today onwards.");
      if (!/^\d{2}:\d{2}$/.test(d.time || "")) throw new Error("Pick a start time.");
      const dur = Number(d.duration);
      if (!(dur >= 15 && dur <= 240)) throw new Error("Choose a length between 15 minutes and 4 hours.");
      const emails = String(d.attendees || "").split(/[\s,;]+/).filter(Boolean);
      if (emails.length > 20) throw new Error("Invite up to 20 people.");
      const bad = emails.find((x) => !/^\S+@\S+\.\S+$/.test(x));
      if (bad) throw new Error(bad + " is not a valid email address.");
      const rec = DB.add("meetings", { id: DB.nextId("M-", "meetings", 7000), companyId: u.companyId, createdBy: u.email, title: title.slice(0, 90), date: d.date, time: d.time, duration: dur, attendees: emails, agenda: String(d.agenda || "").slice(0, 300), status: "scheduled", createdAt: nowMs() });
      notify(u.email, { type: "meeting", tone: "success", title: "Video meeting scheduled", body: [title, " · ", d.date, " at ", d.time, ". The invite is ready to copy."], ref: rec.id, href: "company-meetings" });
      return Object.assign({ kind: "team" }, rec, Api._room(rec.id));
    },
    async cancelMeeting(id) {
      const u = need("company");
      const m = DB.find("meetings", id);
      if (!m || m.companyId !== u.companyId) throw new Error("Meeting not found.");
      DB.patch("meetings", id, { status: "cancelled" });
    },

    /* ---- verification documents: an expert, space owner or company proves who they are; an admin reviews the files ---- */
    async myVerification() {
      const u = need(["expert", "owner", "company"]);
      return DB.all("approvals").filter((a) => a.type === "verification" && a.email === u.email).sort((a, b) => b.at - a.at)[0] || null;
    },
    async submitVerification(d) {
      const u = need(["expert", "owner", "company"]);
      const files = Array.isArray(d.files) ? d.files : [];
      if (!d.docType) throw new Error("Choose the type of document.");
      if (!files.length) throw new Error("Upload at least one document.");
      if (files.length > 3) throw new Error("Upload up to 3 documents.");
      const label = { expert: "Expert", owner: "Space owner", company: "Company" }[u.role];
      const rec = DB.add("approvals", {
        id: DB.nextId("A-", "approvals", 4000),
        type: "verification",
        role: u.role,
        refId: u.email,
        title: (d.name || u.name || u.email) + " · " + label,
        subtitle: d.docType + " · " + files.length + (files.length === 1 ? " file" : " files"),
        submittedBy: d.name || u.name || u.email,
        email: u.email,
        docType: d.docType,
        docs: files.map((f) => ({ name: String(f.name).slice(0, 80), size: Number(f.size) || 0, mime: f.mime || "", data: f.data || null })),
        at: nowMs(),
        status: "pending",
        decidedAt: null,
        note: String(d.note || "").slice(0, 300),
      });
      DB.all("users").filter((x) => x.role === "admin").forEach((a) => notify(a.email, { type: "verify", tone: "action", title: "New verification to review", body: [rec.title, " uploaded ", String(files.length), files.length === 1 ? " document." : " documents."], ref: rec.id, href: "admin-approvals" }));
      NX.Auth.audit(u.email, "Submitted verification documents", d.docType);
      return rec;
    },
    async approvals() {
      need("admin");
      return DB.all("approvals").sort((a, b) => b.at - a.at);
    },
    async decideApproval(id, decision, note) {
      const admin = need("admin");
      const a = DB.find("approvals", id);
      if (!a || a.status !== "pending") throw new Error("This request was already reviewed.");
      if (decision === "rejected" && (!note || note.trim().length < 5))
        throw new Error("Add a short reason so the applicant knows what to fix.");
      const ok = decision === "approved";
      if (a.type === "space")
        DB.patch("spaces", a.refId, { status: ok ? "approved" : "rejected", isNew: ok });
      if (a.type === "expert")
        DB.patch("experts", a.refId, { status: ok ? "approved" : "rejected" });
      if (a.type === "company")
        DB.patch("companies", a.refId, { status: ok ? "approved" : "rejected" });
      if (a.type === "verification")
        notify(a.email, ok
          ? { type: "verify", tone: "success", title: "Your account is verified", body: "The NEXUS team reviewed your documents. Your verified badge is now live.", ref: id, href: "" }
          : { type: "verify", tone: "warn", title: "Documents need a change", body: ["Your documents were not accepted: ", (note || "").trim(), " Upload them again to continue."], ref: id, href: "" });
      DB.patch("approvals", id, {
        status: decision,
        decidedAt: nowMs(),
        note: (note || "").trim(),
      });
      NX.Auth.audit(admin.email, (ok ? "Approved " : "Rejected ") + a.type, a.title);
    },
    async payouts() {
      need("admin");
      return DB.all("payouts").sort((a, b) => b.at - a.at);
    },
    async decidePayout(id, decision, note) {
      const admin = need("admin");
      const p = DB.find("payouts", id);
      if (!p || p.status !== "requested") throw new Error("This payout was already processed.");
      if (decision === "rejected" && (!note || note.trim().length < 5))
        throw new Error("Add a short reason for rejecting.");
      DB.patch("payouts", id, {
        status: decision === "paid" ? "paid" : "rejected",
        resolvedAt: nowMs(),
        note: (note || "").trim(),
      });
      NX.Auth.audit(
        admin.email,
        decision === "paid" ? "Paid payout" : "Rejected payout",
        id + " · JOD " + p.amount,
      );
    },
    async adminFinance() {
      need("admin");
      const rows = [];
      DB.all("bookings")
        .filter((b) => b.status === "completed" || b.status === "confirmed")
        .forEach((b) =>
          rows.push({
            id: b.id,
            kind: NX.unitLabel(b) + " booking",
            date: b.date,
            gross: b.fee,
            cut: b.cut,
            who: spaceName(b.spaceId),
            status: b.status,
          }),
        );
      DB.all("consultations")
        .filter((c) => c.status === "completed" || c.status === "confirmed")
        .forEach((c) =>
          rows.push({
            id: c.id,
            kind: "Expert session",
            date: c.date,
            gross: c.fee,
            cut: c.cut,
            who: (DB.find("experts", c.expertId) || {}).name,
            status: c.status,
          }),
        );
      rows.sort((a, b) => (a.date < b.date ? 1 : -1));
      return rows;
    },
    async allThreadsCount() {
      return DB.all("threads").length;
    },
    async settings() {
      return Object.assign({}, clone(settings()), {
        commission: expertCommissionRate(),
        expertCommission: expertCommissionRate(),
        workspaceCommission: workspaceCommissionRate(),
        workspaceUserFee: workspaceUserFeeRate(),
        expertUserFee: expertUserFeeRate(),
      });
    },
    async saveSettings(p) {
      const admin = need("admin");
      const c = Number(p.commission);
      const wc = p.workspaceCommission === undefined ? workspaceCommissionRate() : Number(p.workspaceCommission);
      const wf = p.workspaceUserFee === undefined ? workspaceUserFeeRate() : Number(p.workspaceUserFee);
      const ef = p.expertUserFee === undefined ? expertUserFeeRate() : Number(p.expertUserFee);
      [["Expert commission", c], ["Owner commission", wc], ["Member fee (spaces)", wf], ["Member fee (sessions)", ef]].forEach(([n, v]) => {
        if (!(v >= 0 && v <= 40)) throw new Error(n + " must be between 0% and 40%.");
      });
      if (!(Number(p.minPayout) >= 1)) throw new Error("Minimum payout must be at least JOD 1.");
      if (!(Number(p.cancelHours) >= 0 && Number(p.cancelHours) <= 168))
        throw new Error("Cancellation window must be 0–168 hours.");
      if (!(Number(p.bookingWindow) >= 1 && Number(p.bookingWindow) <= 120))
        throw new Error("Booking window must be 1–120 days.");
      const next = Object.assign({}, settings(), {
        commission: c,
        expertCommission: c,
        workspaceCommission: wc,
        workspaceUserFee: wf,
        expertUserFee: ef,
        minPayout: Number(p.minPayout),
        cancelHours: Number(p.cancelHours),
        payHours: Number(p.payHours) > 0 ? Math.min(168, Number(p.payHours)) : settings().payHours || 24,
        bookingWindow: Number(p.bookingWindow),
        maintenance: !!p.maintenance,
        allowSignups: !!p.allowSignups,
        supportEmail: p.supportEmail || "nexus@nexus.jo",
      });
      DB.save("settings", next);
      NX.Auth.audit(admin.email, "Updated platform settings", "Owner " + wc + "% · expert " + c + "% · member fee " + wf + "% / " + ef + "%");
      return next;
    },
    async resetDemo() {
      need("admin");
      DB.reset();
      NX.Auth.logout();
    },
    async publicSettings() {
      return {
        maintenance: !!settings().maintenance,
        allowSignups: settings().allowSignups !== false,
        cancelHours: settings().cancelHours,
        payHours: settings().payHours || 24,
        bookingWindow: Number(settings().bookingWindow) || 30,
        commission: expertCommissionRate(),
        workspaceCommission: workspaceCommissionRate(),
        expertCommission: expertCommissionRate(),
        workspaceUserFee: workspaceUserFeeRate(),
        expertUserFee: expertUserFeeRate(),
      };
    },
  };
  NX.Api = Api;
})();
