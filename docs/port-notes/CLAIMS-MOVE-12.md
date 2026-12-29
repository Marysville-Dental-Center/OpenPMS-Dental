# CLAIMS-MOVE-12: the step-by-step review's fixes (program part)

The design: [claims-move-program.md](../specs/claims-move-program.md), sections 4 and 8. Before the release that ships the claims switch,
each writer of the claims area was reviewed against the program's code, step by step (CLAUDE.md, "A move keeps the program's logic"). This
piece fixes what the review found on the program's side. With the claims switch true each writer now behaves as the program's code did;
with it false the program's own code runs, unchanged. Items that wait on the specification are marked `// CLAIMS-MOVE-12: after S<n>` in
the code and listed below.

## (a) Failure handling

Where the program's own step could not fail, a failure of the OpenPMS API's part (it did not answer, or it refused) now ends as the
program's code ends on its own failure: nothing half-written by the program, the window open, the message in the API's words, logged with
the IDs only. A writer outside the windows shows the message through `ClaimsOutsideRouted.ActionShowProgram`, set at start-up (on the main
window's thread when called from another).

- **A subscriber's delete** (Drop or Delete in the Insurance Plan window, a cancelled new plan) calls `reassignClaimReferences`
  `SubscriberDeleted` before the coverage is dropped (`PatPlans.Delete`), so a failure leaves the patient plans and the subscriber as they
  were; the recompute then makes no estimates for the dropped coverage, the same end state. Every failure is an `ApplicationException`
  (`ClaimsAreaFailedException`) in the API's words, a refusal after the program's "Not allowed to delete: ". The plan repair
  (`InsSubs.ValidatePlanNum`) stops on the API's failure and attaches no blank plan (the program's own refusal still attaches one).
- **The provider and referral merges** call the API first (its `Provider` and `Referral` kinds read none of the program's rows): a failure
  stops the merge with nothing written, shown by the merge window. **The plan merge, a plan's insurance history move and a subscriber's plan
  change** still call it after their own tables; a refusal is caught, logged and shown, and the caller writes its log and signal.
  **Combine carriers** keeps every carrier whose etrans the API did not move (refused, or Retry answered No), so no etrans points at a
  deleted carrier.
- **A merge's Retry** is offered only when the API did not answer or answered 5xx, 408 or 429; any other answer (400, 403, 404, 409, 412,
  422) is a refusal shown in the API's words (`ClaimsOutsideRouted.IsRetryable`).
- **Edit Insurance Plan's save** keeps its call on every save (it repairs drifted rows, as the program's statements did); a refusal is shown
  and the save goes on (the subscriber's estimates and the insurance edit log), no longer "Error Code 11". With the plan unchanged, the API
  not answering is logged only, with no Retry question.
- **Multi-visit groups** (a grouped procedure's status change, the Chart's grouping, Ungroup): the procedure and the group rows are saved,
  the failure shown once per change, the claims as they were.
- **The appointment's provider and fee change** shows a failure of the secondary claims' fee update and completes. **The Treatment Plan
  module** shows a failure of its estimates' save and goes on showing the values it computed; the API not answering no longer stops it from
  showing.
- **Insurance history** (the Insurance History window, the eligibility import): when the API cannot save a new date's history row, the new
  Existing Other procedure is deleted again and the date reported as not saved; a moved date is reported (its claim procedures keep the old
  date) and the window goes on with the rest, its log and the recall.
- **A payment plan's delete and Income Transfer's pay-as-total transfer**: the API not answering is the window's message too (nothing is
  written before the call).
- **Batch Insurance Payment's row order** (load, refresh, attach, detach, Up and Down): a failure is logged only (the order is cosmetic); an
  attach keeps its count.
- **The ERA window:** a refused match (double-click, Add Tracking Status, Find Claim Match) or detach is shown in the API's words; Detach and
  Find Claim Match stop at the first refusal and fill the grid again from the database (the rows done before it are kept). **Batch and Auto
  Process** stop after the API-not-answering message (one message, nothing sent).
- **Send Claims' Undo** sends every selected transaction in one `undoClaimSends` call; a refusal (`undo_one_at_a_time`) is shown and the
  grids are filled again. **Send Claims' Print and Claim Print:** a refused `markClaimsPrinted` does not stop the print (the paper is
  already out); since 2026-12-28 it is tried again and said at the end, see "A printed claim that is not marked" below.

## (b) Wrong calls and lost values

- **Edit Procedure's estimates:** with the claims area served, the code change's revert after the overpaid warning (answered No) is a
  preview as the change is (a saving recompute after the served `ClearClaimProcs` added new rows beside the stored ones). After a preview
  (the typed fee, the code change, Do Not Bill to Ins, the fee put back at save) the grid shows the preview's rows instead of reading the
  database again; the code change's overallocation check reads them too; the Claim Procedure window opened on a row the preview made edits
  it in memory (the close's recompute saves it). **Do Not Bill to Ins** then recomputes and saves the procedure's stored estimates, as the
  program's click saves them, so a Cancel leaves no row with the box set and its old estimate.
- **deleteClaimProc's cases (G32, OpenPMS-Dental-API 3847b9b):** Edit Procedure's Cancel of a new procedure sends `NewProcedureCancel` for
  each estimate row the window made (no refusal logged any more); the Claim Procedure window's Delete sends `ClaimProcWindow` after its own
  permission check, and a refusal keeps the window open in the API's words.
- **The Treatment Plan module's frequency branch** (`InsChecksFrequency`) sends every procedure's date (`EstimateDate`) and
  `UseProcDateOnProc`, as the module computes them there.
- **A new insurance payment on the practice's automatic deposit** is put on it by `updateClaimPayment` after `createClaimPayment` (which
  took no deposit), so the deposit is never left with no payment; a refusal is shown and the payment kept. Since
  [CLAIMS-MOVE-13](CLAIMS-MOVE-13.md) (S7) `createClaimPayment` takes the deposit and the second call is gone.
- **Claims to Send's Retry** sends the row's own retry key as the Idempotency-Key, as the program's Retry does.
- **The ERA window's Batch** finds the claim for Finalize Payment without detaching the skipped preauthorizations again
  (`finalizeEraPayment` did it).
- **Request Benefits' Cancel** stops the call's wait (`ApiCall.CancellationToken`, which the transport links with its time limit) and
  nothing is read back after it: null with the pending note, as the OpenPMS API connection's transport.
- **New Claim's later claims:** a refusal is headed "Tertiary Claim Error" when the patient has no secondary plan, "Secondary Claim Error"
  otherwise (the secondary is made first), as the program heads the claim it could not make.
- **A tracking entry's refusal** is shown with the program's detail (`GetUserText`); **Edit Claim's "Claim saved" log** is the API's
  (`saveClaimEdit` writes it), so the program no longer writes a second one.

## (c) Guards

- **Canadian Reverse** (Edit Claim, the day a claim was sent with a transaction reference) is disabled while the claims area is served or
  the API owning it does not answer: no operation sends a reversal and its claim write. Its click refuses too ("While the OpenPMS API
  serves claims, a claim cannot be reversed here."), in case the switch turned on while the window was open; nothing is sent or written.
- **The 270 window's Delete:** the API owning the claims area and not answering is shown in its words, as the window's save shows it; the
  window stays open and nothing is deleted.

## (d) The docs

- `PreauthClaimCheck` needs `ClaimView`, the permission Edit Claim is opened with ([CLAIMS-MOVE-10](CLAIMS-MOVE-10.md),
  [CLAIMS-MOVE-11](CLAIMS-MOVE-11.md)).
- The design's section 4.3: Canadian Reverse is disabled with the switch true.
- E8 and Edit Claim's Split: the pinned specification did not yet say that `splitClaim` runs `UpdateGroupForProc` (8d73825 changed
  `splitEraClaim`); asked (S13), answered and built in [CLAIMS-MOVE-13](CLAIMS-MOVE-13.md). The program's group loop stays skipped with the
  switch true.
- G30: in the `InsChecksFrequency` branch every procedure as of its `TpEstimateDates` date.
- The merges' order on failure and their Retry ([CLAIMS-MOVE-9](CLAIMS-MOVE-9.md), [CLAIMS-MOVE-11](CLAIMS-MOVE-11.md)) and the security
  logs ([CLAIMS-MOVE-7](CLAIMS-MOVE-7.md)) corrected with (a) and (b).

## Deviations

- **A merge's Retry** is new: the program wrote the claims in the same database work and had nothing to retry. Retry is offered only when
  the API did not answer or answered 5xx, 408 or 429; any other refusal is shown in the API's words. The provider and referral merges and a
  subscriber's delete call the API before the program's own writes, so a failure leaves them as they were. After a plan merge, a carrier
  combine, a plan's insurance history move or a subscriber's plan change, the program's part is already written: No leaves the claims
  (and a carrier's etrans) pointing at the old plan or carrier, which the program has already merged away, logged with the IDs only; fix them with a later merge or Database Maintenance. A carrier
  combine keeps the carriers whose etrans were not moved.
- **Every Edit Insurance Plan save reaches the API:** with the switch true, each Edit Insurance Plan save with a subscriber sends
  `reassignClaimReferences` `SubscriberPlan`, as the program ran its statements on every save (they also repair rows that drifted); a
  refusal is shown in the API's words and the save goes on.
- **The next insurance's claim before the medical EOB:** with a payment entered in Edit Claim, the next insurance's claim is made (and,
  when the answer is Send, sent) when the payment is entered, as `receiveClaimPayment` asks the question at its write; Edit Claim's OK asks
  for the medical EOB afterwards, so the EOB is attached to the paid claim only. Attach it to the next insurance's claim by hand when the
  payer needs it there.
- **Send Claims' received-as-no-payment refresh** counts a claim received today with nothing paid as received by this send or print, even
  when it was received by hand earlier today; this affects only which rows the window refreshes after the send.
- **A tracking entry with no error code** (a bug fix): saving a new claim tracking entry with no error code chosen no longer fails (the
  program's window threw a null reference); with the switch true the entry is saved with no error code.
- **Request Benefits' Cancel:** the window stops showing the answer, but the API still records the 270 and the 271 it receives; the
  program's own path stopped writing once cancelled.
- **Canadian Reverse** is not available with the switch true (no operation sends it).

Two deviations this piece recorded were closed by [CLAIMS-MOVE-13](CLAIMS-MOVE-13.md): a new insurance payment's deposit as a second call
(S7, S8) and the Claim Procedure window's own logs for a payment entry's rows (S5).

## After the specification (S items)

Built in [CLAIMS-MOVE-13](CLAIMS-MOVE-13.md); the code marked each with `// CLAIMS-MOVE-12: after S<n>`:

- `ClaimsOutsideRouted.DeleteSubscriberClaimProcs`: after S26 (a `Context` for the plan repair, which checks no permission).
- Edit Procedure: after S11, the provider and clinic of its claim procedure rows sent before the close's recompute (F18), and the four
  internal row updates through `updateClaimProc` with their `Context` and fields only (F19: Do Not Bill to Ins, the date loop, Edit All
  Procedures, Edit Claim's ortho zeroing).
- Procedures Not Billed: after S18, a group with a claim already sends the missing ordinal (F20).
- The payment entry: after S1 and S2, the columns the window changed (F22).
- The Claim Procedure window from a payment entry: after S5, its logs left to `receiveClaimPayment` (F23).
- Mark All Received: after S6, the rows written at once (F24).
- A new insurance payment: after S7, `DepositNum` on `createClaimPayment` (F25).
- Claims to Send's Retry: after S15, the delivery the window showed and the program's two log texts (F26).

## Tests

`OpenPmsApiTests.ClaimsReviewFailureTests` (new): a subscriber's delete on an outage and a 422 (the API's words, the prefix for a refusal
only) and its order; the plan repair's stop; the provider and referral merges first (a refusal thrown, nothing shown twice, the count),
their order and the windows' catch; a plan merge's refusal shown; a carrier combine keeping the refused and the not-retried carriers; which
failures are retried; 403 and 404 shown, 503 and an outage asked, Yes and No; Edit Insurance Plan's save quiet on an unchanged plan and
showing a refusal; multi-visit's three kinds on an outage and a 422; the fee update and the Treatment Plan's save on an outage and a 422;
insurance history's new procedure deleted again and a moved date reported; a payment plan's delete and pay-as-total on an outage; the row
order after an attach; Undo in one call; a print loop going on after a refusal; the ERA window's stops and Batch's one message.
`ClaimsLastGapsApiTests` and `ClaimsOutsideApiTests`: the merge's no-asker and refusal cases now shown, not thrown; the refusals'
exception type. `OpenPmsApiTests.ClaimsReviewCallsTests` (new): Edit Procedure's revert, refills, double-click and Do Not Bill to Ins
(their source order; the stored estimates' recompute in one call); deleteClaimProc's two cases in the query and a refusal's words; the
Treatment Plan's frequency branch dates; a new payment on a deposit, without one, and the deposit refused; Retry's key; Batch without the
second detach; Request Benefits cancelled before and while waiting (no read-back) and not cancelled (read back); the later claims' heading;
a tracking entry's refusal and Edit Claim's log; Canadian Reverse disabled and refused, and the 270 window's Delete on an outage (their
source order). The switch false runs the program's code, covered by the database suites as before.

## A printed claim that is not marked (2026-12-28)

The paper is out before the API is told. When `markClaimsPrinted` then failed, staff read only the API's words ("Someone else is saving this right now. Nothing was saved."): not that the claim was
printed, nor which one. It stayed Waiting and could be sent electronically as well. `OpenPmsDental/Logic/ClaimPrintJob.cs` now holds the claims of one print, and `ClaimPrintL.cs` says what is left.

| Answer | What the program does |
|---|---|
| `record_busy`, 502, 503, 504, no answer | Again after 1, 2 and 4 seconds, same `Idempotency-Key` |
| `idempotency_in_progress` | Again after its `Retry-After`, same key, for up to 150 seconds: the API may still be at work on a request that was cut short |
| `save_in_doubt` | Not repeated |
| Any other refusal, and a question that staff cancelled | Not repeated |

- The first try is made at once, as before; the rest runs in the background while the print goes on. A request with other answers to the API's questions has a key of its own. Nobody is asked the same
  question twice.
- After any answer that leaves it open whether the claim was marked, the program reads whether a `ClaimPrinted` transaction was recorded since the print. If so, nothing is said.
- **One message at the end of the print** names the claims (patient, date of service, carrier), each with its reason, and says that they must not be sent electronically as well. **Retry** reads that
  record first and then marks with a new key; it prints nothing. The message comes too when the print's window is closed already, but not while nobody is logged on.
- Until then this computer neither sends nor prints such a claim (`ClaimL.ConfirmMayBeWithPayer`). Closing the program and logging off wait, at most 150 seconds, and then name what is left. When Windows
  ends the session, or the program is ended from outside, nothing waits: the log has the claim's number from the first repeat on.
- **Known gap:** a colleague at another computer can still send the claim electronically during these seconds, as their list shows it as waiting.
- All prints go through it: Insurance Claims, the preview and the CDA form, Edit Claim, the next insurance's claims, and Claims to Mail, which records all mailings before it marks the claims. A
  mailing that the API refuses is named in its message.
- Insurance Claims' Print no longer leaves at a printer that fails: the claims printed before it are finished, and the lists are read again. The others stay selected.
- While the claims area is not the API's, the program marks the claims in the database as before.

Tests: `tests/OpenPmsApiTests/ClaimPrintJobTests.cs`, `MailingsApiTests.cs`; `tests/BCLAIMTests/LegacySendDbTests.cs`. The printer that fails and the wait at the program's end are held by the source only.
