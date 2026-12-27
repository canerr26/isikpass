// IşıkPass Web Client — API layer
// Every page talks to the server only through window.Api. Response shapes are in API-CONTRACT.md.

class ApiError extends Error {
  constructor(status, title, detail, errors) {
    super(detail || title || "HTTP " + status);
    this.status = status;       // 0 = no connection, otherwise the HTTP status
    this.title = title || "";
    this.detail = detail || "";
    this.errors = errors || {}; // field name -> [messages]
  }
}
window.ApiError = ApiError;

window.Api = (() => {
  const base = window.CONFIG.API_BASE;

  async function request(method, path, body) {
    const options = {
      method,
      credentials: "same-origin",                  // sends the HttpOnly session cookie
      headers: { "X-Requested-With": "IsikPass" }  // required by the server for state changes (CSRF)
    };
    if (body instanceof FormData) {
      options.body = body;                         // the browser sets the multipart boundary
    } else if (body !== undefined) {
      options.headers["Content-Type"] = "application/json";
      options.body = JSON.stringify(body);
    }

    let res;
    try {
      res = await fetch(base + path, options);
    } catch {
      throw new ApiError(0, "Network error", "The server cannot be reached. Check the connection and try again.");
    }
    if (res.status === 204) return null;

    const isJson = (res.headers.get("Content-Type") || "").includes("json");
    const data = isJson ? await res.json().catch(() => null) : null;
    if (!res.ok) {
      const p = data || {};
      throw new ApiError(res.status, p.title, p.detail, p.errors);
    }
    return data;
  }

  const get = (path) => request("GET", path);
  const post = (path, body) => request("POST", path, body);
  const put = (path, body) => request("PUT", path, body);
  const del = (path) => request("DELETE", path);

  // Leaves out empty values: { q: "", page: 2 } -> "?page=2"
  function query(params) {
    const q = new URLSearchParams();
    Object.entries(params || {}).forEach(([k, v]) => {
      if (v !== undefined && v !== null && v !== "") q.append(k, v);
    });
    const s = q.toString();
    return s ? "?" + s : "";
  }

  function paymentForm({ payerName, referenceNo, paymentDate, receipt }) {
    const form = new FormData();
    form.append("payerName", payerName);
    form.append("referenceNo", referenceNo);
    form.append("paymentDate", paymentDate);
    if (receipt) form.append("receipt", receipt);
    return form;
  }

  return {
    // Accounts
    register: (data) => post("/auth/register", data),
    login: (email, password) => post("/auth/login", { email, password }),
    logout: () => post("/auth/logout"),
    me: () => get("/auth/me"),

    // Events
    listClubs: () => get("/clubs"),
    listEvents: (filters) => get("/events" + query(filters)),
    getEvent: (id) => get("/events/" + id),
    myClubEvents: () => get("/events/mine"),

    // Registrations
    registerForEvent: (eventId) => post("/events/" + eventId + "/registrations", {}),
    myRegistrations: () => get("/registrations/mine"),
    cancelRegistration: (id) => del("/registrations/" + id),

    // Payments
    getPaymentPage: (registrationId) => get("/registrations/" + registrationId + "/payment"),
    setPaymentMethod: (registrationId, method) => put("/registrations/" + registrationId + "/payment-method", { method }),
    submitPayment: (registrationId, data) => post("/registrations/" + registrationId + "/payment", paymentForm(data)),

    // Reviews
    reviews: (eventId) => get("/events/" + eventId + "/reviews"),
    saveReview: (eventId, rating, comment) => put("/events/" + eventId + "/reviews/mine", { rating, comment }),
    deleteReview: (eventId) => del("/events/" + eventId + "/reviews/mine"),

    // Tickets
    getTicket: (id) => get("/tickets/" + id),
    ticketQrUrl: (id) => base + "/tickets/" + id + "/qr.png",
    validateTicket: (eventId, tokenOrCode) => post("/events/" + eventId + "/validate", { tokenOrCode }),

    // Event manager panel: the club's own events, payments and participants
    listManagedEvents: () => get("/manage/events"),
    getManagedEvent: (id) => get("/manage/events/" + id),
    createEvent: (input) => post("/manage/events", input),
    updateEvent: (id, input) => put("/manage/events/" + id, input),
    uploadEventImage: (id, file) => {
      const form = new FormData();
      form.append("image", file);
      return put("/manage/events/" + id + "/image", form);
    },
    deleteEventImage: (id) => del("/manage/events/" + id + "/image"),
    publishEvent: (id) => post("/manage/events/" + id + "/publish"),
    cancelEvent: (id) => post("/manage/events/" + id + "/cancel"),
    listPayments: (status) => get("/manage/payments" + query({ status })),
    approvePayment: (paymentId) => post("/manage/payments/" + paymentId + "/approve"),
    rejectPayment: (paymentId, note) => post("/manage/payments/" + paymentId + "/reject", { note }),
    recordCash: (registrationId) => post("/manage/registrations/" + registrationId + "/cash"),
    receiptUrl: (paymentId) => base + "/manage/payments/" + paymentId + "/receipt",
    participants: (eventId) => get("/manage/events/" + eventId + "/participants"),

    // Administrator panel
    admin: {
      stats: () => get("/admin/stats"),
      users: (filters) => get("/admin/users" + query(filters)),
      createStaff: (input) => post("/admin/users", input),
      changeRole: (userId, role, clubId) => put("/admin/users/" + userId + "/role", { role, clubId }),
      clubs: () => get("/admin/clubs"),
      createClub: (input) => post("/admin/clubs", input),
      updateClub: (id, input) => put("/admin/clubs/" + id, input),
      events: (status) => get("/admin/events" + query({ status })),
      cancelEvent: (id) => post("/admin/events/" + id + "/cancel"),
      reviews: () => get("/admin/reviews"),
      deleteReview: (id) => del("/admin/reviews/" + id)
    }
  };
})();
