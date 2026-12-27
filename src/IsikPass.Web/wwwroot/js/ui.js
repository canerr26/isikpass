// IşıkPass Web Client — shared UI helpers
// User data is always inserted as text (textContent), never as HTML (XSS).

window.UI = (() => {
  // el("div", { class: "x", onclick: fn }, "text", childNode, ...)
  function el(tag, attrs, ...children) {
    const node = document.createElement(tag);
    Object.entries(attrs || {}).forEach(([k, v]) => {
      if (v === null || v === undefined || v === false) return;
      if (k.startsWith("on") && typeof v === "function") node.addEventListener(k.slice(2), v);
      else if (k === "class") node.className = v;
      else node.setAttribute(k, v === true ? "" : v);
    });
    children.flat().forEach((c) => {
      if (c === null || c === undefined || c === false) return;
      node.appendChild(c instanceof Node ? c : document.createTextNode(String(c)));
    });
    return node;
  }

  const $ = (selector, root) => (root || document).querySelector(selector);
  const param = (name) => new URLSearchParams(location.search).get(name);

  // ---------- formatting ----------
  const fmtDateTime = (s) => new Date(s).toLocaleString("en-GB", {
    weekday: "short", day: "numeric", month: "short", year: "numeric", hour: "2-digit", minute: "2-digit" });
  const fmtDate = (s) => new Date(s).toLocaleDateString("en-GB", { day: "numeric", month: "short", year: "numeric" });
  const fmtTime = (s) => new Date(s).toLocaleTimeString("en-GB", { hour: "2-digit", minute: "2-digit", second: "2-digit" });
  const fmtClock = (s) => new Date(s).toLocaleTimeString("en-GB", { hour: "2-digit", minute: "2-digit" });
  const fmtPrice = (p) => (Number(p) === 0 ? "Free" : Number(p).toLocaleString("tr-TR") + " TL");

  // <input type="date"|"datetime-local"> work in local time; toISOString alone would give the UTC date.
  const toLocalIso = (d) => new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString();
  const localToday = () => toLocalIso(new Date()).slice(0, 10);
  const toLocalInput = (iso) => toLocalIso(new Date(iso)).slice(0, 16);
  const toUtc = (local) => (local ? new Date(local).toISOString() : null);

  function fmtRemaining(deadline) {
    const ms = new Date(deadline) - new Date();
    if (ms <= 0) return "expired";
    const h = Math.floor(ms / 3600000), m = Math.floor((ms % 3600000) / 60000);
    return h > 0 ? h + " h " + m + " min left" : m + " min left";
  }

  // ---------- status badges (text + colour, never colour alone) ----------
  const STATUS = {
    PendingPayment:   ["Pending payment", "warn"],
    PaymentSubmitted: ["Payment submitted", "info"],
    Confirmed:        ["Confirmed", "ok"],
    Cancelled:        ["Cancelled", "muted"],
    Expired:          ["Expired", "muted"],
    Active:           ["Valid", "ok"],
    Used:             ["Used", "muted"],
    Void:             ["Void", "bad"],
    Draft:            ["Draft", "muted"],
    Published:        ["Published", "ok"],
    Submitted:        ["To review", "info"],
    Approved:         ["Approved", "ok"],
    Rejected:         ["Rejected", "bad"],
    // Result of reading the payment code from a receipt
    CodeFound:        ["Code found in receipt", "ok"],
    CodeNotFound:     ["Code not in receipt", "warn"],
    Unreadable:       ["Receipt not readable", "muted"]
  };
  function badge(status) {
    const [text, kind] = STATUS[status] || [status, "muted"];
    return el("span", { class: "badge badge-" + kind }, text);
  }

  // Calendar tile (month, day, weekday). The full date is written elsewhere for screen readers.
  function dateBlock(iso) {
    const d = new Date(iso);
    return el("div", { class: "date-block", "aria-hidden": "true" },
      el("span", { class: "date-month" }, d.toLocaleDateString("en-GB", { month: "short" })),
      el("span", { class: "date-day" }, d.getDate()),
      el("span", { class: "date-weekday" }, d.toLocaleDateString("en-GB", { weekday: "short" })));
  }

  // The event's photo with a club tag and a date badge. Events without a photo get a club colour and their title.
  const POSTER_STYLES = 6;
  function poster(e) {
    const d = new Date(e.startDateTime);
    const date = el("span", { class: "poster-date" },
      el("b", {}, d.getDate()), el("span", {}, d.toLocaleDateString("en-GB", { month: "short" })));
    const club = el("span", { class: "poster-club" }, e.clubName);
    return e.imageUrl
      ? el("div", { class: "poster has-photo", "aria-hidden": "true" },
          el("img", { src: e.imageUrl, alt: "", loading: "lazy", decoding: "async" }), club, date)
      : el("div", { class: "poster poster-" + (e.clubId % POSTER_STYLES), "aria-hidden": "true" },
          club, el("span", { class: "poster-title" }, e.title), date);
  }

  // "★★★★☆" for a rating, read out as "4 out of 5".
  const stars = (rating) => el("span", { class: "stars", role: "img", "aria-label": rating + " out of 5" },
    "★".repeat(Math.round(rating)) + "☆".repeat(5 - Math.round(rating)));

  // ---------- messages ----------
  function toast(message, kind) {
    let box = $("#toasts");
    if (!box) {
      box = el("div", { id: "toasts", role: "status", "aria-live": "polite" });
      document.body.appendChild(box);
    }
    const t = el("div", { class: "toast" + (kind ? " toast-" + kind : "") }, message);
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

  // ---------- forms ----------
  // Field elements need id = field name, so server errors land next to the right input.
  function clearFieldErrors(form) {
    form.querySelectorAll(".field-error").forEach((n) => n.remove());
    form.querySelectorAll("[aria-invalid]").forEach((n) => n.removeAttribute("aria-invalid"));
  }

  function setFieldError(form, field, message) {
    const input = form.querySelector("#" + field);
    if (!input) return false;
    input.setAttribute("aria-invalid", "true");
    input.setAttribute("aria-describedby", field + "-error");
    (input.closest(".field") || input.parentElement).appendChild(el("div", { class: "field-error", id: field + "-error" }, message));
    return true;
  }

  // Marks every field in errors ({ field: message }) and focuses the first. False when there was nothing to mark.
  function showFieldErrors(form, errors) {
    clearFieldErrors(form);
    const entries = Object.entries(errors);
    entries.forEach(([field, message]) => setFieldError(form, field, message));
    if (entries.length) form.querySelector("[aria-invalid=true]")?.focus();
    return entries.length > 0;
  }

  // Server validation errors next to the fields; anything else goes to the alert box.
  function applyApiErrors(form, e, alertBox) {
    clearFieldErrors(form);
    let placed = false;
    Object.entries(e instanceof window.ApiError ? e.errors : {}).forEach(([field, messages]) => {
      const name = field.charAt(0).toLowerCase() + field.slice(1);
      if (setFieldError(form, name, [].concat(messages)[0])) placed = true;
    });
    if (alertBox) showAlert(alertBox, placed ? "Please correct the marked fields." : errorText(e));
  }

  function setBusy(button, busy, busyText) {
    if (busy) {
      button.dataset.label = button.textContent;
      button.textContent = busyText || "Please wait…";
      button.disabled = true;
    } else {
      button.textContent = button.dataset.label || button.textContent;
      button.disabled = false;
    }
  }

  // A button that runs one server call: busy while it runs, a toast on success or failure.
  // options: { busy: "Saving…", done: "Saved.", confirm: "Really?", then: reload, onError: reload }
  function actionButton(label, kind, run, options = {}) {
    const button = el("button", { type: "button", class: "btn btn-sm btn-" + kind }, label);
    button.addEventListener("click", async () => {
      if (options.confirm && !confirm(options.confirm)) return;
      setBusy(button, true, options.busy);
      try {
        await run();
        if (options.done) toast(options.done, "ok");
        options.then?.();
      } catch (e) {
        toast(errorText(e), "error");
        setBusy(button, false);
        options.onError?.();
      }
    });
    return button;
  }

  // Tabs remembered in the address (page.html#name). Buttons: .tab[data-tab] with id tab-<name>; panels: #panel-<name>.
  function tabs(names, onShow) {
    function show(name) {
      if (!names.includes(name)) name = names[0];
      names.forEach((t) => {
        const on = t === name;
        $("#panel-" + t).classList.toggle("hidden", !on);
        $("#tab-" + t).classList.toggle("active", on);
        $("#tab-" + t).setAttribute("aria-selected", String(on));
      });
      history.replaceState(null, "", "#" + name);
      onShow(name);
    }
    document.querySelectorAll(".tab").forEach((b) => b.addEventListener("click", () => show(b.dataset.tab)));
    window.addEventListener("hashchange", () => show(location.hash.slice(1)));
    show(location.hash.slice(1));
  }

  // ---------- layout & sign-in ----------
  const HOME = { Student: "events.html", EventManager: "gate.html", Administrator: "admin.html" };
  const homeFor = (role) => HOME[role] || "events.html";

  const NAV = {
    Student: [["events.html", "Events", "events"], ["tickets.html", "My Tickets", "tickets"]],
    EventManager: [["manage.html", "Manage", "manage"], ["gate.html", "Validate Tickets", "gate"]],
    Administrator: [["admin.html", "Admin", "admin"]]
  };

  async function logout() {
    try { await window.Api.logout(); } catch { /* signed out anyway */ }
    location.href = "login.html";
  }

  function renderHeader(user, active) {
    const header = $("#app-header");
    if (!header) return;
    const links = user ? NAV[user.role] || [] : [];
    header.replaceChildren(
      el("div", { class: "header-inner" },
        el("a", { href: user ? homeFor(user.role) : "login.html", class: "brand" },
          el("img", { class: "brand-mark", src: "logo.svg", alt: "", width: 34, height: 34 }),
          el("span", { class: "brand-word" }, "Işık", el("b", {}, "Pass"))),
        user ? el("nav", { class: "nav", "aria-label": "Main" },
          links.map(([href, label, key]) =>
            el("a", { href, class: key === active ? "active" : null, "aria-current": key === active ? "page" : null }, label))) : null,
        user ? el("div", { class: "user-box" },
          el("span", { class: "user-name" }, user.fullName),
          el("button", { class: "btn btn-ghost btn-sm", type: "button", onclick: logout }, "Log out")) : null));
  }

  // Loads the signed-in user and draws the header. Others are sent to their own home page; guests to login.
  const never = () => new Promise(() => {});
  async function requireUser(roles, active) {
    try {
      const user = await window.Api.me();
      if (roles && !roles.includes(user.role)) {
        location.href = homeFor(user.role);
        return never();
      }
      renderHeader(user, active);
      return user;
    } catch (e) {
      if (e instanceof window.ApiError && (e.status === 401 || e.status === 403)) {
        location.href = "login.html?next=" + encodeURIComponent(location.pathname.split("/").pop() + location.search);
        return never();
      }
      renderHeader(null);
      throw e;
    }
  }

  return {
    el, $, param, fmtDateTime, fmtDate, fmtTime, fmtClock, fmtPrice, fmtRemaining, localToday, toLocalInput, toUtc,
    badge, dateBlock, poster, stars, toast, errorText, showAlert, clearFieldErrors, setFieldError, showFieldErrors, applyApiErrors,
    setBusy, actionButton, tabs, homeFor, renderHeader, requireUser
  };
})();
