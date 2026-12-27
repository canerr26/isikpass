// S6 – My Tickets (UC7 list, UC8 Cancel Registration)
(async () => {
  const { $, el, fmtDateTime, fmtPrice, fmtRemaining, badge, dateBlock, showAlert, errorText, toast, requireUser } = UI;
  await requireUser(["Student"], "tickets");
  const list = $("#list"), alertBox = $("#alert");

  async function load() {
    let regs;
    try { regs = await Api.myRegistrations(); }
    catch (e) { showAlert(alertBox, errorText(e)); return; }
    if (!regs.length) {
      list.replaceChildren(el("div", { class: "card empty" },
        el("p", {}, "You have no registrations yet."),
        el("a", { class: "btn btn-primary", href: "events.html" }, "Browse events")));
      return;
    }
    list.replaceChildren(...regs.map(item));
  }

  function statusLine(r) {
    switch (r.status) {
      case "PendingPayment":
        return el("span", { class: "small" }, r.paymentMethod === "Cash"
          ? "Hand over the cash to the club. "
          : "Pay and submit the transfer details. ",
          el("span", { class: "deadline" }, "Deadline: " + fmtDateTime(r.paymentDeadline) + " (" + fmtRemaining(r.paymentDeadline) + ")"));
      case "PaymentSubmitted": return el("span", { class: "small muted" }, "Waiting for the club to check your payment.");
      case "Confirmed": return r.ticketStatus === "Used"
        ? el("span", { class: "small muted" }, "Your ticket was used at the entrance.")
        : el("span", { class: "small muted" }, "Your ticket is ready.");
      case "Expired": return el("span", { class: "small muted" }, "The payment deadline passed; the seat was released.");
      case "Cancelled": return el("span", { class: "small muted" }, r.cancelledWithPayment
        ? "Cancelled. You had paid; the club arranges the refund outside IşıkPass."
        : "Cancelled.");
      default: return null;
    }
  }

  function item(r) {
    const actions = el("div", { class: "actions" });
    if (r.status === "Confirmed" && r.ticketId) {
      actions.append(el("a", { class: "btn btn-primary", href: "ticket.html?id=" + r.ticketId }, "Open ticket"));
    }
    if (r.status === "PendingPayment") {
      actions.append(el("a", { class: "btn btn-primary", href: "payment.html?registrationId=" + r.registrationId }, "Pay now"));
    }
    if (r.status === "Confirmed" && new Date(r.startDateTime) <= new Date()) {
      actions.append(el("a", { class: "btn btn-secondary", href: "event.html?id=" + r.eventId + "#reviews" }, "Rate event"));
    }
    const canCancel = ["PendingPayment", "PaymentSubmitted", "Confirmed"].includes(r.status)
      && r.ticketStatus !== "Used" && new Date(r.startDateTime) > new Date();
    if (canCancel) {
      actions.append(el("button", { class: "btn btn-danger", type: "button", onclick: () => cancel(r) }, "Cancel"));
    }

    const card = el("div", { class: "card reg-item" },
      dateBlock(r.startDateTime),
      el("div", { class: "stack" },
        el("div", { class: "row" }, badge(r.status),
          r.ticketStatus === "Used" ? badge("Used") : null,
          el("span", { class: "small muted" }, r.clubName)),
        el("h2", {}, el("a", { href: "event.html?id=" + r.eventId, style: "color:inherit;text-decoration:none" }, r.eventTitle)),
        el("div", { class: "small muted" }, fmtDateTime(r.startDateTime), " · ", r.location, " · ", fmtPrice(r.price)),
        statusLine(r),
        r.rejectionNote && r.status === "PendingPayment"
          ? el("div", { class: "note" }, el("strong", {}, "Payment rejected: "), r.rejectionNote) : null),
      actions);
    return card;
  }

  async function cancel(r) {
    const msg = "Cancel your registration for \"" + r.eventTitle + "\"?\n\n" +
      (r.status === "Confirmed" ? "Your ticket will become invalid. " : "") +
      "Refunds are handled by the club outside IşıkPass.";
    if (!confirm(msg)) return; // UC8 step 2–3
    try {
      await Api.cancelRegistration(r.registrationId);
      toast("Registration cancelled.", "ok");
      load();
    } catch (e) { toast(errorText(e), "error"); load(); }
  }

  load();
})();
