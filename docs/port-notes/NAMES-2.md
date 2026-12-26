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
  The notes grid shows names. **Task history**: the Changes column shows names. A task named in another text ("the task \"Call ...\"")
  shows its first line with the records it mentions named, one level deep.
- **Alerts and Workflow** (`RecordNameText.FindLabelled`, `Combine`): also find the reference form and the other labels.
- **Message boxes** (`StoredTextNamer.ForMessage`): the income transfer's limit and warnings, the confirmation list's send failures, and
  the Account module's statement refusals name the records their text gives.
- **Shown text** (design 6.1): the ERA windows' procedures by code, tooth and date (column and label "Procedure"); Edit Etrans' claim by
  its date of service and carrier, its number kept (label "Claim", the box as wide as the note); the adjustment picker's family member by first name (column "Patient"); the EHR measure events'
  patient name beside the number; the CRM's chart line and patient line by the patient's name the API gives, with "Patient #N"; an image
  attached to a task named by the task; a task attachment's image by its date (label "Image"); a duplicate fee by its schedule, code, clinic
  and provider; the standard mount templates by their names; Capture Settings' device by its description. Texts that may reach a log or a
  stored record carry the reference form and are named where shown: the statement refusals, the income transfer's overpayment warning and
  sources, the confirmation failures, the ortho auto claim's and the claim validation's errors, the plan merge warning's plan.

## The stored-text writers

Every text the program writes that names a record now carries its reference, written by the one helper (`RecordReferenceText.Of`):

- **The program's own** (design 6.2): the claim lock's release, a delivery's failure, a dropped plan, a down payment's payment plan, a
  pay split's patient and payment plan changes, the clearinghouse payer's medicaid mark, inventory counts (the user groups by name), the
  capture session's retake and rotate, the photo retake, mount regrouping, chart letter versions, a radiograph's 16-bit original, the ERA
  auto split's new claim, PDMP's and the preferred clinic's clinic, a video frame's description, the capture recovery's journal note and
  its errors, the predetermination task, the family balancer's payment note.
- **Open Dental's** (design 6.3): plan changes, merges and subscriber moves; a new PatPlan; the superfamily guarantor; a claim attachment
  removed; insurance payments; the ERA windows' open and close; task deleted, reminder shown, copied, moved from a deleted list; a sheet
  or eForm moved to another patient; a deleted eForm; a sheet's signature; a credit card moved; the log-on; a prescription's provider; a
  procedure moved from an appointment that is gone.
- **Patient names in the Audit Trail** (design 6.4; the owner, 2026-12-20: "Audit trail store ids"): the inherited entries that wrote a
  patient's name (adjustments, claims created, saved, previewed, cancelled and deleted, insurance and patient payments, voids and returns,
  recurring charges, payment plan guarantors, the superfamily disbanded, Rx from a procedure group, the capture recovery's assign, reassign
  and discard; a task's patient or appointment changed, found later) write "patient #N". Old entries are never rewritten. Employee, referral and user names stay as they are.

- **The Database Maintenance log** (dbmlog), a log: "Added new claim from ClaimProcWithInvalidClaimNum. patient #N", without the name
  (Open Dental wrote "N - First Last"); the maintenance window's own result lines, which the administrator reads, keep the name.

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
- Open Dental's Audit Trail texts and task history store references in place of bare numbers and labels ("ClaimPaymentNum: 612" is
  "insurance payment #612", "Task 88 deleted" is "Task #88 deleted", "Subscriber Changed from Sampleton, Alex #2" is "Subscriber
  changed from patient #2"), and in place of a patient's name ("New claim created for Sampleton,Alex" is "New claim created for
  patient #2"): the owner, 2026-12-20, "You can change existing od behavior to store ids".
- The income transfer's summary (`IncomeTransferData.SummaryText`) is shown nowhere, so it keeps its numbers.

## Gallery G-NAMES2

`Names2Gallery.Gallery_Names2_Windows_At100And150` (UiRefreshTests; `OPMS_NAMES2_GALLERY` names the folder, `OPMS_NAMES2_SIDE` before or
after) draws Edit Task, Edit Task Note, the task history, the adjustment picker, Edit Etrans, Edit Task Attachment and the EHR measure
events at 100% and 150% on the fictional practice; the same file builds on the tree before NAMES-2 for the before pictures. The audit
fixed two findings before the owner: Edit Etrans' claim was cut in its box, and a copied task's history quoted the original's stored
words. The Audit Trail has no pictures (it shows its entries as stored). Not drawn: the ERA windows (they need an 835). Approved by the owner on 2026-12-20 ("Approve as drawn"): its 14 after pictures are rows of approved.tsv.

**G-NAMES2-CRM**, the CRM contact window (WPF), drawn on a connected desktop by `CrmWindowGallery` (`OPMS_CRM1_STATE`
contact-patient-new and contact-patient-matched, and with `OPMS_CRM1_CLICKTOCALL` off, ready and notregistered): 10 pictures, all
changed ("chart #601" became "Casey Example, Patient #601"). Approved by the owner on 2026-12-20; its 10 after pictures are rows of
approved.tsv.

## Tests

`StoredTextNamesTests` (OpenPmsApiTests): every kind's reference form, longest word and case, the API's words shown as written, the API's
description kept, the labels, free numbers never matched, the task history's phrase, the numbers each kind keeps, gone and hidden records,
a sentence's capital, Edit Task's box saved back, the cache, task texts named together, Alerts' reference form. The CRM, income transfer
and mount template tests follow the new texts. The writers' tests (claims, payments, plans, imaging and capture, inventory, eForms, chart
letters, audit texts, predeterminations) check the reference form.
