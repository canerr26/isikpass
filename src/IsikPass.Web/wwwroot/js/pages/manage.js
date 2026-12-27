// S8–S10, S12 – Event manager panel (UC9 create/edit event, UC10 publish/cancel,
// UC11 review transfers, UC12 record cash, UC13 participant list).
// Everything is limited to the manager's own club by the server.
(async () => {
  const { $, el, fmtDateTime, fmtDate, fmtTime, fmtPrice, toLocalInput, toUtc, badge, showAlert, errorText, toast, setBusy,
    clearFieldErrors, setFieldError, showFieldErrors, applyApiErrors, actionButton, tabs, requireUser } = UI;
  await requireUser(["EventManager"], "manage");
  const alertBox = $("#alert");
  let events = [];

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
    // A hint only: a found code does not prove the money arrived, so compare with the bank statement before approving.
    if (p.receiptCheck) actions.append(el("span", { title: RECEIPT_HINT[p.receiptCheck] }, badge(p.receiptCheck)));
    if (p.status === "Submitted" && p.registrationStatus === "Cancelled") {
      actions.append(el("span", { class: "small muted" }, "Registration cancelled – a refund may be due."));
    } else if (p.status === "Submitted") {
      const approve = actionButton("Approve", "primary", () => Api.approvePayment(p.paymentId),
        { busy: "Approving…", done: "Approved. " + p.studentName + "'s ticket has been issued.", then: loadPayments, onError: loadPayments });
      const reject = el("button", { type: "button", class: "btn btn-danger btn-sm" }, "Reject…");
      reject.addEventListener("click", () => openReject(card, p, actions));
      actions.append(approve, reject);
    }
    return card;
  }

  const RECEIPT_HINT = {
    CodeFound: "The payment code appears in the receipt. Still check that the money is in the club's account.",
    CodeNotFound: "The payment code was not found in the receipt. Look at it closely before approving.",
    Unreadable: "The receipt could not be read automatically (e.g. a photo or scan). Check it by eye."
  };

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
    const live = e.status !== "Cancelled";
    const actions = el("div", { class: "row" },
      live ? el("button", { type: "button", class: "btn btn-secondary btn-sm", onclick: () => editEvent(e.eventId) }, "Edit") : null,
      e.status === "Draft" ? actionButton("Publish", "primary", () => Api.publishEvent(e.eventId),
        { busy: "Publishing…", done: "\"" + e.title + "\" is now visible to students.", then: loadEvents }) : null,
      live ? actionButton("Cancel event", "danger", () => Api.cancelEvent(e.eventId), {
        confirm: "Cancel \"" + e.title + "\"?\n\nAll registrations are cancelled and every ticket stops working. This cannot be undone.",
        busy: "Cancelling…", done: "Event cancelled.", then: loadEvents }) : null);
    return el("div", { class: "manage-event" },
      e.imageUrl ? el("img", { class: "manage-thumb", src: e.imageUrl, alt: "" }) : el("div", { class: "manage-thumb" }),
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
    try { d = await Api.getManagedEvent(id); }
    catch (e) { toast(errorText(e), "error"); return; }
    const f = $("#event-form");
    clearFieldErrors(f);
    $("#eventId").value = id;
    $("#title").value = d.title;
    $("#location").value = d.location;
    $("#description").value = d.description || "";
    $("#startDateTime").value = toLocalInput(d.startDateTime);
    $("#registrationDeadline").value = toLocalInput(d.registrationDeadline);
    $("#price").value = d.price;
    $("#capacity").value = d.capacity;
    $("#paymentWindowHours").value = d.paymentWindowHours;
    $("#paymentInstructions").value = d.paymentInstructions || "";
    showPhoto(events.find((e) => e.eventId === Number(id))?.imageUrl);
    $("#form-title").textContent = "Edit: " + d.title;
    $("#save-btn").textContent = "Save changes";
    $("#form-reset").classList.remove("hidden");
    f.scrollIntoView({ behavior: "smooth", block: "start" });
    $("#title").focus();
  }

  // ---------- photo: preview the chosen file, upload it after the event is saved ----------
  let removePhoto = false, objectUrl = null;
  function showPhoto(url) {
    if (objectUrl) URL.revokeObjectURL(objectUrl);
    objectUrl = null;
    removePhoto = false;
    $("#image").value = "";
    setPreview(url);
  }
  function setPreview(url) {
    $("#image-preview").replaceChildren(url ? el("img", { src: url, alt: "Event photo preview" }) : el("span", {}, "No photo yet"));
    $("#image-remove").classList.toggle("hidden", !url);
  }
  $("#image").addEventListener("change", () => {
    const file = $("#image").files[0];
    if (!file) return;
    if (!CONFIG.IMAGE_TYPES.includes(file.type) || file.size > CONFIG.IMAGE_MAX_BYTES) {
      showFieldErrors($("#event-form"), { image: "Choose a JPG, PNG or WebP photo of at most 5 MB." });
      $("#image").value = "";
      return;
    }
    clearFieldErrors($("#event-form"));
    if (objectUrl) URL.revokeObjectURL(objectUrl);
    objectUrl = URL.createObjectURL(file);
    removePhoto = false;
    setPreview(objectUrl);
  });
  $("#image-remove").addEventListener("click", () => {
    $("#image").value = "";
    removePhoto = true;
    setPreview(null);
  });

  async function savePhoto(id) {
    const file = $("#image").files[0];
    if (file) await Api.uploadEventImage(id, file);
    else if (removePhoto) await Api.deleteEventImage(id);
  }

  function resetForm() {
    const f = $("#event-form");
    f.reset();
    showPhoto(null);
    clearFieldErrors(f);
    $("#eventId").value = "";
    $("#form-title").textContent = "New event";
    $("#save-btn").textContent = "Save as draft";
    $("#form-reset").classList.add("hidden");
  }
  $("#form-reset").addEventListener("click", resetForm);

  $("#event-form").addEventListener("submit", async (ev) => {
    ev.preventDefault();
    const f = ev.target;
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
    if (showFieldErrors(f, errs)) return;
    const id = $("#eventId").value;
    const btn = $("#save-btn");
    setBusy(btn, true, "Saving…");
    try {
      let saved = id;
      if (id) await Api.updateEvent(id, input);
      else { saved = (await Api.createEvent(input)).eventId; $("#eventId").value = saved; } // a failed photo upload then retries as an edit
      await savePhoto(saved);
      toast(id ? "Changes saved." : "Saved as draft. Publish it to show it to students.", "ok");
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
      const action = p.status !== "PendingPayment" ? null : actionButton("Record cash", "secondary", () => Api.recordCash(p.registrationId), {
        confirm: "Record a cash payment for " + p.fullName + "? Their ticket is issued at once.",
        busy: "Saving…", done: "Cash recorded. Ticket issued.", then: loadPeople });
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

  // Tabs are kept in the address, e.g. manage.html#events.
  tabs(["payments", "events", "people"], (name) => {
    alertBox.replaceChildren();
    ({ payments: loadPayments, events: loadEvents, people: loadPeopleEvents })[name]();
  });
})();
