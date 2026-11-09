/* NEXUS — company video meetings: schedule team meetings, join online expert sessions inside the page (Jitsi Meet) */
document.addEventListener("DOMContentLoaded", async () => {
  const NX = window.NX;
  const esc = NX.esc;
  const pg = NX.Portal.init({
    role: "company",
    page: "company-meetings",
    title: "Video meetings",
    sub: "Schedule meetings for your team and join your online expert sessions in one click.",
    actions: `<button class="btn btn-primary" id="zmNew" type="button">${NX.ic("plus")}<span>New meeting</span></button>`,
  });
  if (!pg) return;
  let list = [];
  let tab = "upcoming";

  const startMs = (m) => new Date(m.date + "T" + m.time + ":00").getTime();
  const endMs = (m) => startMs(m) + m.duration * 60000;
  const isPast = (m) => m.status === "cancelled" || endMs(m) < Date.now();
  const when = (m) => NX.fmtDate(m.date, { weekday: "short", day: "numeric", month: "short" }) + " · " + m.time;
  const inviteText = (m) => `${m.title}\n${NX.fmtDate(m.date, { weekday: "long", day: "numeric", month: "long" })} · ${m.time} (${m.duration} min)\n\nJoin the video meeting:\n${m.url}`;
  const ics = (m) => {
    const f = (ms) => new Date(ms).toISOString().replace(/[-:]/g, "").replace(/\.\d{3}/, "");
    return ["BEGIN:VCALENDAR", "VERSION:2.0", "PRODID:-//NEXUS//Meetings//EN", "BEGIN:VEVENT", "UID:" + m.id + "@nexus", "DTSTAMP:" + f(Date.now()), "DTSTART:" + f(startMs(m)), "DTEND:" + f(endMs(m)), "SUMMARY:" + m.title.replace(/[,;\n]/g, " "), "DESCRIPTION:Join: " + m.url, "LOCATION:" + m.url, "END:VEVENT", "END:VCALENDAR"].join("\r\n");
  };
  const copy = async (text, ok) => {
    try { await navigator.clipboard.writeText(text); NX.toast(ok); }
    catch (e) {
      const t = document.createElement("textarea"); t.value = text; t.setAttribute("readonly", ""); t.className = "sr-only"; document.body.appendChild(t); t.select();
      try { document.execCommand("copy"); NX.toast(ok); } catch (x) { NX.toast("Select and copy the invite by hand.", true); }
      t.remove();
    }
  };
  const joinBtn = (m, cls) => `<a class="btn ${cls || "btn-primary btn-sm"}" href="${esc(m.url)}" data-jitsi="${esc(m.id)}" data-title="${esc(m.title)}">${NX.ic("video")}<span>Join meeting</span></a>`;
  const iconBtn = (attr, ic, label) => `<button class="icon-btn zm-ib" ${attr} type="button" title="${label}" aria-label="${label}">${NX.ic(ic)}</button>`;

  const row = (m) => {
    const live = startMs(m) - 10 * 60000 <= Date.now() && Date.now() <= endMs(m) && m.status !== "cancelled";
    const past = isPast(m);
    const d = new Date(m.date + "T12:00:00");
    const people = (m.attendees || []).length;
    return `<li class="zm-row">
      <div class="zm-day" aria-hidden="true"><b>${d.getDate()}</b><span>${d.toLocaleString("en", { month: "short" })}</span></div>
      <div class="zm-info">
        <div class="zm-t"><b>${esc(m.title)}</b>${m.kind === "expert" ? `<span class="tag acc">Expert session</span>` : ""}${live ? `<span class="zm-live"><i></i>Starting now</span>` : ""}${m.status === "cancelled" ? `<span class="sts sts-cancelled">Cancelled</span>` : m.status === "awaiting payment" ? `<span class="sts sts-approved">Pay to confirm</span>` : ""}</div>
        <p class="zm-s">${NX.ic("clock")}<span>${esc(when(m))} · ${m.duration} min</span>${people ? `<span class="zm-dot"></span>${NX.ic("users")}<span>${people} invited</span>` : ""}</p>
        ${m.agenda ? `<p class="zm-s zm-ag">${esc(m.agenda)}</p>` : ""}
      </div>
      <div class="zm-act">
        ${past ? "" : joinBtn(m)}
        ${m.status === "cancelled" ? "" : iconBtn(`data-copy="${m.id}"`, "clipboard", "Copy invite") + iconBtn(`data-ics="${m.id}"`, "calendar", "Add to calendar")}
        ${m.kind === "team" && !past ? iconBtn(`data-cancel="${m.id}"`, "close", "Cancel meeting") : ""}
      </div></li>`;
  };

  function draw() {
    const up = list.filter((m) => !isPast(m));
    const past = list.filter(isPast).reverse();
    const next = up[0];
    const shown = tab === "upcoming" ? up : past;
    const hero = next
      ? `<section class="zm-hero" aria-label="Next meeting">
          <div class="zm-hero-t"><span class="zm-kicker">${NX.ic("video")} Next meeting</span><h2>${esc(next.title)}</h2><p>${esc(when(next))} · ${next.duration} min${next.kind === "expert" ? " · Expert session" : ""}</p></div>
          <div class="zm-hero-a">${joinBtn(next, "btn-light")}<button class="btn btn-ghost-light" data-copy="${next.id}" type="button">${NX.ic("clipboard")}<span>Copy invite</span></button></div>
        </section>`
      : "";
    pg.innerHTML = `${hero}
      <div class="tabs zm-tabs" role="tablist">
        <button class="tab" role="tab" data-tab="upcoming" aria-selected="${tab === "upcoming"}">${NX.ic("calendar")} Upcoming <span class="n">${up.length}</span></button>
        <button class="tab" role="tab" data-tab="past" aria-selected="${tab === "past"}">${NX.ic("clock")} Past and cancelled <span class="n">${past.length}</span></button>
      </div>
      ${shown.length
        ? `<ul class="card panel zm-list">${shown.map(row).join("")}</ul>`
        : NX.empty("video", tab === "upcoming" ? "No meetings scheduled" : "Nothing here yet", tab === "upcoming" ? "Schedule a video meeting for your team. Online expert sessions you book will show up here too." : "Finished and cancelled meetings are listed here.", tab === "upcoming" ? `<button class="btn btn-primary" data-new type="button">${NX.ic("plus")}<span>New meeting</span></button>` : "")}
      <p class="hint zm-hint">Meetings run on Jitsi Meet, right inside this page. No account or app is needed, and guests can join with the invite link.</p>`;
    NX.$$("[data-new]", pg).forEach((b) => b.addEventListener("click", openForm));
    NX.$$("[data-tab]", pg).forEach((b) => b.addEventListener("click", () => { tab = b.dataset.tab; draw(); }));
    NX.$$("[data-copy]", pg).forEach((b) => b.addEventListener("click", () => copy(inviteText(list.find((x) => x.id === b.dataset.copy)), "Invite copied. Paste it in an email or chat.")));
    NX.$$("[data-ics]", pg).forEach((b) =>
      b.addEventListener("click", () => {
        const m = list.find((x) => x.id === b.dataset.ics);
        const url = URL.createObjectURL(new Blob([ics(m)], { type: "text/calendar" }));
        const a = document.createElement("a");
        a.href = url; a.download = "meeting-" + m.date + ".ics"; document.body.appendChild(a); a.click(); a.remove();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
        NX.toast("Calendar file downloaded.");
      }),
    );
    NX.$$("[data-cancel]", pg).forEach((b) =>
      b.addEventListener("click", async () => {
        if (!(await NX.confirm("Cancel this meeting?", "It stops being listed. Tell your guests, because they are not notified automatically.", "Cancel meeting", true))) return;
        await NX.run(b, async () => { await NX.Api.cancelMeeting(b.dataset.cancel); NX.toast("Meeting cancelled."); await load(); });
      }),
    );
  }

  function openForm() {
    const soon = new Date(Date.now() + 3600000);
    const hh = String(soon.getHours()).padStart(2, "0") + ":00";
    NX.dlg.open(`${NX.dlg.head("New video meeting", "We create a private room. Share the invite with your team.")}<form class="dlg-b" id="zmForm" novalidate>
      ${NX.field("zmTitle", "Title", '<input id="zmTitle" maxlength="90" placeholder="e.g. Sprint planning" autocomplete="off">')}
      <div class="zm-form-row">${NX.field("zmDate", "Date", `<input id="zmDate" type="date" min="${NX.todayISO}" value="${NX.todayISO}">`)}${NX.field("zmTime", "Start time", `<input id="zmTime" type="time" value="${hh}">`)}${NX.field("zmDur", "Length", `<select id="zmDur">${[[15, "15 minutes"], [30, "30 minutes"], [45, "45 minutes"], [60, "1 hour"], [90, "1.5 hours"], [120, "2 hours"]].map((o) => `<option value="${o[0]}"${o[0] === 45 ? " selected" : ""}>${o[1]}</option>`).join("")}</select>`)}</div>
      ${NX.field("zmWho", "Invite by email (optional)", '<textarea id="zmWho" rows="2" placeholder="name@company.com, other@company.com"></textarea>', "", "Separate addresses with commas or spaces.")}
      ${NX.field("zmAgenda", "Agenda (optional)", '<textarea id="zmAgenda" rows="2" maxlength="300"></textarea>')}
      <div class="dlg-actions"><button class="btn btn-ghost" type="button" data-close>Cancel</button><button class="btn btn-primary" type="submit">Create meeting</button></div></form>`);
    NX.$("#zmForm").addEventListener("submit", async (e) => {
      e.preventDefault();
      const v = (id) => NX.$("#" + id).value;
      const t = NX.$("#zmTitle");
      if (!NX.fieldErr(t, t.value.trim().length < 3 ? "Give the meeting a title (3+ characters)." : "")) return;
      await NX.run(e.submitter, async () => {
        try {
          await NX.Api.createMeeting({ title: v("zmTitle"), date: v("zmDate"), time: v("zmTime"), duration: v("zmDur"), attendees: v("zmWho"), agenda: v("zmAgenda") });
        } catch (err) {
          NX.fieldErr(/email/i.test(err.message) ? NX.$("#zmWho") : /date/i.test(err.message) ? NX.$("#zmDate") : t, err.message);
          return;
        }
        NX.dlg.close();
        NX.toast("Meeting created.");
        tab = "upcoming";
        await load();
      });
    });
  }

  async function load() {
    list = await NX.Api.meetings();
    draw();
  }
  const nb = document.getElementById("zmNew");
  if (nb) nb.addEventListener("click", openForm);
  try {
    await load();
  } catch (e) {
    pg.innerHTML = NX.errorBox(e.message);
  }
});
