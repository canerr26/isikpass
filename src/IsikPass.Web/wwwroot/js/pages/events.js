// S3 – Event List (UC3): search, club pills, price and date filters, poster cards.
(async () => {
  const { $, el, fmtDateTime, fmtClock, fmtPrice, poster, showAlert, errorText, requireUser } = UI;
  await requireUser(["Student"], "events");
  const list = $("#list"), alertBox = $("#alert"), chips = $("#club-chips");
  let clubId = "";

  try {
    const clubs = await Api.listClubs();
    chips.append(...clubs.map((c) => el("button", { type: "button", class: "chip", "data-club": c.clubId, "aria-pressed": "false" }, c.name)));
  } catch (e) { /* the list still works without club pills */ }

  function pickClub(id) {
    clubId = id;
    chips.querySelectorAll(".chip").forEach((c) => {
      const on = c.dataset.club === String(id);
      c.classList.toggle("active", on);
      c.setAttribute("aria-pressed", on);
    });
  }

  function seatsLabel(e) {
    const n = e.remainingSeats;
    if (!e.registrationOpen) return el("span", { class: "seats none" }, "Registration closed");
    if (n <= 0) return el("span", { class: "seats none" }, "Sold out");
    if (n <= 5) return el("span", { class: "seats low" }, n + (n === 1 ? " seat left" : " seats left"));
    return el("span", { class: "seats" }, n + " seats left");
  }

  function card(e) {
    const day = new Date(e.startDateTime).toLocaleDateString("en-GB", { weekday: "short", day: "numeric", month: "short" });
    return el("a", { href: "event.html?id=" + e.eventId, class: "event-card" },
      poster(e),
      el("div", { class: "event-card-body" },
        el("h2", {}, e.title),
        el("p", { class: "event-meta" },
          el("span", { class: "sr-only" }, fmtDateTime(e.startDateTime) + ", "),
          el("span", { "aria-hidden": "true" }, day + " · " + fmtClock(e.startDateTime))),
        el("p", { class: "event-meta" }, e.location),
        el("div", { class: "event-side" }, el("span", { class: "price" }, fmtPrice(e.price)), seatsLabel(e))));
  }

  // The hero shows the next event that has a photo, chosen once from the first, unfiltered list.
  let featuredShown = false;
  function showFeatured(items) {
    featuredShown = true;
    const e = items.find((i) => i.imageUrl);
    if (!e) return;
    const box = $("#featured");
    box.href = "event.html?id=" + e.eventId;
    box.replaceChildren(
      el("img", { src: e.imageUrl, alt: "" }),
      el("div", { class: "featured-info" },
        el("span", { class: "featured-label" }, "Next up · " + e.clubName),
        el("strong", {}, e.title),
        el("span", {}, fmtDateTime(e.startDateTime) + " · " + e.location)));
    box.classList.remove("hidden");
  }

  function filters() {
    const price = $("#price").value;
    return {
      q: $("#q").value.trim(),
      clubId,
      maxPrice: price === "free" ? 0 : undefined,
      minPrice: price === "paid" ? 1 : undefined,
      from: $("#from").value,
      to: $("#to").value
    };
  }

  let seq = 0;
  async function load() {
    const my = ++seq;
    list.setAttribute("aria-busy", "true");
    try {
      const page = await Api.listEvents(filters());
      if (my !== seq) return; // a newer search started
      alertBox.replaceChildren();
      $("#count").textContent = page.totalCount + (page.totalCount === 1 ? " event" : " events");
      if (!featuredShown) showFeatured(page.items);
      list.replaceChildren(...(page.items.length ? page.items.map(card) : [el("div", { class: "card empty" },
        el("p", {}, "No events found."),
        el("button", { class: "btn btn-secondary", type: "button", onclick: clear }, "Clear filters"))]));
    } catch (e) {
      showAlert(alertBox, errorText(e));
    } finally {
      list.removeAttribute("aria-busy");
    }
  }

  function clear() { $("#filters").reset(); pickClub(""); load(); }

  let timer;
  $("#q").addEventListener("input", () => { clearTimeout(timer); timer = setTimeout(load, 300); });
  ["#price", "#from", "#to"].forEach((s) => $(s).addEventListener("change", load));
  chips.addEventListener("click", (ev) => {
    const chip = ev.target.closest(".chip");
    if (chip) { pickClub(chip.dataset.club); load(); }
  });
  $("#clear").addEventListener("click", clear);
  $("#filters").addEventListener("submit", (e) => { e.preventDefault(); load(); });

  load();
})();
