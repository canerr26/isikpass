# IşıkPass – API contract used by the Web Client (for Person A / C)

Paths follow SDD Section 4. This file fixes the **response shapes** the student pages and the gate page expect.
The backend in `src/IsikPass.Api` implements it; the API tests in `tests/IsikPass.Api.Tests/Api` show each call in use.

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
| `POST /auth/login` | `{email, password}` | `{role, startPage}` + cookie. `startPage`: `"events.html"` (Student), `"gate.html"` (EventManager), `"admin.html"` (Administrator). 401 on wrong credentials |
| `POST /auth/logout` | – | 204 |
| `GET /auth/me` | – | `{userId, fullName, email, role, clubId}` or 401 |

## Events
`GET /clubs` → `[{clubId, name}]`

`GET /events?q=&clubId=&minPrice=&maxPrice=&from=&to=&page=` → paged list
```json
{ "items": [ { "eventId": 1, "title": "...", "clubId": 1, "clubName": "...", "startDateTime": "...",
               "location": "...", "price": 150, "remainingSeats": 37, "registrationOpen": true, "status": "Published",
               "imageUrl": "/api/events/1/image?v=3f2a…" | null } ],
  "page": 1, "pageSize": 20, "totalCount": 4 }
```
- `minPrice` was added to the SDD's list: the "Paid" filter sends `minPrice=1`, "Free" sends `maxPrice=0`. `from` / `to` are `yyyy-mm-dd`.
- `registrationOpen` = Published, deadline not passed, event not started.

`GET /events/{id}` → the list item plus
`description, capacity, registrationDeadline, paymentWindowHours, myRegistration: {registrationId, status} | null`
(`myRegistration` = the caller's active registration, i.e. not Cancelled/Expired.)

`GET /events/{id}/image` → the event's photo (JPG, PNG or WebP). The `v` in `imageUrl` changes with every new photo,
so the response is cached for a year. 404 when there is no photo; drafts only for their own club.

`PUT /manage/events/{id}/image` (EventManager) **multipart/form-data** `image` (JPG, PNG or WebP ≤ 5 MB; the type is read
from the file's bytes, SVG is refused) → `{imageUrl}`; 400 with `errors.image`; 404 for another club's event.
`DELETE /manage/events/{id}/image` → 204.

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
`{registrationId, eventId, eventTitle, clubName, amount, paymentInstructions, paymentCode, paymentDeadline, paymentMethod, status, rejectionNote, receiptCheck}`

`PUT /registrations/{id}/payment-method` `{method: "BankTransfer" | "Cash"}` → 204

`POST /registrations/{id}/payment` **multipart/form-data**: `payerName`, `referenceNo`, `paymentDate` (`yyyy-mm-dd`), `receipt` (optional file, PDF/JPG/PNG ≤ 5 MB)
→ `201 {paymentId, receiptCheck}`; 400 with `errors`; 409 if expired / not Pending Payment.

`receiptCheck` says whether the payment code (e.g. `IP-2026-00012`) appears in the uploaded receipt:
`CodeFound`, `CodeNotFound`, `Unreadable`, or `null` when no receipt was sent. Spaces, dashes and case are ignored, and
the letter O counts as zero. PDFs are read directly; JPG/PNG need the Tesseract OCR program (`IsikPass:OcrCommand`,
default `tesseract`), otherwise they are `Unreadable`. It is a hint for the manager, never an automatic approval:
a receipt can be edited, so the money is still checked on the bank statement.

The manager's list `GET /manage/payments?status=` returns the same `receiptCheck` on every item.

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

## Reviews
`GET /events/{id}/reviews` (any signed-in user) →
```json
{ "averageRating": 4.5, "count": 2, "canReview": true,
  "mine": { "reviewId": 2, "rating": 4, "comment": "...", "author": "Ayşe D.", "createdAt": "...", "updatedAt": null, "isMine": true } | null,
  "items": [ /* same shape, the caller's own review first, then newest; at most 50 */ ] }
```
- `averageRating` is `null` when there are no reviews. `author` is the first name and last initial.
- `canReview`: the caller has a Confirmed registration and the event has started.

`PUT /events/{id}/reviews/mine` (Student) `{rating: 1-5, comment?: string ≤ 1000}` → 204. Creates or replaces the review;
400 with `errors`; 409 if the student did not take part or the event has not started.

`DELETE /events/{id}/reviews/mine` (Student) → 204; 404 if there is none.

## Administration (Administrator only)
| Call | Request | Response |
|---|---|---|
| `GET /admin/stats` | – | `{students, managers, clubs, upcomingEvents, draftEvents, activeRegistrations, paymentsToReview, ticketsUsed, reviews}` |
| `GET /admin/users?q=&role=&page=` | – | paged `{items: [{userId, fullName, email, role, clubId, clubName, studentNumber, department, createdAt}], page, pageSize, totalCount}` |
| `POST /admin/users` | `{fullName, email, password, role: "EventManager" \| "Administrator", clubId?}` | `201 {userId}`; 400; 409 if the e-mail exists |
| `PUT /admin/users/{id}/role` | `{role, clubId?}` | 204; signs the user out everywhere; 409 for your own account |
| `GET /admin/clubs` | – | `[{clubId, name, description, managers, events}]` |
| `POST /admin/clubs` / `PUT /admin/clubs/{id}` | `{name, description?}` | `201 {clubId}` / 204; 409 if the name exists |
| `GET /admin/events?status=` | – | every club's events, newest first |
| `POST /admin/events/{id}/cancel` | – | 204; same rules as a manager cancelling |
| `GET /admin/reviews` | – | latest 100 `[{reviewId, eventId, eventTitle, clubName, author, email, rating, comment, createdAt}]` |
| `DELETE /admin/reviews/{id}` | – | 204 (moderation) |
