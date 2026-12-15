// S7 – Ticket with QR code (UC7 steps 4–5)
(async () => {
  const { $, el, param, fmtDateTime, fmtTime, badge, showAlert, errorText, requireUser } = UI;
  await requireUser(["Student"], "tickets");
  const content = $("#content"), alertBox = $("#alert");
  const id = param("id");

  async function load() {
    let t, qrUrl;
    try {
      t = await Api.getTicket(id);
      qrUrl = await Api.ticketQrUrl(id);
    } catch (e) { showAlert(alertBox, e.status === 404 ? "Ticket not found." : errorText(e)); return; }

    const used = t.status === "Used", isVoid = t.status === "Void";
    content.replaceChildren(
      el("article", { class: "card ticket" },
        el("div", { class: "ticket-top" },
          el("div", { class: "club" }, t.event.clubName || "IşıkPass"),
          el("h1", {}, t.event.title)),
        el("div", { class: "ticket-qr" + (used || isVoid ? " used" : "") },
          isVoid ? el("p", { class: "used-stamp" }, "✕ VOID – this ticket is no longer valid") : null,
          el("img", { src: qrUrl, alt: "QR code of ticket " + t.ticketCode, width: "260", height: "260" }),
          el("div", { class: "ticket-code" }, t.ticketCode),
          el("div", { class: "small muted" }, "Show this QR code at the entrance, or tell the code."),
          used ? el("p", { class: "used-stamp", style: "margin-top:.5rem" }, "✓ USED at " + fmtTime(t.usedAt)) : null),
        el("div", { class: "ticket-body" },
          el("dl", { class: "facts" },
            el("dt", {}, "Holder"), el("dd", {}, t.holder.fullName),
            el("dt", {}, "Student no."), el("dd", {}, t.holder.studentNumber || "–"),
            el("dt", {}, "Date"), el("dd", {}, fmtDateTime(t.event.startDateTime)),
            el("dt", {}, "Location"), el("dd", {}, t.event.location),
            el("dt", {}, "Status"), el("dd", {}, badge(t.status))),
          el("p", { class: "small muted", style: "margin:1rem 0 0" },
            "This ticket is personal and can be used once. Bring your student ID card."))),
      el("div", { class: "row no-print", style: "justify-content:center;margin-top:1rem" },
        el("button", { class: "btn btn-secondary", type: "button", onclick: () => window.print() }, "Print ticket"),
        el("button", { class: "btn btn-secondary", type: "button", onclick: load }, "Refresh status")));
  }

  load();
})();
