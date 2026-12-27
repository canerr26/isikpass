// S1 – Log In (UC2)
(() => {
  const { $, setBusy, showAlert, errorText, renderHeader, homeFor, param } = UI;
  renderHeader(null);
  const form = $("#login-form"), btn = $("#login-btn"), alertBox = $("#alert");

  if (param("registered")) showAlert(alertBox, "Account created. You can log in now.", "ok");

  form.addEventListener("submit", async (ev) => {
    ev.preventDefault();
    alertBox.replaceChildren();
    const email = $("#email").value.trim(), password = $("#password").value;
    if (!email || !password) { showAlert(alertBox, "Enter your e-mail address and password."); return; }
    setBusy(btn, true, "Logging in…");
    try {
      const res = await Api.login(email, password);
      const next = param("next");
      // Only plain page names are accepted as a redirect target.
      location.href = next && /^[a-z]+\.html(\?[\w=&%-]*)?$/i.test(next) ? next : (res.startPage || homeFor(res.role));
    } catch (e) {
      // Generic message: do not reveal which field was wrong (UC2, 2a)
      showAlert(alertBox, e.status === 401 ? "E-mail address or password is wrong." : errorText(e));
      setBusy(btn, false);
    }
  });
})();
