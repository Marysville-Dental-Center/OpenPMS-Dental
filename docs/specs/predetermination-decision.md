# Predeterminations decided by the provider (PREDET)

Status: **design, approved** by the owner 2026-12-06 ("looks good"), with a tolerance of $300. Owner decisions in
[owner-questions.md](../decisions/owner-questions.md) ("Predeterminations decided by the provider", 2026-12-06 and 2026-12-09). PREDET-1
is in the OpenPMS API's specification; PREDET-2, PREDET-3 and PREDET-4 are built ([port note PREDET-2](../port-notes/PREDET-2.md),
[port note PREDET-3](../port-notes/PREDET-3.md), [port note PREDET-4](../port-notes/PREDET-4.md), in the next version).
Section 7 (one rule for the need) and section 8 (a procedure only declined treatment options hold) are the consistency audit's fixes F4
and F7, built as follow-ups in [port note PREDET-4](../port-notes/PREDET-4.md).

## 1. Why

The owner, 2026-12-06: "the provider decides whether a Predetermination is needed. need ux for that with openPMS".

Today the program only knows which codes a carrier wants preauthorized (Edit Carrier's list, `carrier.PreAuthCodes`, Open Dental 26.1):
it marks those procedures `[PreAuth]` in the Treatment Plan module, reminds in the Chart and tags the appointment, until someone creates
the preauthorization by hand (the Treatment Plan module's PreAuthorization button, or "Create Preauth Now"). A predetermination the
carrier does not require (a crown the patient wants priced, an implant) is never suggested, and the provider's judgement is not recorded
anywhere. Nothing tells the front desk that it was decided, sent or answered.

Given the choices, the owner chose a checkbox in the Treatment Plan module (no pop-ups) and, once the provider says yes, a fully automatic
path: created, sent, answered and posted with no staff step.

## 2. The Predet column (Treatment Plan module)

A new display field, **Predet**, in the Treatment Plan module's grid (Setup > Display Fields, Treatment Plan category; shown by default,
first column). It is the one place the decision is made, as the owner chose; where it goes follows
[ui-organization.md](ui-organization.md) (a module's records, in that module).

One cell per treatment-planned procedure (TP or TPi) of a patient with dental insurance, in a current (Active or Inactive) plan. Saved
plans show the column read-only, as presented.

| Cell | Meaning |
|---|---|
| (blank) | Not a candidate, not decided. |
| `?` | A **candidate** not yet decided: a code the patient's carrier lists (`carrier.PreAuthCodes`) or the practice's own list (below). Highlighted as the `[PreAuth]` flag is today. |
| ☑ | The provider said yes; the predetermination is waiting to go (section 3). Also a procedure in an unsent preauthorization that somebody made by hand, with no decision: a person sends that one, never the program. |
| ☐ | The provider said no. The candidate highlight, the Chart reminder and the appointment's PreAuth tag stop for this procedure. |
| `Sent 12/06` | Sent; the answer is expected around the date shown on hover (section 5). |
| `$820 / $430` | Answered: plan pays / patient pays, from the payer's answer; the treatment plan's estimate uses it. Hover: the payer's notes and the date the estimate lapses. |
| `Lapsed` | The payer's estimate lapsed before the procedure was done. Clicking it again sends a new one. |
| `Declined 12/10` | Only treatment options the patient declined (on the date shown) hold the procedure: read-only, never sent (section 8). |

- **Clicking** a blank, `?` or ☐ cell makes it ☑; clicking ☑ makes it ☐. Space does the same on the selected rows, so several
  procedures are decided at once. Nothing opens.
- **Who:** a new fork permission, **Predetermination Decision** (`PredeterminationDecide`, 10205, in the OpenPMS API's block of
  [openpms-api-permissions.md](openpms-api-permissions.md)), checked by the API on every decision. No upgrade grant: the administrator
  grants it to the providers' user group. Without it the column is read-only.
- **The practice's list:** Setup > Family / Insurance > **Predeterminations**: candidate procedure codes and ranges, edited and checked as
  Edit Carrier's list is (`CarrierPreAuths.Check`), empty by default; the same window holds the quiet time (section 3) and, through the API, section 5's settings. The carrier's
  list still marks candidates; neither decides.
- **Through the API** (CLAUDE.md, a new feature takes the API path): the program reads the column's states and writes each decision with
  the OpenPMS API's predetermination operations (`/workflow/predeterminations`). The preauthorization itself is a claim, a billing write,
  which stays in the program until the API has its billing engine (the API's decisions of 2026-11-28); and no API feature becomes a staff
  task because of that rule, so the program makes and sends it by itself (section 3).
- The `[PreAuth]` marker in the Description column, the Chart reminder and the appointment tag read the decision: a ☐ procedure no longer
  "needs" a preauthorization, a ☑ one is shown as on its way. Which procedures they count is section 7's one rule, the column's codes
  included.

## 3. After yes: created, sent and posted with no staff step

- **Created by the program** once the provider has left the patient's decisions alone for a quiet time (a program setting, default 15
  minutes, so the plan is finished first), or at once when the provider moves to another patient or closes the module; if the program
  closes first, at the next sign-in on any computer, one computer at a time, through the API's list of what is due across patients
  (`listDueWorkflowPredeterminations`; [catch-up-program.md](catch-up-program.md#4-deferred-predeterminations-at-the-next-sign-in)): one
  preauthorization per patient and insurance plan for the ☑ procedures not yet in one (primary only; a secondary predetermination stays
  the PreAuthorization button's, by hand), with the rows the PreAuthorization button makes (`PreAuthL.CreatePreAuth`: the claim, a preauth
  claimproc and estimate per procedure, the codes' default claim notes), without opening Edit Claim. A check that would stop the button
  (no clearinghouse, a "Do not bill to ins" procedure, mixed clinics) leaves the procedure ☑ and raises a workflow alert with the reason
  (below).
- **Sent by the program** at once, as an 837 through the practice's default clearinghouse, as Send Claims would for that one claim. No
  one presses Send. A payer that takes no predeterminations online gets it by fax or mail, as the OpenPMS API's clearinghouse routes
  every claim.
- **Not made or not sent: an OpenPMS API workflow alert** (PREDET-4). The owner's answer of 2026-12-09 ("API workflow alert", from the
  options offered) supersedes PREDET-2's alert of the program's own (the Alerts menu, `AlertType.PredeterminationNotSent`, 111). The
  program reports the fact and the API decides the alert: `reportWorkflowPredeterminationNotSent`
  (`POST /workflow/predeterminations/ReportNotSent`, OpenPMS-Dental-API `07393ef`) with the patient, the primary plan (none when the
  patient has none), the ☑ procedures, the preauthorization when one was made, and a reason from the specification's closed list
  (`WorkflowPredeterminationNotSentReason`):

  | Reason | The program's check |
  |---|---|
  | `NoInsurance` | No primary plan, or it was dropped before the claim was made |
  | `NoClearinghouse` | No default dental clearinghouse (or medical, when medical insurance is shown), or the claim's clearinghouse is gone |
  | `ClearinghouseNot837` | The clearinghouse's format is not an 837 |
  | `DoNotBillToInsurance` | A procedure is marked "Do not bill to ins" |
  | `MixedClinics`, `MixedPlacesOfService` | The procedures' clinics, or places of service, differ |
  | `ZeroFee` | A $0 procedure, and the practice blocks claims for one |
  | `ClaimTypeMismatch` | The claim's type against the clearinghouse's format |
  | `NoElectronicClaims` | The carrier takes no electronic claims, or only primary ones |
  | `Icd9Codes` | A procedure has ICD-9 codes (Send Claims asks about them) |
  | `MissingInformation` | Send Claims' missing information |
  | `PreauthorizationMissing` | The preauthorization was deleted, or is not in Send Claims |
  | `SendFailed` | The send itself failed, and it surely did not go (the export folder, the connection, the sender's details) |
  | `MayHaveBeenSent` | It was handed over and nobody knows whether it arrived, or an earlier send of it may be with the payer (specification `764aa6e`, 2026-12-24). The program does not send it again by itself: a run leaves alone, and doesn't report again, what `listDueWorkflowPredeterminations` leaves out for that reason. A server that does not know the reason answers `400` and is told `SendFailed`; the column shows **Sent?** either way |
  | `Other` | Anything else (a check that gave no reason) |

  The report carries numbers and the reason only, never the program's message text, which can hold names (Send Claims' missing
  information); `Detail` is at most the clearinghouse's number. The API raises one `PredeterminationNotSent` alert per patient and plan
  (a repeat report counts as happened again), shown in the program's Workflow window and its toolbar count like every workflow alert,
  and **clears it by itself** once none of its procedures is still waiting: sent or answered, decided No, or no longer treatment planned.
  A procedure the program finds no longer treatment planned is not reported. **Who:** the report needs the Treatment Plan module
  permission (`TPModule`): it runs under whichever user's session triggered the attempt, not only the provider's.
- **When the API does not take the report** (not answering, or not serving the operation yet, which `/capabilities` says): the program
  logs the reason with the numbers only and reports it again on its next attempt, which comes as a decision's retry does (the next time
  the patient's Treatment Plan is read). A 404, 409 or 422 (the procedure is gone, no longer decided yes or already sent, or not the
  patient's) is logged and not retried until the check stops it again. The program raises no alert of its own any more; the patient's
  PREDET-2 alerts still in the Alerts menu are removed once its predeterminations are sent or reported.
- **Once sent,** the cell no longer toggles; its menu offers "Withdraw", which files a task: a sent predetermination is withdrawn with the
  payer by a person.
- **Answered:** the API's clearinghouse reads the payer's answer and returns it as an 835 for a predetermination (`CLP02` 25, each line's
  estimate as an `OA 101` adjustment). The program's automatic ERA processing posts it as it does any predetermination 835 (Open Dental's
  own handling: the preauth claimprocs' estimates, the claim received), so the Treatment Plan's estimates and the appointment show the
  payer's figures. The API keeps the estimate's lapse date and the payer's notes with the decision.
- **Denied or held for more information:** not mapped yet (the owner, on claims: "we'll have explore this when there's one"); the API
  files a task with the payer's words until then.

## 4. Data

The decisions are the OpenPMS API's own data (one writer per table), not an Open Dental column (CLAUDE.md, schema): per procedure the
decision (yes or no), who made it and when, and, from the payer's answer, the lapse date and the notes. Everything else is Open PMS's
own: the preauthorization's claim and claimprocs (`claim.DateSent`, `DateReceived`, the estimates). The API serves both together as
each procedure's state.

The program keeps two settings of its own (`forksetting`): the candidate list (`PredetCandidateCodes`, stored as `carrier.PreAuthCodes`
is) and the quiet time. Section 5's values are settings of the API's job that files the tasks, edited in the same setup window (common
rules: behaviour values are settings).

## 5. Scheduling while the answer is out

The owner, 2026-12-06: "predeter can take up to a week or so, need to consider this"; then, on this section: "higher than 50, change to
300. looks good".

- **Expected date.** Sent date plus the payer's usual time to answer, measured from the practice's own answers (the median of its last 20
  for that payer); 7 days until a payer has 5 answers. Shown on the `Sent` cell and the appointment.
- **Booking before the expected date is allowed** and says so once in the appointment window: "Predetermination expected about 12/13: the
  patient's portion is an estimate until then." Not a block: the patient decides whether to wait, and often the next free appointment is
  past the date anyway.
- **The answer arrives before the appointment:** posted by itself (section 3); the appointment's tag turns to the payer's figures. If the
  patient's portion rose by more than the practice's tolerance (a setting, default $300, the owner's), a task for the front desk to tell the patient.
- **No answer 2 working days before the appointment:** one task for the front desk ("Predetermination not back for the appointment on
  12/15"): go ahead or move it is the patient's call with staff, the one step a person has to take.
- **Lapsing.** The payer's estimate lapses (its close date): an appointment booked after that date warns in the appointment window, and an
  unscheduled procedure past it shows `Lapsed`.

## 6. Parts and order

1. **PREDET-1, the API** (written into the specification repository by its rules, built by the API's session): the decisions and
   each procedure's state (`/workflow/predeterminations`), the permission, the job that files section 5's tasks and its settings, and the
   clearinghouse's predetermination answers as 835s.
2. **PREDET-2, the program:** the permission, the column, the setup window, creating and sending the preauthorization, the existing
   flags reading the decision; a how-to guide.
3. **PREDET-3, scheduling** (section 5): the expected date and the appointment window's notes in the program; the tasks are PREDET-1's.
4. **PREDET-4, the alert through the API** (section 3, the owner's answer of 2026-12-09): the report operation and the alert kind in the
   specification, the API's build plan (OpenPMS-Dental-API-Service `docs/predeterminations.md`, built by the API's session), and the
   program reporting instead of raising its own alert.

## 7. One rule for "needs a predetermination"

The consistency audit of 2026-12-11 (finding F4) found the need worked out two ways: the Predet column counted the primary carrier's list
or the practice's list, primary plan only, while the `[PreAuth]` marker, the Chart reminder and the appointment tag started from the
carriers' lists of every plan and then read the decisions. A code only the practice lists showed `?` in the column but no marker, no
reminder and no tag, and once ticked never showed as on its way. The owner, asked whether the marker should still show a code only the
secondary carrier lists (a secondary predetermination is made by hand), answered with the recommendation: "all recommended for the fixes"
([owner-questions.md](../decisions/owner-questions.md), "The consistency audit: eight answers"): it still shows it, as Open Dental does.

One rule, in the business layer (`PredetLogic`, testable without a window or database), used by all four places:

- **Listed** (`PredetLogic.GetListing`), per procedure and insurance plan: the plan's carrier lists the code (`carrier.PreAuthCodes`); for
  the patient's **primary** plan (the lowest ordinal) the practice's list (Setup > Family / Insurance > Predeterminations) counts too. Any
  other plan counts by its carrier's list only: its predetermination is made by hand (the PreAuthorization button), never by the program.
  The column's `?` is the primary plan's test.
- **A candidate** (`CarrierPreAuths.GetNeeds`): a TP or TPi procedure (not a Canadian lab procedure), listed for the plan, with no
  preauthorization for that plan yet (sent or not) and not marked Do Not Bill Ins for it. An entry only the practice's list makes is
  marked so (`PreAuthNeed.IsPracticeListOnly`).
- **Needed** (`PredetLogic.GetNeeds`): without the OpenPMS API's states (no API address, the API not answering, or not offering
  predeterminations) the candidates the carriers list, every plan: Open Dental's rule, unchanged; the practice's list is not read. With
  the states, every candidate, read through the procedure's decision: none, needed (`[PreAuth]`, the reminder, the tag); ☑ (Waiting), on
  its way (the marker and the tag; the reminder leaves it out); ☐, sent, answered or lapsed, not needed. The decision is the procedure's,
  so it applies to a secondary-only code too.
- **The appointment tag** (`Appointments.FillPreAuthFlags`, in the data table): the flag and codes columns stay Open Dental's needs; the
  procedures column (`preAuthProcs`) lists every candidate, the practice's included, so with the states the Appointments module shows
  "PreAuth" or "PreAuth on its way" for a procedure only the practice lists.
- **The Chart reminder's sentence** names the practice's list when a procedure in it is there only by that list: "The patient's
  insurance carrier or the practice's predetermination list wants a preauthorization for these procedures: ..."; otherwise it is
  unchanged.

The `[PreAuth]` marker has no hover text, so it does not name the secondary carrier; the Chart reminder's Carrier and Plan columns do.

## 8. A procedure only declined treatment options hold (DeclinedOption)

The consistency audit of 2026-12-11 (finding F7) found predeterminations blind to declined treatment options
([declined-treatment-plans.md](declined-treatment-plans.md)): when the provider saved option A (an implant) and option B (a bridge) and the
patient signed B, option A's source plan became Inactive and its procedures TPi, which still counted as treatment planned. A ticked implant
was still made and sent, and the Chart kept reminding about it. The audit's fix needed no owner decision for the program, only the API
side's answer on whether a decline changes a predetermination; the owner approved the audit's recommended fixes on 2026-12-11 ("all
recommended for the fixes", [owner-questions.md](../decisions/owner-questions.md), "The consistency audit: eight answers"). The API's
session answered with a new state in the specification (OpenPMS-Dental-API `0c97d67`, built by the service in `15be56c`).

**The rule** (the API's words): a procedure is held only by declined options when it is TP or TPi, its ProcNum appears as
`proctp.ProcNumOrig` on at least one saved plan (TPStatus 0) that has a `treatplandecline` row, and on no saved plan without one. A
procedure on no saved plan never is. The program has the same rule in one business function, `TreatPlanDeclines.GetDeclinedOnly` (read
for a patient by `GetDeclinedOnlyForPat`), which also gives the latest of those declines' dates.

**The state** `DeclinedOption` (`WorkflowPredeterminationState`): not sent, and only declined options hold the procedure. The API orders
the states so that `Sent`, `Answered` and `Lapsed` come first (a predetermination sent before the patient chose keeps its state), then
`DeclinedOption` whatever the provider decided, then `Waiting` or `Declined`. The provider's decision is kept: the state returns to
`Waiting` or `Declined` once an open or chosen option holds the procedure again (the provider saves the option again). The API answers a
report of one not sent with `409 declined_option`, its `PredeterminationNotSent` alert clears when only such procedures remain, and its
follow-up job files no "not back" task for one. A decision for one is still taken and answered `DeclinedOption`.

**What the program does** (only with the OpenPMS API's states; without an API address, or with the API not answering, nothing changes:
Open Dental's rule, section 7):

- **Not a candidate:** `PredetLogic.GetNeeds` treats `DeclinedOption` as not needed, as it does No and Sent, so the `[PreAuth]` marker,
  the Chart reminder (and its Create Preauth Now) and the appointment tag leave it out.
- **Shown read-only as declined:** the Predet cell shows `Declined 12/10` (the decline's month and day, as Sent does; `Declined` when
  the date is not known yet), not highlighted, not changed by a click or Space; on hover: "The patient declined the treatment options that
  hold this procedure on 12/10/2026, so no predetermination is sent for it. It counts again once a saved option the patient has not
  declined holds it, with the provider's decision kept." An undecided procedure of a declined option that no list names stays blank, and
  is not decided either. A lapsed estimate on a declined option stays `Lapsed` but is not asked for again (read-only).
- **Never made, sent or reported:** `PredetPreAuths.Run` and `PredetLogic.GetPlan` leave such a procedure out of the preauthorization the
  program makes and of the report, whatever the API's state says (an API before `0c97d67` still says Waiting) or a renewal asks; a `409
  declined_option` to a report is expected (`PredetReportOutcome.DeclinedOption`): logged, never shown, and it counts as done.
- **The local rule and the API agree:** the program reads the declines from the practice database with the states
  (`PredetRead.DeclinedOnly`), and `PredetRead.Find` applies the rule to the API's state (`PredetLogic.ApplyDeclinedOnly`), so an
  undecided candidate (which the API does not list) is treated the same as a decided one.
- **Not changed:** the PreAuthorization button and Edit Claim stay a person's choice of procedures (Open Dental's); an unsent
  preauthorization made before the patient chose is sent as it was made when another procedure on it is ticked.
