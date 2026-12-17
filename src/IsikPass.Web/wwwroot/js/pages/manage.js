// S8–S10, S12 – Event manager panel (UC9 create/edit event, UC10 publish/cancel,
// UC11 review transfers, UC12 record cash, UC13 participant list).
// Everything is limited to the manager's own club by the server.
(async () => {
  const { $, el, fmtDateTime, fmtDate, fmtTime, fmtPrice, badge, showAlert, errorText, toast, setBusy,
    clearFieldErrors, setFieldError, applyApiErrors, requireUser } = UI;
  await requireUser(["EventManager"], "manage");
  const alertBox = $("#alert");
  let events = [];

  // ---------- tabs (kept in the address, e.g. manage.html#events) ----------
  const TABS = ["payments", "events", "people"];
  function showTab(name) {
    if (!TABS.includes(name)) name = "payments";
    TABS.forEach((t) => {
      const on = t === name;
      $("#panel-" + t).classList.toggle("hidden", !on);
      $("#tab-" + t).setAttribute("aria-selected", on ? "true" : "false");
      $("#tab-" + t).classList.toggle("active", on);
    });
    alertBox.replaceChildren();
    if (history.replaceState) history.replaceState(null, "", "#" + name);
    if (name === "payments") loadPayments();
    if (name === "events") loadEvents();
    if (name === "people") loadPeopleEvents();
  }
  document.querySelectorAll(".tab").forEach((b) => b.addEventListener("click", () => showTab(b.dataset.tab)));

  // ---------- helpers ----------
  // <input type="datetime-local"> works in local time; the API wants UTC (ISO 8601).
  const toUtc = (local) => (local ? new Date(local).toISOString() : null);
  const toLocalInput = (iso) => {
    const d = new Date(iso);
    return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
  };
  const methodText = (m) => (m === "Cash" ? "Cash" : "Bank transfer");

  // ============ Payments ============
  async function loadPayments() {
    const list = $("#pay-list");
    const status = $("#pay-filter").value;
    let items;
    try { items = await Api.listPayments(status); }
    catch (e) { showAlert(alertBox, errorText(e)); return; }
    if (status === "Submitted") $("#pay-count").textContent = items.length ? "(" + items.length + ")" : "";
    if (!items.length) {
      list.replaceChildren(el("div", { class: "card empty" },
        el("p", { style: "margin:0" }, status === "Submitted" ? "No payments are waiting for review." : "No payments in this list.")));
      return;
    }
    list.replaceChildren(...items.map(paymentCard));
  }

  function paymentCard(p) {
    const actions = el("div", { class: "row", style: "margin-top:1rem" });
    const card = el("div", { class: "card pay-card" },
      el("div", { class: "row", style: "justify-content:space-between;align-items:flex-start" },
        el("div", {},
          el("div", { class: "small muted" }, p.eventTitle),
          el("h2", { style: "margin:.1rem 0 .2rem" }, p.studentName),
          el("div", { class: "small muted" }, "Student no. " + (p.studentNumber || "–"))),
        el("div", { style: "text-align:right" }, badge(p.status),
          el("div", { class: "price", style: "margin-top:.35rem" }, fmtPrice(p.amount)))),
      el("dl", { class: "facts", style: "margin-top:1rem" },
        el("dt", {}, "Payment code"), el("dd", { class: "mono" }, p.paymentCode),
        el("dt", {}, "Method"), el("dd", {}, methodText(p.method)),
        p.payerName ? [el("dt", {}, "Payer"), el("dd", {}, p.payerName)] : null,
        p.referenceNo ? [el("dt", {}, "Reference no."), el("dd", { class: "mono" }, p.referenceNo)] : null,
        p.paymentDate ? [el("dt", {}, "Paid on"), el("dd", {}, fmtDate(p.paymentDate))] : null,
        el("dt", {}, "Sent"), el("dd", {}, fmtDateTime(p.submittedAt)),
        p.reviewNote ? [el("dt", {}, "Note"), el("dd", {}, p.reviewNote)] : null),
      actions);

    const receipt = p.hasReceipt && Api.receiptUrl(p.paymentId);
    if (receipt) actions.append(el("a", { class: "btn btn-secondary btn-sm", href: receipt, target: "_blank", rel: "noopener" }, "View receipt"));
    if (p.status === "Submitted" && p.registrationStatus === "Cancelled") {
      actions.append(el("span", { class: "small muted" }, "Registration cancelled – a refund may be due."));
    } else if (p.status === "Submitted") {
      const approve = el("button", { type: "button", class: "btn btn-primary btn-sm" }, "Approve");
      approve.addEventListener("click", async () => {
        setBusy(approve, true, "Approving…");
        try {
          await Api.approvePayment(p.paymentId);
          toast("Approved. " + p.studentName + "'s ticket has been issued.", "ok");
          loadPayments();
        } catch (e) { toast(errorText(e), "error"); setBusy(approve, false); loadPayments(); }
      });
      const reject = el("button", { type: "button", class: "btn btn-danger btn-sm" }, "Reject…");
      reject.addEventListener("click", () => openReject(card, p, actions));
      actions.append(approve, reject);
    }
    return card;
  }

  // The student sees the note, so a reason is required (UC11 3a).
  function openReject(card, p, actions) {
    actions.classList.add("hidden");
    const form = el("form", { class: "reject-form", novalidate: true },
      el("div", { class: "field" },
        el("label", { for: "note-" + p.paymentId }, "Why is the payment rejected? The student will see this."),
        el("textarea", { id: "note-" + p.paymentId, rows: "2", maxlength: "500", placeholder: "e.g. No transfer with this reference number" })),
      el("div", { class: "row" },
        el("button", { type: "submit", class: "btn btn-danger btn-sm" }, "Reject payment"),
        el("button", { type: "button", class: "btn btn-secondary btn-sm", onclick: () => { form.remove(); actions.classList.remove("hidden"); } }, "Back")));
    form.addEventListener("submit", async (ev) => {
      ev.preventDefault();
      clearFieldErrors(form);
      const note = form.querySelector("textarea").value.trim();
      if (!note) { setFieldError(form, "note-" + p.paymentId, "Write a short reason."); return; }
      const btn = form.querySelector("button[type=submit]");
      setBusy(btn, true, "Rejecting…");
      try {
        await Api.rejectPayment(p.paymentId, note);
        toast("Payment rejected. The student can send it again.", "ok");
        loadPayments();
      } catch (e) {
        if (e.status === 400 && e.errors && e.errors.note) setFieldError(form, "note-" + p.paymentId, [].concat(e.errors.note)[0]);
        else toast(errorText(e), "error");
        setBusy(btn, false);
      }
    });
    card.appendChild(form);
    form.querySelector("textarea").focus();
  }

  $("#pay-filter").addEventListener("change", loadPayments);

  // ============ Events ============
  async function loadEvents() {
    const list = $("#event-list");
    try { events = await Api.listManagedEvents(); }
    catch (e) { showAlert(alertBox, errorText(e)); return; }
    if (!events.length) {
      list.replaceChildren(el("p", { class: "muted", style: "margin:0" }, "No events yet. Create the first one above."));
      return;
    }
    list.replaceChildren(...events.map(eventRow));
  }

  function eventRow(e) {
    const actions = el("div", { class: "row" });
    if (e.status !== "Cancelled") {
      actions.append(el("button", { type: "button", class: "btn btn-secondary btn-sm", onclick: () => editEvent(e.eventId) }, "Edit"));
    }
    if (e.status === "Draft") {
      const pub = el("button", { type: "button", class: "btn btn-primary btn-sm" }, "Publish");
      pub.addEventListener("click", async () => {
        setBusy(pub, true, "Publishing…");
        try { await Api.publishEvent(e.eventId); toast("\"" + e.title + "\" is now visible to students.", "ok"); loadEvents(); }
        catch (err) { toast(errorText(err), "error"); setBusy(pub, false); }
      });
      actions.append(pub);
    }
    if (e.status !== "Cancelled") {
      const cancel = el("button", { type: "button", class: "btn btn-danger btn-sm" }, "Cancel event");
      cancel.addEventListener("click", async () => {
        if (!confirm("Cancel \"" + e.title + "\"?\n\nAll registrations are cancelled and every ticket stops working. This cannot be undone.")) return;
        setBusy(cancel, true, "Cancelling…");
        try { await Api.cancelEvent(e.eventId); toast("Event cancelled.", "ok"); loadEvents(); }
        catch (err) { toast(errorText(err), "error"); setBusy(cancel, false); }
      });
      actions.append(cancel);
    }
    return el("div", { class: "manage-event" },
      el("div", { class: "manage-event-main" },
        el("div", { class: "row", style: "gap:.5rem" }, badge(e.status),
          e.status === "Published" ? el("span", { class: "small muted" }, e.registrationOpen ? "Registration open" : "Registration closed") : null),
        el("strong", { class: "manage-event-title" }, e.title),
        el("div", { class: "small muted" }, fmtDateTime(e.startDateTime), " · ", e.location, " · ", fmtPrice(e.price),
          " · ", e.remainingSeats + " seats left")),
      actions);
  }

  async function editEvent(id) {
    let d;
    try { d = await Api.getEvent(id); }
    catch (e) { toast(errorText(e), "error"); return; }
    const f = $("#event-form");
    clearFieldErrors(f);
    $("#eventId").value = d.eventId;
    $("#title").value = d.title;
    $("#location").value = d.location;
    $("#description").value = d.description || "";
    $("#startDateTime").value = toLocalInput(d.startDateTime);
    $("#registrationDeadline").value = toLocalInput(d.registrationDeadline);
    $("#price").value = d.price;
    $("#capacity").value = d.capacity;
    $("#paymentWindowHours").value = d.paymentWindowHours;
    // The event detail does not return the payment instructions, so they must be typed again for paid events.
    $("#paymentInstructions").value = d.paymentInstructions || "";
    $("#instr-hint").textContent = d.price > 0 && !d.paymentInstructions
      ? "Type the payment instructions again before saving (they are not loaded for editing)."
      : "Needed for paid events. Students see this on the payment page.";
    $("#form-title").textContent = "Edit: " + d.title;
    $("#save-btn").textContent = "Save changes";
    $("#form-reset").classList.remove("hidden");
    f.scrollIntoView({ behavior: "smooth", block: "start" });
    $("#title").focus();
  }

  function resetForm() {
    const f = $("#event-form");
    f.reset();
    clearFieldErrors(f);
    $("#eventId").value = "";
    $("#form-title").textContent = "New event";
    $("#save-btn").textContent = "Save as draft";
    $("#instr-hint").textContent = "Needed for paid events. Students see this on the payment page.";
    $("#form-reset").classList.add("hidden");
  }
  $("#form-reset").addEventListener("click", resetForm);

  $("#event-form").addEventListener("submit", async (ev) => {
    ev.preventDefault();
    const f = ev.target;
    clearFieldErrors(f);
    alertBox.replaceChildren();
    const input = {
      title: $("#title").value.trim(),
      description: $("#description").value.trim(),
      location: $("#location").value.trim(),
      startDateTime: toUtc($("#startDateTime").value),
      registrationDeadline: toUtc($("#registrationDeadline").value),
      price: Number($("#price").value || 0),
      capacity: parseInt($("#capacity").value, 10) || 0,
      paymentWindowHours: parseInt($("#paymentWindowHours").value, 10) || 0,
      paymentInstructions: $("#paymentInstructions").value.trim()
    };
    // Quick checks here; the server checks everything again.
    const errs = {};
    if (!input.title) errs.title = "Enter a title.";
    if (!input.location) errs.location = "Enter a location.";
    if (!input.startDateTime) errs.startDateTime = "Choose the start date and time.";
    if (!input.registrationDeadline) errs.registrationDeadline = "Choose when registration closes.";
    else if (input.startDateTime && input.registrationDeadline > input.startDateTime) errs.registrationDeadline = "Registration must close before the event starts.";
    if (input.price > 0 && !input.paymentInstructions) errs.paymentInstructions = "Paid events need payment instructions.";
    if (Object.keys(errs).length) {
      Object.entries(errs).forEach(([k, m]) => setFieldError(f, k, m));
      f.querySelector("[aria-invalid=true]").focus();
      return;
    }
    const id = $("#eventId").value;
    const btn = $("#save-btn");
    setBusy(btn, true, "Saving…");
    try {
      if (id) { await Api.updateEvent(id, input); toast("Changes saved.", "ok"); }
      else { await Api.createEvent(input); toast("Saved as draft. Publish it to show it to students.", "ok"); }
      setBusy(btn, false);
      resetForm();
      loadEvents();
    } catch (e) {
      setBusy(btn, false);
      applyApiErrors(f, e, alertBox);
    }
  });

  // ============ Participants ============
  async function loadPeopleEvents() {
    const sel = $("#people-event");
    try { events = await Api.listManagedEvents(); }
    catch (e) { showAlert(alertBox, errorText(e)); return; }
    const keep = sel.value;
    const usable = events.filter((e) => e.status !== "Draft");
    sel.replaceChildren(...usable.map((e) =>
      el("option", { value: e.eventId }, e.title + " – " + fmtDate(e.startDateTime) + (e.status === "Cancelled" ? " (cancelled)" : ""))));
    if (!usable.length) {
      sel.appendChild(el("option", { value: "" }, "No published events"));
      $("#people-rows").replaceChildren();
      $("#people-summary").replaceChildren();
      return;
    }
    if (keep && usable.some((e) => String(e.eventId) === keep)) sel.value = keep;
    loadPeople();
  }

  async function loadPeople() {
    const id = $("#people-event").value;
    if (!id) return;
    let d;
    try { d = await Api.participants(id); }
    catch (e) { showAlert(alertBox, errorText(e)); return; }
    $("#people-summary").replaceChildren(
      el("div", { class: "stat" }, el("span", { class: "stat-value" }, d.registered), el("span", { class: "stat-label" }, "registered")),
      el("div", { class: "stat" }, el("span", { class: "stat-value" }, d.checkedIn), el("span", { class: "stat-label" }, "came in")));
    if (!d.participants.length) {
      $("#people-rows").replaceChildren(el("tr", {}, el("td", { colspan: "6", class: "muted" }, "Nobody has registered yet.")));
      return;
    }
    $("#people-rows").replaceChildren(...d.participants.map((p) => {
      let action = null;
      if (p.status === "PendingPayment") {
        action = el("button", { type: "button", class: "btn btn-secondary btn-sm" }, "Record cash");
        action.addEventListener("click", async () => {
          if (!confirm("Record a cash payment for " + p.fullName + "? Their ticket is issued at once.")) return;
          setBusy(action, true, "Saving…");
          try { await Api.recordCash(p.registrationId); toast("Cash recorded. Ticket issued.", "ok"); loadPeople(); }
          catch (e) { toast(errorText(e), "error"); setBusy(action, false); }
        });
      }
      return el("tr", {},
        el("td", {}, el("strong", {}, p.fullName), el("div", { class: "small muted" }, p.email)),
        el("td", {}, p.studentNumber || "–"),
        el("td", {}, badge(p.status)),
        el("td", { class: "mono" }, p.ticketCode || "–"),
        el("td", {}, p.ticketStatus === "Used" ? "In at " + fmtTime(p.usedAt) : (p.ticketStatus ? badge(p.ticketStatus) : "–")),
        el("td", {}, action));
    }));
  }
  $("#people-event").addEventListener("change", loadPeople);

  // Also react when only the #part of the address changes (typed link, back button).
  window.addEventListener("hashchange", () => showTab(location.hash.slice(1)));
  showTab(location.hash.slice(1));
})();
