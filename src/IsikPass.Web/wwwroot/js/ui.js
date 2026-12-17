// IşıkPass Web Client — shared UI helpers
// User data is always inserted as text (textContent), never as HTML (SDD 3.5.3, XSS).

const UI = (() => {
  // el("div", {class: "x", onclick: fn}, "text", childNode, ...)
  function el(tag, attrs, ...children) {
    const node = document.createElement(tag);
    Object.entries(attrs || {}).forEach(([k, v]) => {
      if (v === null || v === undefined || v === false) return;
      if (k.startsWith("on") && typeof v === "function") node.addEventListener(k.slice(2), v);
      else if (k === "class") node.className = v;
      else if (k === "dataset") Object.assign(node.dataset, v);
      else node.setAttribute(k, v === true ? "" : v);
    });
    children.flat().forEach((c) => {
      if (c === null || c === undefined || c === false) return;
      node.appendChild(c instanceof Node ? c : document.createTextNode(String(c)));
    });
    return node;
  }

  const $ = (sel, root) => (root || document).querySelector(sel);
  const param = (name) => new URLSearchParams(location.search).get(name);

  // ---------- formatting ----------
  const fmtDateTime = (s) => new Date(s).toLocaleString("en-GB", {
    weekday: "short", day: "numeric", month: "short", year: "numeric", hour: "2-digit", minute: "2-digit" });
  const fmtDate = (s) => new Date(s).toLocaleDateString("en-GB", { day: "numeric", month: "short", year: "numeric" });
  const fmtTime = (s) => new Date(s).toLocaleTimeString("en-GB", { hour: "2-digit", minute: "2-digit", second: "2-digit" });
  // today's date in local time as yyyy-mm-dd (toISOString would give the UTC date)
  const localToday = () => { const d = new Date(); return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 10); };
  const fmtPrice = (p) => (Number(p) === 0 ? "Free" : Number(p).toLocaleString("tr-TR") + " TL");

  function fmtRemaining(deadline) {
    const ms = new Date(deadline) - new Date();
    if (ms <= 0) return "expired";
    const h = Math.floor(ms / 3600000), m = Math.floor((ms % 3600000) / 60000);
    return h > 0 ? h + " h " + m + " min left" : m + " min left";
  }

  // ---------- status badges (text + colour, never colour alone: NFR-U2) ----------
  const STATUS = {
    PendingPayment:   { text: "Pending payment",   cls: "badge-warn" },
    PaymentSubmitted: { text: "Payment submitted", cls: "badge-info" },
    Confirmed:        { text: "Confirmed",         cls: "badge-ok" },
    Cancelled:        { text: "Cancelled",         cls: "badge-muted" },
    Expired:          { text: "Expired",           cls: "badge-muted" },
    Active:           { text: "Valid",             cls: "badge-ok" },
    Used:             { text: "Used",              cls: "badge-muted" },
    Void:             { text: "Void",              cls: "badge-bad" },
    // events and payments in the manager panel
    Draft:            { text: "Draft",             cls: "badge-muted" },
    Published:        { text: "Published",         cls: "badge-ok" },
    Submitted:        { text: "To review",         cls: "badge-info" },
    Approved:         { text: "Approved",          cls: "badge-ok" },
    Rejected:         { text: "Rejected",          cls: "badge-bad" }
  };
  const badge = (status) => {
    const s = STATUS[status] || { text: status, cls: "badge-muted" };
    return el("span", { class: "badge " + s.cls }, s.text);
  };

  // Calendar tile (month, day, weekday) shown next to events. The full date is written elsewhere for screen readers.
  function dateBlock(iso) {
    const d = new Date(iso);
    return el("div", { class: "date-block", "aria-hidden": "true" },
      el("span", { class: "date-month" }, d.toLocaleDateString("en-GB", { month: "short" })),
      el("span", { class: "date-day" }, d.getDate()),
      el("span", { class: "date-weekday" }, d.toLocaleDateString("en-GB", { weekday: "short" })));
  }
  const fmtClock = (s) => new Date(s).toLocaleTimeString("en-GB", { hour: "2-digit", minute: "2-digit" });

  // ---------- messages ----------
  function toast(message, kind) {
    let box = $("#toasts");
    if (!box) { box = el("div", { id: "toasts", role: "status", "aria-live": "polite" }); document.body.appendChild(box); }
    const t = el("div", { class: "toast " + (kind ? "toast-" + kind : "") }, message);
    box.appendChild(t);
    setTimeout(() => t.remove(), 4500);
  }

  function errorText(e) {
    if (e instanceof window.ApiError) return e.detail || e.title || "Something went wrong.";
    return "Something went wrong. Please try again.";
  }

  function showAlert(container, message, kind) {
    container.replaceChildren(el("div", { class: "alert alert-" + (kind || "error"), role: "alert" }, message));
  }

  // Show server validation errors next to the fields (NFR-U3). Field elements need id = field name.
  function clearFieldErrors(form) {
    form.querySelectorAll(".field-error").forEach((n) => n.remove());
    form.querySelectorAll("[aria-invalid]").forEach((n) => n.removeAttribute("aria-invalid"));
  }
  function setFieldError(form, field, message) {
    const input = form.querySelector("#" + field);
    if (!input) return false;
    input.setAttribute("aria-invalid", "true");
    const msg = el("div", { class: "field-error", id: field + "-error" }, message);
    input.setAttribute("aria-describedby", field + "-error");
    const wrap = input.closest(".field") || input.parentElement;
    wrap.appendChild(msg);
    return true;
  }
  function applyApiErrors(form, e, alertBox) {
    clearFieldErrors(form);
    let placed = false;
    if (e instanceof window.ApiError && e.errors) {
      Object.entries(e.errors).forEach(([field, msgs]) => {
        const name = field.charAt(0).toLowerCase() + field.slice(1);
        if (setFieldError(form, name, [].concat(msgs)[0])) placed = true;
      });
    }
    if (alertBox) showAlert(alertBox, placed ? "Please correct the marked fields." : errorText(e));
  }

  function setBusy(button, busy, busyText) {
    if (busy) { button.dataset.label = button.textContent; button.textContent = busyText || "Please wait…"; button.disabled = true; }
    else { button.textContent = button.dataset.label || button.textContent; button.disabled = false; }
  }

  // ---------- layout & auth ----------
  async function logout() {
    try { await window.Api.logout(); } catch (e) { /* ignore */ }
    location.href = "login.html";
  }

  function renderHeader(user, active) {
    const header = $("#app-header");
    if (!header) return;
    const links = [];
    if (user && user.role === "Student") {
      links.push(["events.html", "Events", "events"], ["tickets.html", "My Tickets", "tickets"]);
    }
    if (user && user.role === "EventManager") {
      links.push(["manage.html", "Manage", "manage"], ["gate.html", "Validate Tickets", "gate"]);
    }
    header.replaceChildren(
      el("div", { class: "header-inner" },
        el("a", { href: user ? (user.role === "EventManager" ? "gate.html" : "events.html") : "login.html", class: "brand" },
          el("span", { class: "brand-mark", "aria-hidden": "true" }, "IP"), "IşıkPass"),
        user ? el("nav", { class: "nav", "aria-label": "Main" },
          links.map(([href, label, key]) =>
            el("a", { href, class: key === active ? "active" : null, "aria-current": key === active ? "page" : null }, label))) : null,
        user ? el("div", { class: "user-box" },
          el("span", { class: "user-name" }, user.fullName),
          el("button", { class: "btn btn-ghost btn-sm", type: "button", onclick: logout }, "Log out")) : null
      )
    );
    if (window.CONFIG.USE_MOCK) {
      header.appendChild(el("div", { class: "mock-banner" }, "Demo mode: mock data, no server"));
    }
  }

  // Load the current user; redirect to login if needed. roles: allowed roles or undefined.
  async function requireUser(roles, active) {
    try {
      const user = await window.Api.me();
      if (roles && !roles.includes(user.role)) {
        location.href = user.role === "EventManager" ? "gate.html" : "events.html";
        return new Promise(() => {});
      }
      renderHeader(user, active);
      return user;
    } catch (e) {
      if (e instanceof window.ApiError && (e.status === 401 || e.status === 403)) {
        location.href = "login.html?next=" + encodeURIComponent(location.pathname.split("/").pop() + location.search);
        return new Promise(() => {});
      }
      renderHeader(null);
      throw e;
    }
  }

  return { el, $, param, fmtDateTime, fmtDate, fmtTime, fmtClock, fmtPrice, fmtRemaining, localToday, badge, dateBlock, toast, errorText,
    showAlert, clearFieldErrors, setFieldError, applyApiErrors, setBusy, renderHeader, requireUser, logout };
})();
window.UI = UI;
