// S5 – Payment (UC5 step 4, UC6 Submit Payment Information)
(async () => {
  const { $, el, param, fmtDateTime, fmtPrice, fmtRemaining, localToday, badge, showAlert, errorText, toast,
    setBusy, showFieldErrors, applyApiErrors, requireUser } = UI;
  await requireUser(["Student"], "tickets");
  const content = $("#content"), alertBox = $("#alert");
  const regId = param("registrationId");
  let data;

  async function load() {
    try { data = await Api.getPaymentPage(regId); }
    catch (e) { showAlert(alertBox, e.status === 404 ? "Registration not found." : errorText(e)); return; }
    render();
  }

  function copyButton(text) {
    return el("button", { type: "button", class: "btn btn-sm btn-ghost", onclick: async () => {
      try { await navigator.clipboard.writeText(text); toast("Copied: " + text); } catch (e) { toast("Copy not available"); }
    } }, "Copy");
  }

  function summary() {
    return el("div", { class: "card" },
      el("div", { class: "row", style: "justify-content:space-between" },
        el("div", {}, el("div", { class: "small muted" }, data.clubName), el("h1", {}, data.eventTitle)),
        badge(data.status)),
      el("dl", { class: "facts", style: "margin-top:.75rem" },
        el("dt", {}, "Amount"), el("dd", {}, fmtPrice(data.amount)),
        el("dt", {}, "Pay by"), el("dd", {},
          fmtDateTime(data.paymentDeadline), " ",
          data.status === "PendingPayment" ? el("span", { class: "deadline" }, "(" + fmtRemaining(data.paymentDeadline) + ")") : null)));
  }

  function render() {
    const parts = [summary()];

    if (data.status === "PaymentSubmitted") {
      parts.push(el("div", { class: "card stack" },
        el("div", { class: "alert alert-info", style: "margin:0" },
          "Your payment information was sent. The club checks it against its bank statement. Your ticket appears in My Tickets after approval."),
        data.receiptCheck === "CodeNotFound"
          ? el("div", { class: "alert alert-warn", style: "margin-bottom:0" },
              "We could not find your payment code " + data.paymentCode + " in the receipt. If the transfer description is missing it, " +
              "tell the club so they can match your payment.")
          : data.receiptCheck === "CodeFound"
            ? el("p", { class: "small muted", style: "margin-bottom:0" }, "✓ Your payment code was found in the receipt.")
            : null));
    } else if (data.status === "Confirmed") {
      parts.push(el("div", { class: "card" },
        el("div", { class: "alert alert-ok" }, "Your payment was approved."),
        el("a", { class: "btn btn-primary", href: "tickets.html" }, "Open My Tickets")));
    } else if (data.status === "Expired" || data.status === "Cancelled") {
      parts.push(el("div", { class: "card" },
        el("div", { class: "alert alert-warn" }, data.status === "Expired"
          ? "The payment deadline has passed and your seat was released. You can register again if seats are left."
          : "This registration was cancelled."),
        el("a", { class: "btn btn-secondary", href: "event.html?id=" + data.eventId }, "Back to the event")));
    } else {
      parts.push(methodCard());
    }
    content.replaceChildren(el("div", { class: "stack" }, ...parts));
  }

  function methodCard() {
    const method = data.paymentMethod || "BankTransfer";
    const card = el("div", { class: "card" });
    const radio = (value, title, sub) => el("label", {},
      el("input", { type: "radio", name: "method", value, checked: method === value }),
      el("span", {}, title, el("small", {}, sub)));

    const body = el("div");
    if (data.rejectionNote) card.append(el("div", { class: "note", style: "margin-bottom:1rem" },
      el("strong", {}, "Your last payment was rejected: "), data.rejectionNote, ". Please check and submit again."));
    card.append(
      el("h2", {}, "How do you pay?"),
      el("div", { class: "method-choice", role: "radiogroup", "aria-label": "Payment method" },
        radio("BankTransfer", "Bank transfer", "Transfer to the club's IBAN"),
        radio("Cash", "Cash", "Hand over to a club representative")),
      body);

    card.querySelectorAll("input[name=method]").forEach((r) => r.addEventListener("change", async () => {
      try { await Api.setPaymentMethod(regId, r.value); data.paymentMethod = r.value; }
      catch (e) { toast(errorText(e), "error"); }
      fill(body, r.value);
    }));
    fill(body, method);
    return card;
  }

  function fill(body, method) {
    const instr = el("div", { class: "instructions" }, data.paymentInstructions || "Ask the club for payment instructions.");
    if (method === "Cash") {
      body.replaceChildren(
        el("p", {}, "Hand over ", el("strong", {}, fmtPrice(data.amount)), " in cash to a representative of ", data.clubName,
          " before the deadline. The club records the payment and your ticket appears in My Tickets."),
        instr,
        el("p", { class: "small muted", style: "margin-top:.75rem" }, "Tell them your name and student number. Your seat is held until the deadline."),
        el("a", { class: "btn btn-secondary", href: "tickets.html" }, "Done, go to My Tickets"));
      return;
    }

    const today = localToday();
    const form = el("form", { novalidate: true },
      el("p", {}, "1. Transfer ", el("strong", {}, fmtPrice(data.amount)), " to the club:"),
      instr,
      el("p", { style: "margin-top:1rem" }, "2. Write this payment code in the transfer description:"),
      el("div", { class: "code-box" }, el("span", {}, data.paymentCode), copyButton(data.paymentCode)),
      el("p", { style: "margin-top:1rem" }, "3. Enter the transfer details:"),
      el("div", { class: "field" }, el("label", { for: "payerName" }, "Payer name (as on the transfer)"),
        el("input", { type: "text", id: "payerName", maxlength: "100", autocomplete: "name" })),
      el("div", { class: "two-col" },
        el("div", { class: "field" }, el("label", { for: "referenceNo" }, "Transaction reference number"),
          el("input", { type: "text", id: "referenceNo", maxlength: "50" })),
        el("div", { class: "field" }, el("label", { for: "paymentDate" }, "Payment date"),
          el("input", { type: "date", id: "paymentDate", max: today, value: today }))),
      el("div", { class: "field" }, el("label", { for: "receipt" }, "Receipt (optional)"),
        el("input", { type: "file", id: "receipt", accept: ".pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png" }),
        el("div", { class: "hint" }, "PDF, JPG or PNG, at most 5 MB.")),
      el("button", { type: "submit", class: "btn btn-primary btn-block" }, "Submit payment information"));

    form.addEventListener("submit", (ev) => { ev.preventDefault(); submit(form); });
    body.replaceChildren(form);
  }

  async function submit(form) {
    alertBox.replaceChildren();
    const d = {
      payerName: $("#payerName").value.trim(),
      referenceNo: $("#referenceNo").value.trim(),
      paymentDate: $("#paymentDate").value,
      receipt: $("#receipt").files[0] || null
    };
    const errs = {};
    if (!d.payerName) errs.payerName = "Enter the name on the transfer.";
    if (!d.referenceNo) errs.referenceNo = "The reference number is needed to find your transfer.";
    if (!d.paymentDate) errs.paymentDate = "Enter the payment date.";
    else if (d.paymentDate > localToday()) errs.paymentDate = "The payment date cannot be in the future.";
    if (d.receipt) {
      if (!CONFIG.RECEIPT_TYPES.includes(d.receipt.type)) errs.receipt = "Only PDF, JPG or PNG files are accepted.";
      else if (d.receipt.size > CONFIG.RECEIPT_MAX_BYTES) errs.receipt = "The file is larger than 5 MB.";
    }
    if (showFieldErrors(form, errs)) return;
    const btn = form.querySelector("button[type=submit]");
    setBusy(btn, true, "Sending…");
    try {
      await Api.submitPayment(regId, d);
      toast("Payment information sent.", "ok");
      await load();
    } catch (e) {
      if (e.status === 409) { showAlert(alertBox, errorText(e), "warn"); await load(); }
      else { applyApiErrors(form, e, alertBox); setBusy(btn, false); }
    }
  }

  load();
})();
