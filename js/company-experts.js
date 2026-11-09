/* NEXUS — company: request an expert for the team (shared matchmaker; billed to the company invoice) */
document.addEventListener("DOMContentLoaded", async () => {
  const NX = window.NX;
  const pg = NX.Portal.init({
    role: "company",
    page: "company-experts",
    title: "Find an expert",
    sub: "Describe the challenge, get matched, and request a session for your team. Sessions are added to the company invoice.",
  });
  if (!pg) return;

  try {
    await NX.Matchmaker.mount(pg, { showUpcomingSessions: false });
    await NX.MatchStudio.decorate(pg);
  } catch (error) {
    pg.innerHTML = NX.errorBox(error.message);
  }
});
