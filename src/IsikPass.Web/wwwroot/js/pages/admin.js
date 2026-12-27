// Administrator panel: system overview, accounts and roles, clubs, and every club's events.
(async () => {
  const { $, el, fmtDate, fmtDateTime, badge, stars, showAlert, errorText, toast, setBusy, showFieldErrors, applyApiErrors,
    actionButton, tabs, requireUser } = UI;
  const me = await requireUser(["Administrator"], "admin");
  const alertBox = $("#alert");
  const ROLES = { Student: "Student", EventManager: "Event manager", Administrator: "Administrator" };
  let clubs = [];

  // Every tab first loads its data; a failure is shown above the panels.
  async function load(work) {
    alertBox.replaceChildren();
    try { await work(); } catch (e) { showAlert(alertBox, errorText(e)); }
  }

  const options = (items, selected) =>
    items.map(([value, text]) => el("option", { value, selected: String(value) === String(selected) }, text));

  async function loadClubs() {
    clubs = await Api.admin.clubs();
    $("#clubId").replaceChildren(...options(clubs.map((c) => [c.clubId, c.name])));
  }

  // ============ Overview ============
  async function loadStats() {
    const s = await Api.admin.stats();
    const tile = (value, label) => el("div", { class: "stat" }, el("span", { class: "stat-value" }, value), el("span", { class: "stat-label" }, label));
    $("#stats").replaceChildren(
      tile(s.students, "students"), tile(s.managers, "event managers"), tile(s.clubs, "clubs"),
      tile(s.upcomingEvents, "upcoming events"), tile(s.draftEvents, "drafts"),
      tile(s.activeRegistrations, "active registrations"), tile(s.paymentsToReview, "payments to review"),
      tile(s.ticketsUsed, "check-ins"), tile(s.reviews, "reviews"));
  }

  // ============ Users ============
  let page = 1;

  async function loadUsers() {
    if (!clubs.length) await loadClubs();
    const result = await Api.admin.users({ q: $("#user-q").value.trim(), role: $("#user-role").value, page });
    const rows = result.items.map(userRow);
    $("#user-rows").replaceChildren(...(rows.length ? rows
      : [el("tr", {}, el("td", { colspan: "4", class: "muted" }, "No users match."))]));
    const pages = Math.max(1, Math.ceil(result.totalCount / result.pageSize));
    $("#user-page").textContent = "Page " + result.page + " of " + pages + " · " + result.totalCount + " users";
    $("#user-prev").disabled = page <= 1;
    $("#user-next").disabled = page >= pages;
  }

  // Role and club are changed together; the club list only matters for event managers.
  function userRow(u) {
    const role = el("select", { "aria-label": "Role of " + u.fullName }, options(Object.entries(ROLES), u.role));
    const club = el("select", { "aria-label": "Club of " + u.fullName },
      options([["", "No club"], ...clubs.map((c) => [c.clubId, c.name])], u.clubId ?? ""));
    const syncClub = () => { club.disabled = role.value !== "EventManager"; };
    role.addEventListener("change", syncClub);
    syncClub();

    const self = u.userId === me.userId;
    const save = actionButton("Save", "secondary",
      () => Api.admin.changeRole(u.userId, role.value, role.value === "EventManager" ? Number(club.value) || null : null),
      { busy: "Saving…", done: u.fullName + " is now " + ROLES[role.value] + ". Their session was ended.", then: loadUsers });
    if (self) { role.disabled = true; club.disabled = true; save.disabled = true; save.title = "You cannot change your own role."; }

    return el("tr", {},
      el("td", {}, el("strong", {}, u.fullName), el("div", { class: "small muted" }, u.email)),
      el("td", {}, u.studentNumber || "–", u.department ? el("div", { class: "small muted" }, u.department) : null),
      el("td", {}, el("div", { class: "row role-edit" }, role, club)),
      el("td", {}, save));
  }

  let searchTimer;
  $("#user-q").addEventListener("input", () => { clearTimeout(searchTimer); searchTimer = setTimeout(() => { page = 1; load(loadUsers); }, 300); });
  $("#user-role").addEventListener("change", () => { page = 1; load(loadUsers); });
  $("#user-filter").addEventListener("submit", (e) => { e.preventDefault(); page = 1; load(loadUsers); });
  $("#user-prev").addEventListener("click", () => { page -= 1; load(loadUsers); });
  $("#user-next").addEventListener("click", () => { page += 1; load(loadUsers); });

  const syncStaffClub = () => $("#club-field").classList.toggle("hidden", $("#role").value !== "EventManager");
  $("#role").addEventListener("change", syncStaffClub);
  syncStaffClub();

  $("#staff-form").addEventListener("submit", async (ev) => {
    ev.preventDefault();
    const form = ev.target, btn = $("#staff-btn");
    const input = {
      fullName: $("#fullName").value.trim(),
      email: $("#email").value.trim(),
      password: $("#password").value,
      role: $("#role").value,
      clubId: $("#role").value === "EventManager" ? Number($("#clubId").value) || null : null
    };
    const errs = {};
    if (!input.fullName) errs.fullName = "Enter the full name.";
    if (!input.email) errs.email = "Enter the e-mail address.";
    if (!input.password) errs.password = "Enter a first password.";
    if (showFieldErrors(form, errs)) return;

    setBusy(btn, true, "Creating…");
    try {
      await Api.admin.createStaff(input);
      toast("Account created for " + input.fullName + ".", "ok");
      form.reset();
      syncStaffClub();
      showFieldErrors(form, {});
      load(loadUsers);
    } catch (e) {
      applyApiErrors(form, e, alertBox);
    } finally {
      setBusy(btn, false);
    }
  });

  // ============ Clubs ============
  async function loadClubList() {
    await loadClubs();
    $("#club-list").replaceChildren(...clubs.map(clubCard));
  }

  function clubCard(c) {
    const name = el("input", { type: "text", value: c.name, maxlength: "100", "aria-label": "Name" });
    const description = el("input", { type: "text", value: c.description, maxlength: "1000", "aria-label": "Description", placeholder: "Description" });
    const save = actionButton("Save", "secondary", () => Api.admin.updateClub(c.clubId, { name: name.value, description: description.value }),
      { busy: "Saving…", done: "Club saved.", then: () => load(loadClubList) });
    return el("div", { class: "card club-card" },
      el("div", { class: "club-fields" }, name, description),
      el("div", { class: "row" },
        el("span", { class: "small muted" }, c.managers + (c.managers === 1 ? " manager" : " managers") + " · " + c.events + (c.events === 1 ? " event" : " events")),
        save));
  }

  $("#club-form").addEventListener("submit", async (ev) => {
    ev.preventDefault();
    const form = ev.target, btn = $("#club-btn");
    const input = { name: $("#name").value.trim(), description: $("#description").value.trim() };
    if (showFieldErrors(form, input.name ? {} : { name: "Enter the club name." })) return;
    setBusy(btn, true, "Adding…");
    try {
      await Api.admin.createClub(input);
      toast(input.name + " was added.", "ok");
      form.reset();
      load(loadClubList);
    } catch (e) {
      applyApiErrors(form, e, alertBox);
    } finally {
      setBusy(btn, false);
    }
  });

  // ============ Events ============
  async function loadEvents() {
    const events = await Api.admin.events($("#event-status").value);
    const rows = events.map((e) => el("tr", {},
      el("td", {}, el("a", { href: "event.html?id=" + e.eventId }, e.title), el("div", { class: "small muted" }, e.location)),
      el("td", {}, e.clubName),
      el("td", {}, fmtDateTime(e.startDateTime)),
      el("td", {}, badge(e.status)),
      el("td", {}, e.status === "Cancelled" ? "–" : e.remainingSeats),
      el("td", {}, e.status === "Cancelled" ? null : actionButton("Cancel", "danger", () => Api.admin.cancelEvent(e.eventId), {
        confirm: "Cancel \"" + e.title + "\" (" + fmtDate(e.startDateTime) + ")?\n\nEvery registration is cancelled and all tickets stop working. This cannot be undone.",
        busy: "Cancelling…", done: "Event cancelled.", then: () => load(loadEvents) }))));
    $("#event-rows").replaceChildren(...(rows.length ? rows
      : [el("tr", {}, el("td", { colspan: "6", class: "muted" }, "No events in this list."))]));
  }
  $("#event-status").addEventListener("change", () => load(loadEvents));

  // ============ Reviews ============
  async function loadReviews() {
    const reviews = await Api.admin.reviews();
    $("#review-list").replaceChildren(...(reviews.length ? reviews.map((r) => el("div", { class: "card review-admin" },
      el("div", { class: "row" }, stars(r.rating),
        el("a", { href: "event.html?id=" + r.eventId + "#reviews" }, r.eventTitle),
        el("span", { class: "small muted" }, r.clubName + " · " + fmtDate(r.createdAt))),
      r.comment ? el("p", {}, r.comment) : el("p", { class: "muted small" }, "No comment, rating only."),
      el("div", { class: "row" },
        el("span", { class: "small muted" }, r.author + " · " + r.email),
        actionButton("Delete", "danger", () => Api.admin.deleteReview(r.reviewId), {
          confirm: "Delete this review by " + r.author + "? This cannot be undone.",
          busy: "Deleting…", done: "Review deleted.", then: () => load(loadReviews) }))))
      : [el("div", { class: "card empty" }, "No reviews yet.")]));
  }

  tabs(["overview", "users", "clubs", "events", "reviews"], (name) =>
    load({ overview: loadStats, users: loadUsers, clubs: loadClubList, events: loadEvents, reviews: loadReviews }[name]));
})();
