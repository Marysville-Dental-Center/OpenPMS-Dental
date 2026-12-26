# Clearinghouse follow-ups through the OpenPMS API (CH-MAIL, CH-PAYERS, CH-INTERVENE, API-EVENTS, CH-270, CH-ATTACH, CH-RETRY)

Status (2026-12-10): **design decided**: the owner answered section 11 on 2026-12-10, the recommended option each time
([owner-questions.md](../decisions/owner-questions.md#clearinghouse-follow-ups-2026-12-10)): CH-RETRY waited, and the others were built; all seven are built now.
The owner scheduled CH-RETRY on 2026-12-12 ("Do ... retrying a failed claim delivery from Claims to Send (CH-RETRY)"); built 2026-12-12
([port note](../port-notes/CH-RETRY.md)), with section 10's refinement for the API's `MayBeWithPayer` (section 12, question 1, answered).
CH-MAIL built 2026-12-10 ([port note](../port-notes/CH-MAIL.md)); CH-PAYERS built 2026-12-10 ([port note](../port-notes/CH-PAYERS.md)); CH-INTERVENE built 2026-12-10 ([port note](../port-notes/CH-INTERVENE.md)); API-EVENTS built 2026-12-10 ([port note](../port-notes/API-EVENTS.md)); CH-270 built 2026-12-10 ([port note](../port-notes/CH-270.md)); CH-ATTACH built 2026-12-10 ([port note](../port-notes/CH-ATTACH.md)). The owner, 2026-12-10: "Finish clearinghouse follow-ups". It follows
[CH-API](clearinghouse-openpms-api.md) (claims, reports and eligibility through the API) and [HELD-CLAIMS](held-claims.md) (held claims, Send
by Fax), and takes the five items their "Not in this package" sections and the [roadmap](../roadmap.md) left. The questions of section 11
went to the owner before any package was built; the package that changes an Open Dental window (CH-ATTACH) waited for the owner's approval (gallery
G-CH-ATTACH, approved 2026-12-10).

The API's text is the specification OpenPMS-Dental-API `a42e536` (`openapi/clearinghouse.yaml`, `openapi/system.yaml`), the commit the
program is already pinned to: every operation below has been in it since `x-since` 1.0, so no package moves the pin; each adds its
operations to `tools/api-client/operations.txt` and regenerates the client. What the API's service serves is OpenPMS-Dental-API-Service
`8ac7f5d` (its README's status table and `crates/api/src/routes`).

## Contents

1. [The packages](#1-the-packages)
2. [What the API serves today](#2-what-the-api-serves-today)
3. [Where it lives](#3-where-it-lives)
4. [CH-MAIL: the mailings to print, in Claims to Send](#4-ch-mail-the-mailings-to-print-in-claims-to-send)
5. [CH-PAYERS: the payers' settings and payers the practice adds](#5-ch-payers-the-payers-settings-and-payers-the-practice-adds)
6. [CH-INTERVENE: a payer's site needs a person](#6-ch-intervene-a-payers-site-needs-a-person)
7. [API-EVENTS: the API's event stream, in place of the report timer and Refresh](#7-api-events-the-apis-event-stream-in-place-of-the-report-timer-and-refresh)
8. [CH-270: the program's 270 in 5010](#8-ch-270-the-programs-270-in-5010)
9. [CH-ATTACH: claim attachments](#9-ch-attach-claim-attachments)
10. [CH-RETRY: retrying a failed delivery](#10-ch-retry-retrying-a-failed-delivery)
11. [Questions for the owner](#11-questions-for-the-owner)
12. [Questions to the API side](#12-questions-to-the-api-side)

## 1. The packages

In the proposed order: by value (claims that cannot go out without a person first), then by dependency. Each is one track; the ones that
regenerate the API client (all but CH-270) run one at a time (CLAUDE.md, "Parallel tracks"); CH-270 can run beside any of them.

| # | Package | Roadmap item | What staff get | The API's service |
|---|---|---|---|---|
| 1 | **CH-MAIL** | 3, mailings | Claims to the payers reached by mail printed, marked mailed or cancelled, in the window that holds the held claims | Built |
| 2 | **CH-PAYERS** | 2 | Each payer's claims fax number, mailing address, channel order, tax ID and notes; payers the practice adds | Built |
| 3 | **CH-INTERVENE** | 3, interventions | A payer's site that needs a person (a code, terms to accept) answered from the Workflow window's alert | Built |
| 4 | **API-EVENTS** | 5, events | Reports imported and windows refreshed as the API's events come, one stream every area can use | Built |
| 5 | **CH-270** | 5, the 270 | Eligibility asked in 5010 through the API | Takes 4010 and 5010 |
| 6 | **CH-ATTACH** | 4 | The claim window's images sent with the claim through the API; the payer's required attachments as warnings | Built |
| 7 | **CH-RETRY** | 1 | **Retry** of a failed delivery, after the owner says staff trust the failure reasons (scheduled 2026-12-12; built) | `MayBeWithPayer` specified (36a5866, agreed with the service); the retry its own session builds |

Why this order: a claim to a payer reached only by mail waits in the API's mailings and nobody can print it from the program today; a
payer outside the electronic channel has no fax channel until the practice sets its claims fax number (CH-PAYERS); a payer's site waiting
on a person stops eligibility and claims to that payer. API-EVENTS comes after the three windows it refreshes, so it wires them at once.
CH-RETRY comes last by the roadmap's condition and because the service has not built `retryClearinghouseDelivery`.

## 2. What the API serves today

| Operation | Permission (`x-permission`) | Service | Package |
|---|---|---|---|
| `listClearinghouseDeliveries`, `sendClearinghouseDelivery` | ClaimSend (list: or ClaimView) | Built (the program uses them, HELD-CLAIMS) | - |
| `getClearinghouseDelivery` | ClaimSend, ClaimView | Built | CH-RETRY |
| `retryClearinghouseDelivery` | ClaimSend | **Not built** in `8ac7f5d`; `MayBeWithPayer` on a failed part and the delivery agreed with the service 2026-12-12 (specification 36a5866) | CH-RETRY |
| `listClearinghousePayers`, `getClearinghousePayer`, `updateClearinghousePayer` | list, get: ClaimSend, ClaimView, InsuranceVerification; update: CarrierEdit | Built (the program uses them for `ElectronicClaims`) | CH-PAYERS |
| `createClearinghousePayer` | CarrierEdit | Built (`IsPracticeAdded`) | CH-PAYERS |
| `getClearinghousePayerAttachmentRequirements` | ClaimSend, ClaimView | Built (the program uses it for Send Claims' warnings; requirements are practice-kept data, empty until added) | CH-ATTACH |
| `listClearinghouseMailings`, `printClearinghouseMailings`, `getClearinghouseMailing`, `getClearinghouseMailingDocument`, `markClearinghouseMailingPrinted`, `markClearinghouseMailingMailed`, `cancelClearinghouseMailing` | ClaimSend | Built (packets drawn on the practice's claim form, labels, the audit of each print) | CH-MAIL |
| `listClearinghouseInterventions`, `getClearinghouseIntervention`, `respondClearinghouseIntervention` | ClaimSend | Built (the `NeedsPerson` alert's `Resource` names the intervention) | CH-INTERVENE |
| `listClearinghouseAttachments`, `createClearinghouseAttachment`, `getClearinghouseAttachment`, `updateClearinghouseAttachment`, `deleteClearinghouseAttachment`, `addClearinghouseAttachmentImage`, `getClearinghouseAttachmentImage`, `deleteClearinghouseAttachmentImage`, `submitClearinghouseAttachment` | ClaimSend (reads: or ClaimView) | **Not built.** Instead the service reads the images attached in the claim window (`claimattach`) for a claim whose 837 says they go with it (`PWK02` `EL` or `FT`), prints them in a mailed claim's packet or a faxed claim's own mailing, and fails a claim whose images are bound for a payer's site (it does not hand them to its site worker yet) | CH-ATTACH (not used, section 9) |
| `streamEvents`, `listEventTypes` | none (each event checked against the caller's permissions) | Built (resumable, `reset` past 7 days, 4 streams a session) | API-EVENTS |
| `listSubscriptions` ... `deleteSubscription` (webhooks) | ApiSubscription | Not built | Not used: a webhook posts to an endpoint on the practice network, a service's way; a workstation reads the stream |
| `requestClearinghouseEligibility` with a 5010 270 | InsuranceVerification, InsPlanEdit | Built (reads `004010X092` and `005010X279A1`, answers in the request's version) | CH-270 |

No permission is new: the API checks Open Dental's ClaimSend and CarrierEdit, and the program checks the same before each call (a click
without it says which permission is missing, U8).

## 3. Where it lives

By [ui-organization.md](ui-organization.md) (section 6.1's list):

- **Daily part, claims waiting on staff** (U1, U3, U12): one window, today's **Held Claims** (Insurance Claims' toolbar, after Get
  Reports), renamed **Claims to Send** and showing what waits on a person after Send E-Claims: held claims, mailings to print, failed
  deliveries (question 2). Not a second window beside it.
- **Daily part, a payer's site needs a person** (U1, U4, U12): the API raises a `NeedsPerson` workflow alert already, counted by **Workflow
  alerts (n)**; it is answered from that alert in the Manage module's **Workflow**, Alerts tab (question 3). No new count, window or menu.
  (ALERTS-ONE, [consistency-fixes.md](consistency-fixes.md) section 4: the alert is now in the Alerts window and counted in Alerts (n); its
  **Open** answers it.)
- **Setup part, payers** (U2, U9): **Setup > Family / Insurance > Clearinghouses > Payers** (HELD-CLAIMS), gaining **Add** and **Edit**.
  The API keeps the settings; the window is where they are changed.
- **Claim attachments** (U11, U12): Open Dental's claim window, Attachments tab, the one place a claim's images are attached; changed only
  for the API connection, with the owner's approval (question 5).
- **Visibility** (U8): as HELD-CLAIMS, everything is shown when this computer has an OpenPMS API address; when the API does not serve a
  part, the window says so when opened; a missing permission refuses on the click.
- No window opens on its own (U10); no Open Dental element moves (U11). Each built package adds its rows to section 4 of
  [ui-organization.md](ui-organization.md) and `entry-points.tsv`.

## 4. CH-MAIL: the mailings to print, in Claims to Send

**What staff see.** Insurance Claims' **Held Claims** button and window become **Claims to Send** (the button's tool tip today already says
"Claims Waiting for Staff to Send Them"). **Show** offers **Held** (default), **To mail** and **Failed**. Held and Failed are as today.
**To mail** lists `listClearinghouseMailings` (no `State`: waiting and printed, oldest first, page by page, at most 2000), with the
clinic's filter when clinics are on (`ClinicNum`, the clinic Insurance Claims shows):

| Column | From |
|---|---|
| Date | `DateTimeCreated` |
| Patient, Carrier | `PatNum`, `ClaimNum`: names from the practice database (the API sends numbers only) |
| Claim | `ClaimIdentifier` |
| Packet | `Contents` in words (claim form, images, cover letter), `Pages` |
| State | `Waiting` or `Printed` |

With **To mail** shown, the send buttons give way to:

- **Print** (the selected mailings, or every waiting one when none is selected): `printClearinghouseMailings?MailingNums=...&Labels=`, the
  labels chosen beside the button (**With each packet**, default; **On a label sheet**; **None**). The PDF opens in the program's PDF
  print preview (WebView2, as Imaging previews a PDF), served to it from memory, so no patient's packet is left on disk. When the preview
  closes the window asks "Did every packet print?"; **Yes** calls `markClearinghouseMailingPrinted` for each.
- **View** (one mailing): `getClearinghouseMailingDocument` (`Part` `Packet`) in the same preview, to reprint one.
- **Mark Mailed...** (selected): the date (today by default) and an optional tracking number (100 characters), then
  `markClearinghouseMailingMailed` for each. The program then records the claim as printed in its history, as Insurance Claims' Print does
  (an etrans `ClaimPrinted` through `Etranss.SetClaimSentOrPrinted`; the claim's status is already Sent since CH-API).
- **Cancel Mailing...** (one): a reason (255 characters; for example "Sent another way"), asked first, then `cancelClearinghouseMailing`.
- Double-click opens the claim, as for Held and Failed.

Keys: `opms-mail{MailingNum}-Printed`, `-Mailed`, `-Cancel` (a mailing is printed, mailed or cancelled once; a retry replays). Answers:
`409` (a cancelled mailing marked mailed, a mailed one cancelled) says so in the API's words and refreshes; others show the API's message.

**Client.** `ClearinghouseApiClient` gains `ListMailings`, `PrintMailings(nums,labels)` and `GetMailingDocument(num)` (both
`SendForMedia`, `application/pdf` only, the transport's size cap), `MarkMailingPrinted`, `MarkMailingMailed(num,date,tracking)`,
`CancelMailing(num,reason)`. The **To mail** view checks its seven operations in `/capabilities` (`CheckServed`); when they are not served
it says "The OpenPMS API does not offer the mailings to print that this version of Open PMS uses." and Held and Failed work as before. The
rows and keys are in `OpenPmsApiHeldClaims`, renamed `OpenPmsApiClaimsToSend`.

**Not stored.** The API keeps the mailings; the program keeps nothing but the etrans of a mailed claim, as for any printed claim.

**Tests** (`OpenPmsApiTests`, `FakeClearinghouseApi` gains mailings): the list page by page and by clinic, the print's query and the PDF
refused when it is not one, marked printed only after Yes, mailed with date and tracking, the claim's printed etrans (a recording seam, no
database), cancel with its reason, the `409`s, the keys replayed, the view not served. **Gallery:** Insurance Claims' toolbar and the
window (Held, To mail) before and after at 100% and 150% (the renamed button changes G-HELD-CLAIMS' and G-HELD-FAX's approved pictures; the
new ones name this package), the Mark Mailed and Cancel windows. **Docs:** the how-to's "Held claims" becomes "Claims to send" with
"Print the claims to mail"; port note; release notes.

## 5. CH-PAYERS: the payers' settings and payers the practice adds

**What staff see.** Clearinghouse Payers gains **Add** and **Edit** (and double-click); its grid is unchanged. **Edit Payer** is one
ordinary window per payer:

| Field | Sent as | Notes |
|---|---|---|
| Name | `Name` (create only) | Read only for a payer the API made (the update has no name) |
| Payer IDs | `PayerIds` | Editable only for a payer the practice added (`IsPracticeAdded`) |
| Carriers | `CarrierNums` | Picked from the practice's carriers (the program's carrier picker); the API assigns the rest by electronic ID |
| Claims fax number | `FaxNumber` | Typed as a 10-digit number and sent as E.164 (`+1` and the digits); a fax channel exists only with it |
| Claims mailing address | `Address` | **Use the carrier's address** (default, shows the first carrier's from Edit Carrier) or the address typed here; state two letters, ZIP 5 or 9 digits |
| Channel order | `ChannelOrder` | The offered channels with Up and Down; default electronic, fax, mail |
| Tax ID | `TaxId` | Nine digits; the API names the payer by it in a remittance it builds when the carriers have no TIN (Open Dental keeps `carrier.TIN` with no screen) |
| Notes | `Notes` | 1000 characters |
| Send claims automatically | `ElectronicClaims` | As HELD-CLAIMS: also the grid's check column |
| Channels | (read only) | Each channel, its state and `StateDetail` as the API wrote them |

`FaxRadiographs` is not shown: the specification marks it deprecated, and radiographs never go by fax (owner, 2026-11-28), whatever it
says. The roadmap's "radiographs by fax" item therefore needs nothing.

**Calls.** Edit: `getClearinghousePayer` (its ETag), then on OK `updateClearinghousePayer` with `If-Match` and only the changed fields
(`minProperties: 1`); `412` reloads and says someone changed the payer meanwhile. Add (question 4): `createClearinghousePayer` with an
`Idempotency-Key` made when the window opens (`opms-payer-{guid}`), so OK pressed again after a dropped connection replays; `409` and
`422` in the API's words. CarrierEdit first, as the API. The client gains `CreatePayer` and `UpdatePayer(num,eTag,changes)`, the latter
replacing `UpdatePayerElectronicClaims` (the check column sends `{"ElectronicClaims":...}` through it). Input bounds as the schema's
lengths, refused whole with a reason (CLAUDE.md, untrusted input applies to what the API returns too: names and details are shown as text).

**Tests:** the fields to and from the schema (the fax number's forms, the address choice, the order), only changed fields sent, `412`,
create replayed, `409`, a payer the API made with its IDs read only. **Gallery:** Clearinghouse Payers and Edit Payer (an electronic payer,
a practice-added fax and mail payer) at 100% and 150%. **Docs:** the how-to's payer section; port note; release notes.

## 6. CH-INTERVENE: a payer's site needs a person

**What staff see.** When the API's site worker needs a person (a one-time code it did not receive itself, terms to accept, a sign-in that
stopped working), the API raises a `NeedsPerson` workflow alert whose `Resource` is `/clearinghouse/interventions/{n}`; **Workflow alerts
(n)** counts it as today. In the Workflow window's **Alerts** tab (question 3) such an alert gets **Respond...**, beside Acknowledge and
Resolve, opening **Payer Site Needs a Person** (ALERTS-ONE moved both: the alert is in the Alerts window, counted in Alerts (n), and its
**Open** opens the window):

- the payer's name, the intervention's `Prompt` as the API wrote it (no patient data), how many pieces of work wait (`WaitingItems`) and
  when it expires;
- with `ExpectsResponse`, a box for the code (100 characters, masked, never logged or kept) and **Send**;
- **Done on the site** (`Done: true`) for a step a person did on the payer's site, and **Dismiss** (asks first: the work fails over to
  another channel or is tried later).

`getClearinghouseIntervention` on opening (an answered or expired one says so and closes); `respondClearinghouseIntervention` with exactly
one of `Response`, `Done`, `Dismiss`, key `opms-int{InterventionNum}`. `409` (answered, dismissed, expired, `not_waiting`) and `503` (the
worker cannot be reached; the intervention stays open) in the API's words. The alert resolves by itself when the work goes on. ClaimSend
first (the API's permission; Acknowledge and Resolve keep needing Workflow Setup). The logic is in a business class
(`OpenPmsApiInterventions`), the client gains the three operations, the window is WPF beside `FrmWorkflow`.

**Tests:** the alert recognised by its `Resource` only, each answer's body, the code never in the log or the recorded request's log line,
`409` and `503`, not served. **Gallery:** the Alerts tab with Respond, the window with and without a code box, at 100% and 150%. **Docs:**
the Workflow how-to's alerts section; port note.

## 7. API-EVENTS: the API's event stream, in place of the report timer and Refresh

Designed once for every area; this package wires the clearinghouse and the workflow alert count. The CRM's timers move onto it in a package
of their own through its existing seam (`ICrmRefreshTrigger`, [crm.md](crm.md) 11.8).

**The stream** (`Api/ApiEventStream`, business layer, no window):

- One per sign-in, opened after the API session when `/capabilities` lists `streamEvents`: `GET /api/v1/events` with the access token,
  `Types` the union of what is subscribed (families such as `clearinghouse.*`), no `ClinicNum` (each window filters by its clinic).
- The transport gains a streaming call (`ApiTransport.OpenEventStream`): the same TLS, certificate and token as every call, read line by
  line on a background thread with no overall time limit but a read timeout of 45 seconds (three keepalives missed means the connection is
  dead). Input is untrusted: a line over 64 KiB, an `id` that is not a number or a `data` that is not a `SystemEvent` ends the stream with
  a log line (the event's type and number only) and it reconnects.
- **Resuming:** the last `EventNum` is kept in memory and sent as `Last-Event-ID` on reconnect, so nothing is missed (the API keeps 7
  days). `event: reset` (older than that) tells every subscriber to read again what it shows.
- **Reconnecting** after 1, 2, 5, 10, 30, then every 60 seconds; a `401` goes through `ApiSession`'s refresh once, as every call does.
- **The session's idle rule** ([openpms-api-mode.md](openpms-api-mode.md) 3.5: nothing keeps an idle session alive): the stream is closed
  while the user is inactive past the limit the polls use (`Security.DateTimeLastActivity`, the API mode's rule) and reopened with
  `Last-Event-ID` at the next input; it also ends when its token expires and is reopened only while the user is active. Closed at log off,
  user switch and exit.
- **Subscribers** register a type pattern and a callback; events are delivered in order, coalesced per subscriber (a burst of ten
  `clearinghouse.delivery.updated` is one refresh), on the UI thread when the subscriber asks (`BeginInvoke`). An event names what changed;
  each subscriber reads it with its own call and permissions, as the specification says.
- **State** for subscribers: Connected, or Not connected with why; a window that relies on events shows nothing new for it (Refresh stays,
  below).

**What it replaces.**

| Today | With the stream connected | Stream not connected |
|---|---|---|
| The claim report timer (`ClaimReportReceiveInterval` on the computer named in `ClaimReportComputerName`) runs Get Reports for the API connection | On that computer, `clearinghouse.report.available` starts one retrieval for the API clearinghouse (one at a time, one more queued after it); one catch-up retrieval on every connect and `reset`; the timer skips the API clearinghouse | The timer runs it as today |
| Claims to Send reads on opening and Refresh | Also reads again on `clearinghouse.delivery.*` and `clearinghouse.mailing.*` while open | Opening and Refresh |
| Clearinghouse Payers: opening and Refresh | Also on `clearinghouse.payer.updated` | Opening and Refresh |
| **Workflow alerts (n)** read every "Check alerts every" interval | Also read at once on `workflow.alert.*` (a payer's site waiting on a person shows at once) | The interval, as today |

The timer stays for every other clearinghouse, and as the API connection's fallback; Get Reports in Insurance Claims and every Refresh
button stay (staff use them, and the stream can be down; U8: nothing appears or disappears). No setting: the stream is used whenever the
API serves it (an area switches with its release). No data kept.

**Tests** (`OpenPmsApiTests`; `FakeApiServer` gains an SSE endpoint): events parsed and dispatched by pattern, coalesced, resumed with
`Last-Event-ID`, `reset` to every subscriber, the bounds (a long line, bad JSON), the read timeout, reconnect and backoff on a
`TimeProvider`, closed while idle and reopened on input, the report retrieval started by one event and not overlapping, the catch-up on
connect, the timer skipping the API clearinghouse only while connected. No visual change, no gallery. **Docs:** [openpms-api-mode.md](openpms-api-mode.md)
3.6 and 3.7.1, [crm.md](crm.md) 11.8 (the seam's other half), the how-to's "Every day"; port note.

## 8. CH-270: the program's 270 in 5010

Status: **built** 2026-12-10 ([port note CH-270](../port-notes/CH-270.md)).

An X12 change in the program only; the API reads both versions and answers in the request's.

- `X270.GenerateMessageText` gains a 5010 writer for the **OpenPMS API connection** (`005010X279A1`): the 5010 interchange the 837 writes
  (`X837_5010`'s ISA with `^` and `00501`, moved into `X12Generator` as a new method beside `GetISA06`, so no signature changes), GS08 and
  ST03 `005010X279A1`, and each segment of the 4010 writer checked against the 5010 guide and changed where the guides differ (for
  example the eligibility date's qualifier in 2100C and 2100D, the dependent's identification), the batch number in GS06 as today (the
  late 271 is matched by it, CH-API section 4).
- Other connections keep the 4010 270 they accept today (Open Dental's behaviour, which this program cannot test against them).
- `X271` and `EB271` read a 5010 271 (the repetition separator, `ST03`); a gap found is fixed in the reader for every connection.
- `x270Controller` and the late-271 path are unchanged: they take the X12 as it is.

**Tests:** a golden 5010 270 (`GoldenOutputTests`, synthetic patients, subscriber and dependent requests) beside the unchanged 4010
golden; `X271` on a synthetic 5010 271 shaped as the API writes it; the connection's choice of writer. No visual change. **Docs:** CH-API
section 5's line on the 4010 270; port note.

## 9. CH-ATTACH: claim attachments

Status: **built** 2026-12-10; the requirement warnings the same day, once the service served them ([port note CH-ATTACH](../port-notes/CH-ATTACH.md)).

**What the API does already.** For a claim whose 837 has a `PWK` with `PWK02` `EL` (or `FT`), the service reads the images attached in the
claim window (`claimattach`, the A to Z folder's `EmailAttachments`), checks them as the batch arrives, puts them in a mailed claim's
packet or a faxed claim's own mailing (never faxed), and fails the claim, before any part goes, when a file is missing or cannot be printed
(a PDF or TIFF), or when the images are bound for a payer's site (not handed to its worker yet). The API's own attachment operations are
not built and, as recommended (question 5), not used: the claim window stays the one place a claim's images are attached.

**The gap.** The program writes a `PWK` only when the claim has an attachment ID (`X837_5010`, `pwk06`), which staff type for the
attachment services of other connections; with the API connection and images attached but no ID, no `PWK` is written and the images
never go.

**For the API connection only** (the claim's clearinghouse has `CommBridge` `OpenPmsApi`):

- The claim window's Attachments tab, its **NEA/Manual** part: the attachment ID is filled by the program (`OPMS` and the claim number,
  shown read only), so a claim with images, or with an attachment box ticked, writes its `PWK` (`PWK01` from the boxes and counts as today,
  `RB` with radiographs; `PWK02` `EL`, or `BM` when **Mail** is chosen: the practice mails them itself). A line under the group says "Images
  in this list go to the payer with the claim through the OpenPMS API (by mail when the claim is faxed)." The DentalXChange and EDS parts
  stay disabled, as for any connection without them.
- Attaching a PDF or TIFF says the API cannot print it and asks for an image instead (the service's rule; the payer's `AttachmentLimits`
  once requirements are served).
- **Insurance Claims' Warnings** column (Open Dental's validation before sending, where XConnect's findings go today) gains, for the API
  connection: images attached that the API cannot print; and, once the service serves `getClearinghousePayerAttachmentRequirements`, the
  report types the payer requires for the claim's codes and the claim lacks (one call per payer and code set in a validation). A warning
  never blocks the send.

No data kept; no permission beyond ClaimSend's existing checks. **Needs the service** for the requirements and for images to a payer's
site (its C3). **Tests:** the `PWK` for the API connection with and without images and boxes, the ID made, other connections unchanged
(golden 837s), the refusal of a PDF, the warnings with a fake requirements answer. **Gallery:** the claim window's Attachments tab with
the API connection, before and after, at 100% and 150%. **Docs:** the how-to's "Attachments"; port note.

## 10. CH-RETRY: retrying a failed delivery

Built only when the owner says staff trust the failure reasons (question 1) and the service has built `retryClearinghouseDelivery`. The
owner scheduled it on 2026-12-12; the specification answered section 12's question 1 the same day with `MayBeWithPayer` (36a5866, below).

- **Claims to Send, Failed:** **Retry...**, **Retry by Mail...** and **Retry by Fax...**, in the send buttons' place (Failed shows them
  instead of the send buttons); Retry by Fax is shown only for a selected claim whose payer's fax channel is `Ok` with `Claims837`, HELD-FAX's
  test. A claim **Sent again** since is not retried (the click says so). Each reads `getClearinghouseDelivery` first, so the question shows
  every part and the current reason, quoting the failed part's reason as the API wrote it.
- **`MayBeWithPayer`** (a failed part's, null in other states; the delivery's is the OR of its failed parts'). **False** (it never went, or
  the payer refused it): the question quotes the reason, says the API reports the payer does not have the claim, and offers the retry; not
  after a look on the payer's site that did not find the claim, which proves nothing ([MAY-BE-WITH-PAYER](../port-notes/MAY-BE-WITH-PAYER.md)).
  **True, or null on a failed part (treated as true):** the question starts "The payer may already have this claim. Sending it again could
  reach the payer twice. Check the payer's site first." and its default answer is **No**; same-channel Retry is still allowed after it, and
  Retry by Mail or by Fax gets the same warning. (The specification says a client offers a same-channel retry only when it is false and warns
  otherwise; the program warns, as the owner's scheduling asked.)
- `retryClearinghouseDelivery` with `{}` or `{"Channel":...}` (a channel that is the failed part's own is sent as `{}`, the same retry), key
  `opms-dlv{DeliveryNum}-retry-{Channel}-{Attempts}` (the channel it goes on, the failed part's `Attempts`, so a later failure can be
  retried again while a dropped connection replays). `409` (nothing failed any more) and `422` (the channel not offered) in the API's
  words; then refresh. A read finding no failed part says so and refreshes.
- **Permission:** Claim Send, the operation's `x-permission`, checked on the click as the send buttons do.
- **The claim is marked Sent** (fix of 2026-12-16): a retry is a send, so once the API took a Retry or a Retry by Fax, the program marks
  the delivery's claim as the send path marks a sent claim (`Etranss.SetClaimSentOrPrinted`): unless it is Received (`R`) or Hold for In
  Process (`I`), status `S`, `DateSent` the server's date, `DateSentOrig` kept when set. A claim already Sent is dated again, as a resend
  from Send Claims is. No etrans is made (the retry sends the same batch again; its ClaimSent etrans stays the one 999s and 277s match),
  and one Claim Send security log is written per claim marked, under the signed-in user ("Claim sent again from Claims to Send (Retry)." or
  "(Retry by Fax)."). A retry that goes by mail changes nothing here: its mailing's print records it. Claims stay on the database path, so
  the program writes the status at the retry, with the user signed in; not the API, and not on a later Confirmed event, which would need a
  workstation running. Before the fix, a claim saved Unsent in Edit Claim and then retried stayed Unsent after the API sent it.

**Tests:** the bodies and keys, the question's text, `MayBeWithPayer` false, true and null, `409`, `422`, Retry by Fax shown only when
the fax channel takes claims, not served; the claim marked Sent (from Unsent, Waiting to Send and Sent; by fax), Received and Hold for In
Process left, by mail left, a retry the API did not take left. **Gallery:** Failed with the buttons and the questions (false and true), at 100% and 150%.
**Docs:** the how-to; port note.

## 11. Questions for the owner

Answered on 2026-12-10, the recommended option each time: 1. later; 2. one window, Claims to Send; 3. from the alert; 4. allowed;
5. the claim window. The questions as they were asked:

1. **Retrying a failed claim from the program.** A claim the API could not deliver is listed under Failed with the reason; today staff
   look on the payer's site and send it another way by hand. Entering claims on payers' sites is new, so its failure reasons are not
   proven yet.
   - *Later (Recommended):* keep Failed read only until staff have seen real failures and trust the reasons; then build Retry as designed.
   - *Now, by mail or fax only:* never again on the payer's site, where a half-entered claim could be entered twice.
   - *Now, every way:* after a question quoting the reason.
2. **Where the claims to mail are printed.** Claims to payers reached by mail wait as print-ready packets in the API.
   - *One window (Recommended):* Held Claims becomes **Claims to Send**, showing Held, To mail and Failed: everything Send E-Claims left
     for a person, in one place.
   - *A Mailings window of its own,* from a button beside Held Claims.
   - *A button in the Manage module's Daily group.*
3. **Where a payer's site that needs a person is answered** (a one-time code the API did not receive itself, terms to accept, a sign-in
   that stopped working). The API already raises a workflow alert, counted on the toolbar.
   - *From the alert (Recommended):* **Respond...** on that alert in the Workflow window; nothing new to look at.
   - *In Claims to Send,* a "Payer sites" view (but it also stops eligibility, not only claims).
   - *From the alert, and a notice that opens by itself* when one is raised, on every computer with ClaimSend.
4. **Payers the practice adds.** The API makes a payer for every electronic ID the practice's carriers use. A carrier with no usable ID
   (claims by fax or mail only) needs a payer for its fax number and address.
   - *Allowed (Recommended):* **Add** in Clearinghouse Payers, with the Carrier Edit permission.
   - *Not allowed:* only the payers the API makes.
5. **Claim attachments through the API.** Images attached in the claim window are read by the API and sent with the claim (printed in
   a mailed claim's packet); the program does not tell it to today unless someone types an attachment ID.
   - *The claim window as the one place (Recommended):* for the API connection, the Attachments tab fills the attachment ID itself and
     sends its images with the claim; this changes Open Dental's claim window for that connection only.
   - *Upload to the API's attachments:* a new attachments part of the claim window that sends each image to the API (a second copy of
     each image, kept by the API).
   - *No change:* staff type an attachment ID when a claim has images.

## 12. Questions to the API side

For the API's own sessions, not the owner; none blocks CH-MAIL, CH-PAYERS or CH-INTERVENE.

1. **Retry (CH-RETRY):** build `retryClearinghouseDelivery`; and could a failed part say, as data, whether the claim may have reached the
   payer (a part stopped part way on the site) rather than only in `FailReason`'s words? The program would then offer Retry on the same
   channel only when it cannot have arrived. That is a specification change, by that repository's rules. *Answered 2026-12-12:*
   `MayBeWithPayer` on a failed part and on the delivery (specification 36a5866, agreed with the service); section 10 uses it.
2. **Events (API-EVENTS):** does an open stream count as activity on the session? The program closes it while the user is idle either way.
3. **Attachments (CH-ATTACH):** confirm the program need not upload images (the service reads `claimattach` for the payer's site as it
   does for mail); build `getClearinghousePayerAttachmentRequirements` where the service knows a payer's requirements.

## Not in these packages

The evidence (`/clearinghouse/transactions`), claim status inquiries (276/277) from the program, a validation before sending
(`validateClearinghouseBatch`), ERA posting by the API (its billing engine), the CRM's move onto the event stream (its own package), and a
fax part's progress (Pending, Sent, Confirmed) in Claims to Send.
