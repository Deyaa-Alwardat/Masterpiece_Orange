/* NEXUS — company profile: the account admin's personal details + company information */
document.addEventListener("DOMContentLoaded", async () => {
  const NX = window.NX;
  const pg = NX.Portal.init({
    role: "company",
    page: "company-profile",
    title: "Company profile",
    sub: "Your details and your company information.",
  });
  if (!pg) return;
  pg.innerHTML = '<div class="stack"><div id="pBox"></div><div id="coBox"></div></div>';
  try {
    await NX.Profile.mount(NX.$("#pBox"), {
      nameLabel: "Your name (account admin)",
      bioLabel: "About you",
      extras: [{ key: "jobTitle", label: "Job title", placeholder: "e.g. Operations lead" }],
    });
    await NX.CompanyProfile.mount(NX.$("#coBox"));
  } catch (e) {
    pg.innerHTML = NX.errorBox(e.message);
  }
});
