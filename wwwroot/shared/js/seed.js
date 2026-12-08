/* NEXUS — seed data.
   Dates are generated relative to today so the never looks stale.
   Accounts (password for all: Demo1234):
     user@nexus.example · expert@nexus.example · owner@nexus.example · company@nexus.example · admin@nexus.example */
(function () {
  "use strict";
  const NX = window.NX;
  const PASS = "Demo1234";
  const WORKSPACE_USER_FEE = 6; // member service fee (%)
  const WORKSPACE_COMMISSION = 8; // owner commission (%)
  const EXPERT_USER_FEE = 5;
  const EXPERT_COMMISSION = 10;
  const DAY = 86400000;
  const money = (n) => Math.round(n * 100) / 100;

  NX.DEMO_PASSWORD = PASS;
  NX.DEMO_ACCOUNTS = {
    user: "user@nexus.example",
    expert: "expert@nexus.example",
    owner: "owner@nexus.example",
    company: "company@nexus.example",
    admin: "admin@nexus.example",
  };

  NX.buildSeed = function () {
    const ph = NX.hash(PASS);
    const at = (days, hour) => {
      const d = new Date();
      d.setDate(d.getDate() + days);
      d.setHours(hour == null ? 10 : hour, 0, 0, 0);
      return d.getTime();
    };
    const iso = NX.isoOffset;
    const rnd = (function (seed) {
      let s = seed;
      return () => (s = (s * 9301 + 49297) % 233280) / 233280;
    })(7);

    /* ---------- accounts ---------- */
    const users = [
      {
        id: "u1",
        name: "Sara Haddad",
        email: "user@nexus.example",
        role: "user",
        ph,
        phone: "+962 79 555 0101",
        city: "Amman",
        bio: "Product designer working between Amman cafés and coworking desks.",
        status: "active",
        created: at(-60),
      },
      {
        id: "u2",
        name: "Omar Nasser",
        email: "omar.nasser@example.com",
        role: "user",
        ph,
        phone: "+962 78 555 0142",
        city: "Amman",
        bio: "",
        status: "active",
        created: at(-48),
      },
      {
        id: "u3",
        name: "Lina Qasem",
        email: "lina.qasem@example.com",
        role: "user",
        ph,
        phone: "",
        city: "Irbid",
        bio: "",
        status: "active",
        created: at(-40),
      },
      {
        id: "u4",
        name: "Rami Abu‑Zeid",
        email: "rami.abuzeid@example.com",
        role: "user",
        ph,
        phone: "",
        city: "Aqaba",
        bio: "",
        status: "active",
        created: at(-22),
      },
      {
        id: "u5",
        name: "Hala Khoury",
        email: "hala.khoury@example.com",
        role: "user",
        ph,
        phone: "",
        city: "Amman",
        bio: "",
        status: "suspended",
        created: at(-15),
      },
      {
        id: "u6",
        name: "Ahmad Al‑Khatib",
        email: "expert@nexus.example",
        role: "expert",
        ph,
        phone: "+962 79 555 0166",
        city: "Amman",
        expertId: "e1",
        status: "active",
        created: at(-90),
      },
      {
        id: "u7",
        name: "Nadia Salem",
        email: "owner@nexus.example",
        role: "owner",
        ph,
        phone: "+962 79 555 0177",
        city: "Amman",
        bio: "Runs two coworking spaces in Amman.",
        status: "active",
        created: at(-120),
      },
      {
        id: "u8",
        name: "Fadi Mansour",
        email: "owner2@nexus.example",
        role: "owner",
        ph,
        phone: "+962 77 555 0188",
        city: "Amman",
        bio: "",
        status: "active",
        created: at(-75),
      },
      {
        id: "u9",
        name: "Reem Tarawneh",
        email: "owner3@nexus.example",
        role: "owner",
        ph,
        phone: "+962 77 555 0199",
        city: "Irbid",
        bio: "",
        status: "active",
        created: at(-70),
      },
      {
        id: "u10",
        name: "Yousef Barakat",
        email: "company@nexus.example",
        role: "company",
        ph,
        phone: "+962 6 555 0120",
        city: "Amman",
        companyId: "c1",
        status: "active",
        created: at(-80),
      },
      {
        id: "u11",
        name: "Noor Ghanem",
        email: "admin@nexus.example",
        role: "admin",
        ph,
        phone: "",
        city: "Amman",
        status: "active",
        created: at(-200),
      },
    ];

    const companies = [
      {
        id: "c1",
        name: "Orbit Technologies",
        email: "company@nexus.example",
        industry: "Software",
        size: "11–50",
        city: "Amman",
        taxId: "JO‑2038841",
        website: "orbit.example",
        monthlyBudget: 600,
        status: "approved",
        created: at(-80),
        team: [
          {
            id: "m1",
            name: "Yousef Barakat",
            email: "company@nexus.example",
            title: "Operations lead",
            admin: true,
          },
          {
            id: "m2",
            name: "Dalia Hamdan",
            email: "dalia@orbit.example",
            title: "Frontend engineer",
            admin: false,
          },
          {
            id: "m3",
            name: "Zaid Odeh",
            email: "zaid@orbit.example",
            title: "Backend engineer",
            admin: false,
          },
          {
            id: "m4",
            name: "Maysa Rimawi",
            email: "maysa@orbit.example",
            title: "Product manager",
            admin: false,
          },
        ],
      },
      {
        id: "c2",
        name: "Blue Ridge Consulting",
        email: "info@blueridge.example",
        industry: "Consulting",
        size: "1–10",
        city: "Aqaba",
        taxId: "JO‑5512093",
        website: "blueridge.example",
        monthlyBudget: 250,
        status: "pending",
        created: at(-2),
        team: [],
      },
    ];

    /* ---------- spaces ---------- */
    const owners = {
      s1: "owner@nexus.example",
      s2: "owner@nexus.example",
      s3: "owner2@nexus.example",
      s4: "owner2@nexus.example",
      s5: "owner3@nexus.example",
      s6: "owner3@nexus.example",
    };
    const blurbs = {
      s1: "A bright, quiet-first floor in Jubeiha with a social corner by the coffee bar. Popular with freelancers and small teams.",
      s2: "Boutique workspace in Shmeisani with a glass meeting room and free parking for members.",
      s3: "24/7 access hive in Sweifieh — ideal for night owls, students and remote developers.",
      s4: "Calm corner space in Abdoun with private parking and a relaxed lounge.",
      s5: "Affordable workshop floor near the universities in Irbid, with printing and a meeting room.",
      s6: "Sea-breeze desks in Aqaba, open round the clock with meeting rooms for client calls.",
    };
    const spaces = SPACES.map((s) => {
      const copy = JSON.parse(JSON.stringify(s));
      delete copy.owner;
      return Object.assign(copy, {
        ownerEmail: owners[s.id],
        status: "approved",
        paused: false,
        instant: !(s.id === "s2" || s.id === "s3" || s.id === "s4"),
        description: blurbs[s.id],
        address: s.area + ", " + s.city,
        hours: s.am.includes("h24") ? "Open 24/7" : "Sun–Thu 08:00–20:00",
        created: at(-100),
      });
    });
    const s7 = {
      id: "s7",
      name: "Madaba Studio",
      area: "Old Town",
      city: "Madaba",
      price: 6,
      hourlyPrice: 1.25,
      desks: 8,
      quiet: 0.5,
      rating: null,
      hue: 28,
      am: ["wifi", "coffee"],
      load: 0,
      ownerEmail: "owner2@nexus.example",
      status: "pending",
      paused: false,
      instant: true,
      isNew: true,
      description:
        "A small creative studio in Madaba's old town with fast Wi‑Fi and a coffee corner.",
      address: "Old Town, Madaba",
      hours: "Sun–Thu 09:00–18:00",
      created: at(-1),
    };
    buildPlan(s7, 77);
    NX.buildRooms(s7);
    spaces.push(s7);

    /* ---------- experts ---------- */
    const bios = {
      e1: "I design databases and build .NET systems for startups and SMEs. I like practical sessions: bring your schema or your slow query and we fix it together.",
      e2: "Architect of distributed systems with a focus on reliability. Happy to review designs and trade-offs.",
    };
    const times = (e) => {
      const set = [];
      e.slots.forEach((t) => {
        const m = /(\d{2}:\d{2})/.exec(t);
        if (m && !set.includes(m[1])) set.push(m[1]);
      });
      return set.sort();
    };
    const experts = EXPERTS.map((e) => {
      const c = JSON.parse(JSON.stringify(e));
      delete c.slots;
      return Object.assign(c, {
        email: e.id === "e1" ? "expert@nexus.example" : e.id + "@experts.nexus.example",
        status: "approved",
        bio:
          bios[e.id] || e.why + ". Sessions are focused, practical and tailored to your situation.",
        languages: ["Arabic", "English"],
        city: ({ e1: "Amman", e2: "Amman", e3: "Amman", e4: "Irbid", e5: "Amman", e6: "Aqaba", e7: "Amman", e8: "Zarqa", e9: "Irbid", e10: "Amman", e11: "Aqaba", e12: "Madaba" })[e.id] || "Amman",
        avail: { days: [0, 1, 2, 3, 4], times: times(e) },
        created: at(-90),
      });
    });
    experts.push({
      id: "e13",
      name: "Dina Haddad",
      title: "Startup legal advisor",
      skills: ["legal", "strategy"],
      rating: null,
      n: 0,
      rate: 38,
      modes: ["online", "inperson"],
      email: "e13@experts.nexus.example",
      status: "pending",
      why: "Contracts, company registration and IP for early-stage founders",
      bio: "Lawyer helping founders with contracts, company registration and trademarks.",
      languages: ["Arabic", "English"],
      city: "Amman",
      avail: { days: [0, 1, 2, 3], times: ["10:00", "14:00"] },
      created: at(-1),
    });

    /* ---------- bookings + wallet ledger ---------- */
    const bookings = [];
    const tx = [];
    const priceOf = (id) => spaces.find((s) => s.id === id).price;
    let bn = 1000;
    let tn = 5000;
    const mkBooking = (o) => {
      const fee = money(priceOf(o.spaceId) * o.deskIds.length);
      const b = Object.assign(
        {
          id: "B-" + ++bn,
          kind: "space",
          fee,
          cut: money((fee * (WORKSPACE_USER_FEE + WORKSPACE_COMMISSION)) / 100),
          rate: WORKSPACE_USER_FEE,
          method: "card",
          createdAt: at(-3),
        },
        o,
      );
      if (b.method === "invoice" && !b.paymentStatus)
        b.paymentStatus = b.status === "completed" ? "paid" : b.status === "cancelled" ? "cancelled" : "pending";
      bookings.push(b);
      if (b.method === "wallet") {
        tx.push({
          id: "T-" + ++tn,
          email: b.walletEmail,
          type: "booking",
          amount: -b.fee,
          desc: "Desk booking · " + spaces.find((s) => s.id === b.spaceId).name,
          ref: b.id,
          method: "wallet",
          at: b.createdAt,
        });
        if (b.status === "cancelled")
          tx.push({
            id: "T-" + ++tn,
            email: b.walletEmail,
            type: "refund",
            amount: b.fee,
            desc: "Refund · " + b.id,
            ref: b.id,
            method: "wallet",
            at: b.createdAt + DAY,
          });
      }
      return b;
    };

    tx.push({
      id: "T-" + ++tn,
      email: "user@nexus.example",
      type: "topup",
      amount: 150,
      desc: "Wallet sample funds",
      ref: "",
      method: "wallet",
      at: at(-30),
    });
    const U = (extra) =>
      Object.assign(
        {
          userEmail: "user@nexus.example",
          bookedBy: "Sara Haddad",
          payer: "user",
          walletEmail: "user@nexus.example",
          method: "wallet",
        },
        extra,
      );
    mkBooking(
      U({ spaceId: "s1", deskIds: ["T06"], date: iso(0), status: "confirmed", createdAt: at(-1) }),
    );
    mkBooking(
      U({ spaceId: "s1", deskIds: ["T05"], date: iso(2), status: "confirmed", createdAt: at(-1) }),
    );
    mkBooking(
      U({
        spaceId: "s2",
        deskIds: ["T02", "T03"],
        date: iso(-6),
        status: "completed",
        createdAt: at(-9),
      }),
    );
    mkBooking(
      U({
        spaceId: "s1",
        deskIds: ["T09"],
        date: iso(-14),
        status: "completed",
        createdAt: at(-16),
      }),
    );
    mkBooking(
      U({ spaceId: "s4", deskIds: ["T01"], date: iso(-3), status: "cancelled", createdAt: at(-8) }),
    );
    mkBooking(
      U({ spaceId: "s3", deskIds: ["T04"], date: iso(5), status: "pending", createdAt: at(0, 9) }),
    );

    const C = (who, extra) =>
      Object.assign(
        {
          userEmail: "company@nexus.example",
          companyId: "c1",
          bookedBy: who,
          payer: "company",
          method: "invoice",
        },
        extra,
      );
    mkBooking(
      C("Dalia Hamdan", {
        spaceId: "s1",
        deskIds: ["T02", "T03", "T04"],
        date: iso(3),
        status: "confirmed",
        createdAt: at(-2),
      }),
    );
    mkBooking(
      C("Zaid Odeh", {
        spaceId: "s2",
        deskIds: ["T05"],
        date: iso(-4),
        status: "completed",
        createdAt: at(-8),
      }),
    );
    mkBooking(
      C("Maysa Rimawi", {
        spaceId: "s6",
        deskIds: ["T01", "T02"],
        date: iso(-11),
        status: "completed",
        createdAt: at(-14),
      }),
    );
    mkBooking(
      C("Yousef Barakat", {
        spaceId: "s4",
        deskIds: ["T06"],
        date: iso(-19),
        status: "completed",
        createdAt: at(-22),
      }),
    );
    mkBooking(
      C("Dalia Hamdan", {
        spaceId: "s3",
        deskIds: ["T07"],
        date: iso(7),
        status: "pending",
        createdAt: at(0, 8),
      }),
    );
    mkBooking(
      C("Zaid Odeh", {
        spaceId: "s1",
        deskIds: ["T07"],
        date: iso(-27),
        status: "completed",
        createdAt: at(-30),
      }),
    );

    /* background activity from other members so owner and admin dashboards have history */
    const crowd = [
      "omar.nasser@example.com|Omar Nasser",
      "lina.qasem@example.com|Lina Qasem",
      "rami.abuzeid@example.com|Rami Abu‑Zeid",
      "hala.khoury@example.com|Hala Khoury",
    ];
    for (let i = 0; i < 34; i++) {
      const sp = spaces[Math.floor(rnd() * 6)];
      const who = crowd[Math.floor(rnd() * crowd.length)].split("|");
      const off = Math.floor(rnd() * 44) - 36;
      const n = 1 + Math.floor(rnd() * 2);
      const used = bookings
        .filter((b) => b.spaceId === sp.id && b.date === iso(off))
        .flatMap((b) => b.deskIds);
      const desks = [];
      for (let k = 1; desks.length < n && k <= sp.desks; k++) {
        const id = "T" + String(k + 8).padStart(2, "0");
        if (
          k + 8 <= sp.desks &&
          !used.includes(id) &&
          !(sp.plan || []).some((d) => d.id === id && d.base)
        )
          desks.push(id);
      }
      if (!desks.length) continue;
      const bad = rnd() < 0.08;
      mkBooking({
        spaceId: sp.id,
        deskIds: desks,
        date: iso(off),
        userEmail: who[0],
        bookedBy: who[1],
        payer: "user",
        status: off < 0 ? (bad ? "cancelled" : "completed") : sp.instant ? "confirmed" : "pending",
        createdAt: at(off - 2),
      });
    }

    /* sample room bookings (private + team rooms) so every portal has room history */
    [
      ["s1", "P2", "private", 3, 0, "hourly", "10:00", "12:00", "confirmed", 0],
      ["s2", "M1", "team", 5, 1, "daily", "", "", "confirmed", 0],
      ["s1", "M1", "team", 6, -6, "hourly", "14:00", "17:00", "completed", 0],
      ["s5", "P1", "private", 2, -12, "daily", "", "", "completed", 0],
    ].forEach(([sid, rid, type, people, off, dur, st, en, status]) => {
      const sp = spaces.find((x) => x.id === sid);
      const room = sp.rooms.find((r) => r.id === rid);
      const hrs = dur === "hourly" ? Number(en.slice(0, 2)) - Number(st.slice(0, 2)) : 0;
      const baseFee = money(dur === "hourly" ? room.hourlyPrice * hrs : room.price);
      const commission = money((baseFee * WORKSPACE_USER_FEE) / 100);
      const providerCommission = money((baseFee * WORKSPACE_COMMISSION) / 100);
      const o = {
        spaceId: sid,
        deskIds: [rid],
        unitType: type,
        people,
        capacity: room.capacity,
        date: iso(off),
        durationType: dur,
        userEmail: "omar.nasser@example.com",
        bookedBy: "Omar Nasser",
        payer: "user",
        baseFee,
        commission,
        providerCommission,
        providerRate: WORKSPACE_COMMISSION,
        rate: WORKSPACE_USER_FEE,
        fee: money(baseFee + commission),
        cut: money(commission + providerCommission),
        status,
        createdAt: at(off - 2),
      };
      if (dur === "hourly") Object.assign(o, { startTime: st, endTime: en });
      mkBooking(o);
    });

    /* ---------- consultations ---------- */
    const consultations = [];
    let cn = 2000;
    const mkConsult = (o) => {
      const e = experts.find((x) => x.id === o.expertId);
      const baseFee = money(e.rate);
      const commission = money((baseFee * EXPERT_USER_FEE) / 100);
      const providerCommission = money((baseFee * EXPERT_COMMISSION) / 100);
      const fee = money(baseFee + commission);
      const c = Object.assign(
        {
          id: "C-" + ++cn,
          baseFee,
          commission,
          providerCommission,
          providerRate: EXPERT_COMMISSION,
          fee,
          cut: money(commission + providerCommission),
          rate: EXPERT_USER_FEE,
          mode: "online",
          notes: "",
          createdAt: at(-2),
          payer: "user",
          method: "wallet",
        },
        o,
      );
      c.paymentStatus =
        c.paymentStatus ||
        (c.method === "invoice"
          ? c.status === "completed" ? "paid" : ["confirmed", "approved"].includes(c.status) ? "pending" : "not_started"
          : ["confirmed", "completed"].includes(c.status)
          ? c.method === "card"
            ? "demo_success"
            : "paid"
          : c.status === "cancelled" && c.method === "wallet"
            ? "refunded"
            : "not_started");
      consultations.push(c);
      if (c.method === "wallet" && c.walletEmail && ["paid", "refunded"].includes(c.paymentStatus)) {
        tx.push({
          id: "T-" + ++tn,
          email: c.walletEmail,
          type: "consultation",
          amount: -c.fee,
          desc: "Expert session · " + e.name,
          ref: c.id,
          method: "wallet",
          at: c.createdAt,
        });
        if (c.paymentStatus === "refunded")
          tx.push({
            id: "T-" + ++tn,
            email: c.walletEmail,
            type: "refund",
            amount: c.fee,
            desc: "Refund · " + c.id,
            ref: c.id,
            method: "wallet",
            at: c.createdAt + DAY,
          });
      }
    };
    const SU = (x) =>
      Object.assign(
        { userEmail: "user@nexus.example", bookedBy: "Sara Haddad", walletEmail: "user@nexus.example" },
        x,
      );
    mkConsult(
      SU({
        expertId: "e1",
        date: iso(-8),
        time: "16:00",
        mode: "space",
        spaceId: "s1",
        topic: "Database design for my booking app",
        status: "completed",
        createdAt: at(-10),
      }),
    );
    mkConsult(
      SU({
        expertId: "e1",
        date: iso(1),
        time: "17:30",
        mode: "online",
        topic: "Query performance review",
        status: "confirmed",
        createdAt: at(-1),
      }),
    );
    mkConsult(
      SU({
        expertId: "e5",
        date: iso(4),
        time: "16:30",
        mode: "online",
        topic: "Brand identity feedback",
        status: "requested",
        createdAt: at(0, 8),
      }),
    );
    mkConsult({
      expertId: "e1",
      date: iso(2),
      time: "11:00",
      mode: "online",
      topic: "EF Core migrations strategy",
      status: "requested",
      userEmail: "omar.nasser@example.com",
      bookedBy: "Omar Nasser",
      createdAt: at(0, 7),
      method: "card",
    });
    mkConsult({
      expertId: "e1",
      date: iso(-15),
      time: "16:00",
      mode: "online",
      topic: "Schema review",
      status: "completed",
      userEmail: "lina.qasem@example.com",
      bookedBy: "Lina Qasem",
      createdAt: at(-17),
      method: "card",
    });
    mkConsult({
      expertId: "e1",
      date: iso(-21),
      time: "17:30",
      mode: "space",
      spaceId: "s1",
      topic: "Reporting database",
      status: "completed",
      userEmail: "rami.abuzeid@example.com",
      bookedBy: "Rami Abu‑Zeid",
      createdAt: at(-23),
      method: "card",
    });
    mkConsult({
      expertId: "e1",
      date: iso(3),
      time: "16:00",
      mode: "online",
      topic: "API design workshop for our team",
      status: "confirmed",
      userEmail: "company@nexus.example",
      companyId: "c1",
      bookedBy: "Zaid Odeh",
      payer: "company",
      method: "invoice",
      createdAt: at(-1),
    });
    mkConsult({
      expertId: "e1",
      date: iso(-5),
      time: "17:30",
      mode: "online",
      topic: "Cancelled — schedule clash",
      status: "cancelled",
      userEmail: "hala.khoury@example.com",
      bookedBy: "Hala Khoury",
      createdAt: at(-7),
      method: "card",
    });
    mkConsult({
      expertId: "e4",
      date: iso(-12),
      time: "12:00",
      mode: "online",
      topic: "Pricing strategy for our SaaS plan",
      status: "completed",
      userEmail: "company@nexus.example",
      companyId: "c1",
      bookedBy: "Maysa Rimawi",
      payer: "company",
      method: "invoice",
      createdAt: at(-14),
    });
    mkConsult({
      expertId: "e3",
      date: iso(-9),
      time: "15:00",
      mode: "online",
      topic: "Growth channels",
      status: "completed",
      userEmail: "omar.nasser@example.com",
      bookedBy: "Omar Nasser",
      createdAt: at(-12),
      method: "card",
    });
    mkConsult({
      expertId: "e2",
      date: iso(-20),
      time: "17:00",
      mode: "online",
      topic: "Service boundaries",
      status: "completed",
      userEmail: "lina.qasem@example.com",
      bookedBy: "Lina Qasem",
      createdAt: at(-22),
      method: "card",
    });

    /* ---------- service tickets (requests from a desk) ---------- */
    const tickets = [
      {
        id: 101,
        spaceId: "s1",
        deskId: "T03",
        type: "wifi",
        note: "Connection drops every few minutes",
        status: "progress",
        userEmail: "omar.nasser@example.com",
        at: at(-1),
      },
      {
        id: 102,
        spaceId: "s1",
        deskId: "T07",
        type: "projector",
        note: "",
        status: "new",
        userEmail: "lina.qasem@example.com",
        at: at(0, 9),
      },
      {
        id: 103,
        spaceId: "s1",
        deskId: "T05",
        type: "hospitality",
        note: "Two coffees please",
        status: "done",
        userEmail: "user@nexus.example",
        at: at(-14),
      },
      {
        id: 104,
        spaceId: "s2",
        deskId: "T02",
        type: "printing",
        note: "20 pages A4",
        status: "done",
        userEmail: "user@nexus.example",
        at: at(-6),
      },
    ];

    /* ---------- payouts ---------- */
    const payouts = [
      {
        id: "P-3001",
        email: "owner@nexus.example",
        name: "Nadia Salem",
        role: "owner",
        amount: 40,
        method: "Bank transfer ••1204",
        status: "paid",
        at: at(-20),
        resolvedAt: at(-18),
        note: "",
      },
      {
        id: "P-3002",
        email: "owner@nexus.example",
        name: "Nadia Salem",
        role: "owner",
        amount: 25,
        method: "Bank transfer ••1204",
        status: "requested",
        at: at(-1),
        resolvedAt: null,
        note: "",
      },
      {
        id: "P-3003",
        email: "expert@nexus.example",
        name: "Ahmad Al‑Khatib",
        role: "expert",
        amount: 30,
        method: "Bank transfer ••8832",
        status: "paid",
        at: at(-16),
        resolvedAt: at(-14),
        note: "",
      },
      {
        id: "P-3004",
        email: "expert@nexus.example",
        name: "Ahmad Al‑Khatib",
        role: "expert",
        amount: 15,
        method: "Bank transfer ••8832",
        status: "requested",
        at: at(0, 8),
        resolvedAt: null,
        note: "",
      },
      {
        id: "P-3005",
        email: "owner2@nexus.example",
        name: "Fadi Mansour",
        role: "owner",
        amount: 20,
        method: "Bank transfer ••5530",
        status: "requested",
        at: at(-2),
        resolvedAt: null,
        note: "",
      },
      {
        id: "P-3006",
        email: "owner3@nexus.example",
        name: "Reem Tarawneh",
        role: "owner",
        amount: 12,
        method: "Bank transfer ••7719",
        status: "rejected",
        at: at(-9),
        resolvedAt: at(-8),
        note: "Bank details did not match the account holder.",
      },
    ];

    /* ---------- approvals ---------- */
    const approvals = [
      {
        id: "A-4001",
        type: "space",
        refId: "s7",
        title: "Madaba Studio",
        subtitle: "New workspace · 8 desks · 6 JOD/day",
        submittedBy: "Fadi Mansour",
        email: "owner2@nexus.example",
        at: at(-1),
        status: "pending",
        decidedAt: null,
        note: "",
      },
      {
        id: "A-4002",
        type: "expert",
        refId: "e13",
        title: "Dina Haddad",
        subtitle: "Expert profile · Startup legal advisor",
        submittedBy: "Dina Haddad",
        email: "e13@experts.nexus.example",
        at: at(-1),
        status: "pending",
        decidedAt: null,
        note: "",
      },
      {
        id: "A-4003",
        type: "company",
        refId: "c2",
        title: "Blue Ridge Consulting",
        subtitle: "Company account · Consulting · Aqaba",
        submittedBy: "info@blueridge.example",
        email: "info@blueridge.example",
        at: at(-2),
        status: "pending",
        decidedAt: null,
        note: "",
      },
      {
        id: "A-4004",
        type: "space",
        refId: "s6",
        title: "Aqaba Gate",
        subtitle: "New workspace · 10 desks",
        submittedBy: "Reem Tarawneh",
        email: "owner3@nexus.example",
        at: at(-60),
        status: "approved",
        decidedAt: at(-58),
        note: "Photos and licence verified.",
      },
      {
        id: "A-4005",
        type: "expert",
        refId: "e12",
        title: "Maha Al‑Rifai",
        subtitle: "Expert profile · Small business growth",
        submittedBy: "Maha Al‑Rifai",
        email: "e12@experts.nexus.example",
        at: at(-70),
        status: "approved",
        decidedAt: at(-69),
        note: "",
      },
    ];

    /* verification documents: sample files (names only) so the admin screen has something to review */
    const vfDoc = (n, size, mime) => ({ name: n, size, mime: mime || "application/pdf", data: null });
    approvals.forEach((a) => {
      if (a.docs) return;
      if (a.type === "space") { a.docType = "Property ownership deed"; a.docs = [vfDoc("ownership-deed.pdf", 212000), vfDoc("business-licence.pdf", 148000)]; }
      else if (a.type === "expert") { a.docType = "Professional certificate"; a.docs = [vfDoc("national-id.jpg", 320000, "image/jpeg"), vfDoc("certificate.pdf", 176000)]; }
      else { a.docType = "Commercial registration"; a.docs = [vfDoc("commercial-register.pdf", 204000), vfDoc("tax-certificate.pdf", 96000)]; }
    });
    [["expert", "Expert", "Professional certificate", "expert@nexus.example", "Expert account"], ["owner", "Space owner", "Property ownership deed", "owner@nexus.example", "Owner account"], ["company", "Company", "Commercial registration", "company@nexus.example", "Company account"]].forEach((v, i) => {
      approvals.push({ id: "A-41" + (10 + i), type: "verification", role: v[0], refId: v[3], title: v[4] + " · " + v[1], subtitle: v[2] + " · 1 file", submittedBy: v[4], email: v[3], docType: v[2], docs: [vfDoc(v[0] + "-verification.pdf", 150000)], at: at(-90), status: "approved", decidedAt: at(-89), note: "" });
    });
    approvals.push({ id: "A-4120", type: "verification", role: "owner", refId: "lina.q@example.com", title: "Lina Qasem · Space owner", subtitle: "Lease contract · 2 files", submittedBy: "Lina Qasem", email: "lina.q@example.com", docType: "Lease contract", docs: [vfDoc("lease-contract.pdf", 268000), vfDoc("id-front.jpg", 410000, "image/jpeg")], at: at(0), status: "pending", decidedAt: null, note: "" });

    /* ---------- feedback ---------- */
    const feedback = [
      {
        id: "F-6001",
        kind: "space",
        refId: "B-1003",
        targetId: "s1",
        from: "user@nexus.example",
        fromName: "Sara Haddad",
        role: "user",
        rating: 5,
        tags: ["Quiet", "Great Wi‑Fi"],
        text: "Perfect focus day. The quiet zone is exactly as described.",
        at: at(-13),
      },
      {
        id: "F-6002",
        kind: "space",
        refId: "B-1007",
        targetId: "s1",
        from: "company@nexus.example",
        fromName: "Zaid Odeh",
        role: "company",
        rating: 4,
        tags: ["Friendly staff"],
        text: "Good for a small team day. Meeting room was booked out though.",
        at: at(-26),
      },
      {
        id: "F-6003",
        kind: "expert",
        refId: "C-2005",
        targetId: "e1",
        from: "lina.qasem@example.com",
        fromName: "Lina Qasem",
        role: "user",
        rating: 5,
        tags: ["Clear explanations", "On time"],
        text: "Fixed our schema in one session.",
        at: at(-14),
      },
      {
        id: "F-6004",
        kind: "expert",
        refId: "C-2006",
        targetId: "e1",
        from: "rami.abuzeid@example.com",
        fromName: "Rami Abu‑Zeid",
        role: "user",
        rating: 4,
        tags: ["Practical"],
        text: "Very practical advice, a little rushed at the end.",
        at: at(-20),
      },
      {
        id: "F-6005",
        kind: "space",
        refId: "B-1008",
        targetId: "s2",
        from: "company@nexus.example",
        fromName: "Zaid Odeh",
        role: "company",
        rating: 5,
        tags: ["Great Wi‑Fi", "Comfortable"],
        text: "Best space we've tried in Shmeisani.",
        at: at(-3),
      },
      {
        id: "F-6006",
        kind: "platform",
        refId: "",
        targetId: "",
        from: "user@nexus.example",
        fromName: "Sara Haddad",
        role: "user",
        rating: 5,
        tags: ["Easy to use"],
        text: "Booking a desk takes less than a minute.",
        at: at(-20),
      },
    ];

    /* ---------- messaging ---------- */
    const P = (email, name, role) => ({ email, name, role });
    const M = (from, text, days, hour) => ({
      id: "m" + Math.random().toString(36).slice(2, 8),
      from,
      text,
      at: at(days, hour),
    });
    const threads = [
      {
        id: "th1",
        subject: "Desk T05 on Friday",
        participants: [
          P("user@nexus.example", "Sara Haddad", "user"),
          P("owner@nexus.example", "Nadia Salem", "owner"),
        ],
        ctx: { type: "space", refId: "s1" },
        reads: { "owner@nexus.example": at(-1, 15) },
        messages: [
          M("user@nexus.example", "Hi! Is there a power outlet close to desk T05?", -1, 9),
          M(
            "owner@nexus.example",
            "Hello Sara — yes, every desk in the quiet zone has two outlets and a USB‑C port.",
            -1,
            11,
          ),
          M(
            "user@nexus.example",
            "Perfect, thank you. Is the coffee bar included for members?",
            -1,
            12,
          ),
          M(
            "owner@nexus.example",
            "Filter coffee and tea are free. Specialty drinks are on the menu at the bar.",
            0,
            8,
          ),
        ],
      },
      {
        id: "th2",
        subject: "Query performance review",
        participants: [
          P("user@nexus.example", "Sara Haddad", "user"),
          P("expert@nexus.example", "Ahmad Al‑Khatib", "expert"),
        ],
        ctx: { type: "consultation", refId: "C-2002" },
        reads: { "expert@nexus.example": at(0, 7) },
        messages: [
          M(
            "user@nexus.example",
            "Hi Ahmad, I'll bring the slow report query tomorrow. Anything I should prepare?",
            0,
            7,
          ),
          M(
            "expert@nexus.example",
            "Great. Please export the execution plan and the table definitions if you can.",
            0,
            9,
          ),
        ],
      },
      {
        id: "th3",
        subject: "Team day on Thursday",
        participants: [
          P("company@nexus.example", "Orbit Technologies", "company"),
          P("owner@nexus.example", "Nadia Salem", "owner"),
        ],
        ctx: { type: "space", refId: "s1" },
        reads: { "company@nexus.example": at(-2, 18), "owner@nexus.example": at(-2, 17) },
        messages: [
          M(
            "company@nexus.example",
            "We would like the meeting room for 3 hours with our 3 desks. Is that possible?",
            -3,
            10,
          ),
          M(
            "owner@nexus.example",
            "Yes, the meeting room is free on Thursday afternoon. I'll reserve it for you.",
            -3,
            13,
          ),
          M("company@nexus.example", "Wonderful, thanks.", -2, 9),
        ],
      },
      {
        id: "th4",
        subject: "API design workshop",
        participants: [
          P("company@nexus.example", "Orbit Technologies", "company"),
          P("expert@nexus.example", "Ahmad Al‑Khatib", "expert"),
        ],
        ctx: { type: "consultation", refId: "C-2007" },
        reads: { "company@nexus.example": at(-1, 10) },
        messages: [
          M(
            "company@nexus.example",
            "Hello Ahmad, our team of four would like to join the session. Is that fine?",
            -1,
            8,
          ),
          M(
            "expert@nexus.example",
            "Absolutely, send me the API spec beforehand so we can use the time well.",
            -1,
            9,
          ),
        ],
      },
      {
        id: "th5",
        subject: "Madaba Studio listing review",
        participants: [
          P("owner2@nexus.example", "Fadi Mansour", "owner"),
          P("admin@nexus.example", "Noor Ghanem", "admin"),
        ],
        ctx: { type: "approval", refId: "A-4001" },
        reads: { "admin@nexus.example": at(-1, 12) },
        messages: [
          M(
            "owner2@nexus.example",
            "I submitted Madaba Studio yesterday. Do you need more photos?",
            -1,
            11,
          ),
        ],
      },
      {
        id: "th6",
        subject: "Profile verification",
        participants: [
          P("expert@nexus.example", "Ahmad Al‑Khatib", "expert"),
          P("admin@nexus.example", "Noor Ghanem", "admin"),
        ],
        ctx: {},
        reads: { "expert@nexus.example": at(-30, 12), "admin@nexus.example": at(-30, 12) },
        messages: [
          M(
            "admin@nexus.example",
            "Welcome to NEXUS Ahmad — your expert profile is verified.",
            -90,
            10,
          ),
          M("expert@nexus.example", "Thank you!", -90, 11),
        ],
      },
      {
        id: "th7",
        subject: "Before our session",
        participants: [
          P("omar.nasser@example.com", "Omar Nasser", "user"),
          P("expert@nexus.example", "Ahmad Al‑Khatib", "expert"),
        ],
        ctx: { type: "consultation", refId: "C-2004" },
        reads: {},
        messages: [
          M("omar.nasser@example.com", "Hi Ahmad, can we move the session 30 minutes later?", 0, 6),
        ],
      },
    ];

    /* ---------- misc ---------- */
    const support = [
      {
        id: "S-7001",
        email: "user@nexus.example",
        name: "Sara Haddad",
        role: "user",
        category: "Billing",
        subject: "Invoice for booking B-1003",
        message: "Could I get a VAT invoice for last month's booking?",
        status: "open",
        at: at(-2),
        reply: "",
      },
      {
        id: "S-7002",
        email: "owner2@nexus.example",
        name: "Fadi Mansour",
        role: "owner",
        category: "Listings",
        subject: "Change desk count",
        message: "How do I add more desks to Abdoun Corner?",
        status: "resolved",
        at: at(-12),
        reply:
          "Open Space Inventory → Edit listing and change the desk count. Changes to approved listings are applied immediately.",
      },
    ];
    const favorites = {
      "user@nexus.example": { spaces: ["s2", "s6"], experts: ["e1", "e5"] },
      "company@nexus.example": { spaces: ["s1"], experts: ["e4"] },
    };
    const settings = {
      commission: EXPERT_COMMISSION,
      workspaceCommission: WORKSPACE_COMMISSION,
      expertCommission: EXPERT_COMMISSION,
      workspaceUserFee: WORKSPACE_USER_FEE,
      expertUserFee: EXPERT_USER_FEE,
      minPayout: 10,
      currency: "JOD",
      maintenance: false,
      allowSignups: true,
      cancelHours: 24,
      payHours: 24,
      bookingWindow: 30,
      supportEmail: "nexus@nexus.jo",
      payoutDay: "Sunday",
    };
    const prefs = {};
    const audit = [
      {
        id: "L-1",
        at: at(-1, 11),
        actor: "owner2@nexus.example",
        action: "Submitted listing",
        detail: "Madaba Studio",
      },
      {
        id: "L-2",
        at: at(-2, 9),
        actor: "info@blueridge.example",
        action: "Registered company",
        detail: "Blue Ridge Consulting",
      },
      {
        id: "L-3",
        at: at(-8, 14),
        actor: "admin@nexus.example",
        action: "Rejected payout",
        detail: "P-3006",
      },
    ];

    return {
      users,
      companies,
      spaces,
      experts,
      bookings,
      consultations,
      tickets,
      transactions: tx,
      payouts,
      approvals,
      feedback,
      threads,
      support,
      favorites,
      settings,
      prefs,
      audit,
    };
  };
})();
