/* NEXUS — company settings & profile: company details, team, billing wallet, account */
document.addEventListener("DOMContentLoaded", async () => {
  const NX = window.NX;
  const esc = NX.esc;
  const pg = NX.Portal.init({
    role: "company",
    page: "company-settings",
    title: "Settings & profile",
    sub: "Company details, team, billing and account.",
  });
  if (!pg) return;
  let tab = ["team", "billing", "account"].includes(NX.qs("tab")) ? NX.qs("tab") : "company";
  const SIZES = ["1–10", "11–50", "51–200", "200+"];
  const INDUSTRIES = [
    "Software",
    "Consulting",
    "Marketing",
    "Finance",
    "Education",
    "Retail",
    "Other",
  ];

  /* month-end invoices: what the company owes for bookings made on "Company invoice" (only) */
  async function invoices(box) {
    const b = await NX.Api.companyBilling();
    box.innerHTML = `<div class="panel card"><div class="panel-h"><h2>Company invoices</h2><span class="sub">Month-end billing · nothing is really billed</span></div>
      <div class="g3">
        ${NX.statCard("Open invoices", b.outstanding, { icon: "receipt", money: true, cls: b.openCount ? "warn" : "", sub: b.openCount + " item" + (b.openCount === 1 ? "" : "s") + " not settled" })}
        ${NX.statCard("Settled", b.settled, { icon: "check-c", money: true, sub: "All time" })}
        ${NX.statCard("This month", b.monthSpend, { icon: "chart", money: true, sub: b.budget ? "of " + NX.jod(b.budget) + " budget" : "No budget set" })}
      </div>
      ${b.items.length ? `<div class="tbl-wrap" style="margin-top:1rem"><table class="tbl"><thead><tr><th>Item</th><th>Date</th><th>Status</th><th class="num">Amount</th></tr></thead><tbody>${b.items.map((r) => `<tr><td><b>${esc(r.title)}</b><small class="cell-sub">${esc(r.id)} · ${r.kind === "space" ? "Space booking" : "Expert session"}</small></td><td>${NX.dateShort(r.date)}</td><td>${NX.status(r.paymentStatus === "paid" ? "paid" : r.paymentStatus === "cancelled" ? "cancelled" : "pending")}</td><td class="num">${NX.jod(r.fee)}</td></tr>`).join("")}</tbody></table></div>` : NX.empty("receipt", "No invoiced bookings yet", "Choose “Company invoice” at checkout and your bookings will be listed here.")}
      ${b.openCount ? `<div class="form-foot"><button class="btn btn-ghost btn-sm" id="settle" type="button">Mark open invoices as settled</button></div>` : ""}</div>`;
    const s = NX.$("#settle", box);
    if (s) s.addEventListener("click", async () => { await NX.Api.settleInvoices(); NX.toast("Open invoices marked as settled."); draw(); });
  }

  async function draw() {
    pg.innerHTML = `<div class="tabs" role="tablist">${[
      ["company", "Company profile", "building"],
      ["team", "Team", "users"],
      ["billing", "Invoices", "wallet"],
      ["account", "Account & support", "settings"],
    ]
      .map(
        ([k, l, i]) =>
          `<button class="tab" role="tab" data-tab="${k}" aria-selected="${tab === k}">${NX.ic(i)} ${l}</button>`,
      )
      .join("")}</div><div id="tb"></div>`;
    NX.$$(".tab", pg).forEach((b) =>
      b.addEventListener("click", () => {
        tab = b.dataset.tab;
        draw();
      }),
    );
    const tb = NX.$("#tb", pg);
    if (tab === "billing") {
      tb.innerHTML = '<div class="stack"><div id="inv"></div></div>';
      return invoices(NX.$("#inv", tb));
    }
    if (tab === "account") {
      tb.innerHTML = '<div class="stack"><div id="pf"></div><div id="st"></div></div>';
      await NX.Profile.mount(NX.$("#pf"), {
        nameLabel: "Your name (account admin)",
        bioLabel: "About you",
      });
      return NX.Settings.mount(NX.$("#st"));
    }
    if (tab === "team") return team(tb, await NX.Api.myCompany());
    return NX.CompanyProfile.mount(tb, draw);
  }

  function team(tb, co) {
    tb.innerHTML = `<div class="g-main"><div class="panel card"><div class="panel-h"><h2>Team members <span class="sub">(${co.team.length})</span></h2></div>
      ${co.team.map((m) => `<div class="li">${NX.avatar(m.name)}<div class="grow"><div class="t">${esc(m.name)} ${m.admin ? '<span class="tag acc">Admin</span>' : ""}</div><div class="s">${esc(m.email)} · ${esc(m.title)}</div></div>${m.admin ? "" : `<button class="btn btn-danger btn-sm" data-rm="${m.id}" type="button">Remove</button>`}</div>`).join("")}</div>
      <div class="panel card"><div class="panel-h"><h3>Add a teammate</h3></div>
        <form id="tmForm" novalidate class="stack">
          ${NX.field("tmName", "Full name", '<input id="tmName">')}${NX.field("tmMail", "Work email", '<input id="tmMail" type="email">')}${NX.field("tmTitle", "Job title", '<input id="tmTitle" placeholder="e.g. Designer">')}
          <button class="btn btn-primary" type="submit">Add to team</button>
          <p class="hint">Teammates are listed so you can book desks and sessions for them. They do not get their own login.</p>
        </form></div></div>`;
    NX.$("#tmForm").addEventListener("submit", async (e) => {
      e.preventDefault();
      const n = NX.$("#tmName"),
        m = NX.$("#tmMail");
      const a = NX.fieldErr(n, n.value.trim().length < 2 ? "Enter a name." : "");
      const b = NX.fieldErr(m, /^\S+@\S+\.\S+$/.test(m.value) ? "" : "Enter a valid email.");
      if (!a || !b) return;
      await NX.run(e.submitter, async () => {
        try {
          await NX.Api.addTeamMember({
            name: n.value,
            email: m.value,
            title: NX.$("#tmTitle").value,
          });
          NX.toast("Teammate added.");
          await draw();
        } catch (er) {
          NX.fieldErr(m, er.message);
        }
      });
    });
    NX.$$("[data-rm]", tb).forEach((b) =>
      b.addEventListener("click", async () => {
        if (
          !(await NX.confirm(
            "Remove teammate?",
            "They stay on past bookings but can no longer be selected.",
            "Remove",
            true,
          ))
        )
          return;
        await NX.run(b, async () => {
          await NX.Api.removeTeamMember(b.dataset.rm);
          NX.toast("Teammate removed.");
          await draw();
        });
      }),
    );
  }
  try {
    await draw();
  } catch (e) {
    pg.innerHTML = NX.errorBox(e.message);
  }
});
