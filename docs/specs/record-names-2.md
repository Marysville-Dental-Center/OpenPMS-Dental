# Names in place of numbers, everywhere staff look (NAMES-2)

Package **NAMES-2**, release 0.5.2. **Date:** 2026-12-20. **Status:** the display part built ([port note NAMES-2](../port-notes/NAMES-2.md)); the stored-text writers built (the same port note). The
Audit Trail is not named at display (section 10, item 5). It extends
[record-names.md](record-names.md) (NAMES: `RecordNames`, `RecordNameText`, the Alerts window) and keeps
[patient-number-shown.md](patient-number-shown.md) (CHART-PATNUM: the patient number and the claim number shown).

## 1. Why

The owner, 2026-12-20, in the OpenPMS API's session: "The idea is to make things more actionable for staff. If IDs are being referred,
staff don't know how to associate that information. Look across the board ... don't look just in alerts. Look at everything", confirmed
here on a card: "Confirm, in 0.5.2". The stored text, confirmed the same day: "Confirm this plan (Recommended)". Both are in
[owner-questions.md](../decisions/owner-questions.md), "Names in place of numbers, everywhere staff look (NAMES-2, 2026-12-20)".

NAMES named the records in the Alerts window, the Workflow window and the OpenPMS API's refusals. NAMES-2 does the rest of the program:
every window, message box, grid, printout and stored text where staff meet an internal number.

## 2. The rules

1. **Shown text names the record** the way staff know it, with NAMES' names (section 4 of record-names.md; new kinds in section 3 below),
   so one record reads the same everywhere.
2. **Numbers staff use stay, with the name beside them** (owner, 2026-12-19 and 2026-12-20): the patient number, the claim number, the task
   number, the insurance plan's ID, payment and insurance payment numbers where **Show payment and claim numbers** is on, tooth numbers,
   NPI, check numbers, the payer's claim number, invoice numbers. A patient shown where a number showed reads "Sampleton, 'Al' Alex J,
   Patient #2" (the CRM's form, decision of 2026-12-20).
3. **Stored text carries the number, never a name** (section 4): the program writes each record into a text it stores (the Audit Trail,
   task text and task history, notes, a message that may also reach a log or an exception) as a **reference** in one fixed form, `<kind>
   #<number>`. The common rule holds with no exception: a patient's name, or a record named by its patient, is never written with the text.
4. **The screens that show stored text name the references when they show them** (section 5): the Audit Trail, the Tasks windows, the task
   history, the Alerts window and the Workflow window. Old rows read right too: the Audit Trail and the task history are never rewritten,
   so the screens also read the forms the program wrote before (section 5.2).
5. **Logs keep numbers only** (the program's log, `ApiLog`, `Logger`, the capture log, crash reports, exception messages). Nothing here
   changes a log line.
6. **What goes to other systems does not change** (claims, 837 notes, statements to services, bridges, HL7, e-mail templates' `[PatNum]`).
7. **Support-facing places keep their numbers**: Database Maintenance, the query window, the HL7 message log, the database tools'
   columns, the EHR measure reports' patient number columns where a name is beside them, the crash report.
8. **Inherited Open Dental texts that change are deviations**, each listed in the port note (`docs/port-notes/NAMES-2.md`).

## 3. Record kinds: the new ones

NAMES' kinds and names stay (record-names.md section 4). NAMES-2 adds these kinds to the program's `RecordKind` (the program's only; the
OpenPMS API's `RecordReference.Kind` is not changed, and a reference from the API with one of these kinds is read as any other):

| Kind | Reference word | Named as | Seen by (`GetPermissionsToSee`) |
|---|---|---|---|
| Image (`document`) | image | its description and date ("Bitewing, 12/01/2026"); a frame of a video "the photo from the video of 12/01/2026" | the Imaging module |
| Mount | mount | its description and date ("FMX, 12/01/2026") | the Imaging module |
| Payment plan (`payplan`) | payment plan | the patient, the date, the total ("the payment plan of Sampleton, 'Al' Alex J, 12/01/2026, $2,400.00") | the Account module |
| Insurance payment (`claimpayment`) | insurance payment | the carrier, the check number, the amount, the date ("the insurance payment from Example Dental Benefits, check 10442, $412.00, 12/18/2026") | ClaimView or InsPayEdit |
| Adjustment | adjustment | its type, amount, date, patient ("the adjustment Courtesy, -$20.00, 12/01/2026, Sampleton, 'Al' Alex J") | the Account module |
| Statement | statement | the patient and the date ("the statement of Sampleton, 'Al' Alex J, 12/01/2026") | the Account module |
| Sheet | sheet | its description and date ("Medical History, 12/01/2026") | the Family module |
| eForm | eForm | its description and date | the Family module |
| Clinic | clinic | its abbreviation, or its description when it has none | any user |

Reads go into `RecordNameReader` (one query per kind, in batches of at most 500, each kind failing alone, as NAMES), with the clinic rule
for the kinds that have a clinic (a payment plan's, an adjustment's, a statement's patient's clinic).

## 4. Stored text: the reference form

A reference is the kind's reference word (section 3 and NAMES' words: patient, claim, preauthorization, procedure, appointment, task, task
list, delivery, mailing, ERA, payment, plan, carrier, provider, user, clearinghouse), a space, `#` and the number, digits only, written
invariantly: `patient #2`, `claim #456`, `preauthorization #460`, `procedure #789`, `task #88`, `plan #7`, `image #5512`, `payment plan
#31`, `insurance payment #612`. One helper writes it (`RecordReferenceText.Of(RecordKind,long)`), so no writer spells it by hand.

- **Why this form:** it reads right as it is (on a printout, in a query, in the API's other clients) and it is never another number: a
  text's "2 times", "$412.00", a tooth's "#30", "claims 3 of 5" have no kind word with `#` before the digits. The API's texts use "claim
  1234" with references beside them (NAMES); a stored text has no references beside it, so it needs the `#`. Staff may type it too: a task
  that says "call about claim #456" shows the claim's name (the how-to says so).
- **The words around it** are written so the reference stands where a noun would: "Task #88 deleted", "Credit card moved to patient #2",
  "Removed attachment 3391 from claim #456", "Merged plan #7 and plan #8 into plan #9".
- **Never a name with it:** a record about a patient (a patient, a claim, a procedure, an appointment, a payment, an adjustment, a
  payment plan, a statement, an image, a mount, a sheet, an eForm) is written by its reference only. A record that is not about a patient
  (a carrier, a payer, a clinic, a provider, a user, a fee schedule, a procedure code, a task list, a supply) may carry its description
  beside its reference, as Open Dental's texts do today; it is not patient data.
- **Notes that leave the program** (a claim note sent to the payer, a payment note printed on a statement) say what they mean in words, not
  by reference, and without the patient's name: "from the claim of 06/10/2026, Example Dental Benefits (primary)". A note that stays
  inside carries the reference too: "(claim #456, 06/10/2026, Example Dental Benefits)".
- **An exception's message** keeps the reference form (it may be logged), and the message box that shows it names it (section 5.4).

**The OpenPMS API's part** (coordination, the API session's work): its one-time rewrite of tasks and notes writes this same form (tasks and
notes have no references stored beside them); its alerts and run items keep their `References`. From now on the API writes this form in
what it stores in the practice database (task text, Audit Trail entries). The lead passes this section to the API session.

## 5. Naming at display time

### 5.1 Where

| Screen | What is named | How it shows |
|---|---|---|
| Audit Trail (`FormAudit`, `AuditTrailGrid.MakeRow`) and its printout | Log Text | short names in the grid, the printout as the grid |
| An item's audit (`FrmAuditOneType`, opened from Edit Claim, Edit Appointment, a procedure and the others) and the ortho chart's audit (`FormAuditOrtho`) | the log text | short names |
| Tasks (`UserControlTasks` in the Tasks window and the main window's task panel; `FormTasksForAppt`; `FormTaskSearch`'s results) | each task's description and notes | short names |
| Edit Task (`FormTaskEdit`) and its reminder popup | the description and the notes grid | full names (the description box: section 5.5) |
| Task history (`FormTaskHist`, `TaskHists.GetChangesDescription`) | Changes | full names |
| Alerts window (`AlertList`) and Workflow window (`WorkflowView.GetItems`) | as NAMES, plus the references of section 4 found in the text, after the API's references and the keys | as NAMES |
| A message box that shows an exception's message or a stored text | its text | full names, plain (a message box opens nothing) |

### 5.2 Finding the references in a stored text (`StoredTextNames.Find`, tested without a database)

In this order, each match taken once, the longest kind word first ("payment plan #31" before "plan #31", "insurance payment #612" before
"payment #612", "task list #5" before "task #5"):

1. **The reference form** of section 4, case ignored, the number 1 to 19 digits, no letter or digit right before the word or after the
   number.
2. **A database key's label**, as Open Dental and the program wrote them before (`RecordNameText.FindLabelled`, extended): `PatNum`,
   `ClaimNum`, `AptNum`, `ProcNum`, `TaskNum`, `PayNum`, `PlanNum`, `InsPlanNum`, `DocNum`, `MountNum`, `PayPlanNum`, `ClaimPaymentNum`,
   `EtransNum`, `AdjNum`, `StatementNum`, `ProvNum`, `UserNum`, `ClinicNum`, each followed by an optional `:`, `#` or space and the number
   ("PatNum: 2", "ClaimNum:1234", "DocNum 5512", "PatNum #2").
3. **The old phrases**, only in the Audit Trail and only for the permission each was written under (so a phrase never matches another
   entry's words), and in the task history for its own phrase:

| Permission (Audit Trail) | Old words | Kind |
|---|---|---|
| TaskDelete | "Task N deleted" | task |
| TaskReminderPopup | "Reminder task N shown to user" | task |
| InsPayCreate, InsPayEdit | "Claim Payment: N", "Claim Payment Deleted: N" | insurance payment |
| InsPayCreate | "eTrans number: N" | ERA |
| InsPlanChangeSubsc | "Subscribers Moved from N to M"; "Subscriber Changed from <name> #N to <name> #M" | plan; patient |
| InsPlanEdit | "insurance plan number N", "Insurance plan N for the carrier", "Merged the following PlanNum(s): N, ... into M" | plan |
| ClaimEdit | "moved to new claim N" | claim |
| SecurityAdmin | "Edit Claim lock released by hand: claim N" | claim |
| the permission Send Again logs under (`OpenPmsApiClaimDelivery`) | "Delivery N failed at the OpenPMS API" | delivery |
| SheetEdit, EFormEdit | "Sheet with ID N", "eForm with ID N" | sheet, eForm |
| UserLogOnOff | "User: N has logged on." | user |
| RxCreate, RxEdit | the provider in "CREATED(date,drug,ProvNum:N,...)", "FROM(date,drug,N,...)", "TO(date,drug,N,...)" | provider |
| ImageEdit, ImageCreate | "of mount N", "Chart letter edited, new version N replaces M" | mount; image |
| PaymentEdit | "patient number changed from 'N' to 'M'", "payment plan number changed from 'N' to 'M'" (`SecurityLogEntryHelper`'s words) | patient; payment plan |
| (task history) | "This task was copied from task N" | task |

   Rows the OpenPMS API wrote before this release: if the API marks its entries (a `LogSource` of its own, to be confirmed by the API
   session), its "<kind> <digits>" words (its writing standard, record-names.md section 8) are read as references for its rows only.
4. Nothing else. A free number in a text (typed by staff, or an Open Dental phrase not in the table) stays as it is.

### 5.3 How a reference is shown

The reference's words are replaced by the record's name (`RecordNameText.Render`, short in a list, full in a window or message box):

- **The kinds whose numbers staff use keep the number after the name**: a patient "Sampleton, 'Al' Alex J, Patient #2"; a claim or a
  preauthorization "the claim of Sampleton, 'Al' Alex J, 06/10/2026, Example Dental Benefits (primary), $412.00, Sent 06/12/2026 (claim
  #456)"; a task "the task "Call the payer about the crown" (task #88)"; a plan "Example Dental Benefits, group Example Co (EX100) (plan
  #7)"; a payment and an insurance payment, "(payment #40)", only while **Show payment and claim numbers** is on.
- **The other kinds show the name alone**: "the procedure D2391 #30 O, 06/30/2026, Sampleton, 'Al' Alex J".
- **A record that is gone** is named by its kind with its number ("a deleted task (task #88)"), so support can still find it.
- **A record the user may not see** (NAMES' permission and clinic rules) keeps the stored words as they are ("claim #456"): the text
  is not changed, nothing is read for it.
- A sentence's first word is capitalized, as NAMES does.

### 5.4 Reads and speed

Each screen collects the references of the rows it shows, reads them once per kind (`RecordNameReader.ReadAsSeen`, in batches of at most
500) into the screen's `RecordNameBook`, and keeps the book while the screen is open; a refresh reads only what it has not named. The
reads are off the UI thread: the Audit Trail reads the names with its rows (it already reads off the UI thread on a report server when
**AuditTrailUseReportingServer** is on; the names come from the practice database) and fills the grid once; the Tasks grid, which a signal
refreshes often, shows its rows at once and fills the names in, as the Alerts window does. A row's text is parsed once (regular
expressions with a time-out, as NAMES). A read that fails leaves the stored words, with the kind logged (never a name).

A message box that shows an exception's message or a stored text names it through one helper (`StoredTextNames.ForMessage`), which reads
on the calling thread (a message box is shown once, for a few records).

### 5.5 The task's own text boxes (a choice for the lead)

Edit Task's description box and Edit Task Note's box are where staff type. Two ways:

- **A (recommended):** the box shows the names, each named record kept as one unit (a protected span of the rich text box: typing before
  and after it is free; deleting it removes the whole name); OK writes each unit back as its reference. The text staff type is unchanged.
- **B:** the box shows the stored text (the references read "claim #456") while it can be edited; the read-only box (another user's task,
  a task that is done) shows the names. Simpler; staff then see the reference form while they edit.

## 6. Inventory

Found by reading the starting list and by scanning the code for every text that puts a record's number next to words (the program's
`SecurityLogs.MakeLogEntry` texts, message boxes, grid columns, labels, task and note texts, descriptions), excluding SQL, file names,
keys and logs. "Fork" is the program's own code; "OD" is inherited (a deviation when it changes). Line numbers are at `d2257c79e`.

### 6.1 Shown text (named when written; not stored)

| Where (file:line) | Today | New | Origin | Deviation |
|---|---|---|---|---|
| Etrans835 claim pay, `FormEtrans835ClaimPay.cs:186,210` | grid column "ProcNum", the number | column "Procedure": "D2391 #30 O, 06/30/2026" (the claim's patient is the window's) | OD | yes |
| ERA claim, `FormEtrans835ClaimEdit.cs:116,137` | grid column "ProcNum", the number | column "Procedure", as above | OD | yes |
| ERA procedure, `FormEtrans835ProcEdit.cs:189,203` and its "ProcNum" label | "835 Procedure: 1234" (window and printout) | "835 Procedure: D2391 #30 O, 06/30/2026"; the label "Procedure" | OD | yes |
| Edit Etrans, `FormEtransEdit.cs:37` | box "ClaimNum": the number | box "Claim": "#456, Sampleton, 'Al' Alex J, 06/10/2026, Example Dental Benefits" (the number kept, the name beside) | OD | yes |
| Adjustment picker, `FormAdjustmentPicker.cs:59,80` | column "PatNum" alone | column "Patient" (the family member's name) before "PatNum" | OD | yes |
| CRM contact, `CrmFlow.cs:372` (`ChartLine`), `FrmCrmContact.xaml.cs:326` | "Chart #2, linked by staff" | "Sampleton, 'Al' Alex J, Patient #2, linked by staff" | fork | no |
| CRM, `CommFormat.cs:183` (`ChartText`), `CrmFlow.cs:332`, `FrmCrmContact.xaml.cs:282` | "chart #2", "Name from chart #2" | "Patient #2", "Name from Patient #2's chart" | fork | no |
| Imaging, `ControlImageDisplay.cs:364,402` | "... is attached to task 88" | "... is attached to the task "Call the payer about the crown" (task #88)" | 364 fork, 402 OD | 402 yes |
| Statements, `ApiStatements.cs:217` | "Statement 77: <reason>" | "The statement of Sampleton, 'Al' Alex J, 12/01/2026: <reason>" | fork | no |
| Income transfer, `IncomeTransferLimits.cs:295,297` | "Unearned, PatNum #2" | "Unearned, Sampleton, 'Al' Alex J, Patient #2" | fork | no |
| Income transfer warnings, `PaymentEdit.cs:1343`; `AccountEntry.cs:73-93` (`Description`) | "ProcNum #789 for PatNum #2 has ignored insurance overpayment"; "(ProcNum #789)", "(AdjNum #20)", "(PayPlanNum #31)", "PatNum #2", "ProvNum #3 (DOC1)", "ClinicNum #4 (ABC)" | the procedure, adjustment and payment plan by name, "Sampleton, 'Al' Alex J, Patient #2", the provider's and clinic's abbreviations | OD | yes |
| Income transfer summary, `PaymentEdit.cs:2600-2988` | "Moving excess income for AdjNum #20", "Procedure #789 PatNum #2, ProvNum #3 (DOC1)" | the same names (to confirm at build where the summary shows; if it reaches only a log, it stays) | OD | yes |
| Fees, `Fees.cs:207` | "(FeeSched 3, CodeNum 51, ClinicNum 4, ProvNum 2, date)" | "(fee schedule Standard, code D0120, clinic ABC, provider DOC1, date)" | fork | no |
| Confirmations, `FormConfirmList.cs:870-871` | "Message send fail for Patnum:2: <error>" | "Message not sent to Sampleton, 'Al' Alex J, Patient #2: <error>" | OD | yes |
| Ortho auto claims, `ClaimsOutsideRouted.cs:384` (an exception's message) | "... no automatic ortho claim for procedure 789." | "procedure #789" in the message; the message box names it (5.4) | fork | no |
| Claims to Send validation, `x837Controller.cs:218` | "linked to an invalid estimate: PatNum: 2, Date: ..." | "patient #2" in the text (it may be logged); named where it shows | OD | yes |
| Imaging, capture recovery: `CaptureRecoveryFiler.cs:186,192,197,457,473,496`; `CaptureRecoveryModel.cs:307,531,533`; `RadiographImport.cs:98,427,439`; `CaptureSessionController.Monitor.cs:111` | "PatNum 2", "merged into PatNum 3", "DocNum 5512", "delete DocNum 5512 and 5513 by hand" | the patient by name with "Patient #2" (recovery's line, CHART-PATNUM); an image by its description and time ("delete the images Bitewing of 12/01/2026 10:04 AM by hand"); where the same text is also logged, the log keeps the numbers (two texts) | fork | no |
| Imaging, a mount template, `StandardTemplateTexts.cs:26,53` | "Already exists (mount 12, "FMX")" | "Already exists ("FMX")" (the description beside it already names it) | fork | no |
| Imaging, capture settings, `FrmCaptureSettings.xaml.cs:225` | "Device: Sensor (ImagingDeviceNum 3)" | "Device: Sensor" | fork | no |
| Imaging, video category, `VideoCategoryPref.cs:58` | "DefNum 41" (a category that is gone) | "a deleted category" | fork | no |
| Task attachment, `FormTaskAttachmentEdit.cs:49,84,103` | box "DocNum": the number | box "Image": its description and date (the task number box stays) | OD | yes |
| Plan merge warning, `InsPlanMergeMismatches.cs:264` | "... (PlanNum 7)" | "... (plan #7)": the Ins Plan ID kept, in the program's one form | fork | no |
| EHR measure events, `FormEhrMeasureEvents.cs:46` | column "PatNum" alone | a "Patient" column (the name) before it | OD | yes |

### 6.2 Stored text the program writes, its own (written in the reference form from now on)

| Where (file:line) | Today | New (stored) | Shown as |
|---|---|---|---|
| `RecordLocks.cs:294` | "Edit Claim lock released by hand: claim 456, held by ..." | "... claim #456, held by ..." | the claim named |
| `OpenPmsApiClaimDelivery.cs:354` | "Delivery 12 failed at the OpenPMS API; set to Waiting to Send ..." | "Delivery #12 of claim #456 failed ..." | the delivery by its claim |
| `PatPlans.Drop.cs:11` | "(PlanNum 7)" | "(plan #7)" | the plan, its ID kept |
| `PayPlanAudits.cs:68`; `:97` | ", PayPlanNum 31."; "procedure #789" | ", payment plan #31."; unchanged (already the form) | named |
| `PaySplitPayPlanAttach.cs:297,308` | "payment plan #31" | unchanged (already the form) | named |
| `FormPaySplitEdit.cs:790,791`; `FormPayment.cs:4539` (`SecurityLogEntryHelper`) | "patient number changed from '2' to '3'", "payment plan number changed from '31' to '32'" | "patient changed from patient #2 to patient #3", "payment plan changed from payment plan #31 to payment plan #32" | named |
| `OpenPmsApiPayerList.cs:166` | "Clearinghouse payer 51: payer IDs ..." | "Clearinghouse payer Example Dental Plan (payer 51): ..." (a payer is not patient data; the API's payer number kept for support) | as written |
| `InventoryTracking.cs:1056,1078`; `:143` | "(SupplyCountNum 14)"; "(UserGroupNum 3, 5)" | the count is already named by its user and date: the number dropped; the groups by description | as written |
| `CaptureAuditText.cs:112`; `PhotoStore.cs:187` | "Retake: image DocNum 5512 moved from ... of mount 40 ..." | "Retake: image #5512 moved from ... of mount #40 ..." | named |
| `MountRegroup.cs:149,495,539` | "... mount FMX (MountNum 40)" | "... mount #40" (the description is in the name) | named |
| `ChartLetters.cs:236-237,349,378` | "Chart letter edited, new version 5513 replaces 5512" | "... new version image #5513 replaces image #5512" | named |
| `RadiographImport.cs:347` | "... DocNum 5512." | "... image #5512." | named |
| `EraAutoSplit.cs:337` (Audit Trail; its notes were named by NAMES) | "... moved to new claim 1250 (status Unsent)" | "... moved to new claim #1250 (status Unsent)" | named |
| `PdmpCertificate.cs:297` | "(ClinicNum 4)" | "(clinic #4)" | the clinic's abbreviation |
| `Patients.ClinicPreferredAudit.cs:52` | "ClinicNum 4" (a clinic without an abbreviation) | "clinic #4" | the clinic, or "a deleted clinic (clinic #4)" |
| `VideoMedia.cs:88` (an image's description, shown in the image tree and printed) | "From video #30 at 0:17" | "From the video of 12/01/2026 10:04 AM at 0:17" (words, no reference: a description is not named at display) | as written |
| `CaptureRecoveryFiler.cs:215` (the journal's note) | "The original mount (MountNum 40) no longer exists." | "The original mount no longer exists." | as written |
| `PredetPreAuths.cs:277` (a task's text) | "..., then delete preauthorization 460 in the patient's Account" | "..., then delete preauthorization #460 in the patient's Account" | the preauthorization named, "(claim #460)" |
| `PaymentEdit.cs:3783` (a payment's note, shown in Account and printed) | "... insurance overpayment from ClaimNum 456 into patient payment." | "... from claim #456 (06/10/2026, Example Dental Benefits) into a patient payment." | as written (the claim number stays, CHART-PATNUM) |

`PredetNotSent.cs:99` ("clearinghouse 3" in an alert's detail) waits for the API's record kind (the lead's instruction); not in this
package.

### 6.3 Stored text Open Dental's code writes (deviations: the reference form from now on)

| Where (file:line) | Today | New (stored) |
|---|---|---|
| `FormInsPlan.cs:3516,3521` | "insurance plan number 7 for the carrier ..."; "Insurance plan 7 for the carrier ..." | "plan #7 for the carrier ..." |
| `FormInsPlans.cs:275` | "Merged the following PlanNum(s): 7, 8 into 9" | "Merged plan #7, plan #8 into plan #9" |
| `FormSubscriberMove .cs:101` | "Subscribers Moved from 7 to 9" | "Subscribers moved from plan #7 to plan #9" |
| `FormInsPlan.cs:3469` | "Subscriber Changed from <name> #2 to <name> #3" (names stored) | "Subscriber changed from patient #2 to patient #3" |
| `ControlFamily.cs:2947` | "Inserted new PatPlan for patient. InsPlanNum: 7" | "... plan #7" |
| `ControlFamily.cs:2099,2159,2169,2195,2221` | "superfamily guarantor PatNum:2" | "superfamily guarantor patient #2" |
| `FormClaimAttachHistory.cs:62`, `FormClaimAttachment.cs:750` | "Removed attachmentID 3391 for ClaimNum:456" | "Removed attachment 3391 from claim #456" (the attachment ID is the clearinghouse's, kept) |
| `FormClaimPayEdit.cs:704,722,730`, `Etranss.cs:1566` | "ClaimPaymentNum: 612" | "insurance payment #612" |
| `FormClaimPayBatch.cs:633,673,676`, `FormRpUnfinalizedInsPay.cs:298` | "Claim Payment: 612", "Claim Payment Deleted: 612" | "Insurance payment #612", "Insurance payment #612 deleted" |
| `FormEtrans835Edit.cs:71,680` | "ERA EOB window opened for eTrans number: 5, Carrier: ..., Amount: ..., Date: ..." | the same without "eTrans number: 5" (the payer, amount and date already name it) |
| `FormTaskEdit.cs:1213,1493`, `UserControlTasks.cs:2544` | "Task 88 deleted" | "Task #88 deleted" (a deleted task shows "a deleted task (task #88)") |
| `FormOpenDental.cs:3797` | "Reminder task 88 shown to user" | "Reminder of task #88 shown to the user" |
| `UserControlTasks.cs:2169` (task history) | "This task was copied from task 88 in task list ..." | "This task was copied from task #88 in task list ..." (`GetChangesDescription`'s prefix test kept) |
| `Tasks.cs:1370` | "Task moved from <TaskListNum:5>" (a list that is gone) | "Task moved from task list #5" ("a deleted task list (task list #5)") |
| `FormSheetFillEdit.cs:141,142` | "Sheet with ID 11 moved to PatNum 3" | "Sheet #11 moved to patient #3" |
| `FrmEFormFillEdit.xaml.cs:154,155` | "eForm with ID 12 moved to PatNum 3" | "eForm #12 moved to patient #3" |
| `FormSheetImport.cs:3793`, `EFormImport.cs:733`, `EForms.cs:119`, `SheetSignatureSigners.cs:74`, `PatientFormsList.cs:286,292` | "eForm #12 (Medical History)", "(ID 12) deleted", "Sheet with ID 11 (...)" | "eForm #12", "Sheet #11" (the description kept: it is not a patient's name) |
| `FormCreditCardManage.cs:509,510` | "Credit card moved to PatNum: 3" | "Credit card moved to patient #3" |
| `FormLoginFailed.cs:82` | "User: 4 has logged on." | "User #4 has logged on." |
| `FormRxEdit.cs:283,292,317,330`, `FormRxManage.cs:130,136`, `ControlChart.cs:8941` | the provider as "ProvNum:3" or a bare 3 inside "FROM(...)" | "provider #3" |
| `Procedures.cs:4687,4705` | "[INVALID #301]" (an appointment that is gone) | "appointment #301" ("a deleted appointment (appointment #301)") |
| `PayPlanCharges.cs:362` | "after the credit for procedure #789 was removed" | unchanged (already the form) |

### 6.4 Patient names Open Dental's code writes into the Audit Trail (a choice for the owner)

About 50 inherited Audit Trail texts write a patient's name into the text, for example "Delete for patient: Sampleton, Alex, $120.00"
(`FormClaimPayEditOld.cs:153`, `Adjustments.cs:550`, `Payments.cs:366,396,455`, `FormPayment.cs:4497`, `FormClaimEdit.cs` (5),
`ClaimL.cs` (3), `FormAdjust.cs` (3), and others; a scan lists them all at build). The row's Patient column already
shows the patient. Section 2's rule 3 says text the program writes carries the number, never a name; these texts break it today.

- **Recommended:** write "patient #2" in their place (deviations), so the Audit Trail shows the name as it is now, from the patient's
  record, and the entry no longer stores it. Employees', referral sources' and users' names in Audit Trail texts are not patient data and
  stay.
- Or leave Open Dental's texts as they are (the rule then holds for new texts only).

### 6.5 What stays a number, and why

| Where | Why |
|---|---|
| Patient number columns beside a name: Select Patient, recurring charges (`FormCreditRecurringCharges`, `FormRecurringChargesHistory`), `FormPatientEmailShared`, `FormPatientStatusTool`, `FormXchargeTokenTool`, `FormFinanceCharges.cs:231`, `FormLateCharges.cs:331`, `AppointmentL.cs:405`, the super family head "Name (2)" (`ControlChart.cs:4400`, `ControlFamily.cs:1231`), the big tooth chart's title, Edit Task's patient line "Name - 2", Edit Repeat Charge's PatNum box | the patient number with the name beside it (owner, 2026-12-19) |
| Edit Task's TaskNum box, the copy of a task ("Tasknum #88 - Patnum #2", `FormTaskEdit.cs:836`) | the task number and the patient number |
| Edit Insurance Plan's plan ID, the plan merge's Ins Plan ID | the Ins Plan ID |
| Account's "Payment Number" and "Claim Number" lines; the invoice number ("INVOICE #77", `SheetFiller.cs:3113`, `PaymentInvoiceFilter.cs:181`); the statement's account number | owner, 2026-12-19; printed for the patient |
| Provider Setup's and the provider pickers' ProvNum columns, a provider's "3- Doe, John" in dental schools (`Provider.cs:187`) | setup, with the abbreviation and name beside |
| `RecurringCharges.cs` "Unable to find patient 2", PaperlessTechnology's bridge messages (`PaperlessTechnology.cs:77,82`) | there is no record to name: the number is all there is |
| The ortho chart's audit "OrthoChartNum:5 - Field:Value" (`OrthoChartLogs.cs:67`) | a row of the ortho chart has no name staff know; the field and value follow |
| Fee schedule setup's "Num:3" (`FrmFeeSchedEdit.xaml.cs:184`), the digital signature's "(UserNum:4)" (`SignatureBoxWrapper.cs:879`) | setup text with the description beside; the signature's evidence is not changed |
| `FamilyBalancer.cs:116,155`, Database Maintenance, the HL7 message log (`FormHL7Msgs`, `FormHL7MsgEdit`), the HL7 parser's notes (`MessageParser.cs`), `FormAutoCodeLessIntrusive`'s debug text, the EHR export windows with a name beside | support-facing tools |
| Everything that goes to another system: bridges (`ChartNumber`/`PatientID` set from the patient number), EdgeExpress and PaySimple invoice fields, `EHG_statements`, `Tesia_statements`, claim control numbers, temp file names, HL7, the API's query keys | rule 6 |
| Every log line: `PredetPreAuths.cs:75,119,305`, `EB271.cs:1000`, `PayerClaimNumbers.cs`, the capture session's `Log(...)`, `RecallSyncQueue`, the softphone's `ActionLog`, `PayPlanEdit`'s log | rule 5 |
| `PredetNotSent.cs:99` | waits for the API's record kind (another track) |

## 7. Tests

- `StoredTextNamesTests` (OpenPmsApiTests, beside `RecordNamesTests`; no database): the reference form for every kind, the longest word
  first, case, a sentence's start; the labels of section 5.2; each old phrase under its permission and not under another; never a free
  number ("call 2 times", "$412.00", "#30", "claims 3 of 5", "PatNumX 2"); the API's rows only under the API's mark.
- `RecordNameText.Render` with the new kinds and the number rules of section 5.3: the numbers kept per kind and per the payment numbers'
  setting, a gone record, a record not seen left as written.
- `RecordNames` for each new kind on synthetic data, and their permissions (`GetPermissionsToSee`) and clinics.
- The writers: each text of 6.2 and 6.3 builds the reference form (`RecordReferenceText.Of`), tested on the builders without a window
  (`RecordLocks.GetLogTextReleased`, `PayPlanAudits`, `OpenPmsApiClaimDelivery.MakeSendAgainLogText`, `CaptureAuditText`, `MountRegroup`,
  `ChartLetters`, the task texts); a source test lists every `MakeLogEntry` text that puts a number in by hand (outside the helper) and
  fails on a new one; `RecordNamesTests.NoNamedText_InAnExceptionMessage_OrALogLine` extended to the new kinds.
- The screens' rows without a window: `AuditTrailGrid.MakeRow` with a name book (BAUDITTests), the Tasks grid's row text and
  `TaskHists.GetChangesDescription` (BTASKTests), `WorkflowView.GetItems` and `AlertList` with stored references (OpenPmsApiTests), the CRM
  lines (OpenPmsApiTests), the ERA grids' procedure cells, the capture recovery texts (ImagingCaptureTests).
- Against a database (the synthetic dump): the Audit Trail of a patient with old rows ("PatNum: 2", "Task 88 deleted") and new rows names
  them the same way; one read per kind for 500 rows.
- The suites: OpenPmsApiTests, BAUDITTests, BTASKTests, ImagingCaptureTests, M2MISCTests (task attachments), the ERA windows' suite,
  NoHqTests, UiRefreshTests, WindowChecksTests (`-Mode Targeted`).

## 8. Gallery G-NAMES2

Before and after, at 100% and 150% (`UiRefreshTests`, a `Names2Gallery` class, as `PatNumShownGallery`), on the synthetic dump:

- the ERA windows: claim pay (`FormEtrans835ClaimPay`), the ERA claim (`FormEtrans835ClaimEdit`), the 835 procedure
  (`FormEtrans835ProcEdit`), Edit Etrans (`FormEtransEdit`);
- the Adjustment picker; Edit Task Attachment;
- the Audit Trail with old and new rows; an item's audit (`FrmAuditOneType`);
- the Tasks window, Edit Task (with section 5.5's choice), the task history;
- the CRM contact window (`FrmCrmContact`);
- message boxes: an image attached to a task, a statement not deleted, a capture recovery error.

The WPF windows (`FrmAuditOneType`, `FrmCrmContact`) need a connected desktop; the WinForms windows do not. The gallery is audited and
fixed before the owner sees it; its approvals go to the approved list by the owner's answer.

## 9. Documents

- **How-to:** [see-which-record-an-alert-is-about.md](../how-to/see-which-record-an-alert-is-about.md) gains a short part, "Names in the
  Audit Trail and tasks", with one picture: the Audit Trail and a task show names; typing "claim #456" or "patient #2" in a task names
  the record. No new guide.
- **Port note** `docs/port-notes/NAMES-2.md`: what was built, each deviation of 6.1, 6.3 and (if chosen) 6.4.
- **Release notes** `docs/release-notes/next.md`: one entry.
- [record-names.md](record-names.md) links here; [docs/README.md](../README.md) lists this design beside NAMES.

## 10. For the lead and the owner

1. **The stored form** `<kind> #<number>` (section 4): the lead's suggestion was "patient 123"; the `#` keeps a stored text from naming a
   number that is not a record, since a stored text has no references beside it. Passed to the API session for its rewrite and its writes.
2. **Edit Task's boxes** (section 5.5): A, names as protected units (recommended), or B, the stored text while editing.
3. **Open Dental's patient names in Audit Trail texts** (section 6.4): replace with "patient #N" (recommended), or leave them. The owner's
   call: it changes what about 50 inherited entries store.
4. **The API's old Audit Trail rows** (section 5.2, step 3): whether the API marks the entries it writes, so its "<kind> <digits>" words
   can be read for its rows only; without a mark they stay as written.

The answers, 2026-12-20 (the lead records them in [owner-questions.md](../decisions/owner-questions.md)):

1. The stored form `<kind> #<number>` is accepted (the OpenPMS API adopted it).
2. Edit Task's boxes: A, "Names, saved as numbers".
3. "Audit trail store ids": the inherited Audit Trail texts that stored a patient's name write "patient #N"; old entries are never
   rewritten; employee, referral and user names stay. Then "You can change existing od behavior to store ids": every inherited text
   that stores a record's name may store its reference instead (each a deviation); what section 6.5 keeps stays.
4. The API's rows carry LogSource 23 (API).
5. A new rule: "Things that staff see directly should have names, and IDs are too opaque to understand for staff. But for things like
   audit trail, mostly is consumed by you, Claude. Those can be IDs." The Audit Trail and its printout, an item's audit
   (`FrmAuditOneType`) and the ortho chart's audit (`FormAuditOrtho`) show their entries as stored, in the reference form: section 5.1's
   first two rows, the Audit Trail's old phrases of section 5.2 and its pictures in G-NAMES2 are dropped. Logs stay ids.
