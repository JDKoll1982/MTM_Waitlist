# TablesReady Public API — Behaviour Study and Field Test Report

> **Date:** 2026-12-11 · **Author:** Copilot (live probing against `api.tablesready.com`)
> **Scope:** Read the vendor's published API documentation, locate the real API host, and exercise every
> documented method against a live tenant with a supplied API key. Everything below is **observed
> behaviour**, not a restatement of the vendor docs; where the two disagree, both are given.
> **Credential handling:** the API key used for the tests is **not** reproduced in this file and must never
> be committed. It was supplied out of band and is per-restaurant.

---

## 1. Purpose and verdict

The API is small and functional — six endpoints covering create/update/cancel for walk-ins and reservations.
There is **no read API at all**. It is usable for a one-way push integration, but it has several behaviours a
caller must code around, and four defects that can silently corrupt or leak data:

| # | Verdict item | Severity | Confirmed |
|---|---|---|---|
| D1 | Database errors return **HTTP 201** while reporting `success:false`, and leak the full SQL statement, bound parameters and tenant UUID | High (information disclosure) | Yes |
| D2 | ISO-8601 `Z` and numeric UTC offsets are **ignored**; the wall-clock value is always read as restaurant-local time | High (silent wrong bookings) | Yes |
| D3 | `id` is **not unique** — re-posting the same `id` creates a second party, and update/delete then only reach the newest one | High (lost updates) | Yes |
| D4 | `DELETE` is a soft cancel that is repeatable, and `PUT` still edits a cancelled party | Medium (no state guard) | Yes |
| D5 | Name longer than 200 characters is **truncated silently**, and a missing name is accepted even though the docs mark it required | Medium | Yes |
| D6 | Any path or verb outside the six routes answers with a **302 redirect to the web app**, not a JSON 404/405 | Low | Yes |
| D7 | Unsupported `Content-Type: text/plain` leaks a raw JavaScript `TypeError` string | Low | Yes |
| D8 | Rejecting a same-day booking in the past quotes only a clock time ("must be after 6:50 pm"), never a date | Low | Yes |

**Recommendation:** acceptable for a push integration if the caller (a) treats HTTP 201 with `success:false`
as failure, (b) sends reservation datetimes already converted to the restaurant's local wall clock with no
zone suffix, (c) never reuses an `id`, and (d) keeps its own record of `_id` for updates. Not suitable as a
source of truth — the vendor itself points to webhooks for data flowing *out*.

---

## 2. Where the API actually lives

Published docs: `https://support.tablesready.com/article/13-api-documentation`.

| Host | Behaviour |
|---|---|
| `https://host.tablesready.com/` | The customer web app (Angular/Ionic SPA). **Every** path returns the same shell HTML with HTTP 200 — `/api`, `/swagger`, `/openapi.json`, `/api/health` all answer with HTML. Deep links live under `/manager/`. |
| `https://api.tablesready.com/public/...` | The real API. Anonymous requests are answered here. |
| `https://api.tablesready.com/v.1/...` | The web app's own internal API, requires a session Bearer token. An API key is rejected (`401 Unauthorized`), so the key does **not** grant manager-level access. |
| `https://host.tablesready.com/public/walk-in` | Not an API route — returns the SPA HTML. Unlike the app's `/v.1` calls, the public API is **not** same-origin. |

Because the SPA answers 200 for unknown paths, a wrong base URL looks like success. Verify the response body is
JSON before assuming a route exists.

Infrastructure observed on responses: Cloudflare in front, `via: heroku-router`, an
`heroku-session-affinity` cookie (ignorable), an `ETag`, and a Content-Security-Policy header on API replies.

---

## 3. Authentication

```text
appkey: <per-restaurant API key>
```

| Behaviour | Result |
|---|---|
| Header name case | Case-insensitive — `appkey`, `AppKey`, `APPKEY` all work |
| `x-api-key: <key>` | Rejected |
| `Authorization: Bearer <key>` | Rejected (401 on `/v.1`, 400 on `/public`) |
| `?appkey=<key>` query parameter | Rejected |
| Missing or wrong key | `400 {"success":false,"error":"Restaurant not found."}` |

The failure message is identical for a missing key and a wrong key, and reads as a data error rather than an
auth error. A caller must treat any `Restaurant not found.` as "check the key".

The key is scoped to one restaurant; successful responses carry the tenant UUID in the `restaurant` field
(value withheld here). Rotating or disabling the key happens in the web app (Settings → Integrations), not
through the API.

CORS is wide open (`Access-Control-Allow-Origin: *`, allowing the `appkey` header); `OPTIONS` returns 204.

---

## 4. Endpoint reference (as observed)

Only these six routes exist. Everything else 30x-redirects.

| Method | Path | Purpose |
|---|---|---|
| POST | `/public/walk-in` | Create a walk-in |
| PUT | `/public/walk-in/:id` | Update a walk-in |
| DELETE | `/public/walk-in/:id` | Cancel a walk-in |
| POST | `/public/reservations` | Create a reservation |
| PUT | `/public/reservations/:id` | Update a reservation |
| DELETE | `/public/reservations/:id` | Cancel a reservation |

`:id` accepts **either** the caller-supplied `id` (`publicId` in responses) **or** the internal `_id` UUID.
An `_id` is the only way to reach a specific record when a `publicId` is duplicated (see §6.3).

### 4.1 Accepted body fields

Bodies are parsed as JSON when `Content-Type: application/json` and are **also** accepted as
`application/x-www-form-urlencoded` (`name=Form&id=...` worked). `text/plain` is not supported and leaks an
internal error (§8).

| Field | Walk-in | Reservation | Notes |
|---|---|---|---|
| `name` | yes | yes | Documented required — **not enforced**; missing yields `""`; truncated to 200 characters |
| `size` | yes | yes | Coerced from numeric strings; `0` and negative values accepted |
| `phone` | yes | yes | Must pass real-number validation (see §6.5) |
| `note` | yes | yes | 2,000 characters stored verbatim |
| `id` | yes | yes | Caller key, max 255 chars, stored as `publicId`; **not unique** |
| `quoted_time` | yes | **no** | Walk-in only, **minutes** added to check-in time |
| `datetime` | accepted but **ignored** | yes | Walk-ins silently discard it — a trap when the two POST paths are swapped |
| `end_date` | **no** (`"end_date" is not allowed`) | yes | Sets `duration` |

Unknown fields are rejected rather than ignored:

```text
400 {"success":false,"error":"\"bogusField\" is not allowed"}
```

`PUT` has the same strictness, additionally rejecting `id` (`"id" is not allowed`) and an empty body
(`"value" must have at least 1 key`). A reservation `PUT` always requires `datetime`, so `end_date` cannot be
changed on its own.

---

## 5. Response shape

Success:

```json
{
  "success": true,
  "party": { "...": "..." }
}
```

The `party` object carries far more than the vendor's example. Every field observed:

| Field | Type | Observed meaning |
|---|---|---|
| `_id` | UUID | Internal identifier; also accepted by `PUT`/`DELETE` in place of `publicId` |
| `publicId` | string | The caller's `id`, echoed back; `""` when none was supplied |
| `name` | string | Party name, max 200 |
| `size` | number | Party size, unvalidated range |
| `phone` | string | `""` when absent |
| `note` | string | Free text |
| `type` | string | `walk-in` or `reservation`, set by the endpoint |
| `created_time` | epoch ms | Creation instant |
| `checkin_time` | epoch ms \| null | Walk-in: equal to `created_time`; reservation: `null` |
| `quoted_time` | epoch ms | Walk-in: check-in + quoted minutes; reservation: the booking instant |
| `quoted_time_original` | null | Never populated by the API |
| `duration` | ms | Reservation only: `end_date − datetime`; `0` when no `end_date` |
| `seated_time`, `confirmed_time`, `canceled_time` | epoch ms \| null | Lifecycle stamps; `canceled_time` is set by `DELETE` |
| `completedAt` | number | `0` for API-created parties |
| `waitlistId` | 8-char code | **Per-party** short code (differs on every party) — not a shared waitlist identifier |
| `restaurant` | UUID | Tenant identifier |
| `loyalty_count` | number | `0`; not settable |
| `source` | number | `3` for API-created parties |
| `messagingProvider` | string | `telnyx` on this tenant |
| `squareData`, `squareCustomerId`, `stripeData`, `customFields`, `inbounds`, `notifications`, `services`, `resources` | object/array/null | Empty or `null`; not settable through the API |

Responses are **snake_case** even though the underlying PostgreSQL columns are camelCase (`quotedTime`,
`checkinTime`), visible only in the leaked error text (§8).

Status codes: `201` create, `200` update/cancel, `400` validation or auth failure. No `401`, `403`, `404`,
`409` or `429` was ever observed.

---

## 6. Behaviour worth knowing before integrating

### 6.1 Cancelling is a soft delete

`DELETE` sets `canceled_time` and returns the party. Calling it again returns `200` with the same party — no
error, no change. `DELETE` on an unknown identifier returns
`400 {"success":false,"error":"Unable to find party"}`.

The walk-in and reservation delete routes are type-scoped: a party created as a reservation answers
`Unable to find party` on `/public/walk-in/:id` and vice versa. A mixed integration must remember which
endpoint created which record.

### 6.2 A cancelled party can still be edited

After a successful `DELETE`, a `PUT` to the same id returned `200` and changed the name and note of the
cancelled record. Nothing in the API prevents editing a cancelled party.

### 6.3 `id` is not a unique key

Two `POST`s with the same `id` produced **two parties**, both with the same `publicId`:

```text
POST {"id":"copilot-dup","name":"Dup A"}  -> 201, _id f033035d…
POST {"id":"copilot-dup","name":"Dup B"}  -> 201, _id 1fde883e…
PUT  /public/walk-in/copilot-dup          -> 200, updated _id 1fde883e… (the newer one)
```

`PUT` and `DELETE` by `publicId` consistently resolve to the **most recent** party with that value; the older
duplicate becomes unreachable by `publicId` and needs its `_id`. There is no upsert: re-posting an identifier
is not an update.

### 6.4 Empty payloads are accepted

`POST /public/walk-in` with an empty body (or `{}`) returns `201` and creates a party with `name: ""` and
`publicId: ""`. Because `publicId` is empty, that party cannot afterwards be addressed through the documented
route at all. Any caller validating input before sending will avoid this; the API will not.

### 6.5 Phone validation is real

Numbers are checked as real, dialable numbers, not as a length pattern:

| Input | Result |
|---|---|
| `+15550000001` | `400 "phone" must be a valid phone` |
| `abc` | `400 "phone" must be a valid phone` |
| `1111…` (300 digits) | `400 "phone" must be a valid phone` |
| `+18558987243` (the vendor's own doc example) | accepted |

Because `messagingProvider` is configured on the tenant, supplying a phone number on a live tenant may
trigger real text messaging. Use a number you control, or none, when testing.

### 6.6 Field limits

| Field | Limit | Behaviour at the limit |
|---|---|---|
| `name` | 200 chars | Silently truncated |
| `id` / `publicId` | 255 chars | 256 chars returns a leaked database error with HTTP 201 |
| `note` | ≥ 2,000 chars | Stored verbatim at 2,000 |
| `size` | int32 | `2.7` and `2147483648` return leaked database errors with HTTP 201 |

Unicode (accented, CJK, emoji) is stored and returned intact.

### 6.7 No read, no bulk, no pagination

Every `GET` under `/public/*` redirects to the web app. There is no list, detail-read, status-lookup or bulk
endpoint; a caller must keep its own mirror if it needs to know what is on the waitlist. The vendor's
counterpart for reading data back is webhooks configured in the web app (§9).

### 6.8 Load and latency characteristics

Twenty-five consecutive `DELETE`s completed in 2.6 s (about 105 ms each) with no throttling, and five
`POST`s ran 109–119 ms. No rate-limit headers appeared on any response. This is a smoke observation, not a
rate-limit test; the vendor does not document a limit.

---

## 7. Dates and time zones — the biggest trap

The tenant used for testing runs on **America/Chicago** (UTC−6 in December). All epoch values in responses
are true UTC milliseconds.

| Input sent to `POST /public/reservations` | Stored `quoted_time` (UTC) | Conclusion |
|---|---|---|
| `2027-01-15 18:30` | `2027-01-16 00:30Z` | Wall clock read as restaurant-local — correct |
| `2027-01-15T18:30:00Z` | `2027-01-16 00:30Z` | **`Z` ignored** — same instant as the naive form |
| `2027-01-15T18:30:00-05:00` | `2027-01-16 00:30Z` | **Offset ignored** — `-05:00` had no effect |
| `2027-01-15 18:30:45` | `2027-01-16 00:30Z` | Seconds accepted, truncated |
| `2027-01-15` | `2027-01-15 06:00Z` | Date-only accepted as local midnight |
| `2027-13-45 99:99` | — | `400 Not valid date format for datetime. The format should be "YYYY-MM-DD HH:mm" format` |

So the rule is: **take the wall-clock components and discard any zone information.** An integration that
sends a UTC timestamp with `Z` will book the wrong hour, silently, and receive a success response.

Same-day bookings have a **30-minute minimum lead time**. At 18:20 local the threshold was 18:50:

| Local time requested (today) | Result |
|---|---|
| 12:00, 18:25, 18:40, 18:45, 18:50 | `400 Date and time must be after 6:50 pm` |
| 18:51, 18:55, 19:00, 23:00 | accepted |
| Tomorrow 00:05, tomorrow 09:00 | accepted |

The boundary is exclusive (18:50 fails exactly at the threshold). The message quotes only a clock time, so a
caller booking a past date sees "after 6:50 pm" with no date attached.

Walk-in timing is simpler: `quoted_time` is **minutes from now**, not a timestamp. Omitted, `null` or `0`
falls back to the tenant's default (15 minutes here), and the response turns it into an absolute epoch value.

---

## 8. Defects and leaked internals

The following are reproduced verbatim only where the wording carries no secret; the full payload contained
the tenant UUID and is deliberately abbreviated.

**D1 — errors reported as success, with SQL (breaking).** Sending a 256-character `id` (or `size: 2.7`, or
`size: 2147483648`) returns **HTTP 201** with a body of the form:

```text
{"success":false,"error":{"query":"INSERT INTO \"party\"(\"id\", \"mongoId\", \"restaurantId\", …) VALUES (…)",
 "parameters":["826b36fc-…","bf95bc24-…",3,"Long Id",…],
 "driverError":{"code":"22001","file":"varchar.c","routine":"varchar", …}}}
```

Three things follow: a caller that checks only the HTTP status records a failure as a success; the statement
and its bound parameters are exposed (revealing the PostgreSQL schema, table `party`, camelCase columns and
the tenant UUID); and the underlying engine and column types are disclosed. Codes seen: `22001` (value too
long) and `22003` (numeric out of range).

**D2 — zone information ignored.** See §7. This is a correctness defect, not a style issue.

**D3/D4 — identity and lifecycle.** See §6.1–6.3.

**D5 — silent truncation.** A 600-character name was stored as exactly 200 characters with a 201.

**D6 — unknown routes redirect.** `POST /public/foo`, `PATCH /public/walk-in/:id` and `DELETE /public/walk-in/`
all answer `302 Found → https://host.tablesready.com/`. A mistyped path or verb therefore looks like a
redirect rather than an error, and shows up in some clients as HTML content.

**D7 — `text/plain` leaks a JavaScript error.** Posting JSON with `Content-Type: text/plain` returns
`400 {"success":false,"error":"Cannot destructure property 'id' of 'validatedData' as it is undefined."}` — the
body parser failed before validation and the raw runtime message reached the client.

**D8 — misleading lead-time message.** See §7.

---

## 9. Not covered by this study

| Area | Status |
|---|---|
| Webhooks (`support.tablesready.com/article/86-webhooks`) | Not exercised; configured in the web app, not the API. This is the only documented way to get party data *out*. |
| SMS delivery | Not verified. Phone-bearing parties were created with the vendor's own example number; delivery cannot be confirmed from the API. |
| Other tenants / multi-location keys | Only one tenant was tested; regional defaults (quoted time, timezone, messaging provider) are tenant settings. |
| Manager/internal API (`/v.1/*`) | Confirmed to reject the API key; not explored further, by choice. |
| Rate limiting | Only a 25-request burst was measured; no limit observed. |
| Key rotation, API enable/disable, per-key scopes | Not reachable through the API. |

---

## 10. Integration checklist

1. Resolve the API host as `https://api.tablesready.com`; never the web app host, and never infer success
   from an HTTP 200 HTML body.
2. Send `appkey` (header, exact spelling not required) on every call; treat `Restaurant not found.` as an
   auth problem.
3. Convert reservation datetimes to the **restaurant's local wall clock** and send `YYYY-MM-DD HH:mm` with no
   zone suffix. Reject or refuse to send anything with `Z` or an offset.
4. Never reuse an `id`. Store the returned `_id` alongside your own key and use `_id` for every later
   update/cancel, so a duplicate cannot strand a record.
5. Treat the response as authoritative only when the HTTP status is 2xx **and** `success` is `true`.
6. Send only documented fields; unknown fields are rejected, and `datetime` on `/public/walk-in` is accepted
   and ignored.
7. Keep `name` ≤ 200 chars and `id` ≤ 255 chars, and validate them locally — the API will truncate or fail
   unhelpfully.
8. Expect `DELETE` to mean *cancel*; assume the record persists and may still be editable.
9. Budget for a 30-minute lead time on same-day bookings and surface the vendor's message to operators.
10. Keep the key server-side, even though CORS would allow it in a browser.

---

## 11. Test log (condensed)

Every call below was made against the live tenant between 2026-12-12T00:17Z and 00:35Z.

| # | Call | Result |
|---|---|---|
| 1 | `POST /public/walk-in` no key | 400 `Restaurant not found.` |
| 2 | `POST /public/walk-in` bad key | 400 `Restaurant not found.` |
| 3 | `POST /public/walk-in` `{"name":…,"id":…}` | 201, full party; `source:3`, `waitlistId` unique |
| 4 | `PUT /public/walk-in/:id` partial | 200, only supplied fields changed |
| 5 | `DELETE /public/walk-in/:id` | 200, `canceled_time` set, party returned |
| 6 | `DELETE` again | 200, identical response (idempotent) |
| 7 | `PUT` after `DELETE` | 200, applied to the cancelled party |
| 8 | `POST` with no name | 201, `name: ""` |
| 9 | `POST` twice with same `id` | 201 twice; `PUT`/`DELETE` hit the newer record |
| 10 | `DELETE` by `_id` | 200 — undocumented but works |
| 11 | `POST /public/reservations` no `datetime` | 400 `"datetime" is required` |
| 12 | `POST` reservation, `+15550000001` | 400 `"phone" must be a valid phone` |
| 13 | `POST` reservation, `+18558987243`, 18:30–20:30 | 201, `duration: 7200000` |
| 14 | `POST` reservation, `Z` / `-05:00` forms | 201, same instant as naive local — zone ignored |
| 15 | `POST` reservation, invalid datetime | 400 format message |
| 16 | `POST` reservation, date-only | 201, local midnight |
| 17 | `PUT` reservation, `datetime` only | 200, `duration` preserved |
| 18 | `PUT` reservation, `end_date` only | 400 `datetime is required.` |
| 19 | `PUT` reservation, `datetime` + `end_date` | 200, `duration` recomputed |
| 20 | `PUT` reservation, `end_date` before start | 400 |
| 21 | Same-day bookings 12:00…18:50 vs 18:51/19:00/23:00 | 400 vs 201 — 30-minute lead time |
| 22 | Reservation in 2020 | 400 `must be after 6:50 pm` |
| 23 | `quoted_time` 0/5/15/45/90 (walk-in) | deltas 15/5/15/45/90 min; 0 → tenant default |
| 24 | `size` 0, −2, `"4"`, 1e9 | accepted |
| 25 | `size` 2.7, 2147483648; `id` 256 chars | 201 + leaked SQL (codes 22001/22003) |
| 26 | `name` 600 chars; `note` 2,000; emoji/CJK | truncated to 200; stored; preserved |
| 27 | Unknown field (all three endpoints) | 400 `"x" is not allowed` |
| 28 | `end_date` on walk-in | 400 `"end_date" is not allowed` |
| 29 | `datetime` on walk-in | 201, accepted and ignored |
| 30 | `quoted_time` on reservation | 400 `"quoted_time" is not allowed` |
| 31 | `PUT` with `id`, `PUT` `{}` | 400 `"id" is not allowed`; 400 `"value" must have at least 1 key` |
| 32 | Empty body `POST` | 201, empty name and empty `publicId` |
| 33 | `AppKey` / `APPKEY` headers | 201 — header name is case-insensitive |
| 34 | `x-api-key`, `?appkey=`, `Bearer` | rejected |
| 35 | Form-urlencoded body | 201 — accepted alongside JSON |
| 36 | `text/plain` body | 400 with raw JavaScript `TypeError` |
| 37 | `GET /public/*`, `POST /public/foo`, `PATCH` | 302 to the web app, no JSON error |
| 38 | `GET /v.1/parties` with the key (Bearer and header) | 401 Unauthorized — no internal access |
| 39 | 25 rapid `DELETE`s | 25 × 200 in 2.6 s, no throttling |
| 40 | `POST` latency, 5 samples | 109–119 ms |

**Clean-up.** Every party created during testing was cancelled, and a final sweep confirmed no party
returned without a `canceled_time`. One party remains that the API cannot address: an early `POST {}` probe
created a record with `publicId: ""` before the empty-payload behaviour was known, and the documented route
has no way to name it. See the action list in the chat reply.
