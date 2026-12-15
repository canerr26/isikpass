# IşıkPass – API contract used by the Web Client (for Person A / C)

Paths follow SDD Section 4. This file fixes the **response shapes** the student pages and the gate page expect.
The mock in `src/IsikPass.Web/wwwroot/js/mock-api.js` implements exactly this contract and the business rules, so it can be used as a reference.

General:
- Base path `/api`, JSON in camelCase, session in an HttpOnly cookie (`credentials: same-origin`).
- Every request carries the header `X-Requested-With: IsikPass`.
- Errors: ProblemDetails `{ status, title, detail, errors? }`. `errors` is `{ fieldName: ["message"] }` (ASP.NET validation problem details). The client shows `detail` to the user and places `errors` next to the form fields.
- 401 → the client redirects to `login.html`. 409 → business conflict (full, already registered, expired…), `detail` is shown to the user.
- Dates: ISO 8601 UTC strings. Status values are strings: `PendingPayment`, `PaymentSubmitted`, `Confirmed`, `Cancelled`, `Expired`; ticket `Active`, `Used`, `Void`; payment method `BankTransfer`, `Cash`; role `Student`, `EventManager`, `Administrator`.
  - If enums are stored as tinyint, add `JsonStringEnumConverter` in `Program.cs`.

## Account
| Call | Request | Response |
|---|---|---|
| `POST /auth/register` | `{fullName, studentNumber, email, department, password, privacyAccepted}` | `201 {userId}`; 400 with `errors`; 409 if the account exists |
| `POST /auth/login` | `{email, password}` | `{role, startPage}` + cookie. `startPage` e.g. `"events.html"` (Student), `"gate.html"` (or the manager dashboard page). 401 on wrong credentials |
| `POST /auth/logout` | – | 204 |
| `GET /auth/me` | – | `{userId, fullName, email, role, clubId}` or 401 |

## Events
`GET /clubs` → `[{clubId, name}]`

`GET /events?q=&clubId=&minPrice=&maxPrice=&from=&to=&page=` → paged list
```json
{ "items": [ { "eventId": 1, "title": "...", "clubId": 1, "clubName": "...", "startDateTime": "...",
               "location": "...", "price": 150, "remainingSeats": 37, "registrationOpen": true, "status": "Published" } ],
  "page": 1, "pageSize": 20, "totalCount": 4 }
```
- `minPrice` was added to the SDD's list: the "Paid" filter sends `minPrice=1`, "Free" sends `maxPrice=0`. `from` / `to` are `yyyy-mm-dd`.
- `registrationOpen` = Published, deadline not passed, event not started.

`GET /events/{id}` → the list item plus
`description, capacity, registrationDeadline, paymentWindowHours, myRegistration: {registrationId, status} | null`
(`myRegistration` = the caller's active registration, i.e. not Cancelled/Expired.)

`GET /events/mine` (EventManager) → array of list items for the manager's own club (gate page event selector).

## Registrations
`POST /events/{id}/registrations` body `{}` → `201 {registrationId, status, paymentCode, paymentDeadline}`
- status `Confirmed` for a free event (ticket already issued), `PendingPayment` for a paid event.
- 409 with `detail` when full, closed or already registered.

`GET /registrations/mine` → array, newest first:
```json
{ "registrationId": 5, "eventId": 4, "eventTitle": "...", "clubName": "...", "startDateTime": "...", "location": "...",
  "price": 200, "status": "PendingPayment", "paymentMethod": "BankTransfer" | "Cash" | null,
  "paymentCode": "IP-2026-00005", "paymentDeadline": "...",
  "ticketId": 3 | null, "ticketStatus": "Active" | "Used" | "Void" | null,
  "rejectionNote": "Wrong reference code" | null,   // last payment's note if it was rejected
  "cancelledWithPayment": false, "createdAt": "..." }
```

`DELETE /registrations/{id}` → 204; 409 if it can no longer be cancelled.

## Payments
`GET /registrations/{id}/payment` →
`{registrationId, eventId, eventTitle, clubName, amount, paymentInstructions, paymentCode, paymentDeadline, paymentMethod, status, rejectionNote}`

`PUT /registrations/{id}/payment-method` `{method: "BankTransfer" | "Cash"}` → 204

`POST /registrations/{id}/payment` **multipart/form-data**: `payerName`, `referenceNo`, `paymentDate` (`yyyy-mm-dd`), `receipt` (optional file, PDF/JPG/PNG ≤ 5 MB)
→ `201 {paymentId}`; 400 with `errors`; 409 if expired / not Pending Payment.

## Tickets
`GET /tickets/{id}` →
```json
{ "ticketId": 3, "holder": { "fullName": "...", "studentNumber": "..." },
  "event": { "eventId": 1, "title": "...", "clubName": "...", "startDateTime": "...", "location": "..." },
  "ticketCode": "IP-7F3A-91C2", "status": "Active", "usedAt": null, "issuedAt": "..." }
```
`GET /tickets/{id}/qr.png` → PNG of the QR token (used as `<img src>`; must work with the session cookie).

`POST /events/{id}/validate` `{tokenOrCode}` (EventManager) →
`{result: "VALID" | "ALREADY_USED" | "INVALID", name?, studentNumber?, firstUsedAt?}`
- The input is the 256-bit token read from the QR **or** the typed ticket code (case-insensitive).
- `name` and `studentNumber` for VALID and ALREADY_USED; `firstUsedAt` for ALREADY_USED.
- INVALID for unknown token, void ticket, or a ticket of another event / club (FR27).
