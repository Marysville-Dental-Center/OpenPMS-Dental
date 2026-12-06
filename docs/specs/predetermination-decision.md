# Predeterminations decided by the provider (PREDET)

Status: **design, approved** by the owner 2026-12-06 ("looks good"), with a tolerance of $300. Owner decisions in
[owner-questions.md](../decisions/owner-questions.md) ("Predeterminations decided by the provider", 2026-12-06).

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
| ☑ | The provider said yes; the predetermination is waiting to go (section 3). |
| ☐ | The provider said no. The candidate highlight, the Chart reminder and the appointment's PreAuth tag stop for this procedure. |
| `Sent 12/06` | Sent; the answer is expected around the date shown on hover (section 5). |
| `$820 / $430` | Answered: plan pays / patient pays, from the payer's answer; the treatment plan's estimate uses it. Hover: the payer's notes and the date the estimate lapses. |
| `Lapsed` | The payer's estimate lapsed before the procedure was done. Clicking it again sends a new one. |

- **Clicking** a blank, `?` or ☐ cell makes it ☑; clicking ☑ makes it ☐. Space does the same on the selected rows, so several
  procedures are decided at once. Nothing opens.
- **Who:** a new permission, **Predetermination Decision** (given to the Providers group by the migration step; `openpms-api-permissions`
  style: reserved number, audit entry per decision). Without it the column is read-only.
- **The practice's list:** Setup > Family / Insurance > **Predeterminations**: candidate procedure codes and ranges, edited and checked as
  Edit Carrier's list is (`CarrierPreAuths.Check`), empty by default; the same window holds section 3's and 5's settings. The carrier's
  list still marks candidates; neither decides.
- **Through the API** (CLAUDE.md, a new feature takes the API path): the program reads the column's states and writes each decision with
  the OpenPMS API's predetermination operations; it writes nothing to the database itself.
- The `[PreAuth]` marker in the Description column, the Chart reminder and the appointment tag read the decision: a ☐ procedure no longer
  "needs" a preauthorization, a ☑ one is shown as on its way.

## 3. After yes: created and sent with no staff step

- **Created and sent by the OpenPMS API** once the patient's decisions have been left alone for a quiet time (setting, default 15
  minutes, so the provider finishes the plan first): one preauthorization per patient and insurance plan (primary only; a secondary
  predetermination stays the PreAuthorization button's, by hand), with the rows the PreAuthorization button makes today
  (`PreAuthL.CreatePreAuth`: the claim, a preauth claimproc and estimate per procedure, the codes' default claim notes), sent through its
  clearinghouse as Send Claims would. No one presses Send. A ☐ during the quiet time takes the procedure out before anything is made. A payer that takes no predeterminations online gets it by fax or
  mail, as the clearinghouse routes claims.
- **Once sent,** the cell no longer toggles (its menu offers "Withdraw", which files a task: a sent predetermination is withdrawn with the
  payer by a person).
- **Answered:** the API reads the payer's answers daily and posts each to its preauthorization as Edit Claim's preauthorization payment
  does by hand (received, each procedure's estimate), with the payer's notes in the claim note and its lapse date. The Treatment Plan's
  estimates and the appointment then show the payer's figures.
- **Denied or held for more information:** not mapped yet (the owner, on claims: "we'll have explore this when there's one"); it files a
  task with the payer's words until then.

## 4. Fork data

The decision is not an Open Dental column (CLAUDE.md, schema): a fork-only table, `procpredet`, in a `ForkTableSet`, written only by
the OpenPMS API (one writer per table):

| Column | |
|---|---|
| `ProcPredetNum` | key |
| `ProcNum` | the procedure (unique) |
| `Decision` | 1 yes, 2 no |
| `UserNum`, `DateTDecided` | who decided, when |
| `ClaimNum` | the preauthorization it went in (0 while none) |

The candidate list and the values below (the quiet time, the default and measured time to answer, the tolerance, the days before an
appointment) are the API's settings, kept by it and edited in the program's setup window (common rules: behaviour values are settings). The sent date, the
answer and the lapse date are the preauthorization's own (`claim.DateSent`, `DateReceived`, the claimprocs; the lapse date in a
`procpredet`-side column `DateLapses`, since Open Dental's claim has none).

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

1. **PREDET-1, the API's operations** (written into the specification repository by its rules, built by the API's session):
   `procpredet` and its step, the decisions and states, the settings, the permission check; then creating and sending the
   preauthorization, reading and posting the answers, the tasks.
2. **PREDET-2, the program:** the permission, the column, the setup window, the existing flags reading the decision; a how-to guide.
3. **PREDET-3, scheduling** (section 5): the expected date, the appointment window's notes and the tasks.
