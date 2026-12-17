// IşıkPass Web Client — mock backend
// Simulates the server rules (BR1–BR7) in the browser so the student pages and the gate page
// can be built and demonstrated before the real API exists. Data lives in localStorage.
// It has the same method names as RealApi in api.js. Remove it from the pages when USE_MOCK is false.
//
// Demo accounts (password: Demo1234)
//   ayse.demir@isik.edu.tr   Student
//   can.yildiz@isik.edu.tr   Event Manager, Computer Science Club

(() => {
  const KEY = "isikpass-mock-v1";
  const SESSION_KEY = "isikpass-mock-session";
  const delay = (ms = 250) => new Promise((r) => setTimeout(r, ms));
  const now = () => new Date();
  const iso = (d) => d.toISOString();
  const addHours = (d, h) => new Date(d.getTime() + h * 3600 * 1000);
  const err = (status, title, detail, errors) => new window.ApiError(status, title, detail, errors);

  function randomHex(bytes) {
    const a = new Uint8Array(bytes);
    crypto.getRandomValues(a);
    return Array.from(a, (b) => b.toString(16).padStart(2, "0")).join("");
  }
  function ticketCode() {
    const h = randomHex(4).toUpperCase();
    return "IP-" + h.slice(0, 4) + "-" + h.slice(4, 8);
  }

  // ---------- seed data ----------
  function seed() {
    const t = now();
    const day = (n, hour) => { const d = new Date(t); d.setDate(d.getDate() + n); d.setHours(hour, 0, 0, 0); return d; };
    const db = {
      seq: { user: 3, event: 5, reg: 2, payment: 0, ticket: 1, scan: 0 },
      clubs: [
        { clubId: 1, name: "Computer Science Club", description: "Workshops, CTFs and game jams." },
        { clubId: 2, name: "Robotics Club", description: "Hands-on electronics and robotics." },
        { clubId: 3, name: "Music Club", description: "Concerts and jam sessions." }
      ],
      users: [
        { userId: 1, fullName: "Ayşe Demir", email: "ayse.demir@isik.edu.tr", studentNumber: "22SOFT1001",
          department: "Software Engineering", password: "Demo1234", role: "Student", clubId: null },
        { userId: 2, fullName: "Can Yıldız", email: "can.yildiz@isik.edu.tr", studentNumber: null,
          department: null, password: "Demo1234", role: "EventManager", clubId: 1 },
        { userId: 3, fullName: "Burak Aydın", email: "burak.aydin@isik.edu.tr", studentNumber: "22COMP1044",
          department: "Computer Engineering", password: "Demo1234", role: "Student", clubId: null }
      ],
      events: [
        { eventId: 1, clubId: 1, title: "Cyber Security CTF Night",
          description: "A capture-the-flag evening for beginners and experienced players. Teams of up to three. Bring your laptop.",
          location: "Block A, Lab 104", startDateTime: iso(day(4, 18)), registrationDeadline: iso(day(3, 23)),
          price: 150, capacity: 40, reservedSeats: 3, paymentWindowHours: 24,
          paymentInstructions: "Account holder: Işık Üniversitesi Bilgisayar Kulübü\nIBAN: TR00 0000 0000 0000 0000 0000 00\nWrite your payment code in the transfer description.\nCash: Club room B-212, weekdays 12:00–14:00.",
          status: "Published" },
        { eventId: 2, clubId: 1, title: "Game Jam Weekend",
          description: "48 hours, one theme, your own game. Free for all students.",
          location: "Library Hall", startDateTime: iso(day(6, 10)), registrationDeadline: iso(day(5, 23)),
          price: 0, capacity: 60, reservedSeats: 12, paymentWindowHours: 24, paymentInstructions: "", status: "Published" },
        { eventId: 3, clubId: 2, title: "Arduino Basics Workshop",
          description: "Learn to build your first circuit. Kits are provided.",
          location: "Block C, Lab 3", startDateTime: iso(day(5, 14)), registrationDeadline: iso(day(4, 23)),
          price: 200, capacity: 20, reservedSeats: 7, paymentWindowHours: 24,
          paymentInstructions: "Account holder: Işık Üniversitesi Robotik Kulübü\nIBAN: TR11 1111 1111 1111 1111 1111 11",
          status: "Published" },
        { eventId: 4, clubId: 3, title: "Autumn Concert Night",
          description: "Student bands on the main stage.",
          location: "Main Auditorium", startDateTime: iso(day(8, 19)), registrationDeadline: iso(day(7, 23)),
          price: 200, capacity: 100, reservedSeats: 99, paymentWindowHours: 24,
          paymentInstructions: "Account holder: Işık Üniversitesi Müzik Kulübü\nIBAN: TR22 2222 2222 2222 2222 2222 22",
          status: "Published" },
        { eventId: 5, clubId: 3, title: "Open Mic (cancelled)",
          description: "This event was cancelled.", location: "Cafeteria",
          startDateTime: iso(day(2, 20)), registrationDeadline: iso(day(1, 23)),
          price: 0, capacity: 30, reservedSeats: 0, paymentWindowHours: 24, paymentInstructions: "", status: "Cancelled" }
      ],
      registrations: [
        // Burak already holds a confirmed ticket for the Game Jam, so the gate page can be tried at once.
        { registrationId: 1, eventId: 2, userId: 3, paymentCode: "IP-2026-00001", paymentMethod: null,
          paymentDeadline: iso(addHours(t, 24)), status: "Confirmed", createdAt: iso(t) },
        // Burak has a confirmed ticket for a Robotics Club event: scanned at a CS Club gate it is INVALID (FR27).
        { registrationId: 2, eventId: 3, userId: 3, paymentCode: "IP-2026-00002", paymentMethod: "Cash",
          paymentDeadline: iso(addHours(t, 24)), status: "Confirmed", createdAt: iso(t) }
      ],
      payments: [],
      tickets: [
        { ticketId: 1, registrationId: 1, qrToken: randomHex(32), ticketCode: "IP-GAME-0001",
          status: "Active", issuedAt: iso(t), usedAt: null, usedBy: null }
      ],
      scanLog: []
    };
    // ticket for registration 2 (foreign club)
    db.seq.ticket = 2;
    db.tickets.push({ ticketId: 2, registrationId: 2, qrToken: randomHex(32), ticketCode: "IP-ROBO-0002",
      status: "Active", issuedAt: iso(t), usedAt: null, usedBy: null });
    return db;
  }

  function load() {
    try {
      const raw = localStorage.getItem(KEY);
      if (raw) return JSON.parse(raw);
    } catch (e) { /* storage blocked or corrupt */ }
    const db = seed();
    save(db);
    return db;
  }
  function save(db) {
    try { localStorage.setItem(KEY, JSON.stringify(db)); } catch (e) { /* ignore */ }
  }
  function sessionUserId() {
    try { return Number(localStorage.getItem(SESSION_KEY)) || null; } catch (e) { return null; }
  }
  function setSession(id) {
    try { id ? localStorage.setItem(SESSION_KEY, String(id)) : localStorage.removeItem(SESSION_KEY); } catch (e) {}
  }

  function currentUser(db, roles) {
    const id = sessionUserId();
    const u = id && db.users.find((x) => x.userId === id);
    if (!u) throw err(401, "Unauthorized", "Please log in.");
    if (roles && !roles.includes(u.role)) throw err(403, "Forbidden", "You are not allowed to do this.");
    return u;
  }

  // Reservation Expiry Worker (FR15, BR4): runs before every call.
  function expireOverdue(db) {
    const t = now();
    db.registrations.forEach((r) => {
      if (r.status === "PendingPayment" && new Date(r.paymentDeadline) < t) {
        r.status = "Expired";
        const ev = db.events.find((e) => e.eventId === r.eventId);
        if (ev) ev.reservedSeats = Math.max(0, ev.reservedSeats - 1);
      }
    });
  }

  const clubName = (db, id) => (db.clubs.find((c) => c.clubId === id) || {}).name || "";
  const isOpen = (ev) => ev.status === "Published" && new Date(ev.registrationDeadline) > now() && new Date(ev.startDateTime) > now();
  const isActiveReg = (r) => r.status !== "Cancelled" && r.status !== "Expired";

  function lastPayment(db, regId) {
    const ps = db.payments.filter((p) => p.registrationId === regId);
    return ps.length ? ps[ps.length - 1] : null;
  }

  function eventSummary(db, ev) {
    return {
      eventId: ev.eventId, title: ev.title, clubId: ev.clubId, clubName: clubName(db, ev.clubId),
      startDateTime: ev.startDateTime, location: ev.location, price: ev.price,
      remainingSeats: ev.capacity - ev.reservedSeats, registrationOpen: isOpen(ev), status: ev.status
    };
  }

  function registrationDto(db, r) {
    const ev = db.events.find((e) => e.eventId === r.eventId);
    const tk = db.tickets.find((t) => t.registrationId === r.registrationId);
    const p = lastPayment(db, r.registrationId);
    return {
      registrationId: r.registrationId, eventId: r.eventId, eventTitle: ev.title, clubName: clubName(db, ev.clubId),
      startDateTime: ev.startDateTime, location: ev.location, price: ev.price,
      status: r.status, paymentMethod: r.paymentMethod, paymentCode: r.paymentCode, paymentDeadline: r.paymentDeadline,
      ticketId: tk ? tk.ticketId : null, ticketStatus: tk ? tk.status : null,
      rejectionNote: p && p.status === "Rejected" ? p.reviewNote : null,
      cancelledWithPayment: r.status === "Cancelled" && !!p && p.status !== "Rejected",
      createdAt: r.createdAt
    };
  }

  function issueTicket(db, reg) {
    if (db.tickets.some((t) => t.registrationId === reg.registrationId)) return;
    db.seq.ticket += 1;
    db.tickets.push({ ticketId: db.seq.ticket, registrationId: reg.registrationId, qrToken: randomHex(32),
      ticketCode: ticketCode(), status: "Active", issuedAt: iso(now()), usedAt: null, usedBy: null });
  }

  function withDb(fn, ms) {
    return async (...args) => {
      await delay(ms);
      const db = load();
      expireOverdue(db);
      const result = fn(db, ...args);
      save(db);
      return result;
    };
  }

  // ---------- manager helpers ----------
  function ownEvent(db, id) {
    const m = currentUser(db, ["EventManager"]);
    const ev = db.events.find((e) => e.eventId === Number(id) && e.clubId === m.clubId);
    if (!ev) throw err(404, "Not found", "This event does not exist.");
    return ev;
  }
  function ownPayment(db, paymentId) {
    const m = currentUser(db, ["EventManager"]);
    const p = db.payments.find((x) => x.paymentId === Number(paymentId));
    const r = p && db.registrations.find((x) => x.registrationId === p.registrationId);
    const ev = r && db.events.find((e) => e.eventId === r.eventId);
    if (!p || ev.clubId !== m.clubId) throw err(404, "Not found", "Payment not found.");
    return { p, r, ev };
  }
  function checkEventInput(i) {
    const errors = {};
    const t = now();
    if (!i.title || !String(i.title).trim()) errors.title = ["Title is required (max. 200 characters)."];
    if (!i.location || !String(i.location).trim()) errors.location = ["Location is required (max. 200 characters)."];
    if (!(new Date(i.startDateTime) > t)) errors.startDateTime = ["The event must start in the future."];
    if (!(new Date(i.registrationDeadline) > t) || new Date(i.registrationDeadline) > new Date(i.startDateTime))
      errors.registrationDeadline = ["The deadline must be in the future and not after the start."];
    if (!(i.price >= 0 && i.price <= 100000)) errors.price = ["Price must be between 0 and 100000."];
    if (!(i.capacity > 0 && i.capacity <= 100000)) errors.capacity = ["Capacity must be between 1 and 100000."];
    if (!(i.paymentWindowHours >= 1 && i.paymentWindowHours <= 168)) errors.paymentWindowHours = ["Payment window must be 1 to 168 hours."];
    if (i.price > 0 && !(i.paymentInstructions || "").trim()) errors.paymentInstructions = ["Paid events need payment instructions."];
    if (Object.keys(errors).length) throw err(400, "Validation failed", "Please correct the marked fields.", errors);
  }
  function eventFields(i) {
    return { title: String(i.title).trim(), description: (i.description || "").trim(), location: String(i.location).trim(),
      startDateTime: new Date(i.startDateTime).toISOString(), registrationDeadline: new Date(i.registrationDeadline).toISOString(),
      price: Number(i.price), capacity: Number(i.capacity), paymentWindowHours: Number(i.paymentWindowHours),
      paymentInstructions: (i.paymentInstructions || "").trim() };
  }

  const MockApi = {
    // ---------- Account ----------
    register: withDb((db, d) => {
      const errors = {};
      const domain = "@" + window.CONFIG.UNIVERSITY_EMAIL_DOMAIN;
      if (!d.fullName) errors.fullName = ["Full name is required."];
      if (!d.studentNumber) errors.studentNumber = ["Student number is required."];
      if (!d.email || !d.email.toLowerCase().endsWith(domain)) errors.email = ["Use your university e-mail address (" + domain + ")."];
      if (!d.department) errors.department = ["Department is required."];
      if (!d.password || d.password.length < 8 || !/[A-Za-z]/.test(d.password) || !/\d/.test(d.password))
        errors.password = ["At least 8 characters with letters and digits."];
      if (!d.privacyAccepted) errors.privacyAccepted = ["You must accept the privacy notice."];
      if (Object.keys(errors).length) throw err(400, "Validation failed", "Please correct the marked fields.", errors);
      if (db.users.some((u) => u.email.toLowerCase() === d.email.toLowerCase() || u.studentNumber === d.studentNumber))
        throw err(409, "Account exists", "An account with this e-mail address or student number already exists.");
      db.seq.user += 1;
      db.users.push({ userId: db.seq.user, fullName: d.fullName, email: d.email, studentNumber: d.studentNumber,
        department: d.department, password: d.password, role: "Student", clubId: null });
      // The real server sends a confirmation e-mail; the mock activates the account at once.
      return { userId: db.seq.user };
    }, 400),

    login: withDb((db, email, password) => {
      const u = db.users.find((x) => x.email.toLowerCase() === String(email).toLowerCase());
      if (!u || u.password !== password) throw err(401, "Login failed", "E-mail address or password is wrong.");
      setSession(u.userId);
      const startPage = u.role === "EventManager" ? "gate.html" : "events.html";
      return { role: u.role, startPage };
    }, 400),

    logout: withDb(() => { setSession(null); return null; }, 100),

    me: withDb((db) => {
      const u = currentUser(db);
      return { userId: u.userId, fullName: u.fullName, email: u.email, role: u.role, clubId: u.clubId };
    }, 50),

    resendConfirmation: withDb(() => null),

    // ---------- Events ----------
    listClubs: withDb((db) => db.clubs.map((c) => ({ clubId: c.clubId, name: c.name })), 50),

    listEvents: withDb((db, f = {}) => {
      currentUser(db);
      const q = (f.q || "").toLowerCase();
      let items = db.events
        .filter((e) => e.status === "Published" && new Date(e.startDateTime) > now())
        .filter((e) => !q || e.title.toLowerCase().includes(q) || e.description.toLowerCase().includes(q))
        .filter((e) => !f.clubId || e.clubId === Number(f.clubId))
        .filter((e) => f.maxPrice === undefined || f.maxPrice === "" || e.price <= Number(f.maxPrice))
        .filter((e) => !f.minPrice || e.price >= Number(f.minPrice))
        .filter((e) => !f.from || new Date(e.startDateTime) >= new Date(f.from))
        .filter((e) => !f.to || new Date(e.startDateTime) <= new Date(f.to + "T23:59:59"))
        .sort((a, b) => new Date(a.startDateTime) - new Date(b.startDateTime))
        .map((e) => eventSummary(db, e));
      return { items, page: 1, pageSize: items.length, totalCount: items.length };
    }),

    getEvent: withDb((db, id) => {
      const u = currentUser(db);
      const ev = db.events.find((e) => e.eventId === Number(id));
      if (!ev) throw err(404, "Not found", "This event does not exist.");
      const mine = db.registrations.find((r) => r.eventId === ev.eventId && r.userId === u.userId && isActiveReg(r));
      return Object.assign(eventSummary(db, ev), {
        description: ev.description, capacity: ev.capacity, registrationDeadline: ev.registrationDeadline,
        paymentWindowHours: ev.paymentWindowHours,
        myRegistration: mine ? { registrationId: mine.registrationId, status: mine.status } : null
      });
    }),

    myClubEvents: withDb((db) => {
      const u = currentUser(db, ["EventManager"]);
      return db.events.filter((e) => e.clubId === u.clubId && e.status === "Published")
        .sort((a, b) => new Date(a.startDateTime) - new Date(b.startDateTime))
        .map((e) => eventSummary(db, e));
    }),

    // ---------- Registrations ----------
    registerForEvent: withDb((db, eventId) => {
      const u = currentUser(db, ["Student"]);
      const ev = db.events.find((e) => e.eventId === Number(eventId));
      if (!ev) throw err(404, "Not found", "This event does not exist.");
      if (!isOpen(ev)) throw err(409, "Registration closed", "Registration for this event is closed.");
      if (db.registrations.some((r) => r.eventId === ev.eventId && r.userId === u.userId && isActiveReg(r)))
        throw err(409, "Already registered", "You already have a registration for this event.");
      // Conditional update: ReservedSeats < Capacity (BR2, FR12)
      if (ev.reservedSeats >= ev.capacity) throw err(409, "Event full", "This event has no free seats left.");
      ev.reservedSeats += 1;
      db.seq.reg += 1;
      const t = now();
      let deadline = addHours(t, ev.paymentWindowHours);
      if (deadline > new Date(ev.startDateTime)) deadline = new Date(ev.startDateTime); // BR3
      const reg = { registrationId: db.seq.reg, eventId: ev.eventId, userId: u.userId,
        paymentCode: "IP-" + t.getFullYear() + "-" + String(db.seq.reg).padStart(5, "0"),
        paymentMethod: null, paymentDeadline: iso(deadline),
        status: ev.price > 0 ? "PendingPayment" : "Confirmed", createdAt: iso(t) };
      db.registrations.push(reg);
      if (reg.status === "Confirmed") issueTicket(db, reg); // FR14
      return { registrationId: reg.registrationId, status: reg.status, paymentCode: reg.paymentCode,
        paymentDeadline: reg.paymentDeadline };
    }, 500),

    myRegistrations: withDb((db) => {
      const u = currentUser(db, ["Student"]);
      return db.registrations.filter((r) => r.userId === u.userId)
        .sort((a, b) => new Date(b.createdAt) - new Date(a.createdAt))
        .map((r) => registrationDto(db, r));
    }),

    cancelRegistration: withDb((db, id) => {
      const u = currentUser(db, ["Student"]);
      const r = db.registrations.find((x) => x.registrationId === Number(id) && x.userId === u.userId);
      if (!r) throw err(404, "Not found", "Registration not found.");
      const ev = db.events.find((e) => e.eventId === r.eventId);
      if (!["PendingPayment", "PaymentSubmitted", "Confirmed"].includes(r.status) || new Date(ev.startDateTime) <= now())
        throw err(409, "Cannot cancel", "This registration can no longer be cancelled.");
      r.status = "Cancelled";
      ev.reservedSeats = Math.max(0, ev.reservedSeats - 1);
      const tk = db.tickets.find((t) => t.registrationId === r.registrationId);
      if (tk) tk.status = "Void";
      return null;
    }),

    // ---------- Payments ----------
    getPaymentPage: withDb((db, regId) => {
      const u = currentUser(db, ["Student"]);
      const r = db.registrations.find((x) => x.registrationId === Number(regId) && x.userId === u.userId);
      if (!r) throw err(404, "Not found", "Registration not found.");
      const ev = db.events.find((e) => e.eventId === r.eventId);
      const p = lastPayment(db, r.registrationId);
      return { registrationId: r.registrationId, eventId: ev.eventId, eventTitle: ev.title, clubName: clubName(db, ev.clubId),
        amount: ev.price, paymentInstructions: ev.paymentInstructions, paymentCode: r.paymentCode,
        paymentDeadline: r.paymentDeadline, paymentMethod: r.paymentMethod, status: r.status,
        rejectionNote: p && p.status === "Rejected" ? p.reviewNote : null };
    }),

    setPaymentMethod: withDb((db, regId, method) => {
      const u = currentUser(db, ["Student"]);
      const r = db.registrations.find((x) => x.registrationId === Number(regId) && x.userId === u.userId);
      if (!r) throw err(404, "Not found", "Registration not found.");
      if (r.status !== "PendingPayment") throw err(409, "Not possible", "The payment method can no longer be changed.");
      r.paymentMethod = method;
      return null;
    }),

    submitPayment: withDb((db, regId, d) => {
      const u = currentUser(db, ["Student"]);
      const r = db.registrations.find((x) => x.registrationId === Number(regId) && x.userId === u.userId);
      if (!r) throw err(404, "Not found", "Registration not found.");
      if (r.status === "Expired") throw err(409, "Reservation expired", "The payment deadline has passed. You can register again if seats are left.");
      if (r.status !== "PendingPayment") throw err(409, "Not possible", "Payment information cannot be submitted for this registration.");
      const errors = {};
      if (!d.payerName) errors.payerName = ["Payer name is required."];
      if (!d.referenceNo) errors.referenceNo = ["Reference number is required."];
      if (!d.paymentDate) errors.paymentDate = ["Payment date is required."];
      else if (d.paymentDate > window.UI.localToday()) errors.paymentDate = ["The payment date cannot be in the future."];
      if (Object.keys(errors).length) throw err(400, "Validation failed", "Please correct the marked fields.", errors);
      db.seq.payment += 1;
      db.payments.push({ paymentId: db.seq.payment, registrationId: r.registrationId, method: "BankTransfer",
        payerName: d.payerName, referenceNo: d.referenceNo, paymentDate: d.paymentDate,
        receiptName: d.receipt ? d.receipt.name : null, status: "Submitted", reviewNote: null, submittedAt: iso(now()) });
      r.paymentMethod = "BankTransfer";
      r.status = "PaymentSubmitted";
      return { paymentId: db.seq.payment };
    }, 600),

    // ---------- Tickets ----------
    getTicket: withDb((db, id) => {
      const u = currentUser(db, ["Student"]);
      const tk = db.tickets.find((t) => t.ticketId === Number(id));
      const r = tk && db.registrations.find((x) => x.registrationId === tk.registrationId);
      if (!tk || r.userId !== u.userId) throw err(404, "Not found", "Ticket not found.");
      const ev = db.events.find((e) => e.eventId === r.eventId);
      return { ticketId: tk.ticketId,
        holder: { fullName: u.fullName, studentNumber: u.studentNumber },
        event: { eventId: ev.eventId, title: ev.title, clubName: clubName(db, ev.clubId), startDateTime: ev.startDateTime, location: ev.location },
        ticketCode: tk.ticketCode, status: tk.status, usedAt: tk.usedAt, issuedAt: tk.issuedAt };
    }),

    // The real server renders /api/tickets/{id}/qr.png. The mock draws the same token in the browser.
    ticketQrUrl: async (id) => {
      const db = load();
      const tk = db.tickets.find((t) => t.ticketId === Number(id));
      if (!tk) return "";
      const qr = window.qrcode(0, "M");
      qr.addData(tk.qrToken);
      qr.make();
      return qr.createDataURL(8, 16);
    },

    validateTicket: withDb((db, eventId, tokenOrCode) => {
      const m = currentUser(db, ["EventManager"]);
      const ev = db.events.find((e) => e.eventId === Number(eventId));
      if (!ev || ev.clubId !== m.clubId) throw err(404, "Not found", "Event not found.");
      const input = String(tokenOrCode || "").trim();
      const tk = db.tickets.find((t) => t.qrToken === input || t.ticketCode.toUpperCase() === input.toUpperCase());
      const r = tk && db.registrations.find((x) => x.registrationId === tk.registrationId);
      const log = (result) => {
        db.seq.scan += 1;
        db.scanLog.push({ scanLogId: db.seq.scan, eventId: ev.eventId, ticketId: tk ? tk.ticketId : null,
          scannedBy: m.userId, scannedAt: iso(now()), result, rawInput: input.slice(0, 100) });
      };
      // INVALID: unknown, foreign event (FR27) or void
      if (!tk || r.eventId !== ev.eventId || tk.status === "Void") { log("INVALID"); return { result: "INVALID" }; }
      const holder = db.users.find((u) => u.userId === r.userId);
      if (tk.status === "Used") {
        log("ALREADY_USED");
        return { result: "ALREADY_USED", name: holder.fullName, studentNumber: holder.studentNumber, firstUsedAt: tk.usedAt };
      }
      // Conditional update: Status = Active → Used (FR26)
      tk.status = "Used"; tk.usedAt = iso(now()); tk.usedBy = m.userId;
      log("VALID");
      return { result: "VALID", name: holder.fullName, studentNumber: holder.studentNumber };
    }, 300),

    // ---------- Event manager panel (same rules as the real /api/manage endpoints) ----------
    listManagedEvents: withDb((db) => {
      const m = currentUser(db, ["EventManager"]);
      return db.events.filter((e) => e.clubId === m.clubId)
        .sort((a, b) => new Date(a.startDateTime) - new Date(b.startDateTime))
        .map((e) => eventSummary(db, e));
    }),

    createEvent: withDb((db, input) => {
      const m = currentUser(db, ["EventManager"]);
      checkEventInput(input);
      db.seq.event += 1;
      const ev = Object.assign({ eventId: db.seq.event, clubId: m.clubId, reservedSeats: 0, status: "Draft" }, eventFields(input));
      db.events.push(ev);
      return { eventId: ev.eventId };
    }, 400),

    updateEvent: withDb((db, id, input) => {
      const ev = ownEvent(db, id);
      checkEventInput(input);
      if (ev.status === "Cancelled") throw err(409, "Not possible", "A cancelled event cannot be changed.");
      if (input.capacity < ev.reservedSeats) throw err(409, "Not possible", ev.reservedSeats + " seats are already taken; capacity cannot go below that.");
      if (Number(input.price) !== ev.price && ev.reservedSeats > 0) throw err(409, "Not possible", "The price cannot change after students have registered.");
      Object.assign(ev, eventFields(input));
      return null;
    }, 400),

    publishEvent: withDb((db, id) => {
      const ev = ownEvent(db, id);
      if (ev.status !== "Draft") throw err(409, "Not possible", "Only a draft event can be published.");
      ev.status = "Published";
      return null;
    }),

    cancelEvent: withDb((db, id) => {
      const ev = ownEvent(db, id);
      if (ev.status === "Cancelled") throw err(409, "Not possible", "This event is already cancelled.");
      ev.status = "Cancelled";
      db.registrations.filter((r) => r.eventId === ev.eventId && isActiveReg(r)).forEach((r) => {
        r.status = "Cancelled";
        const tk = db.tickets.find((t) => t.registrationId === r.registrationId);
        if (tk) tk.status = "Void";
      });
      return null;
    }),

    listPayments: withDb((db, status) => {
      const m = currentUser(db, ["EventManager"]);
      return db.payments
        .map((p) => ({ p, r: db.registrations.find((x) => x.registrationId === p.registrationId) }))
        .map((x) => Object.assign(x, { ev: db.events.find((e) => e.eventId === x.r.eventId), u: db.users.find((u) => u.userId === x.r.userId) }))
        .filter((x) => x.ev.clubId === m.clubId && (!status || x.p.status === status))
        .filter((x) => status !== "Submitted" || x.r.status === "PaymentSubmitted")
        .sort((a, b) => new Date(b.p.submittedAt) - new Date(a.p.submittedAt))
        .map(({ p, r, ev, u }) => ({ paymentId: p.paymentId, registrationId: r.registrationId, eventId: ev.eventId,
          eventTitle: ev.title, studentName: u.fullName, studentNumber: u.studentNumber, paymentCode: r.paymentCode,
          amount: ev.price, method: p.method, payerName: p.payerName || null, referenceNo: p.referenceNo || null,
          paymentDate: p.paymentDate || null, hasReceipt: !!p.receiptName, status: p.status,
          reviewNote: p.reviewNote || null, submittedAt: p.submittedAt, registrationStatus: r.status }));
    }),

    approvePayment: withDb((db, paymentId) => {
      const { p, r } = ownPayment(db, paymentId);
      if (p.status !== "Submitted" || r.status !== "PaymentSubmitted") throw err(409, "Not possible", "This payment is not waiting for review.");
      p.status = "Approved"; p.reviewedAt = iso(now());
      r.status = "Confirmed";
      issueTicket(db, r);
      return null;
    }),

    rejectPayment: withDb((db, paymentId, note) => {
      if (!note || !String(note).trim()) throw err(400, "Validation failed", "Please correct the marked fields.", { note: ["Tell the student why the payment was rejected."] });
      const { p, r } = ownPayment(db, paymentId);
      if (p.status !== "Submitted" || r.status !== "PaymentSubmitted") throw err(409, "Not possible", "This payment is not waiting for review.");
      p.status = "Rejected"; p.reviewNote = String(note).trim(); p.reviewedAt = iso(now());
      if (new Date(r.paymentDeadline) < now()) {
        r.status = "Expired";
        const ev = db.events.find((e) => e.eventId === r.eventId);
        ev.reservedSeats = Math.max(0, ev.reservedSeats - 1);
      } else r.status = "PendingPayment";
      return null;
    }),

    recordCash: withDb((db, registrationId) => {
      const m = currentUser(db, ["EventManager"]);
      const r = db.registrations.find((x) => x.registrationId === Number(registrationId));
      const ev = r && db.events.find((e) => e.eventId === r.eventId);
      if (!r || ev.clubId !== m.clubId) throw err(404, "Not found", "Registration not found.");
      if (r.status !== "PendingPayment") throw err(409, "Not possible", "This registration is not waiting for payment.");
      db.seq.payment += 1;
      db.payments.push({ paymentId: db.seq.payment, registrationId: r.registrationId, method: "Cash",
        status: "Approved", submittedAt: iso(now()) });
      r.paymentMethod = "Cash"; r.status = "Confirmed";
      issueTicket(db, r);
      return null;
    }),

    receiptUrl: () => null, // the mock keeps no files

    participants: withDb((db, eventId) => {
      const ev = ownEvent(db, eventId);
      const rows = db.registrations
        .filter((r) => r.eventId === ev.eventId && r.status !== "Cancelled" && r.status !== "Expired")
        .map((r) => {
          const u = db.users.find((x) => x.userId === r.userId);
          const tk = db.tickets.find((t) => t.registrationId === r.registrationId);
          return { registrationId: r.registrationId, fullName: u.fullName, studentNumber: u.studentNumber, email: u.email,
            status: r.status, ticketCode: tk ? tk.ticketCode : null, ticketStatus: tk ? tk.status : null, usedAt: tk ? tk.usedAt : null };
        })
        .sort((a, b) => a.fullName.localeCompare(b.fullName));
      return { eventId: ev.eventId, title: ev.title, registered: rows.length,
        checkedIn: rows.filter((x) => x.ticketStatus === "Used").length, participants: rows };
    }),

    // ---------- Mock-only helpers (not part of the real API) ----------
    // Stand-in for the manager's approval screen, which belongs to Person C.
    _approveLatestPayment: withDb((db, regId) => {
      const r = db.registrations.find((x) => x.registrationId === Number(regId));
      const p = r && lastPayment(db, r.registrationId);
      if (!r || r.status !== "PaymentSubmitted" || !p || p.status !== "Submitted") throw err(409, "Not possible", "No submitted payment.");
      p.status = "Approved"; p.reviewedAt = iso(now());
      r.status = "Confirmed";
      issueTicket(db, r);
      return null;
    }),
    _rejectLatestPayment: withDb((db, regId, note) => {
      const r = db.registrations.find((x) => x.registrationId === Number(regId));
      const p = r && lastPayment(db, r.registrationId);
      if (!r || r.status !== "PaymentSubmitted" || !p) throw err(409, "Not possible", "No submitted payment.");
      p.status = "Rejected"; p.reviewNote = note || "Wrong reference code"; p.reviewedAt = iso(now());
      if (new Date(r.paymentDeadline) < now()) {
        r.status = "Expired";
        const ev = db.events.find((e) => e.eventId === r.eventId);
        ev.reservedSeats = Math.max(0, ev.reservedSeats - 1);
      } else r.status = "PendingPayment";
      return null;
    }),
    _recordCash: withDb((db, regId) => {
      const r = db.registrations.find((x) => x.registrationId === Number(regId));
      if (!r || r.status !== "PendingPayment") throw err(409, "Not possible", "Registration is not waiting for payment.");
      db.seq.payment += 1;
      db.payments.push({ paymentId: db.seq.payment, registrationId: r.registrationId, method: "Cash",
        status: "Approved", submittedAt: iso(now()) });
      r.paymentMethod = "Cash"; r.status = "Confirmed";
      issueTicket(db, r);
      return null;
    }),
    _ticketsForDemo: () => {
      const db = load();
      return db.tickets.map((t) => {
        const r = db.registrations.find((x) => x.registrationId === t.registrationId);
        const ev = db.events.find((e) => e.eventId === r.eventId);
        const u = db.users.find((x) => x.userId === r.userId);
        return { ticketCode: t.ticketCode, status: t.status, event: ev.title, holder: u.fullName };
      });
    },
    _reset: () => { localStorage.removeItem(KEY); setSession(null); }
  };

  window.MockApi = MockApi;
})();
