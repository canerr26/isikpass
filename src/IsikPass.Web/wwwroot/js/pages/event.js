// Event page: details, registration (students) and reviews (everyone can read, participants can write).
(async () => {
  const { $, el, param, fmtDateTime, fmtPrice, badge, poster, stars, showAlert, errorText, toast, setBusy,
    showFieldErrors, applyApiErrors, homeFor, requireUser } = UI;
  const user = await requireUser(null, "events");
  const isStudent = user.role === "Student";
  const content = $("#content"), alertBox = $("#alert");
  const id = param("id");
  if (!isStudent) Object.assign($(".back-link"), { href: homeFor(user.role), textContent: "← Back" });

  async function render() {
    let e;
    try { e = await Api.getEvent(id); }
    catch (err) { showAlert(alertBox, err.status === 404 ? "This event does not exist." : errorText(err)); return; }
    document.title = e.title + " – IşıkPass";

    const reviews = el("section", { class: "card reviews", id: "reviews", "aria-live": "polite" });
    // replaceChildren would print null as text, so optional parts are filtered out.
    content.replaceChildren(...[
      e.status === "Cancelled" ? el("div", { class: "banner-cancelled", role: "alert" }, "✕ This event has been cancelled.") : null,
      el("div", { class: "event-layout" },
        poster(e),
        el("div", { class: "event-info" },
          el("span", { class: "eyebrow" }, e.clubName),
          el("h1", {}, e.title),
          el("ul", { class: "event-facts" },
            el("li", {}, el("span", { class: "muted" }, "When"), fmtDateTime(e.startDateTime)),
            el("li", {}, el("span", { class: "muted" }, "Where"), e.location),
            el("li", {}, el("span", { class: "muted" }, "Seats"), Math.max(0, e.remainingSeats) + " of " + e.capacity + " free"),
            el("li", {}, el("span", { class: "muted" }, "Register by"), fmtDateTime(e.registrationDeadline))),
          el("div", { class: "ticket-box" },
            el("div", { class: "ticket-box-price" }, el("span", { class: "muted small" }, "Ticket"), fmtPrice(e.price)),
            action(e)))),
      el("section", { class: "card" },
        el("h2", {}, "About this event"),
        el("p", { class: "description" }, e.description || "No description yet.")),
      reviews].filter(Boolean));

    await renderReviews(e, reviews);
    if (location.hash === "#reviews") reviews.scrollIntoView({ block: "start" });
  }

  // What the ticket box offers: register, pay, go to tickets, or why none of these is possible.
  function action(e) {
    const ended = new Date(e.startDateTime) <= new Date();
    const r = e.myRegistration;
    if (e.status === "Cancelled") return null;
    if (r) {
      return el("div", { class: "stack" },
        el("div", { class: "row" }, el("span", {}, "Your registration:"), badge(r.status)),
        r.status === "PendingPayment"
          ? el("a", { class: "btn btn-primary btn-block", href: "payment.html?registrationId=" + r.registrationId }, "Pay now")
          : el("a", { class: "btn btn-secondary btn-block", href: "tickets.html" }, "Go to My Tickets"));
    }
    if (ended) return el("p", { class: "muted" }, "This event has ended.");
    if (!isStudent) return el("p", { class: "muted small" }, "Students register for events here.");
    if (!e.registrationOpen) return el("div", { class: "alert alert-warn" }, "Registration is closed.");
    if (e.remainingSeats <= 0) return el("div", { class: "alert alert-warn" }, "This event is full.");

    const btn = el("button", { class: "btn btn-primary btn-block", type: "button" }, "Get a ticket");
    btn.addEventListener("click", () => register(e, btn));
    return el("div", { class: "stack" }, btn,
      el("p", { class: "small muted" }, e.price > 0
        ? "Your seat is held for " + e.paymentWindowHours + " hours. Pay the club by bank transfer or in cash before the deadline."
        : "This event is free. You get your ticket immediately."));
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
      // 409: full, closed or already registered. The last seat may have gone between display and click.
      showAlert(alertBox, errorText(err), err.status === 409 ? "warn" : "error");
      render();
    }
  }

  // ---------- reviews ----------
  async function renderReviews(e, box) {
    let data;
    try { data = await Api.reviews(e.eventId); }
    catch (err) { box.replaceChildren(el("h2", {}, "Reviews"), el("p", { class: "muted" }, errorText(err))); return; }

    box.replaceChildren(...[
      el("div", { class: "reviews-head" },
        el("h2", {}, "Reviews"),
        data.count
          ? el("div", { class: "rating-summary" }, el("strong", {}, data.averageRating.toFixed(1)), stars(data.averageRating),
              el("span", { class: "muted small" }, data.count + (data.count === 1 ? " review" : " reviews")))
          : null),
      isStudent && data.canReview ? reviewForm(e, data.mine, box) : null,
      isStudent && !data.canReview && e.myRegistration?.status === "Confirmed"
        ? el("p", { class: "small muted" }, "You can rate this event once it has started.") : null,
      data.items.length
        ? el("ul", { class: "review-list" }, data.items.map(reviewItem))
        : el("p", { class: "muted" }, "No reviews yet.")].filter(Boolean));
  }

  function reviewItem(r) {
    return el("li", { class: "review" + (r.isMine ? " review-mine" : "") },
      el("div", { class: "row" }, stars(r.rating), el("strong", {}, r.isMine ? "You" : r.author),
        el("span", { class: "small muted" }, new Date(r.updatedAt || r.createdAt).toLocaleDateString("en-GB"))),
      r.comment ? el("p", {}, r.comment) : null);
  }

  // Five radio buttons drawn as stars, plus an optional comment.
  function reviewForm(e, mine, box) {
    const picker = el("div", { class: "star-picker", role: "radiogroup", "aria-label": "Your rating", id: "rating" },
      [1, 2, 3, 4, 5].map((n) => el("label", { title: n + (n === 1 ? " star" : " stars") },
        el("input", { type: "radio", name: "rating", value: n, checked: mine?.rating === n, class: "sr-only" }),
        el("span", { "aria-hidden": "true" }, "★"), el("span", { class: "sr-only" }, n + " out of 5"))));
    const paint = () => {
      const value = Number(picker.querySelector("input:checked")?.value || 0);
      picker.querySelectorAll("label").forEach((l, i) => l.classList.toggle("on", i < value));
    };
    picker.addEventListener("change", paint);
    paint();

    const comment = el("textarea", { id: "comment", rows: "3", maxlength: "1000", placeholder: "What was it like? (optional)" });
    comment.value = mine?.comment || "";
    const save = el("button", { type: "submit", class: "btn btn-primary" }, mine ? "Update review" : "Post review");
    const form = el("form", { class: "review-form", novalidate: true },
      el("div", { class: "field" }, el("label", { for: "rating" }, mine ? "Your review" : "Rate this event"), picker),
      el("div", { class: "field" }, comment),
      el("div", { class: "row" }, save,
        mine ? el("button", { type: "button", class: "btn btn-danger", onclick: () => removeReview(e, box) }, "Delete") : null));

    form.addEventListener("submit", async (ev) => {
      ev.preventDefault();
      const rating = Number(picker.querySelector("input:checked")?.value || 0);
      if (showFieldErrors(form, rating ? {} : { rating: "Choose 1 to 5 stars." })) return;
      setBusy(save, true, "Saving…");
      try {
        await Api.saveReview(e.eventId, rating, comment.value.trim());
        toast("Thanks, your review is saved.", "ok");
        await renderReviews(e, box);
      } catch (err) {
        applyApiErrors(form, err, alertBox);
        setBusy(save, false);
      }
    });
    return form;
  }

  async function removeReview(e, box) {
    if (!confirm("Delete your review?")) return;
    try {
      await Api.deleteReview(e.eventId);
      toast("Review deleted.", "ok");
      await renderReviews(e, box);
    } catch (err) { toast(errorText(err), "error"); }
  }

  render();
})();
