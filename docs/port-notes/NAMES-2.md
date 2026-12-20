# Port note: NAMES-2, names in place of numbers everywhere staff look

Design: [record-names-2.md](../specs/record-names-2.md) (section 10 records the owner's answers). It extends [NAMES](NAMES.md).

## The display part

What staff see directly shows names; what is stored keeps record references in the one form `<kind> #<number>` ("patient #2",
"claim #456"), and every screen staff read names them when it shows them.

- **One finder and renderer** (`StoredTextNames`, `OpenPmsDentalBusiness/Logic/StoredTextNames.cs`), without a database: it finds the
  reference form (the longest kind word first, any case, never inside a word, a number of 1 or more), the database labels the program wrote
  before ("PatNum: 2", "ClaimNum 456", "DocNum 5512" and the other keys), and the task history's "This task was copied from task 88". The
  OpenPMS API's own words ("run #3", "batch #9", "transaction #11" and the others of its specification) are read so they are never taken
  for a record of the program's, and are shown as written. A description the API writes after a reference ("procedure #789 (D2740 #3,
  Crn)") stays beside the name. A number in any other words is never named.
- **How a reference shows** (design 5.3): a patient as "Sampleton, Alex, Patient #2"; a claim, task or plan with its number after the name;
  a payment or insurance payment with its number only when Account's "Show payment and claim numbers" is on; a record that is gone as
  "a deleted task (task #88)"; a record the user may not see (its permission, a restricted clinic) as the stored words.
- **The nine program-only kinds** (image, mount, payment plan, insurance payment, adjustment, statement, sheet, eForm, clinic) are named by
  `RecordNames` and read by `RecordNameReader`, each with the permission its window checks.
- **Batching and caching** (`StoredTextNamer`): a screen reads the names of all its texts at once, in pages of 500 and up to 5,000 records,
  and keeps them for two minutes; a text with no reference reads nothing.
- **Tasks** (the Tasks window and the main window's task panel): each description and note shows names. **Edit Task** and **Edit Task
  Note** (the owner's choice A, "Names, saved as numbers"): the box shows each name as one protected unit; typing around it is free,
  Backspace or Delete next to it removes the whole name, and the text is saved with the reference in its place (`StoredTextBoxBinding`).
  The notes grid shows names. **Task history**: the Changes column shows names.
- **Alerts and Workflow** (`RecordNameText.FindLabelled`, `Combine`): also find the reference form and the other labels.
- **Message boxes** (`StoredTextNamer.ForMessage`): the income transfer's limit and warnings, the confirmation list's send failures, and
  the Account module's statement refusals name the records their text gives.
- **Shown text** (design 6.1): the ERA windows' procedures by code, tooth and date (column and label "Procedure"); Edit Etrans' claim by
  name, its number kept (label "Claim"); the adjustment picker's family member by first name (column "Patient"); the EHR measure events'
  patient name beside the number; the CRM's chart line and patient line by the patient's name the API gives, with "Patient #N"; an image
  attached to a task named by the task; a task attachment's image by its date (label "Image"); a duplicate fee by its schedule, code, clinic
  and provider; the standard mount templates by their names; Capture Settings' device by its description. Texts that may reach a log or a
  stored record carry the reference form and are named where shown: the statement refusals, the income transfer's overpayment warning and
  sources, the confirmation failures, the ortho auto claim's and the claim validation's errors, the plan merge warning's plan.

## Deviations from Open Dental

- The Audit Trail shows its entries as stored: the owner, 2026-12-20: "Things that staff see directly should have names, and IDs are too
  opaque to understand for staff. But for things like audit trail, mostly is consumed by you, Claude. Those can be IDs." The design's
  naming of the Audit Trail, its printout, an item's audit and the ortho chart's audit is not built.
- The ERA windows' "ProcNum" column and box, Edit Etrans' "ClaimNum" box, the adjustment picker's "PatNum" column and the task
  attachment's "DocNum" box show names in place of the number; the EHR measure events gain a Patient column.
- The confirmation list's failure reads "Message not sent to <patient>" in place of "Message send fail for Patnum:N".
- The income transfer's overpayment warning names the procedure and the patient.
- Tasks and Edit Task read names on the screen's thread, at once for the list and kept two minutes (the design read them later); a list
  whose texts name nothing reads nothing.
- The income transfer's summary (`IncomeTransferData.SummaryText`) is shown nowhere, so it keeps its numbers.

## Tests

`StoredTextNamesTests` (OpenPmsApiTests): every kind's reference form, longest word and case, the API's words shown as written, the API's
description kept, the labels, free numbers never matched, the task history's phrase, the numbers each kind keeps, gone and hidden records,
a sentence's capital, Edit Task's box saved back, the cache, task texts named together, Alerts' reference form. The CRM, income transfer
and mount template tests follow the new texts.
