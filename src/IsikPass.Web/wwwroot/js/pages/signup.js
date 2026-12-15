// S2 – Sign Up (UC1)
(() => {
  const { $, setBusy, showAlert, clearFieldErrors, setFieldError, applyApiErrors, renderHeader } = UI;
  renderHeader(null);
  const form = $("#signup-form"), btn = $("#signup-btn"), alertBox = $("#alert");
  const domain = "@" + CONFIG.UNIVERSITY_EMAIL_DOMAIN;
  $("#email-hint").textContent = "Must end with " + domain;

  // Client-side checks give immediate feedback; the server checks everything again.
  function validate(d) {
    const errs = {};
    if (!d.fullName) errs.fullName = "Enter your full name.";
    if (!d.studentNumber) errs.studentNumber = "Enter your student number.";
    if (!d.department) errs.department = "Enter your department.";
    if (!d.email) errs.email = "Enter your university e-mail address.";
    else if (!d.email.toLowerCase().endsWith(domain)) errs.email = "Use your university e-mail address (" + domain + ").";
    if (d.password.length < 8 || !/[A-Za-z]/.test(d.password) || !/\d/.test(d.password))
      errs.password = "At least 8 characters with letters and digits.";
    if (d.password !== $("#password2").value) errs.password2 = "The passwords do not match.";
    if (!d.privacyAccepted) errs.privacyAccepted = "You must accept the privacy notice.";
    return errs;
  }

  form.addEventListener("submit", async (ev) => {
    ev.preventDefault();
    alertBox.replaceChildren();
    clearFieldErrors(form);
    const d = {
      fullName: $("#fullName").value.trim(),
      studentNumber: $("#studentNumber").value.trim(),
      email: $("#email").value.trim(),
      department: $("#department").value.trim(),
      password: $("#password").value,
      privacyAccepted: $("#privacyAccepted").checked
    };
    const errs = validate(d);
    if (Object.keys(errs).length) {
      Object.entries(errs).forEach(([f, m]) => setFieldError(form, f, m));
      form.querySelector("[aria-invalid=true]").focus();
      return;
    }
    setBusy(btn, true, "Creating account…");
    try {
      await Api.register(d);
      location.href = "login.html?registered=1";
    } catch (e) {
      if (e.status === 409) showAlert(alertBox, e.detail || "An account already exists. Please log in.");
      else applyApiErrors(form, e, alertBox);
      setBusy(btn, false);
    }
  });
})();
