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
  grids are filled again. **Send Claims' Print and Claim Print:** a refused `markClaimsPrinted` is shown (the paper is already out) and
  the next claim is printed; Claim Print's preview then reports the claim not sent.

## Deviations

- **A merge's Retry** is new: the program wrote the claims in the same database work and had nothing to retry. Retry is offered only when
  the API did not answer or answered 5xx, 408 or 429; any other refusal is shown in the API's words. The provider and referral merges and a
  subscriber's delete call the API before the program's own writes, so a failure leaves them as they were. After a plan merge, a plan's
  insurance history move or a subscriber's plan change, the program's part is already written: No leaves the claims pointing at the old
  plan, which the program has already merged away, logged with the IDs only; fix them with a later merge or Database Maintenance. A carrier
  combine keeps the carriers whose etrans were not moved.
- **Every Edit Insurance Plan save reaches the API:** with the switch true, each Edit Insurance Plan save with a subscriber sends
  `reassignClaimReferences` `SubscriberPlan`, as the program ran its statements on every save (they also repair rows that drifted); a
  refusal is shown in the API's words and the save goes on.

## After the specification (S items)

- `ClaimsOutsideRouted.DeleteSubscriberClaimProcs`: after S26 (a `Context` for the plan repair, which checks no permission).

## Tests

`OpenPmsApiTests.ClaimsReviewFailureTests` (new): a subscriber's delete on an outage and a 422 (the API's words, the prefix for a refusal
only) and its order; the plan repair's stop; the provider and referral merges first (a refusal thrown, nothing shown twice, the count),
their order and the windows' catch; a plan merge's refusal shown; a carrier combine keeping the refused and the not-retried carriers; which
failures are retried; 403 and 404 shown, 503 and an outage asked, Yes and No; Edit Insurance Plan's save quiet on an unchanged plan and
showing a refusal; multi-visit's three kinds on an outage and a 422; the fee update and the Treatment Plan's save on an outage and a 422;
insurance history's new procedure deleted again and a moved date reported; a payment plan's delete and pay-as-total on an outage; the row
order after an attach; Undo in one call; a print loop going on after a refusal; the ERA window's stops and Batch's one message.
`ClaimsLastGapsApiTests` and `ClaimsOutsideApiTests`: the merge's no-asker and refusal cases now shown, not thrown; the refusals'
exception type. The switch false runs the program's code, covered by the database suites as before.
