# Open Dental's service jobs run by the OpenPMS API: closing the gaps

Status (2026-12-12): **design, decided** (the owner's answers in section 8): everything here except other clearinghouses' report
retrieval and the ITRANS carrier list, which stay as they are; all of it ships in one release with the Scheduled Processes packages. The owner, 2026-12-12: "Close gaps from open Dental's service", after
the standing rule "Periodic work runs in the OpenPMS API" (CLAUDE.md) and the answer "One design, after SP (Recommended)" for the program's
other periodic jobs ([owner-questions.md](../decisions/owner-questions.md#the-programs-other-periodic-jobs-the-open-dental-service-monitor-removed-2026-12-12)).

Open Dental's closed background service is not shipped, so the work it did is not done. Scheduled Processes' rows (Recall Sync,
Statements with Aging, the insurance check's two options) are designed in [scheduled-processes-api.md](scheduled-processes-api.md); this
document is everything else the service did, from Open Dental's public manual, and the program's own periodic jobs on practice computers.
The API text referred to is the specification OpenPMS-Dental-API `17d7477` and the service OpenPMS-Dental-API-Service `c2086a2`.

The rules applied: periodic work is a job of the API's workflow, never a program computer's (owner, 2026-12-12); one writer per table and
an area moves whole (common rules); billing writes (completed procedures, claims, claim procedures, payments, pay splits, adjustments) stay
in the client until the API's billing engine, and no API feature becomes a staff task because of that (API decisions, 2026-11-28);
integrations stay off until the practice turns them on; nothing is cut; behaviour values are settings edited in Open PMS.

## Contents

1. [What Open Dental's service did, and where each item stands](#1-what-open-dentals-service-did-and-where-each-item-stands)
2. [The shape every job shares](#2-the-shape-every-job-shares)
3. [Alerts the API raises](#3-alerts-the-api-raises)
4. [Data jobs: claim snapshots, the HIE export, the ITRANS carrier list](#4-data-jobs-claim-snapshots-the-hie-export-the-itrans-carrier-list)
5. [Outside vendors: Podium, CareCredit, PaySimple, Transworld, other clearinghouses' reports](#5-outside-vendors-podium-carecredit-paysimple-transworld-other-clearinghouses-reports)
6. [E-mail: the inbox checked on a schedule](#6-e-mail-the-inbox-checked-on-a-schedule)
7. [Billing jobs: repeating, payment plan and recurring charges, the Family Balancer, automatic ERA posting](#7-billing-jobs-repeating-payment-plan-and-recurring-charges-the-family-balancer-automatic-era-posting)
8. [Questions for the owner](#8-questions-for-the-owner)
9. [Build plan](#9-build-plan)

## 1. What Open Dental's service did, and where each item stands

| Open Dental's service (public manual) | Open PMS today | Here |
|---|---|---|
| Scheduled Processes (Recall Sync, Ins Batch Verify, Statements); aging at a set time | Designed ([scheduled-processes-api.md](scheduled-processes-api.md)); the insurance check runs in the API | - |
| E-mail download at the Inbox Receive Interval | The E-mail Inbox downloads the selected address on open and Refresh ([OD-MONITOR](../port-notes/OD-MONITOR.md)); nothing on a schedule | 6 |
| Clearinghouse reports with "Receive Reports by Service" | One chosen computer's timer, which that box turns off, so with it checked nothing retrieves | 5 |
| Transworld (TSI): transactions sent at the send time, paid-in-full billing type | The periodic sync is not in the program (only message builders and the A/R Manager's manual sends) | 5 |
| Podium invitations with "use service" | One chosen computer; with "use service" checked nothing sends | 5 |
| CareCredit processes | One chosen computer (vendor job host) | 5 |
| Automated recurring (card) charges | Manual Recurring Charges window only | 7 |
| Dynamic payment plan charges at the Pay Plan run time | Issued only when someone opens that plan | 7 |
| Automated repeating charges | Manual Tools > Repeating Charges only | 7 |
| Automated Family Balancer (preferences; no public page) | Manual window only | 7 |
| HIE (CCD) export, every 5 minutes for an hour from the set time | Queue rows pile up; nothing exports | 4 |
| Claim snapshots at a set time | Never taken | 4 |
| Alerts: MySQL connections, EHR radiology orders | Never raised | 3 |
| Its own heartbeat | Removed (OD-MONITOR) | - |
| eServices (web forms, portal, Web Sched, secure e-mail), MariaDB backups | Removed by the decoupling plan; backups left out (features-26.2) | - |

The program's own periodic jobs on practice computers: on every computer, the maintenance reminders' alerts, the inventory alerts and the
Canadian ITRANS carrier list; on one chosen computer, claim reports, Podium, CareCredit, PaySimple's ACH status and the clock check. They
work today; under the rule they move too.

## 2. The shape every job shares

- **A workflow job type per job**, its schedule the practice's (`TriggerFrom` `Practice`): read on every scheduler pass from the setting
  Open PMS already edits (for example `RepeatingChargesAutomatedTime`, `DynamicPayPlanRunTime`, `ClaimSnapshotRunTime`,
  `TransworldServiceTimeDue`, `EmailInboxCheckInterval`, `hieclinic.TimeOfDayExportCCD`), never written by the API. The program's setting
  windows stay where they are and say "The OpenPMS API runs this at this time." once the job's feature is listed (as Scheduled
  Processes does).
- **Its runs, items and alerts are the workflow's**; one run at a time is the API's, replacing Open Dental's lock preferences
  (`*BeginDateTime`).
- **Its Open Dental setting turns it on** (question 5, the owner: "Run at once"): a job whose setting is on in the database runs from
  the release on, catching up as Open Dental would (repeating charges backdate within Open Dental's limit, dynamic plans issue missed
  periods, failed recurring charges retry daily).
- **It catches up after downtime** (common rule "Periodic work catches up after downtime", owner, 2026-12-13): a run whose time came
  while the API was down is made when it is back, once each, never twice; date-tied work (claim snapshots, the metrics digest, Podium
  invitations) once per missed date; work whose moment passed (staff lists, reminder stages, missed-call follow-ups) recorded as missed;
  the rest in one run. Each job's rule is stated in the specification
  ([Catching up after downtime](https://github.com/Marysville-Dental-Center/OpenPMS-Dental-API/blob/main/docs/reference/workflow-job-types.md)); the program's own periodic work is in [catch-up-program.md](catch-up-program.md).
- **One rule per job:** the job's logic lives in the API only. A program window that runs the same work by hand (Tools > Repeating
  Charges, Recurring Charges, the Family Balancer) asks the API to run the job now and shows its run.
- **Deployed together** (question 4, the owner: "They will be deployed together"): every job here ships in one release with the API
  part and the program part; the program's timer for each job is removed in that same release, so nothing runs twice and nothing stops.
- **Credentials move to the API's key store** with their job: an outside integration's passwords and tokens (today `programproperty`
  values, some as `osd1$`) are entered in Open PMS's setup and kept by the API (owner rule: no secrets in code or files; the key store).

## 3. Alerts the API raises

Maintenance reminders, inventory (low stock, expiring), the clock check, the EHR radiology-orders alert and the database connections alert
become **workflow alerts**, which every program already receives through its event stream (`workflow.alert.*`) and shows in the Alerts
menu (ALERTS-ONE). The program's alert types for them (126, 127, 118, 119) are no longer raised; their rows still read.

What the specification gains: a **recipient** on an alert (a user or a user group; none = everyone), since maintenance reminders go to the
item's assignee or group and radiology alerts to a provider; kinds **Reminder** and **Stock**; open targets for a maintenance item
(`/maintitems/{n}`, the maintenance board) and a supply (`/supplies/{n}`). The API resolves an alert itself when its condition goes, as
it does today.

- **Maintenance reminders:** the API owns the maintenance area already; it computes due and overdue on the work-day calendar (MAINT-2's
  rule, moved, not copied) and raises one alert per item and recipient.
- **Inventory:** the API reads stock (`supply`, lots) to raise low-stock and expiring alerts; reading adds no second writer. The inventory
  area itself moves later, whole.
- **Clock check:** the API compares the database server's clock (`SELECT NOW()`) with the NTP server the practice names, every 4 hours,
  alerting when they differ by more than 5 seconds, never setting a clock. This replaces the check on the database server's computer.
- **Radiology orders** (EHR): the API runs the program's query and alerts the provider.
- **Database connections:** the API reads the server's connection count and `max_connections` and alerts above half, as Open Dental's
  manual says.

## 4. Data jobs: claim snapshots, the HIE export, the ITRANS carrier list

- **Claim snapshots at a set time** (`ClaimSnapshotTriggerType` Service): a `ClaimSnapshot` job at `ClaimSnapshotRunTime` takes
  Open Dental's service snapshot (primary claim procedures of procedures completed today, `claimsnapshot` rows with trigger Service).
  `claimsnapshot` is a reporting copy, not a billing write. The trigger setting chooses one writer: with Service, the program's
  claim-creation and payment snapshots do not run, so the table keeps one writer at a time. The program's Preferences group shows the run
  time again (its save is commented out today).
- **HIE export:** an `HieExport` job per HIE clinic, every 5 minutes for an hour from `TimeOfDayExportCCD`: one CCD per queued patient per
  day, Medicaid filter, files into the export folder, queue rows deleted. The API generates the CCD (Open Dental's summary of care, about
  3,500 lines to port), and queues on its own appointment and patient writes as the program does. The export folder is a path the API
  host reaches (a share), set in HIE Setup. The program's 13 queueing sites stay (an insert is not the export), until the appointments
  and patients areas move.
- **ITRANS carrier list** (Canada, ITRANS 2.0): **not moved for now** (question 7, the owner: "Actually skip this work for now"): it
  stays the hourly check on program computers, reading `n-cpl.json` from the ITRANS install.

**The program part (OS-DATA).** The API part is the specification OpenPMS-Dental-API `437b82d` (job types `ClaimSnapshot` and `HieExport`,
`TriggerFrom` `Practice`; `checkHieExportFolder`; features `ClaimSnapshot` and `HieExport` on `/workflow/jobs`) and the service design
OpenPMS-Dental-API-Service `4832ff5` (`docs/service-data-jobs.md`). The owner's answers of 2026-12-12: the Preferences group always shows
the trigger, run time and Enabled box ("Always show them (Recommended)"); the Medicaid-only filter checks each patient's own plans ("Each
patient's own plans (Recommended)", which the specification already says).

- **Setup > Preferences, Family - General, Claim Snapshot group** (until [SETTINGS-PLACES](../port-notes/SETTINGS-PLACES.md) on Enterprise > Family too)**:** always shown (no longer hidden while the trigger is
  Claim Created), with the Enabled box (`ClaimSnapshotEnabled`) in the group, editable, saved with the trigger and run time
  (`FormPreferences.SaveSyncedPrefs`). A line under the run time says what happens: snapshots are off; taken when a claim is created or an
  insurance payment is received; or, with Service, "The OpenPMS API takes claim snapshots at this time." and the job's last run
  (`listWorkflowJobs?JobType=ClaimSnapshot`, read off the UI thread) once the feature is listed, else why it is not shown. The commented-out
  direct saves and hide code go.
- **Setup > Advanced Setup > HIE:** the local folder check and its "Attempt to create?" (which tested the program computer, not the API's
  host) is replaced by `checkHieExportFolder` at Save for each enabled setting, its message shown with Save anyway or not; a line under the
  time: "The OpenPMS API writes the CCDs into this shared folder every 5 minutes for an hour from the time shown." and the setting's job's
  last run (`listWorkflowJobs?JobType=HieExport`, the job whose `Settings.HieClinicNum` is the setting's).
- **Workflow Setup:** both are practice jobs: no schedule editor; a read-only schedule line ("daily at 11:30 PM", "every 5 minutes from 9:00 PM
  to 10:00 PM") with **Preferences...** or **HIE Setup...** beside it; HieExport is not offered by New (the API makes its jobs); Next run of
  a job with no schedule says why.
- **Unchanged:** the program's 13 HIE queueing sites (an insert is not the export); `HieQueues.ProcessQueues` and
  `ClaimSnapshots.CreateClaimSnapShotService` keep their code and tests, with no program caller (nothing is cut).
- **The reference documents:** `tests/EhrTests` records the summaries of care as XML, made stable as `CdaGeneratedCcdTests.MakeStable`
  does, beside the rendered pages, so the API's port compares byte for byte at the pinned program commit.

### What the summary of care says

The one rule for every document `EhrCCD.GenerateCCD` writes (summary of care, clinical summary, electronic copy, patient export, HIE
export) and for the API's port of it. The documents declare the templates of C-CDA R1.1 (July 2012); the CONF numbers are that guide's.
The recorded examples are `tests/EhrTests/Golden/SummaryOfCare/Rule-*.xml`, from the patients 3 to 7 of
`Generated-SummaryOfCare.seed.sql`.

**Everything the chart has is in the document, by its name.** Only what is left out on purpose is not: treatment planned, deleted and
referred procedures. What cannot go in (a laboratory result that does not say what was tested, a smoking assessment without a result) is
named in the warnings, and so is a row that points to something gone from its list, and a code without a name.

- **The readable part** lists each row by name, with its code when it has one, and with its status (Active, Inactive, Resolved).
- **The coded part** has an entry for each row:
  - a code of the code system the guide wants: that code;
  - a code of another system only (an encounter or a problem with an ICD code, a procedure of the practice's own codes, a laboratory's own
    code): `nullFlavor="OTH"`, the name as `originalText` (an encounter's and a procedure's with its code before it), each code as a
    `translation` (ICD-10 before ICD-9; without `codeSystem` when the system has no OID) (CONF:14293);
  - no code: `nullFlavor="UNK"` and the name as `originalText`, so that a reader takes it by its name.
- **A definition that is gone** does not stop the document: the entry has what is still known, as "Allergy without a name", "Problem
  without a name (its note)", "Medication without a name", "Vaccine without a name", "Procedure without a name".
- **An end** (`high`) says that something is over, also an unknown one. It stands only in what has ended: with its date, or `UNK` without
  one or when the date is before the start (the readable part keeps the date). A medication always has one, because the guide asks for it
  (CONF:7512): `UNK` while the patient takes it.
- **Each entry has its own status:** a problem by `ProbStatus`, an allergy by `StatusIsActive`, a medication "completed" once its stop date
  has passed.

**Allergies.** An allergy to a medication is one whose definition has a medication, whatever its type.

| The definition has | Readable | Coded |
|---|---|---|
| a medication with an RxNorm code, of the same name | code - name | the RxNorm code |
| the same, of another name | name (code - medication) | the RxNorm code, the name as `originalText` |
| the same and a UNII | as above, with "UNII code" in the brackets | the RxNorm code, the UNII as `translation` |
| a UNII and no RxNorm code | UNII - name, "(medication)" when that has another name | the UNII |
| no code | name, "(medication)" when that has another name | `UNK`, the same words as `originalText`; for a medication with the code system RxNorm |

The type is the definition's own (Allergy and Intolerance Type, 2.16.840.1.113883.3.88.12.3221.6.2: 419199007 allergy to a substance,
418038007 propensity to a substance, 414285001 food allergy, 235719002 food intolerance); without one it is the general 420134006, never
a drug type by guess. The observation and its reaction (`MFST`, CONF:7907) begin on the date of the reaction, `UNK` without one; the day
the row was last changed is the time of the act only. An inactive allergy is listed as Inactive. "No known allergies" goes out only when
somebody recorded it, as any other allergy.

**Problems.** Every type goes out with its own code (empty: 55607006). `FunctionStatus` alone decides between the problem list and the
functional status section.

**Results.** A quantity (`PQ`) only for a number whose unit stands in the practice's UCUM list, letter for letter; a coded result as `CD`;
everything else as text (`ST`), such as ">200 mg/dL", "1:128", a date. The interpretation is the laboratory's own flag when the value
set 2.16.840.1.113883.5.83 has it, else `UNK` with the flag as `originalText`; no flag, no interpretation. The code of a test is LOINC
when the laboratory says so (`LN`), or names no system and the practice's LOINC list has it.

**Smoking.** A status ends the day before the next one, but never before it began; the last one has no end, except a former smoker's
(8517006), which is `UNK`. Those without a date come first, in the order they were written down; the readable part says "to" and the
date for one of which only the end is known.

**Vital signs.** Height and weight stand as the chart has them, in the readable and in the coded part: the stored value rounded to two decimals, a tie away from zero, a point as the decimal sign, no zeros
at the end (65, 65.5, 65.125 as 65.13, 70.015 as 70.02, 130.256 as 130.26). The stored value is the text the database gives for the column (`FLOAT`, six significant digits: 1234567.5 comes as 1234570), and it is rounded from these decimal digits, never
from the binary number, which for 70.015 is a little less. The body mass index is calculated from the stored values and has one decimal.

**Encounters.** The chart does not say what kind of visit it was, so the encounter's own code is `<code nullFlavor="UNK" />`; what the visit was for stands in its diagnosis. The guide of R2.1 asks for the element and says where its
code should come from (CONF:1198-8714); the rules of R1.1 as we have them name none for it.

**Ids.** No id is empty. The patient's id has the OID that is set up for patients as its `root` and the patient number as its `extension`. Without an OID it is `<id nullFlavor="UNK" />`: a number without a root says nothing outside
the practice, and a root made up for one document would make the patient another one in the next. The warnings then say that no OID is set up for patients and where to do it (Setup, Chart, EHR, Internal OID Registry); an export of many patients
says it once. A provider without an NPI has `<id nullFlavor="UNK" root="2.16.840.1.113883.4.6" />`.

**Nothing recorded.** The chart cannot tell "none" from "never asked". Allergies, medications and problems say "None recorded", with the one
entry the guide demands (CONF:7531, 7572, 9183): `nullFlavor="NI"` on the act, not on the section. The other sections say "None".

**A section left out** (the user's choice, or not allowed) says "Not included in this document". Where the guide demands an entry it has one
with `nullFlavor="MSK"`: the sender has not provided it. Functional status, plan of care and social history then have none.

**Read back.** The program's own import takes all of this, and its own older documents: "None", "None recorded" and "Not included in this
document" are empty; an allergy without a date of the reaction gets none; a problem's status decides, and only without a status an end date
that has passed. The functional status section is not read.

- **Medications.** One whose status is `completed` and that has no end date comes in as being taken, and Reconcile Medications says at its row: "The sender marks this one as completed, without an end date." The sentence is
  shown only: it is in neither the name, the directions nor what is compared by name. Of one medication that is there twice, the row that is taken stays: first one without that mark, then one with it, then a stopped one.
- **Allergies.** A UNII, as the substance's code or as a translation of it, is read when it has the form of one: ten letters or digits. Anything else is neither sent to the API nor stored. An allergy goes on the definition of its
  medication, else on that of the same UNII, else on that of its name. UNIIs are compared without regard to capitals, and sent and stored in capitals. Two different UNIIs do not stop a match by the same name. Of several definitions with
  the UNII it is the one of the same name, else a visible one before a hidden one, else the one with the lowest number. A definition that is there is not changed. A new one gets the UNII only when it has no medication, because a
  definition has one code, a medication or a UNII. A substance with a UNII and no name is called "UNII" and its code.
- **Another name.** When an allergy is found by its UNII alone and the definition has another name than the document, its row in Reconcile Allergies shows both before anything is saved: the document's name, and "In your list of allergies:"
  with the definition's.

## 5. Outside vendors: Podium, CareCredit, PaySimple, Transworld, other clearinghouses' reports

Each is off until the practice turns it on, with its credentials in the API's key store.

- **Podium:** a `PodiumInvitations` job every 5 minutes: invitations for appointments set complete, arrived or dismissed, as the program
  does; the commlog line as today. One copy of the rule, in the API; the program's thread and "use service" box retire.
- **CareCredit:** the whole Synchrony connection moves to the API (the owner, 2026-12-12: "Whole connection in API (Recommended)"): the
  API holds the credentials, gets the token, builds the prefilled hosted pages (QuickScreen, Apply, Lookup, Purchase, Refund, the admin
  and report pages, the Self-Service link) for the program to open, pulls the results back, and runs the poll (every minute) and the daily
  QuickScreen batch as jobs; the vendor job host's lease and the session poller retire, and no credential reaches a practice computer.
  Payments CareCredit returns are billing writes: section 7's answer applies.
- **PaySimple ACH status:** an hourly job updating the ACH payments' status (a billing table's status field) and alerting on returns.
- **Transworld:** a `TransworldSync` job at the send time and repeat interval: builds the update messages (payments, adjustments, charges
  of guarantors placed with Transworld) from the manual and the program's message builders, uploads them by SFTP per clinic, writes
  `tsitranslog`, sets the paid-in-full billing type. New work (the program never had the sync).
  **A placement sent twice, waiting for the specification** (2026-12-27): when an upload for one of the accounts is not settled, or went out the same day, `sendTransworldPlacements` answers 409
  `confirm_required` with the time of that earlier placement, and places nothing. Once the generated client has it, the A/R Manager's send shows the question with that time ("This account may have been
  placed with Transworld already, on ... Send it again?", No as the default) and sends the same request again with the reason in `Confirm` only after Yes; for several accounts it names them, as
  staff know them. Until then the refusal is shown and nothing is sent. A 409 `save_in_doubt` is not that question: the account may be placed, and staff look at its collection entries first.
- **Other clearinghouses' reports: not changed** (question 6, the owner: "Skip making changes to the built-in clearinghouse"): the
  program keeps retrieving reports from the ten clearinghouses Open Dental built in, on the one chosen computer, with their automatic ERA
  posting; "Receive Reports by Service" stays as it is. The OpenPMS API clearinghouse needs no adapter.

## 6. E-mail: the inbox checked on a schedule

Checking every address's inbox at the Inbox Receive Interval needs the API to receive mail (POP3, Gmail and Microsoft 365), keep the
addresses' credentials, store messages and attachments, and resend Direct acknowledgements. Statements (SP-STMT) and the recurring charges'
fail e-mail already need the API to send from the practice's addresses with attachments. So the **e-mail area moves to the API whole**
(question 2): receiving and sending for every address, the credentials in the key store, the program's e-mail windows reading and sending
through the API in one release. The E-mail Inbox's download on open and Refresh then asks the API.


**As specified** (specification `65ee37f`, service design `215e190` `docs/email-area.md`): feature `EmailArea` on `/emailmessages`
gates the whole area (Direct included), and the API is then the only writer of the e-mail tables; one sending path
(`sendEmailMessage`: SMTP, Gmail's API, Microsoft Graph; attachments as files the API allocates or chart documents by number; S/MIME and
Direct); `receiveEmailMessages` and the `EmailInbox` job every `EmailInboxCheckInterval` minutes; sign-in by the system browser with the
API redeeming the code, so no token reaches a client. The owner, 2026-12-12: credentials sealed under a new key-store key
`email-credentials-key`, taken over from the practice database at deploy and the columns blanked; the Recall and Confirmation Lists'
e-mails honour unsubscribes and do-not-contact; the Gmail service-account sender retires; Direct certificates move to one practice-wide
store at the API and are imported once more. Statements can't be opted out (owner, 2026-12-12): the Statements e-mail opt-out is removed.
The chart's communication opt-outs move to the API with it (OS-OPTOUT, feature `CommOptOutArea`; specification `4a16456`).
Built: [port note OS-EMAIL](../port-notes/OS-EMAIL.md).
## 7. Billing jobs: repeating, payment plan and recurring charges, the Family Balancer, automatic ERA posting

These write billing tables, which stay the program's until the API's billing engine. Open Dental runs them in an order: repeating charges,
then dynamic payment plan charges, then recurring charges (30 to 60 minutes apart), with aging and statements after.

- **Repeating charges:** completed procedures, claims (primary, secondary) and unearned allocation, with backdating up to Open Dental's
  limit.
- **Dynamic payment plan charges:** every missed charge up to today, then prepayments moved into them by transfer pay splits.
- **Recurring charges:** each due card or ACH charged at its processor (EdgeExpress, X-Charge through X-Web, PayConnect, PaySimple,
  Global Payments), approved ones posted as payments, declined cards inactivated when set, the fail e-mail; retried daily.
- **Family Balancer:** income transfers in the family.
- **Automatic ERA posting:** with the API as clearinghouse, its `EraPosting` job; the other clearinghouses' posting stays in the program
  (section 5).

Two ways (question 1):

- **A. Each job moves whole now** (recommended): the job's rule, its runs and its manual run (the program's window asks the API) live in
  the API only, and the API writes the billing rows that job writes, as the owner allowed for Create Adjustments (2026-12-12). The tables
  keep the program as a writer for everything else until their areas move with the billing engine. One billing run in the API keeps
  Open Dental's order: repeating, payment plan, recurring, Family Balancer, then aging and statements.
- **B. Wait for the billing engine:** the jobs move when the payments, procedures and claims areas move whole. Until then the gap stays
  (nothing posts these charges automatically).


**As specified** (specification `40d8829`, `e676d48`, `ec467f3`; `c782875` withdrawn the same day; service design `9b44673`
`docs/billing-charges.md`): jobs `RepeatingCharges`, `PayPlanCharges`, `RecurringCharges`, `FamilyBalancer` and `EraPosting` in the
billing lane before Aging and Statements, and `EdgeExpressReconcile` (the vendor job host's last job). The manual windows (Repeating
Charges, Recurring Charges, Family Balancer, the dynamic payment plan) ask the API to run and show its progress. Recurring charges send
saved tokens only, never a card number. Desk (one-time) charges, refunds, voids and saved cards stay in the program for every processor;
each processor's credentials are kept in both places, encrypted (the owner, 2026-12-12). A recurring charge whose outcome is unknown is
never retried and waits for a person (the owner: "Wait for a person (Recommended)"). The Family Balancer's fixed password is not carried
over (security by obscurity); the API requires SecurityAdmin. The program never ran these jobs itself (Open Dental's service did), so
only the API clearinghouse's 835 pickup and the EdgeExpress reconcile job retire from the program.
## 8. Questions for the owner

1. **Billing jobs (section 7): each job moves whole to the API now, writing its billing rows, or wait for the billing engine?**
   Recommended: now (A).
2. **E-mail (section 6): the e-mail area moves to the API whole (receive and send, every address, credentials in the key store), or the
   inbox stays checked only when the window opens?** Recommended: the area moves whole.
3. **Alerts (section 3): the specification gains recipients and the Reminder and Stock kinds, and the API raises the maintenance,
   inventory, clock, radiology and connections alerts?** Recommended: yes.
4. **Until each job's API version ships, the program keeps running the jobs that work today where they run, or they stop now?**
   Recommended: keep them running until replaced.
5. **Automation an adopted Open Dental database left on: off until the practice turns each job on in Open PMS, or run at once with Open
   Dental's catch-up?** Recommended: off until turned on.
6. **Other clearinghouses' reports: an API adapter per clearinghouse, built when a practice turns it on, or all ten now?** Recommended:
   built when turned on.
7. **ITRANS carrier list: the API reads it from a shared folder set in Open PMS, or it stays on one program computer as an exception?**
   Recommended: a shared folder.

The owner's answers (2026-12-12): 1 "Move each now (Recommended)"; 2 "Area moves whole (Recommended)"; 3 "Yes, API raises them
(Recommended)"; 4 "They will be deployed together"; 5 "Run at once"; 6 "Skip making changes to the built-in clearinghouse"; 7 "Actually
skip this work for now". The release: "SP + all OS packages" are built before the next release and deployed together, program and API.

## 9. Build plan

After the Scheduled Processes packages (owner, 2026-12-12), in this order, all in the next release with them ("SP + all OS
packages"); each package's API part is written from here into the
specification with a design for the service, which the clearinghouse session builds (owner, 2026-12-12); each program part routes and
retires the program's timer for that job in the same release.

| Package | Jobs | Size |
|---|---|---|
| OS-ALERTS | maintenance reminders, inventory alerts, clock check, radiology, connections; alert recipients and kinds; program part built ([port note](../port-notes/OS-ALERTS.md)) | medium |
| OS-DATA | claim snapshots, HIE export (the CCD in the API); program part built ([port note OS-DATA](../port-notes/OS-DATA.md)) | medium; HIE large |
| OS-VENDOR | Podium, CareCredit, PaySimple ACH, Transworld | medium each; Transworld large; program part built ([port note](../port-notes/OS-VENDOR.md)) |
| OS-EMAIL | the e-mail area (receive, send, attachments, credentials) and the chart's communication opt-outs (OS-OPTOUT); program part built ([port note](../port-notes/OS-EMAIL.md)) | large |
| OS-BILLING | repeating, payment plan and recurring charges, Family Balancer, automatic ERA posting; one ordered billing run with SP-STMT's aging and statements | large; program part built ([port note OS-BILLING](../port-notes/OS-BILLING.md)) |
