// S1 – Log In (UC2)
(() => {
  const { $, el, setBusy, showAlert, errorText, renderHeader, param } = UI;
  renderHeader(null);
  const form = $("#login-form"), btn = $("#login-btn"), alertBox = $("#alert");

  if (param("registered")) showAlert(alertBox, CONFIG.USE_MOCK
    ? "Account created. You can log in now."
    : "Account created. Open the confirmation link in your e-mail, then log in.", "ok");

  if (CONFIG.USE_MOCK) {
    $("#demo-hint").replaceChildren(el("div", { class: "demo-hint" },
      el("strong", {}, "Demo accounts"), el("br"),
      "Student: ayse.demir@isik.edu.tr", el("br"),
      "Event Manager: can.yildiz@isik.edu.tr", el("br"),
      "Password: Demo1234"));
  }

  form.addEventListener("submit", async (ev) => {
    ev.preventDefault();
    alertBox.replaceChildren();
    const email = $("#email").value.trim(), password = $("#password").value;
    if (!email || !password) { showAlert(alertBox, "Enter your e-mail address and password."); return; }
    setBusy(btn, true, "Logging in…");
    try {
      const res = await Api.login(email, password);
      const next = param("next");
      // only allow relative page names as redirect target
      location.href = next && /^[a-z]+\.html(\?[\w=&%-]*)?$/i.test(next) ? next : (res.startPage || "events.html");
    } catch (e) {
      // Generic message: do not reveal which field was wrong (UC2, 2a)
      showAlert(alertBox, e.status === 401 ? "E-mail address or password is wrong." : errorText(e));
      setBusy(btn, false);
    }
  });
})();
