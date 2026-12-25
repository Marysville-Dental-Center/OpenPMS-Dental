# PREDET-4: a predetermination not sent raises the OpenPMS API's workflow alert

Package PREDET-4 of [predetermination-decision.md](../specs/predetermination-decision.md) (section 3, section 6 item 4). The owner,
2026-12-09, choosing from the options offered on PREDET-2's question 1: "API workflow alert" ([owner-questions.md](../decisions/owner-questions.md),
"Predeterminations decided by the provider"). It supersedes [PREDET-2](PREDET-2.md)'s alert of the program's own: the program reports what
stopped a preauthorization, and the API decides and clears the alert.

## Across the three repositories

- **Specification** (OpenPMS-Dental-API `07393ef`): `reportWorkflowPredeterminationNotSent` (`POST /workflow/predeterminations/ReportNotSent`,
  `x-permission` `[TPModule]`, `Idempotency-Key`), its body `WorkflowPredeterminationNotSent` (`PatNum`, `PlanNum` left out with
  `NoInsurance`, `ProcNums`, `Reason`, `ClaimNum`, `Detail` of at most 200 characters, numbers only), the closed list
  `WorkflowPredeterminationNotSentReason`, and the alert kind `PredeterminationNotSent`: one open alert per patient and plan (code
  `predetermination_not_sent.<PatNum>.<PlanNum>`), a repeat report counted on it, resolved on its own once none of its procedures is still
  waiting (sent or answered, decided No, or no longer treatment planned). `200` with the alert; `404` an unknown patient, procedure, plan or
  claim; `409` a procedure not decided yes, or sent or answered; `422` not the patient's, not treatment planned, or a plan missing or not
  the patient's. Its decision record has the 2026-12-09 row.
- **The API's build plan** (OpenPMS-Dental-API-Service `84bb4f0`, `docs/predeterminations.md`, "PREDET-4"): the route, per-procedure marks
  on its own predetermination table, the alert's text per reason, and when it clears (on listing or deciding the patient's
  predeterminations and on every follow-up run). The API's own session builds it.
- **The program** (this package): below.

## The client

`tools/api-client/operations.txt` gained `reportWorkflowPredeterminationNotSent`; `spec-pin.txt` moved to `07393ef` (the committed bundle's
SHA-256); the generated client gained the operation and `WorkflowPredeterminationNotSent` only (`generate_api_client.py --check` passes).

## What changed

- **The reasons** (`OpenPmsDentalBusiness/Api/Workflow/PredetNotSent.cs`): `PredetReasons` (the specification's fourteen, fifteen since 764aa6e, and
  `NotTreatmentPlanned`, which is never reported), `PredetCheck` (a check's reason and its own words), `PredetNotSent` (one report: the
  patient, the primary plan or none, the procedures, the preauthorization when one was made, the clearinghouse's number; `ToBody` and a log
  text of numbers only) and `PredetReportOutcome`.
- **The checks give the reason:** `PreAuthClaims.GetClearinghouseCheck` and `GetProcedureCheck`, `PredetPreAuths.GetSendCheck` (the
  string versions the button and the tests used are kept, as their `Text`); `PreAuthClaimResult.ReasonCode`, `PredetPlan.ReasonCode`;
  `PredetPreAuths.Send` returns a `PredetCheck`, with `SendFailed` when the clearinghouse did not take it.
- **In doubt** (2026-12-24): a preauthorization of which nobody knows whether it went was reported as `SendFailed` too, whose alert says that the clearinghouse did not take it, so staff could send it twice. It is
  `MayHaveBeenSent` now (`PredetPreAuths.GetNotSentReason`): the answer was lost, the program found it in doubt from before ([LEGACY-LS0](LEGACY-LS0.md)), or it may be with the payer
  ([MAY-BE-WITH-PAYER](MAY-BE-WITH-PAYER.md)). The API's question about that is asked of nobody when the program sends by itself. A server from before the reason (`400`) is told `SendFailed`, and its alert's text is its
  own: so the Predet column of the Treatment Plan shows **Sent?** in red, and its hover text says to ask first.
  Gallery G-PREDET-DOUBT: `PredetDoubtGallery`, `OPMS_PREDETDOUBT_GALLERY`.
- **`PredetPreAuths.Run`** no longer raises an alert: each problem becomes a `PredetNotSent` in `ListNotSent` (it replaces `ListProblems`),
  naming the procedures the provider asked for that the preauthorization holds. A procedure no longer treatment planned is logged, not
  reported. **`Report`** sends each one (`PredetClient.ReportNotSent`, one idempotency key per report and attempt), never throwing: the
  outcome is `Reported`, `NotServed` (the capabilities do not list the operation; nothing is asked), `NotAnswering`, `Refused` (403, 404,
  409, 422) or `Failed`, each logged with numbers and the reason. **`RunAndReport`** (what the module calls on its worker thread) reads the
  states, runs, reports.
- **Retry:** a report not taken is made again on the next attempt, as a decision's retry is: the next time the patient's Treatment Plan is
  read, the waiting decision is run again and the same check stops it again. No queue is kept.
- **The program's own alert** (`AlertType.PredeterminationNotSent`, 111) is no longer raised; `RaiseAlert`, its texts and the link to the
  "All" alert category are removed. The value stays defined: databases that ran PREDET-2 hold alert rows and category links with it, and
  a fork value is never reused (the "nothing is cut" rule keeps features; this one the owner replaced). `ClearAlerts` remains and removes a
  patient's leftover alerts when a run has nothing left to report or every report was taken.
- **The module** (`ControlTreat.Predet.cs`) calls `RunAndReport`; no UI change. The API's alert shows in the Workflow window and its
  toolbar count, as every workflow alert ([use the Workflow window](../how-to/use-the-workflow-window.md)).

## Decided here (for the owner's review)

- **The report's permission is `TPModule`**: the run happens under whichever user's session opened the patient's Treatment Plan, not only a
  provider's; a narrower one would leave the alert unraised for most users.
- **No text of the program's goes to the API**: Send Claims' missing information can name people. `Detail` carries at most
  "clearinghouse 3"; the API's alert text is its own, per reason.
- **`NoInsurance` with no plan**: the API keys its alert as plan 0. A plan dropped while the claim was being made is `NoInsurance` too.
- **A `PreauthorizationMissing` report names no claim** (the claim is gone; naming it would be a 404).
- **Leftover program alerts** are removed by the program when the patient's predeterminations are sent or reported, not by a fork step
  (rows of Open Dental's table are not changed by schema steps).

## Tests

- `M2CARRIERTests.PredetLogicTests` (19, no database; was 17): every check's reason (`Checks_GiveTheApisReason`), the report's body and log
  text (`NotSent_Body_NumbersAndTheReasonOnly`), the no-insurance plan's reason; the alert texts' test became the task text's.
- `M2CARRIERTests.PredetDbTests` (7, scratch database; was 6): a stopped run makes nothing, raises no program alert and gives the report
  (twice, on two attempts); no insurance reported without a plan; a PREDET-2 alert removed once sent; a claim that cannot be sent gives
  its claim, procedures and clearinghouse.
- `OpenPmsApiTests.PredetReportTests` (6, fake API): every reason reported, one alert per patient and plan, a repeat counted; the same
  attempt answered once, the next counted; not served (nothing asked, the column still shown) then reported on the next attempt;
  capabilities unknown (tried); the API not answering; 404, 409 and 422 refused.
- Updated: `OpenPmsApiTests.WorkflowApiTests` (30 workflow operations; the report's permission and key), `FakePredeterminationsApi` (the
  report).

## Follow-up: one rule for "needs a predetermination" (2026-12-11)

The consistency audit's finding F4: the Predet column counted the primary carrier's list or the practice's list, while the `[PreAuth]`
marker, the Chart reminder and the appointment tag counted the carriers' lists of every plan, so a code only the practice lists was `?` in
the column and nowhere else. One rule now ([design section 7](../specs/predetermination-decision.md#7-one-rule-for-needs-a-predetermination)),
with the owner's answer of 2026-12-11 (a code only the secondary carrier lists still shows `[PreAuth]`, as Open Dental does):

- `PredetLogic.GetListing`: per plan, its carrier's list; for the primary plan also the practice's list. The column's `?` is its primary test.
- `CarrierPreAuths.GetNeeds(..., practiceCodes)` makes the candidates and marks an entry only the practice's list makes
  (`PreAuthNeed.IsPracticeListOnly`); `GetNeedsForProcNums` and `GetNeedsForAppointments` read the practice's list when asked
  (`isPracticeListCounted`, default false: Open Dental's needs).
- `PredetLogic.GetNeeds`: without the API's states, the carriers' entries only (Open Dental's rule, unchanged); with them, every candidate
  through the procedure's decision. Used by the marker (`ControlTreat.PreAuth.cs`), the reminder (`ControlChart.PreAuth.cs`) and the
  appointment table (`Appointments.PreAuth.cs`: the flag and codes stay Open Dental's, `preAuthProcs` lists every candidate, and
  `ControlApptPanel.Predet.cs` tags an appointment with no flag once the decisions are read).
- The Chart reminder's sentence names the practice's list when a procedure is there only by it (`FormPreAuthReminder`); gallery
  G-PREDET-F4 (the reminder at 100% and 150%, before and after). The marker has no hover text, so none was added.

Tests: `M2CARRIERTests.PredetLogicTests` (+4: the listing, the candidates, the needs without and with the states),
`M2CARRIERTests.PredetDbTests` (+1: the appointment table and the reminder's read with a practice's code),
`UiRefreshTests.PreAuthReminderGallery` (opt-in, the gallery's pictures).

## Follow-up: a procedure only declined treatment options hold (2026-12-11)

The consistency audit's finding F7: predeterminations took every TP or TPi procedure as still planned, so after the patient signed option
B the implant the provider ticked on option A was still made and sent, and still reminded of. The API's session answered with a new state
(specification OpenPMS-Dental-API `0c97d67`, service `15be56c`); the program's side follows
([design section 8](../specs/predetermination-decision.md#8-a-procedure-only-declined-treatment-options-hold-declinedoption)).

**The pin** moved from `62d1955` to `0c97d67` (`tools/api-client/spec-pin.txt`, the committed bundle's SHA-256; regenerated from the
bundle at that commit with `generate_api_client.py --spec`, then `--check`). `ApiModels.g.cs` changed in its pin lines only: enums stay
strings, so `DeclinedOption` needs no generated change. Every change of the specification between the two commits, checked:

- `f6c2a50` Forms: a consent's Treatment rule counts, for a patient's client and the front desk schedule's `FormsDue`, only treatment on a
  saved option not declined. Wording only, no field; the program reads neither (staff's `listFormsDue` is unchanged). Compatible.
- `0c97d67` Predeterminations: `WorkflowPredeterminationState` gains `DeclinedOption`; `reportWorkflowPredeterminationNotSent` answers
  `409 declined_option` for such a procedure; the `PredeterminationNotSent` alert resolves when only such procedures remain; the
  `PredeterminationFollowUp` job files no "not back" task for one. Additive; handled below. An API before it keeps saying `Waiting`, and the
  program's own rule leaves the procedure out all the same.

**What changed:**

- **The rule** (`TreatPlanDeclines.GetDeclinedOnly`, pure, and `GetDeclinedOnlyForPat`, one query when the patient declined anything):
  the API's words, a procedure TP or TPi on at least one saved plan with a `treatplandecline` row and on no saved plan without one, with
  the latest decline's date.
- **The state** (`PredetLogic.STATE_DECLINED_OPTION`, `PredetCellKind.DeclinedOption`): `GetCell` shows `Declined 12/10`, read-only, not
  highlighted, with its hover text; an undecided procedure no list names stays blank and read-only; a lapsed estimate on a declined option
  is not asked for again. `GetPreAuthNeed` counts it as not needed (the marker, the Chart reminder and its Create Preauth Now, the
  appointment tag).
- **The read** (`PredetL.ReadAsync`): with the states, the patient's declined-only procedures (`PredetRead.DeclinedOnly`);
  `PredetRead.Find` applies the rule to the API's state (`PredetLogic.ApplyDeclinedOnly`: Sent, Answered and Lapsed keep theirs), so
  an undecided candidate the API does not list is treated as a decided one is.
- **Made, sent, reported** (`PredetPreAuths.Run`, `PredetLogic.GetPlan`): a declined-only procedure is left out of the preauthorization
  and of the report, whatever the API's state or a renewal says (`PredetPlan.ListProcNumsDeclinedOnly`). `PredetClient.ReportNotSent`
  takes `409 declined_option` as `PredetReportOutcome.DeclinedOption`: logged, not shown, and counted as done (the patient's PREDET-2
  alerts are cleared as on a report taken).
- **The module** (`ControlTreat.Predet.cs`): the cell's date, and the run after a read starts only for a procedure still Waiting by the
  rule. Without an API address nothing changes.

Tests: `M2CARRIERTests.PredetLogicTests` (+4: the cell, the rule applied to each state, the needs with and without the states, the plan),
`M2CARRIERTests.PredetDbTests` (+1: a run leaves the declined-only crown out of the claim and the report), `BTPTests.TreatPlanDeclineTests`
(+2: the rule in the API's words, and on the scratch database), `OpenPmsApiTests.PredetReportTests` (+2: `409 declined_option` expected,
`DeclinedOption` listed and decided against the fake API; `FakePredeterminationsApi` answers both). Gallery G-PREDET-F7 (`PredetGallery`,
states `f7-before` and `f7-after`, and the hover texts): the Treatment Plan module on a declined option, at 100% and 150%.
