// S11 – Ticket Validation at the entrance (UC16)
// Camera scanning with html5-qrcode; the ticket code field is always available (NFR-X2, UC16 2a).
// The result is shown with symbol + word + colour (NFR-U2), and optionally a sound.
(async () => {
  const { $, el, fmtTime, showAlert, errorText, requireUser } = UI;
  await requireUser(["EventManager"], "gate");
  const alertBox = $("#alert"), select = $("#event"), resultBox = $("#result");
  const history = $("#history"), counter = $("#counter");
  let scanner = null, busy = false, lastText = "", lastAt = 0, validCount = 0, scanCount = 0;

  // ---------- events of the manager's club ----------
  try {
    const events = await Api.myClubEvents();
    if (!events.length) {
      select.appendChild(el("option", { value: "" }, "No upcoming events of your club"));
      select.disabled = true;
    } else {
      events.forEach((e) => select.appendChild(el("option", { value: e.eventId },
        e.title + " – " + new Date(e.startDateTime).toLocaleDateString("en-GB"))));
    }
  } catch (e) { showAlert(alertBox, errorText(e)); }

  select.addEventListener("change", () => {
    history.replaceChildren(); validCount = 0; scanCount = 0; updateCounter(); showIdle();
  });

  // ---------- result display ----------
  function showIdle() {
    resultBox.className = "result result-idle";
    resultBox.replaceChildren(
      el("div", { class: "result-symbol", "aria-hidden": "true" }, "⌁"),
      el("div", { class: "result-word", style: "font-size:1.4rem" }, "Ready to scan"),
      el("div", { class: "result-detail" }, "Select the event and scan a ticket."));
  }

  function show(res) {
    let cls, symbol, word, lines = [];
    if (res.result === "VALID") {
      cls = "result-valid"; symbol = "✓"; word = "VALID";
      lines = [el("div", { class: "result-name" }, res.name),
               el("div", { class: "result-detail" }, "Student no. " + (res.studentNumber || "–")),
               el("div", { class: "result-detail", style: "margin-top:.4rem;opacity:.9" }, "Compare with the ID card.")];
    } else if (res.result === "ALREADY_USED") {
      cls = "result-used"; symbol = "!"; word = "ALREADY USED";
      lines = [el("div", { class: "result-detail" }, "First used at " + (res.firstUsedAt ? fmtTime(res.firstUsedAt) : "?")),
               res.name ? el("div", { class: "result-detail" }, "Ticket of " + res.name + (res.studentNumber ? " (" + res.studentNumber + ")" : "")) : null];
    } else {
      cls = "result-invalid"; symbol = "✕"; word = "INVALID";
      lines = [el("div", { class: "result-detail" }, "Unknown, void or for another event. Do not let in.")];
    }
    resultBox.className = "result " + cls + " result-pulse";
    resultBox.replaceChildren(
      el("div", { class: "result-symbol", "aria-hidden": "true" }, symbol),
      el("div", { class: "result-word" }, word), ...lines);
    beep(res.result === "VALID");
    addHistory(res, word);
  }

  function showError(message) {
    resultBox.className = "result result-idle result-pulse";
    resultBox.replaceChildren(
      el("div", { class: "result-symbol", "aria-hidden": "true" }, "⚠"),
      el("div", { class: "result-word", style: "font-size:1.4rem" }, "Not checked"),
      el("div", { class: "result-detail" }, message),
      el("div", { class: "result-detail" }, "The ticket was not marked. Scan again."));
  }

  function addHistory(res, word) {
    scanCount += 1;
    if (res.result === "VALID") validCount += 1;
    updateCounter();
    const badgeCls = res.result === "VALID" ? "badge-ok" : res.result === "ALREADY_USED" ? "badge-warn" : "badge-bad";
    history.prepend(el("li", {},
      el("span", {}, fmtTime(new Date().toISOString()), " · ", res.name || "Unknown ticket"),
      el("span", { class: "badge " + badgeCls }, word)));
    while (history.children.length > 8) history.lastChild.remove();
  }

  function updateCounter() { counter.textContent = scanCount ? validCount + " admitted · " + scanCount + " scans" : ""; }

  // Short tones: high for valid, low double for problems (only if sound is on)
  let audio;
  function beep(ok) {
    if (!$("#sound").checked) return;
    try {
      audio = audio || new (window.AudioContext || window.webkitAudioContext)();
      const tone = (freq, start, dur) => {
        const o = audio.createOscillator(), g = audio.createGain();
        o.frequency.value = freq; o.type = "sine";
        g.gain.setValueAtTime(0.25, audio.currentTime + start);
        g.gain.exponentialRampToValueAtTime(0.001, audio.currentTime + start + dur);
        o.connect(g).connect(audio.destination);
        o.start(audio.currentTime + start); o.stop(audio.currentTime + start + dur);
      };
      if (ok) tone(880, 0, 0.18); else { tone(220, 0, 0.2); tone(220, 0.25, 0.2); }
    } catch (e) { /* no audio */ }
  }

  // ---------- validation ----------
  async function validate(input) {
    const eventId = select.value;
    if (!eventId) { showError("Select an event first."); return; }
    if (!input || busy) return;
    busy = true;
    try {
      const res = await Api.validateTicket(eventId, input);
      show(res);
    } catch (e) {
      // UC16 5a: network failure → nothing was marked, repeat the scan
      showError(e.status === 0 ? "No connection to the server." : errorText(e));
      beep(false);
    } finally {
      busy = false;
    }
  }

  $("#manual-form").addEventListener("submit", async (ev) => {
    ev.preventDefault();
    const input = $("#code").value.trim();
    if (!input) { $("#code").focus(); return; }
    await validate(input);
    $("#code").value = "";
    $("#code").focus();
  });

  // ---------- camera ----------
  const camMsg = $("#cam-msg"), startBtn = $("#cam-start"), stopBtn = $("#cam-stop");

  function onScan(text) {
    const t = Date.now();
    // ignore the same code while it is still in front of the camera
    if (text === lastText && t - lastAt < CONFIG.SCAN_PAUSE_MS) return;
    lastText = text; lastAt = t;
    validate(text);
  }

  async function startCamera() {
    if (!window.isSecureContext) {
      camMsg.textContent = "The camera needs HTTPS or localhost. Type the ticket code instead.";
      return;
    }
    if (typeof Html5Qrcode === "undefined") { camMsg.textContent = "Scanner library not loaded. Type the ticket code."; return; }
    startBtn.disabled = true;
    camMsg.textContent = "Starting camera…";
    try {
      $("#camera-placeholder") && $("#camera-placeholder").remove();
      scanner = scanner || new Html5Qrcode("reader", { verbose: false });
      await scanner.start(
        { facingMode: "environment" },                 // back camera on phones
        { fps: 10, qrbox: (w, h) => { const s = Math.floor(Math.min(w, h) * 0.7); return { width: s, height: s }; } },
        onScan,
        () => {}                                       // "no QR in this frame" – ignore
      );
      camMsg.textContent = "Point the camera at the QR code.";
      startBtn.classList.add("hidden");
      stopBtn.classList.remove("hidden");
    } catch (e) {
      // permission denied or no camera (NFR-X2)
      camMsg.textContent = "Camera not available (" + (e && e.name ? e.name : "permission denied") + "). Type the ticket code instead.";
      $("#reader").replaceChildren(el("div", { class: "camera-placeholder", id: "camera-placeholder" }, "Camera is off."));
      scanner = null;
    } finally {
      startBtn.disabled = false;
    }
  }

  async function stopCamera() {
    try { if (scanner) await scanner.stop(); } catch (e) { /* already stopped */ }
    stopBtn.classList.add("hidden");
    startBtn.classList.remove("hidden");
    camMsg.textContent = "";
  }

  startBtn.addEventListener("click", startCamera);
  stopBtn.addEventListener("click", stopCamera);
  window.addEventListener("pagehide", stopCamera);

  // ---------- mock mode: list of demo ticket codes ----------
  if (CONFIG.USE_MOCK) {
    const box = $("#mock-codes");
    const render = () => {
      const rows = Api._ticketsForDemo();
      box.replaceChildren(el("div", { class: "mock-tools" },
        el("strong", {}, "Demo · ticket codes in this browser"),
        el("ul", { class: "scan-history", style: "margin-top:.5rem" },
          rows.map((r) => el("li", {},
            el("span", {}, el("button", { type: "button", class: "btn btn-sm btn-secondary", onclick: () => { $("#code").value = r.ticketCode; $("#code").focus(); } }, r.ticketCode),
              " ", r.holder, " · ", r.event),
            el("span", { class: "small muted" }, r.status))))));
    };
    render();
    new MutationObserver(render).observe(history, { childList: true });
  }
})();
