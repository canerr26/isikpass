// IşıkPass Web Client — settings shared by the pages.
window.CONFIG = {
  API_BASE: "/api",
  // Only e-mail addresses of this domain may sign up (FR2).
  UNIVERSITY_EMAIL_DOMAIN: "isik.edu.tr",
  // Receipt upload limits (FR17)
  RECEIPT_MAX_BYTES: 5 * 1024 * 1024,
  RECEIPT_TYPES: ["application/pdf", "image/jpeg", "image/png"],
  IMAGE_MAX_BYTES: 5 * 1024 * 1024,
  IMAGE_TYPES: ["image/jpeg", "image/png", "image/webp"],
  // Gate page: pause after a scan so the same QR is not read again immediately (ms)
  SCAN_PAUSE_MS: 2500
};
