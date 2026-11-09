/* NEXUS — member profile (shared profile component) and password change. */
document.addEventListener("DOMContentLoaded", async () => {
  const NX = window.NX;
  const pg = NX.Portal.init({
    role: "user",
    page: "user-profile",
    title: "Your profile",
    sub: "Manage your personal details and account security.",
  });
  if (!pg) return;

  pg.innerHTML = `<div class="stack">
    <div id="pBox"></div>
    <section class="panel card" aria-labelledby="securityHeading">
      <div class="panel-h"><div><h2 id="securityHeading">Password &amp; security</h2><p class="muted">Choose a strong password to protect your account.</p></div></div>
      <form id="passwordForm" class="form-grid" novalidate>
        ${NX.field("currentPassword", "Current password", '<input id="currentPassword" type="password" autocomplete="current-password">', "full")}
        ${NX.field("newPassword", "New password", '<input id="newPassword" type="password" autocomplete="new-password" placeholder="8+ characters, letters and numbers">')}
        ${NX.field("confirmPassword", "Confirm new password", '<input id="confirmPassword" type="password" autocomplete="new-password">')}
        <div class="pf-foot full"><button class="btn btn-primary" type="submit">Update password</button></div>
      </form>
      <p class="hint">Passwords are hashed with a simple function and offer no real security. Do not enter real passwords or personal data.</p>
    </section></div>`;

  try {
    await NX.Profile.mount(NX.$("#pBox"), {
      bioLabel: "A little about you",
      bioHint: "What do you work on? What helps you do your best work?",
    });
  } catch (error) {
    pg.innerHTML = NX.errorBox(error.message);
    return;
  }

  NX.$("#passwordForm", pg).addEventListener("submit", async (event) => {
    event.preventDefault();
    const current = NX.$("#currentPassword", pg);
    const next = NX.$("#newPassword", pg);
    const confirm = NX.$("#confirmPassword", pg);
    const validCurrent = NX.fieldErr(current, current.value ? "" : "Enter your current password.");
    const validNext = NX.fieldErr(
      next,
      next.value.length >= 8 && /[A-Za-z]/.test(next.value) && /\d/.test(next.value)
        ? ""
        : "Use at least 8 characters with letters and numbers.",
    );
    const validConfirm = NX.fieldErr(confirm, confirm.value === next.value ? "" : "Passwords do not match.");
    if (!validCurrent || !validNext || !validConfirm) return;
    await NX.run(event.submitter, async () => {
      try {
        await NX.Api.changeUserPassword(current.value, next.value);
        event.target.reset();
        NX.toast("Your password has been updated.");
      } catch (error) {
        NX.fieldErr(current, error.message);
      }
    });
  });
});
