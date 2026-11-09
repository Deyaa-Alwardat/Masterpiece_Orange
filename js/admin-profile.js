/* NEXUS — admin profile: personal details of the signed-in administrator */
document.addEventListener("DOMContentLoaded", async () => {
  const NX = window.NX;
  const pg = NX.Portal.init({
    role: "admin",
    page: "admin-profile",
    title: "Admin profile",
    sub: "Your administrator details.",
  });
  if (!pg) return;
  pg.innerHTML = '<div id="pBox"></div>';
  try {
    await NX.Profile.mount(NX.$("#pBox"), {
      bioLabel: "About you",
      extras: [{ key: "jobTitle", label: "Job title", placeholder: "e.g. Platform operations" }],
    });
  } catch (e) {
    pg.innerHTML = NX.errorBox(e.message);
  }
});
