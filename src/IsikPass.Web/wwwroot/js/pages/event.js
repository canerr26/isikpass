// S4 – Event Details (UC4) and Register for Event (UC5)
(async () => {
  const { $, el, param, fmtDateTime, fmtPrice, badge, showAlert, errorText, toast, setBusy, requireUser } = UI;
  await requireUser(["Student"], "events");
  const content = $("#content"), alertBox = $("#alert");
  const id = param("id");

  async function render() {
    let e;
    try { e = await Api.getEvent(id); }
    catch (err) { showAlert(alertBox, err.status === 404 ? "This event does not exist." : errorText(err)); return; }
    document.title = e.title + " – IşıkPass";

    const remaining = Math.max(0, e.remainingSeats);
    const action = el("div", { class: "stack" });

    if (e.status === "Cancelled") {
      // UC4 2a: cancelled events have no Register button
    } else if (e.myRegistration) {
      const r = e.myRegistration;
      action.append(
        el("div", { class: "row" }, el("span", {}, "Your registration:"), badge(r.status)),
        r.status === "PendingPayment"
          ? el("a", { class: "btn btn-primary btn-block", href: "payment.html?registrationId=" + r.registrationId }, "Pay now")
          : el("a", { class: "btn btn-secondary btn-block", href: "tickets.html" }, "Go to My Tickets"));
    } else if (!e.registrationOpen) {
      action.append(el("div", { class: "alert alert-warn" }, "Registration is closed."));
    } else if (remaining === 0) {
      action.append(el("div", { class: "alert alert-warn" }, "This event is full."));
    } else {
      const btn = el("button", { class: "btn btn-primary btn-block", type: "button" }, "Register for this event");
      btn.addEventListener("click", () => register(e, btn));
      action.append(btn,
        el("p", { class: "small muted", style: "margin:0" }, e.price > 0
          ? "Your seat is held for " + e.paymentWindowHours + " hours. Pay the club by bank transfer or in cash before the deadline."
          : "This event is free. You get your ticket immediately."));
    }

    content.replaceChildren();
    if (e.status === "Cancelled") content.append(el("div", { class: "banner-cancelled", role: "alert" }, "✕ This event has been cancelled."));
    content.append(
      el("div", { class: "detail-grid" },
        el("div", { class: "card" },
          el("span", { class: "small", style: "font-weight:700;color:var(--navy-2);text-transform:uppercase" }, e.clubName),
          el("h1", {}, e.title),
          el("p", { class: "description", style: "margin-top:1rem" }, e.description)),
        el("aside", { class: "card" },
          el("dl", { class: "facts" },
            el("dt", {}, "Date"), el("dd", {}, fmtDateTime(e.startDateTime)),
            el("dt", {}, "Location"), el("dd", {}, e.location),
            el("dt", {}, "Price"), el("dd", {}, fmtPrice(e.price)),
            el("dt", {}, "Seats"), el("dd", {}, remaining + " of " + e.capacity + " free"),
            el("dt", {}, "Register by"), el("dd", {}, fmtDateTime(e.registrationDeadline))),
          el("hr", { style: "border:0;border-top:1px solid var(--line);margin:1rem 0" }),
          action)));
  }

  async function register(e, btn) {
    alertBox.replaceChildren();
    setBusy(btn, true, "Reserving your seat…");
    try {
      const res = await Api.registerForEvent(e.eventId);
      if (res.status === "Confirmed") {
        toast("You are registered. Your ticket is ready.", "ok");
        location.href = "tickets.html";
      } else {
        location.href = "payment.html?registrationId=" + res.registrationId;
      }
    } catch (err) {
      // 409: full, closed or already registered (UC5 2a/2b). The last seat may have gone between display and click.
      showAlert(alertBox, errorText(err), err.status === 409 ? "warn" : "error");
      setBusy(btn, false);
      render();
    }
  }

  render();
})();
