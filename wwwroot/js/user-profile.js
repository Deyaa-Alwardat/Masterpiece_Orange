/* This page uses MVC forms. All profile data and passwords are saved by the server. */
document.addEventListener("DOMContentLoaded", () => {
  const NX = window.NX;
  const owner = document.body.dataset.portal === "owner";
  const admin = document.body.dataset.portal === "admin";
  const role = admin ? "admin" : owner ? "owner" : "user";
  const profilePath = admin ? "/Admin/Profile" : owner ? "/Owners/Profile" : "/Users/Profile";
  const serverUser = document.getElementById("nx-server-user");
  if (!serverUser) { location.replace(profilePath + location.search); return; }
  const page = NX.Portal.init({ role, page: admin ? "admin-profile" : owner ? "owner-profile" : "user-profile", title: admin ? "Admin profile" : owner ? "Owner profile" : "My profile", sub: "Personal details, your photo and account security." });
  if (!page) return;
  const content = document.getElementById("profileContent");
  page.replaceChildren(...Array.from(content.childNodes));
  content.remove();
  const t = (text) => NX.i18n.t(text);
  window.addEventListener("pageshow", event => { if (event.persisted && admin) location.reload(); });
  const notice = document.getElementById("profileNotice");
  if (notice) notice.focus({ preventScroll: true });
  const form = document.getElementById("profileForm");
  if (!form) return;
  const passwordForm = document.getElementById("passwordForm");
  const fileInput = document.getElementById("avatarUpload");
  const photo = document.getElementById("profilePhoto");
  const remove = document.getElementById("removeAvatar");
  const removeButton = document.getElementById("removePhoto");
  const photoFeedback = document.getElementById("photoFeedback");
  const saveButton = document.getElementById("saveProfile");
  const saveState = document.getElementById("saveState");
  const bio = document.getElementById("profileBio");
  // The shared translator leaves textarea values untouched; translate only its hint.
  bio.placeholder = t("A short introduction about you and your work.");
  const joined = document.querySelector(".identity-since time");
  if (joined) joined.textContent = new Intl.DateTimeFormat(NX.i18n.rtl ? "ar-JO" : "en", { month: "short", year: "numeric" }).format(new Date(joined.dateTime + "T12:00:00"));
  const conflict = !!notice?.querySelector("[data-profile-reload]");
  let previewUrl = null;
  let photoRead = 0;
  let submitting = false;
  let dirty = false;

  function values() {
    return JSON.stringify(Array.from(new FormData(form), ([name, value]) => [name, value instanceof File ? (value.size ? [value.name, value.size, value.lastModified] : null) : value]));
  }
  const original = values();
  function updateState() {
    dirty = original !== values();
    saveState.textContent = t(dirty ? "You have unsaved changes" : "No unsaved changes");
    saveState.classList.toggle("is-dirty", dirty);
    saveButton.disabled = conflict || (!dirty && !notice?.classList.contains("error"));
    document.getElementById("bioCount").textContent = `${bio.value.length} / 500`;
  }
  function error(input, message) {
    const box = input.closest(".field");
    if (!box) return;
    const hint = box.querySelector(".field-error");
    if (hint) { hint.textContent = message ? t(message) : ""; hint.setAttribute("role", "alert"); }
    input.setAttribute("aria-invalid", message ? "true" : "false");
  }
  function initials() { const span = document.createElement("span"); span.textContent = photo.dataset.initials; photo.replaceChildren(span); }
  function showPhoto(url) {
    const image = new Image(); image.alt = t("Your profile photo"); image.src = url; image.onerror = initials; photo.replaceChildren(image);
  }
  if (photo.querySelector("img")) photo.querySelector("img").addEventListener("error", initials);
  form.addEventListener("input", (event) => { if (event.target.matches("input:not([type=hidden]),textarea,select")) error(event.target, ""); updateState(); });
  form.addEventListener("change", updateState);
  fileInput.addEventListener("change", async () => {
    const read = ++photoRead;
    const file = fileInput.files[0];
    if (!file) return;
    const allowed = ["image/jpeg", "image/png", "image/webp"];
    if (!allowed.includes(file.type) || file.size > 3 * 1024 * 1024 || file.size === 0) {
      fileInput.value = ""; photoFeedback.textContent = t("Choose a valid JPG, PNG or WebP photo smaller than 3 MB."); photoFeedback.classList.add("is-error"); updateState(); return;
    }
    const url = URL.createObjectURL(file);
    try {
      const image = new Image(); image.src = url; await image.decode();
      if (read !== photoRead) { URL.revokeObjectURL(url); return; }
      if (image.naturalWidth * image.naturalHeight > 16000000) throw new Error("Too many pixels");
      if (previewUrl) URL.revokeObjectURL(previewUrl);
      previewUrl = url; showPhoto(url); remove.value = "false"; removeButton.hidden = false;
      photoFeedback.textContent = t("Photo ready. Save changes to keep it."); photoFeedback.classList.remove("is-error");
    } catch (_) {
      if (read !== photoRead) { URL.revokeObjectURL(url); return; }
      URL.revokeObjectURL(url); fileInput.value = ""; photoFeedback.textContent = t("This photo could not be read. Choose another photo."); photoFeedback.classList.add("is-error");
    }
    updateState();
  });
  removeButton.addEventListener("click", () => {
    ++photoRead;
    if (previewUrl) URL.revokeObjectURL(previewUrl);
    previewUrl = null; fileInput.value = ""; remove.value = "true"; initials(); removeButton.hidden = true;
    photoFeedback.textContent = t("Photo will be removed when you save."); photoFeedback.classList.remove("is-error"); updateState();
  });
  document.getElementById("cancelProfile").addEventListener("click", (event) => {
    event.preventDefault();
    if(owner && !notice?.classList.contains('error') && !conflict){
      ++photoRead;if(previewUrl)URL.revokeObjectURL(previewUrl);previewUrl=null;
      form.reset();fileInput.value='';
      if(photo.dataset.avatar)showPhoto(photo.dataset.avatar);else initials();
      removeButton.hidden=!photo.dataset.avatar;photoFeedback.textContent='';photoFeedback.classList.remove('is-error');
      form.querySelectorAll('[aria-invalid]').forEach(input=>input.removeAttribute('aria-invalid'));
      form.querySelectorAll('.field-error').forEach(hint=>hint.textContent='');
      updateState();return;
    }

    if (passwordForm && Array.from(passwordForm?.querySelectorAll('input:not([type="hidden"])') || []).some(input => input.value) && !window.confirm(t("Your unsaved profile changes will be lost. Continue?"))) return;
    submitting = true; location.assign(profilePath);
  });
  form.addEventListener("submit", (event) => {
    if (submitting) { event.preventDefault(); return; }
    let valid = true;
    const name = document.getElementById("profileName"), phone = document.getElementById("profilePhone");
    if (name.value.trim().length < 2) { error(name, "Enter a full name of at least 2 characters."); valid = false; }
    const digits = phone.value.replace(/[^0-9]/g, "");
    if (phone.value.trim() && (!/^\+?[0-9 ()-]+$/.test(phone.value.trim()) || digits.length < 7 || digits.length > 15)) { error(phone, "Enter a valid phone number with 7–15 digits."); valid = false; }
    if (!valid) { event.preventDefault(); form.querySelector('[aria-invalid="true"]')?.focus(); return; }
    submitting = true; saveButton.disabled = true; saveButton.querySelector("span").textContent = t("Saving…");
  });
  document.querySelectorAll("[data-password]").forEach((button) => button.addEventListener("click", () => {
    const input = document.getElementById(button.dataset.password);
    const show = input.type === "password"; input.type = show ? "text" : "password";
    button.setAttribute("aria-pressed", String(show)); button.setAttribute("aria-label", t(show ? "Hide password" : "Show password"));
    button.querySelector("use").setAttribute("href", show ? "#i-lock" : "#i-eye");
  }));
  passwordForm?.addEventListener("input", (event) => { if (event.target.matches("input:not([type=hidden])")) error(event.target, ""); });
  passwordForm?.addEventListener("submit", (event) => {
    if (submitting) { event.preventDefault(); return; }
    const current = document.getElementById("currentPassword"), next = document.getElementById("newPassword"), confirm = document.getElementById("confirmPassword");
    let valid = true;
    if (!current.value) { error(current, "Enter your current password."); valid = false; }
    if (!/^(?=.*[A-Za-z])(?=.*\d).{8,128}$/.test(next.value)) { error(next, "Use 8–128 characters with a letter and a number."); valid = false; }
    if (!confirm.value || confirm.value !== next.value) { error(confirm, "Passwords do not match."); valid = false; }
    if (!valid) { event.preventDefault(); passwordForm.querySelector('[aria-invalid="true"]')?.focus(); return; }
    if (dirty && !window.confirm(t("Your unsaved profile changes will be lost. Continue?"))) { event.preventDefault(); return; }
    submitting = true; passwordForm.querySelector('button[type="submit"]').disabled = true;
    passwordForm.querySelector('button[type="submit"] span').textContent = t("Updating…");
  });
  window.addEventListener("beforeunload", (event) => {
    const passwordTyped = Array.from(passwordForm?.querySelectorAll("input:not([type=hidden])") || []).some(input => input.value);
    if (!submitting && (dirty || passwordTyped)) { event.preventDefault(); event.returnValue = ""; }
  });
  window.addEventListener("pageshow", () => { submitting = false; updateState(); const button = passwordForm?.querySelector('button[type="submit"]'); if(button){button.disabled = false; button.querySelector("span").textContent = t("Update password");} saveButton.querySelector("span").textContent = t("Save changes"); });
  updateState();
});
