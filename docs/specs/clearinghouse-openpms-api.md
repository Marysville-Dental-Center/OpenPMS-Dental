# Claims, reports and eligibility through the OpenPMS API (CH-API)

Status (2026-12-06): built, package CH-API ([port note](../port-notes/CH-API.md)); the design was reviewed by the OpenPMS API's clearinghouse work (its answers are in the open questions below). The API side is written and built: the
specification's `openapi/clearinghouse.yaml` (OpenPMS-Dental-API) and its implementation (OpenPMS-Dental-API-Service). This document is the
program's side, as the API's proposal (section 7.3, "In the Open PMS client") asks.

## Why

The practice's clearinghouse is the OpenPMS API: Open PMS sends every claim batch to it, gets its reports (999, 277, 835) from it and asks it
for eligibility. The API reaches each payer however the payer allows and answers in X12, so the program's own X12 handling (the etrans log,
acknowledgement matching, ERAs in Manage, benefit import) stays as it is. Only how the bytes travel is new.

Staff see the screens they know: **Send Claims**, **Get Reports**, eligibility from the insurance plan, ERAs in Manage. In the clearinghouse
setup they choose **OpenPMS API** as the clearinghouse's connection. No password or login is set there: the program uses this computer's
connection to the API and its certificate, so no staff credential reaches the API (common rule, "Identity and permissions").

In text people read this is "the clearinghouse connection to the API"; "comm bridge" stays only in the code that already has that name
(`EclaimsCommBridge`).

## 1. The connection's value

- `EclaimsCommBridge.OpenPmsApi=111`. Open Dental's values end at 22. `clearinghouse.CommBridge` is `tinyint(3) unsigned` and
  `electid.CommBridge` `tinyint(4)`, so the fork-only value comes from the tinyint region (100 to 127,
  [FORK-ENUMS](../port-notes/FORK-ENUMS.md)). The OpenPMS API feature takes the tinyint range 104 to 111 (free today), counted down from 111.
  `EclaimsCommBridge` joins `ForkEnums.ArrayTinyIntEnums`; `ForkEnumRangeTests` holds code and document together. No schema change.
- Code that treats the enum as running 0 to 22 without gaps is changed to use the values: `FormClearinghouseEdit` fills its list from
  `Enum.GetValues` and selects by value (today `SelectedIndex=(int)CommBridge`). Every other place that turns an index into the enum is found
  and fixed the same way (a test walks the code for `(EclaimsCommBridge)` casts of an index).

## 2. The transport: X12 over the API

`ApiTransport` sends and accepts JSON only today. It gains one method for X12, `SendX12(ApiCall call,string x12)`:

- request body `application/edi-x12` (UTF-8; the program's X12 is ASCII), `Accept: application/edi-x12`;
- the answer: status, the X12 text (or the JSON body of a `202`), and the headers `Location`, `Retry-After`, `Openpms-Inquiry`,
  `Idempotent-Replayed`;
- the same TLS, session, token refresh, size cap, log and problem mapping as every other call (`ApiException` and its kinds);
- `GET .../x12` uses the same method without a body.

The clearinghouse operations are added to `tools/api-client/operations.txt` and the generated models regenerated, with `spec-pin.txt` moved
to the specification commit that has them. A hand-written `Api/Clearinghouse/ClearinghouseApiClient.cs` wraps the operations the program
uses, taking a `Func<ApiSession>` like `CommClient`.

Before the first call the program checks that the API serves the operations (`/capabilities`). When it does not, staff get one message:
"The OpenPMS API does not offer the clearinghouse (claims, reports and eligibility) that this version of Open PMS uses. Check the OpenPMS API
connection in the connection settings tool." When this computer has no API address, they get the API connection's own message, as
everywhere else the program uses the API.

## 3. Send Claims

`Eclaims.SendBatch` gets a branch for `OpenPmsApi`, beside the other connections:

1. The 837 batch the program writes today (5010) is sent as it is to `submitClearinghouseBatch` (`POST /clearinghouse/batches`), with an
   `Idempotency-Key` made once per batch, so a retry after a dropped connection replays the first answer instead of sending the claims twice.
   Without a sure answer the same batch is asked for again, until 130 seconds after the first try began, with a progress window; then nobody knows
   whether it was taken ([legacy-claims-sending.md](legacy-claims-sending.md#84-when-the-answer-cannot-be-trusted-ls-4)).
2. The answer is the 999 (or a TA1), at once. The claims are marked sent and the batch's etrans saved as today (`SetClaimSentOrPrinted`),
   only once the API answered. A refusal (`400`, `422`, the API down) leaves the claims unsent, with the API's message.
3. Then the acknowledgement is imported through the one import routine every report goes through, `Etranss.ProcessIncomingReport`, so it
   shows as with any clearinghouse (accepted, or rejected with the 999's errors). It is imported after the claims are marked sent because
   the import matches it to the batch's etrans by batch number. The API keeps the same acknowledgement in its reports already acknowledged,
   so Get Reports does not import it twice.

No claim export file is written for this connection (`x837Controller.SendBatch` skips it whatever `IsClaimExportAllowed` says), and the
setup window hides the option. Validate without sending
(`validateClearinghouseBatch`) is not used by the program yet.

## 4. Get Reports

`Clearinghouses.RetrieveReports` gets a branch for `OpenPmsApi`. Unlike the connections that download files into the response folder, it
imports each report straight away, so nothing is left on disk:

1. `listClearinghouseReports` (the reports not yet acknowledged, oldest first, page by page).
2. For each: `getClearinghouseReportX12`, then the import routine (`Etranss.ProcessIncomingReport`): 999, 997, TA1, 277CA, 277 and 835 go
   where they go today, the 835 to Manage (ERAs). An unsolicited 835 the API built from a payer's records is matched like any ERA whose claim
   identifier the program does not know.
3. Then `acknowledgeClearinghouseReport`. Its `EtransNum` is optional and left out: the import routine does not say which etrans it made
   (it can make several, or attach the report to an etrans that exists). A report that fails to import is not acknowledged: it stays listed
   and is tried again at the next Get Reports; the failure is logged with the report's number and type only. One whose acknowledgement fails
   after its import is imported again next time, as a file left in a response folder would be.
4. **A late 271** (`Eligibility271`, an eligibility answer that came after the request stopped waiting) is attached to its 270: the program
   fetches the 270 as sent (`getClearinghouseEligibilityX12?Request=true`, the request byte for byte), finds this program's 270 etrans by its
   batch number (GS06, unique per clearinghouse), and saves the 271 against it as `x270Controller` does with an answer that came at once.
   Staff open it from the insurance plan's eligibility history as today. A 271 with no 270 here is saved on its own and logged. (The report's
   `InquiryNum` would match without that call, but the program would have to store it with its 270, a new column or table in the database
   the program writes directly; late answers are rare, so one call each is the smaller change.)

The automatic report retrieval (`ClaimReportReceiveInterval`, on the computer named in `ClaimReportComputerName`) uses the same branch, so
nothing else changes. `Clearinghouses.RetrieveAndImport` then skips the folder import for this connection when no report folder is set (the
setup window clears it), since the reports were imported as they came. Since the API imports the reports of its clearinghouse itself, the timer fetches none of them; it runs for legacy Open Dental claims.

## 5. Eligibility

`x270Controller.RequestBenefits` gets a branch for `OpenPmsApi`, and the check that allows eligibility from the insurance plan only for some
connections (`FormInsPlan.butGetElectronic_Click`) lets it through.

**Batch insurance verification is the API's** (owner, relayed 2026-12-06: eligibility is automatic from the first deploy). The API's
`InsuranceCheck` workflow job (daily at the Ins Verify Batch times of Scheduled Processes since INSCHECK-TIME,
[consistency-fixes.md](consistency-fixes.md) section 3; on once the API's browser worker is set up) reads the Insurance Verification list and the program's
`InsVerify*` and `InsBatchVerify*` preferences, makes its own 270s, asks the payer, applies the same checks as
`InsVerifies.TryBatchPatInsVerify`, and writes `insverify` and `insverifyhist` as the program does (`ServiceError` with a note on a
problem). Its inquiries are the workflow's: their 271s are never offered as reports, so Get Reports never sees one it cannot match. It does
not yet do what `InsBatchVerifyCreateAdjustments` and `InsBatchVerifyChangeInsHist` ask; a run with either on says so
(specification 40d58a5), and Scheduled Processes greys those two boxes until the API lists them as features (INSCHECK-TIME). So the program never sends batch verification through this connection: `TryInsVerifyRequest` keeps its
check (the connection is not in it), and `TryBatchPatInsVerify` does nothing, with one log line, while the default eligibility clearinghouse
is the API, so the two never both write those tables.

- The 270 the program writes for this connection goes to `requestClearinghouseEligibility` with `Prefer: wait=120` (the most the
  API waits). It was 4010 (`004010X092A1`) in this package; since [CH-270](../port-notes/CH-270.md) it is 5010 (`005010X279A1`) for this
  connection, and the API answers in the request's version.
- `200`: the 271 (or a 999 or TA1 for a 270 that could not be read) goes where an answer goes today.
- `202`: the payer is slow. **From the insurance plan**, a progress window says "Waiting for the payer's answer" with **Cancel**; the program
  asks the inquiry's `x12` again at each `Retry-After` (kept between 1 and 60 seconds; 5 when the API names none) until the 271 comes or
  staff cancel. After Cancel the answer comes later with Get Reports (section 4). The 270's etrans keeps the 270's batch number (GS06), which
  the late 271 is matched by, and a note that the answer is still to come, written before the first wait (after a cancel no database command
  starts on the worker). There is no fixed time limit: staff decide how long to wait. (A payer's site takes about 30 to 60 seconds an inquiry,
  sign-in included.)
- The request runs off the UI thread (`ProgressWin` and its cancellation token), never blocking it. The handling of the answer is
  `x270Controller.ProcessResponse`, taken out of `RequestBenefits` unchanged, so a late 271 is saved exactly as one that came at once.

## 6. The clearinghouse setup window

`FormClearinghouseEdit`, with **OpenPMS API** chosen:

- the login, password, export and response folders, the launch program, the Location ID, the claim export option and the vendor-specific
  groups are hidden, and cleared when the window is saved (no credential for the API is kept here); a line says "Claims, reports and
  eligibility go through this computer's OpenPMS API connection (<address>).", or "This computer has no OpenPMS API connection: set its
  address in the connection settings tool (OpenPmsDentalDbSettings.exe)." when it has none;
- the claim format must be one of the 5010 837s; another is refused on OK with a message;
- ERA behaviour (automatic posting) stays as for other connections: the program posts ERAs until the API's billing engine does
  (proposal 7.2).

The envelope values (ISA and GS sender and receiver) stay in the window as for any clearinghouse. The API takes any that pass X12 syntax and
swaps them back in its replies; unsolicited 835s are addressed to the sender of the latest 837 batch, so the sender values must stay the
same once claims are sent.

**Choosing OpenPMS API sets what it needs** (owner, 2026-12-14, after setting it up by hand: "is the clearinghouse data missing openpms
api also a miss? how can we fix it?"), over the values there, since the API takes any (`OpenPmsApiClearinghouse.ApplySetup`): the
receiver `ZZ` / `OPENPMSAPI` (ISA07, ISA08, GS03), ISA15 `P`, the format `x837D_5010_dental` (unless `x837_5010_med_inst` is chosen), and
the practice as the sender when no Sender TIN is set; ISA05 gets `ZZ` only when it is blank (a sender value). Before, it filled only empty
receiver fields, so a clearinghouse changed to OpenPMS API (every database has Open Dental's rows, with their own receivers) kept the
old receiver. **OpenPMS API is first** in the Comm Bridge list; the others follow in their stored order.

**The update sets it up** (fork step 2026121401; owner, 2026-12-14: "just set it as defualt. no need to remind"): the update makes OpenPMS
API the dental and eligibility clearinghouse. A database without a clearinghouse of the connection gets "OpenPMS API" with the values
above, as the practice's own row; one that has it keeps its row as it is. The practice's row of the connection then becomes the default
for dental claims and for eligibility (`ClearinghouseDefaultDent`, `ClearinghouseDefaultEligibility`, what Set Default writes); the medical
default and each clinic's own defaults stay. The step runs once per database, so a default the office changes later stays.

## 7. Not in this package

**Claims a person sends:** a claim to a payer the API reaches by entering it on the payer's website waits, held, until a person sends it
(the owner: claims are sent by a person until that automation is proven). The program's list of held claims and the payer setting that
makes them automatic are their own package, [HELD-CLAIMS](held-claims.md), built after this one.

Attachments (the API has `attachments`; the claim window's attachment tab stays with the connections that have it), the window for mailings
to print and for interventions, claims held for a person to send through a payer's site, the program's 270 in 5010, and the event that would
replace the report timer. Each is its own package when the API side is ready; their design is
[clearinghouse-followups.md](clearinghouse-followups.md).

## 8. Permissions

The API checks each operation's permission (`ClaimSend`, `ClaimView`, `InsuranceVerification`, `InsPlanEdit`) for the signed-in user, from
Open PMS's own permission model. The program's screens keep their checks as today (Send Claims and Get Reports need `ClaimSend`); a `403`
from the API is shown with its permission name, as the API connection does elsewhere.

## 9. Tests

- `ClearinghouseApiTests` in `OpenPmsApiTests`, against the in-process fake API server (`FakeApiServer`) with a `FakeClearinghouseApi`: the
  837 sent as X12 with its key and its acknowledgement returned, an idempotent retry sent once, a refused batch and an API without the
  clearinghouse (claims stay unsent, nothing sent), an answer that is not X12 refused; the report list read page by page; Get Reports
  importing then acknowledging each report, a report that fails to import left waiting and picked up next time, a failed acknowledgement
  counted; eligibility `200`, `202` then the 271, the inquiry found from `Location` alone, Cancel; the 270 as sent and its batch number.
  The import itself is Open Dental's routine, unchanged; these tests give the connection a recording import instead.
- `ClearinghouseApiDbTests` in `INSVERIFYTests` (the database): batch verification doing nothing while the API is the eligibility
  clearinghouse, and the waiting 270 found by its batch number on its clearinghouse only.
- The enum: `ForkEnumRangeTests` with the new tinyint range, and the setup window's list by value.
- The setup window: a before/after gallery at 100% and 150% for the owner (UI rules).

## 10. Documents

A how-to guide, "Send claims and check eligibility through the OpenPMS API" (setup, Send Claims, Get Reports, eligibility, with
screenshots), linked from [how-to/README.md](../how-to/README.md); the port note; the release notes; [FORK-ENUMS](../port-notes/FORK-ENUMS.md).

## Questions to the API side, answered (2026-12-06)

1. **The envelope:** any values that pass X12 syntax; replies swap them back. Keep one sender and receiver for the connection, because
   unsolicited 835s go to the sender of the latest batch; `ZZ` / `OPENPMSAPI` as the receiver (section 6).
2. **A late 271:** `?Request=true` returns the stored 270 byte for byte; every 271 report also has its `InquiryNum` (section 4).
3. **Batch verification:** not through this connection; the API's `InsuranceCheck` workflow job does it (section 5). No `429` on
   eligibility.
