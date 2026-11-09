/* NEXUS — admin management: members, experts, owners, companies, spaces, support */
document.addEventListener("DOMContentLoaded", async () => {
  const NX = window.NX;
  const esc = NX.esc;
  const pg = NX.Portal.init({
    role: "admin",
    page: "admin-management",
    title: "Management",
    sub: "Approve or reject any booking and session, manage accounts and listings, and answer support requests.",
  });
  if (!pg) return;
  const TABS = [
    ["bookings", "Bookings", "calendar"],
    ["members", "Members", "users"],
    ["experts", "Experts", "briefcase"],
    ["owners", "Owners", "building"],
    ["companies", "Companies", "layers"],
    ["spaces", "Spaces", "desk"],
    ["support", "Support", "help"],
  ];
  let tab = TABS.some((t) => t[0] === NX.qs("tab")) ? NX.qs("tab") : "bookings";
  let q = "";
  let bkFilter = "all";

  async function bookings(box) {
    const all = await NX.Api.adminBookings();
    const acts = (r) => {
      const d = (k, l, cls) => `<button class="btn ${cls} btn-sm" data-k="${r.kind}" data-id="${r.id}" data-d="${k}" type="button">${l}</button>`;
      if (["pending", "requested"].includes(r.status)) return d("approve", "Approve", "btn-primary") + d("reject", "Reject", "btn-danger");
      if (r.kind === "space" && r.status === "approved") return d("reject", "Cancel", "btn-danger");
      if (r.kind === "space" && r.status === "confirmed") return (r.date <= NX.todayISO ? d("complete", "Complete", "btn-ghost") + d("noshow", "No-show", "btn-ghost") : "") + d("reject", "Cancel", "btn-danger");
      if (r.kind === "session" && ["approved", "confirmed"].includes(r.status)) return (r.payment === "paid" || r.payer === "company" ? d("complete", "Complete", "btn-ghost") : "") + d("reject", "Cancel", "btn-danger");
      return "";
    };
    const FILTERS = [["all", "All"], ["pending", "Awaiting approval"], ["approved", "Awaiting payment"], ["confirmed", "Paid & confirmed"], ["completed", "Completed"], ["cancelled", "Cancelled / declined"]];
    const match = (r) => bkFilter === "all" || (bkFilter === "cancelled" ? ["cancelled", "declined", "rejected"].includes(r.status) : bkFilter === "pending" ? ["pending", "requested"].includes(r.status) : bkFilter === "confirmed" ? ["confirmed"].includes(r.status) : bkFilter === "approved" ? r.status === "approved" : r.status === bkFilter);
    const list = all.filter((r) => match(r) && (!q || (r.id + " " + r.who + " " + r.email + " " + r.what).toLowerCase().includes(q)));
    const live = all.filter((r) => ["confirmed", "completed", "approved"].includes(r.status));
    const sum = (a, k) => Math.round(a.reduce((t, r) => t + (Number(r[k]) || 0), 0) * 100) / 100;
    box.innerHTML = `
      <div class="g3">${NX.statCard("All bookings", all.length, { icon: "calendar", sub: all.filter((r) => ["pending", "requested"].includes(r.status)).length + " waiting for approval" })}${NX.statCard("Booked value", sum(live, "fee"), { icon: "wallet", money: true, sub: "Confirmed + completed" })}${NX.statCard("NEXUS earnings", sum(live, "cut"), { icon: "chart", money: true, sub: "Fees + commissions" })}</div>
      <div class="toolbar" style="margin-top:1rem"><div class="grow"><label class="sr" for="mq">Search</label>${NX.ic("search")}<input id="mq" type="search" placeholder="Search ID, member, space or expert…" value="${esc(q)}"></div><select id="bf" aria-label="Status">${FILTERS.map(([k, l]) => `<option value="${k}"${bkFilter === k ? " selected" : ""}>${l}</option>`).join("")}</select><span class="hint">${list.length} of ${all.length}</span></div>
      <div class="panel card">${
        list.length
          ? `<div class="tbl-wrap"><table class="tbl"><thead><tr><th>ID</th><th>Type</th><th>Booked by</th><th>Space / expert</th><th>Date</th><th>Status</th><th class="num">Paid by member</th><th class="num">NEXUS</th><th></th></tr></thead><tbody>${list
              .map(
                (r) => `<tr><td style="white-space:nowrap"><b>${esc(r.id)}</b></td><td>${r.kind === "space" ? "Desk / room" : "Expert session"}${r.payer === "company" ? "<small class=\"cell-sub\">Company invoice</small>" : ""}</td><td><div class="who">${NX.avatar(r.who)}<span>${esc(r.who)}<small>${esc(r.email || "")}</small></span></div></td><td>${esc(r.what)}<small class="cell-sub">${esc(r.sub)}</small></td><td>${r.date ? NX.dateShort(r.date) : "—"}</td><td>${NX.status(r.status)}</td><td class="num">${NX.jod(r.fee)}</td><td class="num">${NX.jod(r.cut)}</td><td><div class="acts">${acts(r)}</div></td></tr>`,
              )
              .join("")}</tbody></table></div>`
          : NX.empty("calendar", "No bookings here", "Bookings and sessions made on the platform appear in this list.")
      }</div>`;
    NX.$("#mq").addEventListener("input", (e) => {
      q = e.target.value.trim().toLowerCase();
      bookings(box).then(() => { const i = NX.$("#mq"); i.focus(); i.setSelectionRange(q.length, q.length); });
    });
    NX.$$("[data-d]", box).forEach((b) =>
      b.addEventListener("click", async () => {
        const d = b.dataset.d;
        const msg = { noshow: ["Mark as no-show?", "The member did not attend. 50% is kept as a no-show fee and 50% is refunded.", "Mark no-show", true], approve: ["Approve this booking?", "The request is approved. The member can now pay to confirm it.", "Approve", false], reject: ["Reject this booking?", "Wallet payments are refunded in full and any coupon is returned.", "Reject", true], complete: ["Mark as completed?", "Points and earnings are released for this booking.", "Complete", false] }[d];
        if (!(await NX.confirm(msg[0], msg[1], msg[2], msg[3]))) return;
        try {
          if (d === "noshow") await NX.Api.markNoShow(b.dataset.k, b.dataset.id);
          else await NX.Api.adminDecideBooking(b.dataset.k, b.dataset.id, d);
          NX.toast("Done · " + b.dataset.id);
          bookings(box);
        } catch (e) {
          NX.toast(e.message, true);
        }
      }),
    );
    NX.$("#bf").addEventListener("change", (e) => { bkFilter = e.target.value; bookings(box); });
  }

  async function draw() {
    pg.innerHTML = `<div class="tabs" role="tablist">${TABS.map(([k, l, i]) => `<button class="tab" role="tab" data-tab="${k}" aria-selected="${tab === k}">${NX.ic(i)} ${l}</button>`).join("")}</div><div id="tb">${NX.skeleton(2)}</div>`;
    NX.$$(".tab", pg).forEach((b) =>
      b.addEventListener("click", () => {
        tab = b.dataset.tab;
        q = "";
        draw();
      }),
    );
    if (tab === "support") return support(NX.$("#tb"));
    if (tab === "bookings") return bookings(NX.$("#tb"));
    const rows = await NX.Api.adminAccounts(tab);
    const me = NX.Auth.user();
    const list = rows.filter(
      (r) => !q || (r.name + " " + r.email + " " + r.sub).toLowerCase().includes(q),
    );
    NX.$("#tb").innerHTML = `
      <div class="toolbar"><div class="grow"><label class="sr" for="mq">Search</label>${NX.ic("search")}<input id="mq" type="search" placeholder="Search name, email or detail…" value="${esc(q)}"></div><span class="hint">${list.length} of ${rows.length}</span></div>
      <div class="panel card">${
        list.length
          ? `<div class="tbl-wrap"><table class="tbl"><thead><tr><th>Name</th><th>Contact</th><th>Status</th><th>Joined</th><th></th></tr></thead><tbody>
        ${list
          .map(
            (
              r,
            ) => `<tr><td><div class="who">${NX.avatar(r.name)}<span>${esc(r.name)}<small>${esc(r.sub)}</small></span></div></td><td>${esc(r.email || "—")}</td><td>${NX.status(r.status)}</td><td>${r.created ? NX.dshort(r.created) : "—"}</td>
          <td><div class="acts">${r.status === "active" ? `<button class="btn btn-danger btn-sm" data-s="${tab === "spaces" ? "paused" : "suspended"}" data-id="${r.id}" type="button">${tab === "spaces" ? "Pause" : "Suspend"}</button>` : ["suspended", "paused"].includes(r.status) ? `<button class="btn btn-ghost btn-sm" data-s="active" data-id="${r.id}" type="button">Restore</button>` : `<a class="btn btn-ghost btn-sm" href="${NX.page("admin-approvals")}">Review</a>`}
</div></td></tr>`,
          )
          .join("")}
      </tbody></table></div>`
          : NX.empty("search", "Nothing found", "Try another search.")
      }</div>`;
    NX.$("#mq").addEventListener("input", (e) => {
      q = e.target.value.trim().toLowerCase();
      draw().then(() => {
        const i = NX.$("#mq");
        i.focus();
        i.setSelectionRange(q.length, q.length);
      });
    });
    NX.$$("[data-s]", pg).forEach((b) =>
      b.addEventListener("click", async () => {
        const st = b.dataset.s;
        if (
          st !== "active" &&
          !(await NX.confirm(
            (st === "paused" ? "Pause" : "Suspend") + " this " + tab.replace(/s$/, "") + "?",
            st === "paused"
              ? "The space disappears from search until restored."
              : "They will not be able to sign in or appear in listings until restored.",
            st === "paused" ? "Pause" : "Suspend",
            true,
          ))
        )
          return;
        await NX.run(b, async () => {
          await NX.Api.setAccountStatus(tab, b.dataset.id, st);
          NX.toast("Updated.");
          await draw();
        });
      }),
    );
  }

  async function support(tb) {
    const list = await NX.Api.supportList();
    tb.innerHTML = `<div class="panel card">${list.length ? list.map((s) => `<div class="li" style="align-items:flex-start"><div class="grow"><div class="t" style="white-space:normal">${esc(s.subject)}</div><div class="s" style="white-space:normal">${esc(s.message)}</div><div class="s">${esc(s.name)} (${esc(NX.ROLES[s.role].label)}) · ${esc(s.category)} · ${NX.dshort(s.at)}</div>${s.reply ? `<div class="banner ok" style="margin:.6rem 0 0">${NX.ic("mail")}<span>${esc(s.reply)}</span></div>` : ""}</div>${NX.status(s.status)}${s.status === "open" ? `<button class="btn btn-primary btn-sm" data-rep="${s.id}" type="button">Reply</button>` : ""}</div>`).join("") : NX.empty("help", "No support requests", "Requests from members appear here.")}</div>`;
    NX.$$("[data-rep]", tb).forEach((b) =>
      b.addEventListener("click", () => {
        const s = list.find((x) => x.id === b.dataset.rep);
        NX.dlg.open(
          `${NX.dlg.head("Reply to " + esc(s.name), esc(s.subject))}<form class="dlg-b" id="rf" novalidate>${NX.field("rt", "Your reply", '<textarea id="rt" rows="4" maxlength="600"></textarea>')}<div class="dlg-actions"><button class="btn btn-ghost" type="button" data-close>Cancel</button><button class="btn btn-primary" type="submit">Send &amp; resolve</button></div></form>`,
        );
        NX.$("#rf").addEventListener("submit", async (e) => {
          e.preventDefault();
          const t = NX.$("#rt");
          if (!NX.fieldErr(t, t.value.trim().length < 3 ? "Write a reply." : "")) return;
          await NX.run(e.submitter, async () => {
            await NX.Api.replySupport(s.id, t.value);
            NX.dlg.close();
            NX.toast("Reply sent.");
            await draw();
          });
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
