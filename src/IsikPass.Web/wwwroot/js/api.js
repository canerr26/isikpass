// IşıkPass Web Client — API layer
// Every page talks to the server only through window.Api.
// The method names and paths follow SDD Section 4; response shapes are in API-CONTRACT.md.

class ApiError extends Error {
  constructor(status, title, detail, errors) {
    super(detail || title || ("HTTP " + status));
    this.status = status;          // 400, 401, 403, 404, 409, 503 ...
    this.title = title || "";
    this.detail = detail || "";
    this.errors = errors || {};    // field name -> [messages] (ASP.NET validation problem details)
  }
}
window.ApiError = ApiError;

const RealApi = (() => {
  const base = () => window.CONFIG.API_BASE;

  async function request(method, path, body) {
    const opts = {
      method,
      credentials: "same-origin",                 // send the HttpOnly session cookie
      headers: { "X-Requested-With": "IsikPass" } // custom header required for state changes (SDD 3.5.3, CSRF)
    };
    if (body instanceof FormData) {
      opts.body = body;                           // browser sets multipart boundary
    } else if (body !== undefined) {
      opts.headers["Content-Type"] = "application/json";
      opts.body = JSON.stringify(body);
    }

    let res;
    try {
      res = await fetch(base() + path, opts);
    } catch (e) {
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

  const qs = (params) => {
    const u = new URLSearchParams();
    Object.entries(params || {}).forEach(([k, v]) => {
      if (v !== undefined && v !== null && v !== "") u.append(k, v);
    });
    const s = u.toString();
    return s ? "?" + s : "";
  };

  return {
    // Account & Access Management (SDD 4.2)
    register: (data) => request("POST", "/auth/register", data),
    login: (email, password) => request("POST", "/auth/login", { email, password }),
    logout: () => request("POST", "/auth/logout"),
    me: () => request("GET", "/auth/me"),
    resendConfirmation: (email) => request("POST", "/auth/resend-confirmation", { email }),

    // Event Management (SDD 4.3)
    listClubs: () => request("GET", "/clubs"),
    listEvents: (filters) => request("GET", "/events" + qs(filters)),
    getEvent: (id) => request("GET", "/events/" + id),
    myClubEvents: () => request("GET", "/events/mine"),

    // Registration Management (SDD 4.4)
    registerForEvent: (eventId, paymentMethod) =>
      request("POST", "/events/" + eventId + "/registrations", paymentMethod ? { paymentMethod } : {}),
    myRegistrations: () => request("GET", "/registrations/mine"),
    cancelRegistration: (id) => request("DELETE", "/registrations/" + id),

    // Payment Management (SDD 4.5)
    getPaymentPage: (registrationId) => request("GET", "/registrations/" + registrationId + "/payment"),
    setPaymentMethod: (registrationId, method) =>
      request("PUT", "/registrations/" + registrationId + "/payment-method", { method }),
    submitPayment: (registrationId, { payerName, referenceNo, paymentDate, receipt }) => {
      const fd = new FormData();
      fd.append("payerName", payerName);
      fd.append("referenceNo", referenceNo);
      fd.append("paymentDate", paymentDate);
      if (receipt) fd.append("receipt", receipt);
      return request("POST", "/registrations/" + registrationId + "/payment", fd);
    },

    // Ticketing & QR Validation (SDD 4.6)
    getTicket: (id) => request("GET", "/tickets/" + id),
    ticketQrUrl: async (id) => base() + "/tickets/" + id + "/qr.png",
    validateTicket: (eventId, tokenOrCode) =>
      request("POST", "/events/" + eventId + "/validate", { tokenOrCode }),

    // Event manager panel (manage.html): the club's own events, payments and participants
    listManagedEvents: () => request("GET", "/manage/events"),
    createEvent: (input) => request("POST", "/manage/events", input),
    updateEvent: (id, input) => request("PUT", "/manage/events/" + id, input),
    publishEvent: (id) => request("POST", "/manage/events/" + id + "/publish"),
    cancelEvent: (id) => request("POST", "/manage/events/" + id + "/cancel"),
    listPayments: (status) => request("GET", "/manage/payments" + qs({ status })),
    approvePayment: (paymentId) => request("POST", "/manage/payments/" + paymentId + "/approve"),
    rejectPayment: (paymentId, note) => request("POST", "/manage/payments/" + paymentId + "/reject", { note }),
    recordCash: (registrationId) => request("POST", "/manage/registrations/" + registrationId + "/cash"),
    receiptUrl: (paymentId) => base() + "/manage/payments/" + paymentId + "/receipt",
    participants: (eventId) => request("GET", "/manage/events/" + eventId + "/participants")
  };
})();

// Pick the implementation once. mock-api.js must be loaded before this file when USE_MOCK is true.
window.Api = window.CONFIG.USE_MOCK ? window.MockApi : RealApi;
