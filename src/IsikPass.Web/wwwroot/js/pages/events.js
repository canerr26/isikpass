// S3 – Event List (UC3)
(async () => {
  const { $, el, fmtDateTime, fmtClock, fmtPrice, dateBlock, showAlert, errorText, requireUser } = UI;
  await requireUser(["Student"], "events");
  const list = $("#list"), alertBox = $("#alert");

  try {
    const clubs = await Api.listClubs();
    clubs.forEach((c) => $("#clubId").appendChild(el("option", { value: c.clubId }, c.name)));
  } catch (e) { /* the filter still works without club names */ }

  function seatsLabel(n) {
    if (n <= 0) return el("span", { class: "seats none" }, "Sold out");
    if (n <= 5) return el("span", { class: "seats low" }, n + (n === 1 ? " seat left" : " seats left"));
    return el("span", { class: "seats" }, n + " seats left");
  }

  function card(e) {
    return el("a", { href: "event.html?id=" + e.eventId, class: "event-row" },
      dateBlock(e.startDateTime),
      el("div", {},
        el("span", { class: "club" }, e.clubName),
        el("h2", {}, e.title),
        el("p", { class: "event-meta" },
          el("span", { class: "sr-only" }, fmtDateTime(e.startDateTime) + ", "), fmtClock(e.startDateTime), " · ", e.location)),
      el("div", { class: "event-side" },
        el("span", { class: "price" }, fmtPrice(e.price)),
        e.registrationOpen ? seatsLabel(e.remainingSeats) : el("span", { class: "seats none" }, "Registration closed")),
      el("span", { class: "chevron", "aria-hidden": "true" }, "→"));
  }

  function filters() {
    const price = $("#price").value;
    return {
      q: $("#q").value.trim(),
      clubId: $("#clubId").value,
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
      if (!page.items.length) {
        list.replaceChildren(el("div", { class: "card empty" },
          el("p", {}, "No events found."),
          el("button", { class: "btn btn-secondary", type: "button", onclick: clear }, "Clear filters")));
      } else {
        list.replaceChildren(...page.items.map(card));
      }
    } catch (e) {
      showAlert(alertBox, errorText(e));
    } finally {
      list.removeAttribute("aria-busy");
    }
  }

  function clear() { $("#filters").reset(); load(); }

  let timer;
  $("#q").addEventListener("input", () => { clearTimeout(timer); timer = setTimeout(load, 300); });
  ["#clubId", "#price", "#from", "#to"].forEach((s) => $(s).addEventListener("change", load));
  $("#clear").addEventListener("click", clear);
  $("#filters").addEventListener("submit", (e) => { e.preventDefault(); load(); });

  load();
})();
