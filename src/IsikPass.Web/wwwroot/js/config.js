// IşıkPass Web Client — configuration
// USE_MOCK = true  → the pages work without a backend (data is kept in this browser's localStorage).
// USE_MOCK = false → the pages call the real ASP.NET Core API under API_BASE (SDD Section 4).
window.CONFIG = {
  USE_MOCK: false,
  API_BASE: "/api",
  // Only e-mail addresses of this domain may sign up (FR2). Confirm the real domain with the team.
  UNIVERSITY_EMAIL_DOMAIN: "isik.edu.tr",
  // Receipt upload limits (FR17)
  RECEIPT_MAX_BYTES: 5 * 1024 * 1024,
  RECEIPT_TYPES: ["application/pdf", "image/jpeg", "image/png"],
  // Gate page: pause after a scan so the same QR is not read again immediately (ms)
  SCAN_PAUSE_MS: 2500
};
