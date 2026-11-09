/* NEXUS — member "All pages" hub: every member page as a card, grouped, with a quick filter */
document.addEventListener("DOMContentLoaded", async () => {
  const NX = window.NX, esc = NX.esc;
  const pg = NX.Portal.init({ role: "user", page: "user-hub", title: "All pages", sub: "Everything in your account, one tap away." });
  if (!pg) return;
  const G = [
    ["Your work", [
      ["user-dashboard", "Overview", "Your day at a glance: next booking, spend and quick actions.", "grid", "accent"],
      ["user-bookings", "My bookings", "Desks, rooms and service requests, with status and receipts.", "calendar", "cyan"],
      ["user-pass", "NEXUS Pass", "Points, rewards, discounts and your booking activity.", "star", "amber"],
      ["user-matchmaking", "AI matchmaking", "Describe the problem and meet the right expert.", "spark", "violet"],
      ["user-messages", "Messages", "Chat with experts and space owners.", "chat", "violet", "msg"],
      ["user-saved", "Saved", "Spaces and experts you bookmarked for later.", "heart", "pink"],
      ["user-feedback", "Feedback", "Rate sessions and spaces you used.", "star", "amber"],
    ]],
    ["Account", [
      ["user-wallet", "Wallet & invoices", "Balance, payments and downloadable invoices.", "wallet", "mint"],
      ["user-profile", "Profile", "Your name, photo and contact details.", "user", "cyan"],
      ["user-settings", "Settings & support", "Preferences, notifications and help.", "settings", "plain"],
    ]],
    ["Discover", [
      ["spaces", "Explore spaces", "Find a desk, a private office or a meeting room.", "search", "mint"],
      ["services", "Desk services", "Wi-Fi, printing, hospitality and maintenance from your seat.", "zap", "amber"],
      ["experts", "Find an expert", "Browse vetted experts by specialty and availability.", "briefcase", "violet"],
    ]],
  ];
  const card = (c, i) => `<a class="hub-card" data-tone="${c[4]}" href="${NX.page(c[0])}" data-q="${esc((c[1] + " " + c[2]).toLowerCase())}" style="--i:${i}">
      <span class="hub-ic">${NX.ic(c[3])}</span>
      <span class="hub-t"><b>${esc(c[1])}</b>${c[5] ? `<em class="hub-badge" data-badge="${c[5]}" hidden></em>` : ""}<small>${esc(c[2])}</small></span>
      <span class="hub-go">${NX.ic("arrow-r")}</span></a>`;
  let n = 0;
  pg.innerHTML = `<div class="hub-find"><label>${NX.ic("search")}<input id="hubQ" type="search" placeholder="Find a page…" autocomplete="off" aria-label="Find a page"></label></div>
    ${G.map(([t, items]) => `<section class="hub-sec"><h2 class="hub-h">${t}</h2><div class="hub-grid">${items.map((c) => card(c, n++)).join("")}</div></section>`).join("")}
    <p class="hub-empty empty" hidden>No page matches that search.</p>`;
  const q = document.getElementById("hubQ");
  q.addEventListener("input", () => {
    const t = q.value.trim().toLowerCase();
    let any = false;
    pg.querySelectorAll(".hub-card").forEach((c) => { const m = !t || c.dataset.q.includes(t) || c.textContent.toLowerCase().includes(t); c.hidden = !m; any = any || m; });
    pg.querySelectorAll(".hub-sec").forEach((s) => (s.hidden = !s.querySelector(".hub-card:not([hidden])")));
    pg.querySelector(".hub-empty").hidden = any;
  });
  NX.Api.unread().then((u) => pg.querySelectorAll("[data-badge=msg]").forEach((b) => { b.textContent = u > 9 ? "9+" : u; b.hidden = !u; }));
});
