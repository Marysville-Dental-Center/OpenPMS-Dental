# CH-API: claims, reports and eligibility through the OpenPMS API (built)

Design: [clearinghouse-openpms-api.md](../specs/clearinghouse-openpms-api.md), the program's side of the API proposal's section 7.3, asked for
by the API's clearinghouse work on the owner's behalf (2026-12-06), with that work's answers to the design's questions. How-to:
[Send claims and check eligibility through the OpenPMS API](../how-to/send-claims-through-the-openpms-api.md).

## Done

- **The connection's value** (design, section 1): `EclaimsCommBridge.OpenPmsApi=111`, the first value of the OpenPMS API feature's new
  tinyint range 104 to 111 ([FORK-ENUMS](FORK-ENUMS.md)); `EclaimsCommBridge` joins `ForkEnums.ArrayTinyIntEnums`. The clearinghouse
  setup window fills its list from the enum's values and selects by value, and the database maintenance check
  `ClearinghouseInvalidCommBridge` takes the enum's values instead of a range, so 111 is valid. No schema change.
- **X12 over the API** (section 2): `ApiTransport.SendX12` and `ApiSession.SendX12` (an `application/edi-x12` body and answer, `Prefer`,
  and the answer's `Location`, `Retry-After`, `Openpms-Inquiry` and `Idempotent-Replayed`; an answer that is not strict UTF-8 X12 is
  refused); the six clearinghouse operations generated from the specification pinned at `e8b31eb`; `Api/Clearinghouse/ClearinghouseApiClient`
  over them, which checks `/capabilities` before its first call.
- **The connection** (`Eclaims/OpenPmsApiClearinghouse`, kept out of the windows):
  - **Send Claims** (section 3): `Eclaims.SendBatch` sends the 837 with a key made from the clearinghouse, the batch number and the batch's
    SHA-256, so a retry replays; a refusal leaves the claims unsent with the API's message; the 999 or TA1 is imported after the claims are
    marked sent. `x837Controller.SendBatch` writes no export file for this connection.
  - **Get Reports** (section 4): `Clearinghouses.RetrieveReports` lists the waiting reports, imports each through
    `Etranss.ProcessIncomingReport` and then acknowledges it (no `EtransNum`); a failed import stays waiting, the log has numbers and types
    only. A late 271 is attached to its 270 by the 270's batch number (`getClearinghouseEligibilityX12?Request=true`, then
    `x270Controller.ProcessResponse`). `RetrieveAndImport` skips the folder import for this connection when no report folder is set.
  - **Eligibility** (section 5): `x270Controller.RequestBenefits` sends the 270 with `Prefer: wait=120` and asks again at each
    `Retry-After` while the payer is slow; its handling of the answer moved unchanged into `x270Controller.ProcessResponse`. The 270's etrans
    keeps its batch number, and a note while the answer is to come. From the insurance plan (`FormInsPlan`, whose check now lets this
    connection through) the wait runs in `ProgressWin` with **Cancel**; after Cancel the answer comes with Get Reports.
  - **Batch verification** stays the API's: `InsVerifies.TryBatchPatInsVerify` does nothing, with one log line, while the default
    eligibility clearinghouse is the API (one writer of `insverify`).
- **The setup window** (section 6, `FormClearinghouseEdit`): with **OpenPMS API** chosen the login, password, folders, launch program,
  Location ID and export option are hidden and cleared on save; a line names this computer's API connection (or says it has none); only the
  5010 claim formats are accepted; empty receiver fields get `ZZ` / `OPENPMSAPI`.

## Tests

- `OpenPmsApiTests`: `ClearinghouseApiTests` (15) against `FakeApiServer` with the new `FakeClearinghouseApi` (the server now writes the
  answer headers a part sets, `RecordedRequest.DictHeadersAnswer`). 277 tests, 271 pass, 6 skipped as before.
- `INSVERIFYTests`: `ClearinghouseApiDbTests` (2, the database): batch verification doing nothing, the waiting 270 by batch number. 29 pass.
- `RegistryTests` (`ForkEnumRangeTests`, `ApiPermissionTests`) 51 pass; `BINBTests` (`DialupTerminalRemovedTests`: the list by value) 100
  pass, 7 skipped; NoHq 143 pass.
- Gallery G-CH-API: the setup window before, and after with **OpenPMS API** chosen (`OPMS_UI_CHAPI_GALLERY_STATE=1`, `ChApiGallery`), at
  100% and 150%, audited (the new line and the combo boxes' text at the 150% font) before the owner sees it. The owner approved it on
  2026-12-07 ("approve G-CH-API too"): its two after pictures, drawn at c7cec43a5, are in `tests/WindowChecksTests/UiApproved/approved.tsv`
  as G-CH-API.

## Not in this package

Held claims, sent by a person (their own package, [HELD-CLAIMS](HELD-CLAIMS.md), built after this one),
attachments, the mailings and interventions window, the program's 270 in 5010, and the report event in place of the timer (design,
section 7).

## Follow-up: the update sets it up (2026-12-14)

Owner, 2026-12-14 ("just set it as defualt. no need to remind"; [design](../specs/clearinghouse-openpms-api.md) section 6): fork step
2026121401 (`db/migrations/2026121401_openpms_api_clearinghouse.sql`, `db/init/new-database.sql` regenerated) adds the OpenPMS API
clearinghouse where there is none and makes the practice's row of it the dental and eligibility default; Edit Clearinghouse lists OpenPMS
API first (`OpenPmsApiClearinghouse.GetCommBridgeOrder`) and choosing it sets the receiver, ISA15, the format and the practice as the
sender over the values there (`ApplySetup`; before, only empty receiver fields were filled, so a row changed to the API kept Open Dental's
receiver). Every way of choosing (the list, the arrow and letter keys, the mouse wheel) raises SelectionChangeCommitted in the program's
ComboBox, and Add starts from empty fields; the clinic box shows a clinic's override, whose Comm Bridge is the practice's. Tests:
`ClearinghouseApiTests.ApplySetup_SetsWhatTheApiNeeds_OverOldValues_AndTheListStartsWithIt`, `ForkMigrationTests`
`OpenPmsApiClearinghouseStepTests` (the row and the defaults; an existing row kept; a second run changes nothing).
