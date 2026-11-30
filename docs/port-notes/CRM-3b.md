# Port note: CRM-3b, who is calling

Design: [specs/crm.md](../specs/crm.md), section 13 (the owner's answers in 13.12, 2026-11-30). How-to: [See who is calling](../how-to/see-who-is-calling.md).
A feature of the fork's own (no Open Dental code), on CRM-3a's softphone ([port note](CRM-3a.md)), CRM-1's adapters and session
([CRM-1b](CRM-1b.md), [CRM-2](CRM-2.md)) and CRM-3c's dial prefix ([CRM-3c](CRM-3c.md)).

## 1. What it adds

- **The operations** (13.1): `matchCommPhoneNumber`, `createCommPlacedCall`, `updateCommPlacedCall` and `getCommPlacedCall` in
  `tools/api-client/operations.txt` under `# CRM-3b`, generated at the program's pin (`e6e47bc`, not moved: it already has `Phone`, `PatNum`
  and the answered calls); `CommClient.MatchPhone`, `CreatePlacedCall` (its own Idempotency-Key; `ContactNum` or `Phone`, never both),
  `UpdatePlacedCall` (If-Match), `GetPlacedCall`, `GetSoftphone` (null on 404), each with its own time limit.
- **The seams reworked** (13.10, `OpenPmsDentalBusiness/Softphone/`, no API type): `CallerView` (its state, three lines or a list of three
  rows with "<N> more...", the chart and contact the buttons open, the number as E.164), `ICallerLookup.GetInitialView` and `LookupAsync`;
  `IPlacedCallReporter` through the call's life (`StartOutboundAsync` returning the dial string, `StartInboundAsync`, `AnsweredAsync`,
  `EndedAsync`, `MoveToNumberAsync`, `IsReported`, `FlushAsync`); `ISoftphoneLineSource` returning a `SoftphoneLineText`;
  `SoftphoneDialRequest`; `PlacedCallEnd.From` (13.5's table). The engine gives each call a `ClientCallKey` (a GUID, never reused) and
  records who ended it and a blind transfer; it no longer reports anything itself.
- **`SoftphoneService`**: the providers per sign-in (`SetProviders`, a generation: a result of an earlier sign-in is dropped); each call's band
  by its key (`GetCallerView`, `CallerViewChanged`); the lookup on the thread pool with the 3-second bound (then "could not look up ... in
  time", a later answer still shown); `PlaceCallAsync`: the report's start bounded to 2 seconds, the API's `DialString` dialled through
  `DialString.Normalize` (a bad one refused, its record ended `Failed`), else the number with CRM-3c's prefix (read in parallel, moved here
  from the dialer) or as typed; answered, ended and inbound reports on the thread pool; at stop, the reports on their way and the kept ones
  get at most 2 seconds.
- **The adapters** (`OpenPmsDentalBusiness/Api/Comm/CommCaller.cs`, `CommPlacedCallReport.cs`): `CallerViewBuilder` (13.3's table, 12.10's
  words, untrusted text cleaned and cut at 100 characters, a chart this database does not have shown without Open chart and logged by
  PatNum), `LiveCallPick`, `SoftphoneLineTextBuilder`, `PlacedCallReport` (the server's clock: its `DateTimeStart` plus the monotonic time
  elapsed here), `ApiCallerLookup`, `ApiPlacedCallReporter` (one operation at a time; 412 read again; 409 final; 409 `already_on_a_call`
  cleared by this workstation's own kept end; updates kept, at most 20 for at most 15 minutes, sent before the next create and at the CRM's
  refresh), `ApiSoftphoneLineSource` (at most once a minute). `CrmHost` tells the main window the sign-in's session (Available or
  Unavailable) and each answered refresh; the main window gives the softphone the three adapters, and CRM-3a's do-nothing ones at log off.
- **The windows** (WinForms, on the grid, built in code): `SoftphoneCallerBand`, four rows reserved in the notice (under the caller name)
  and in the softphone window (above the call buttons), every control in a fixed place (a view only shows and hides), names in the body font
  bold, details in `TextSecondary`, spam and problems in `Danger`, long text cut with an ellipsis and its tool tip; Open chart (the Family
  module; "Close the open window first to open the chart." while a modal window is open), Open contact, Add and open, "<N> more..." (Select
  Patient with the number). The notice: "No caller ID" for a hidden number, the number formatted, on top while it rings, 420 px wide (300
  before). The softphone window: the band, **Got their number?** (a box and **Move this call to that number**) for a reported hidden caller,
  and the line row (two rows, the API's line text, amber with a line's problem; CRM-3a's account line without it).
- **The inbox** (CRM-1b's Needs attention): a call waiting for its note says "Answered by <user>: needs a note" from
  `LatestInboundAnsweredByUserNum`.

## 2. Deviations from section 13, and judgement calls

- An outgoing call's band comes from looking the dialled number up (13.3's lookup, the chart it was placed from first), since the report
  sends `Phone` and no Match any more (13.9); only an answer naming someone shows.
- The band is kept by the service under the call's `ClientCallKey`, not inside the `SoftphoneCall` snapshot; `ICallerLookup` gained
  `GetInitialView`; the reporter gained `MoveToNumberAsync`, `IsReported` and `FlushAsync` (all written into 13.10).
- A number typed in the softphone window is reported too (the API's `DialString`, with the prefix); unreported it is dialled as typed, as in
  CRM-3c. One typed with the workstation's prefix already in front is reported without it, so the prefix is dialled once (owner,
  2026-11-30: "Don't double it"; `CallNumber.RemoveTypedPrefix`, crm.md 13.5; tests `TypedNumber_*` in `CallerTests`). Click to call's numbers, unreported, get the prefix from the same API record (CRM-3c's read, now started with the report).
- The notice is 420 px wide (was 300) so 13.3's longest lines show whole at 100% and 150%; the line row of the softphone window is two rows
  high and, with a line's problem, wholly amber (one label) rather than only the problem.
- The softphone window keeps the band's four rows when there is no call, so the call buttons never move when a call comes (an empty area in
  the idle pictures).
- Spam: the status line is left out ("Marked spam" says it); businesses only: lines, no list.

## 3. Tests

`tests/SoftphoneTests`: `CallerTests` (the band for each row of 13.3, a chart not in the database, the preferred chart, a hostile name;
every row of 13.5's end reasons; `LiveCallPick`; the line text with each part, a line down and hostile values; the softphone on the fake
library: the notice before the lookup answers and Answer while it hangs, the result after the call ended and of an earlier sign-in
dropped, the 3-second bound and a late answer, a hidden number with no request, the API's dial string dialled and the call reported through
its life off the engine thread, a bad dial string refused, the start's 2-second bound with the prefix and a typed number, and no number,
name or dial string in the log); `EngineTests` (the key and who ended it); `SoftphoneWindowTests` (the layout audit and the gallery with
the 19 states of 13.11; the audit counts only the controls a state shows). `tests/OpenPmsApiTests/CommCallerTests` against `FakeCommApi`,
which learned Match and the placed calls (13 tests: each kind of match, 403 and no permission, the record's life on the server's clock with
the workstation's clock an hour off, the transport's retry with one key, 422, 409 cleared and not, 412, 409 by the API, kept and dropped
updates, inbound and Got their number?, two hidden callers, a user switch, the line text and its 404, the inbox's "Answered by").

Results: section 5.

## 4. Gallery

`crm3b-gallery` in the build PC's temp folder: `before` from `main` at 82d7f9729 (CRM-3a's and CRM-3c's states), `after` with every state
of 13.11 at 100% and 150%, and `index.txt` mapping each after picture to its before. Drawn by `PrintWindow` on a connected desktop (no
`DrawToBitmap` fallback was used); a picture is taken once two in a row are the same. The list of several matches draws its rows at the
screen's DPI, which the off-screen 150% picture does not have: its text shows at the 100% size there (the program draws it at 150%). The
approvals go to `tests/WindowChecksTests/UiApproved/approved.tsv` after the owner's review, none before.

## 5. Results and open points

Results (2026-11-30, this PC, on `main` at 82d7f9729 plus this package): the full build of `OpenDental.Local.slnf` (x64, analyzers on)
passes. `tools\run-tests.ps1 -Mode Full -Platform x64`: 133 assemblies, 12,170 tests, 12,025 passed, 145 skipped, 0 failed (it runs every
assembly of the Core gate too; the M2MISC parallel-pool timing test passed this time). SoftphoneTests 85: 70 passed, the 15 skipped are
CRM-3a's live tests without `opms_sip.dll` and the opt-in pictures; OpenPmsApiTests 227: 221 passed, 6 skipped (opt-in pictures).
`element_inventory.py --check` (after regenerating: the tool tips' count), `colour_literals.py --check`, `check_doc_links.py` and the
generator's `--check` pass. GridRulesTests and FinalSweepTests pass; the notice (wider, the band) and the softphone window (the band and
the line's second row) changed size, laid out by code.

For the owner:

- Review the gallery (`crm3b-gallery`, `index.txt`); the approvals then go to `approved.tsv`.
- The softphone window keeps the band's four rows empty when no call is up (so nothing moves when a call comes): keep, or let the window
  grow only during a call.
- Answered (2026-11-30, "Don't double it"): a typed number that already starts with the workstation's prefix is dialled with it once.
- Answering does not open the chart (13.12, answer 2); Open chart is a button.
