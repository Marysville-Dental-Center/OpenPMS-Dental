# Open Dental's service jobs run by the OpenPMS API: closing the gaps

Status (2026-12-12): **design, for the owner's answers** (section 8). The owner, 2026-12-12: "Close gaps from open Dental's service", after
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
- **Off until the practice turns it on in Open PMS** (question 5): a database adopted from Open Dental may hold automation switched on
  that nothing has run for a while; the first run happens only after the practice confirms the job in Open PMS, and catches up only as
  far as Open Dental's own limits allow.
- **One rule per job:** the job's logic lives in the API only. A program window that runs the same work by hand (Tools > Repeating
  Charges, Recurring Charges, the Family Balancer) asks the API to run the job now and shows its run.
- **Until a job's API version ships, the program keeps running it where it runs today** (question 4): nothing that works stops working;
  the program's timer for a job retires in the release that routes it.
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
  host reaches (a share), set in HIE Setup. The program's 14 queueing sites stay (an insert is not the export), until the appointments
  and patients areas move.
- **ITRANS carrier list** (Canada, ITRANS 2.0): the API reads `n-cpl.json` hourly from a shared folder set in Open PMS (ITRANS writes it
  into its own install folder; the practice points its response folder or a copy at a share), and updates carriers (question 7).

## 5. Outside vendors: Podium, CareCredit, PaySimple, Transworld, other clearinghouses' reports

Each is off until the practice turns it on, with its credentials in the API's key store.

- **Podium:** a `PodiumInvitations` job every 5 minutes: invitations for appointments set complete, arrived or dismissed, as the program
  does; the commlog line as today. One copy of the rule, in the API; the program's thread and "use service" box retire.
- **CareCredit:** the poll (every minute) and the daily QuickScreen batch become API jobs; the vendor job host's lease and the session
  poller retire. Payments CareCredit returns are billing writes: section 7's answer applies.
- **PaySimple ACH status:** an hourly job updating the ACH payments' status (a billing table's status field) and alerting on returns.
- **Transworld:** a `TransworldSync` job at the send time and repeat interval: builds the update messages (payments, adjustments, charges
  of guarantors placed with Transworld) from the manual and the program's message builders, uploads them by SFTP per clinic, writes
  `tsitranslog`, sets the paid-in-full billing type. New work (the program never had the sync).
- **Other clearinghouses' reports:** the program retrieves reports from ten clearinghouses (web services and folders). In the API, one
  adapter per clearinghouse, each built when a practice turns that clearinghouse on (question 6); the one-computer timer runs each until
  its adapter ships. Automatic ERA posting is a billing write (section 7).

## 6. E-mail: the inbox checked on a schedule

Checking every address's inbox at the Inbox Receive Interval needs the API to receive mail (POP3, Gmail and Microsoft 365), keep the
addresses' credentials, store messages and attachments, and resend Direct acknowledgements. Statements (SP-STMT) and the recurring charges'
fail e-mail already need the API to send from the practice's addresses with attachments. So the **e-mail area moves to the API whole**
(question 2): receiving and sending for every address, the credentials in the key store, the program's e-mail windows reading and sending
through the API in one release. The E-mail Inbox's download on open and Refresh then asks the API.

## 7. Billing jobs: repeating, payment plan and recurring charges, the Family Balancer, automatic ERA posting

These write billing tables, which stay the program's until the API's billing engine. Open Dental runs them in an order: repeating charges,
then dynamic payment plan charges, then recurring charges (30 to 60 minutes apart), with aging and statements after.

- **Repeating charges:** completed procedures, claims (primary, secondary) and unearned allocation, with backdating up to Open Dental's
  limit.
- **Dynamic payment plan charges:** every missed charge up to today, then prepayments moved into them by transfer pay splits.
- **Recurring charges:** each due card or ACH charged at its processor (EdgeExpress, X-Charge through X-Web, PayConnect, PaySimple,
  Global Payments), approved ones posted as payments, declined cards inactivated when set, the fail e-mail; retried daily.
- **Family Balancer:** income transfers in the family.
- **Automatic ERA posting:** with the API as clearinghouse its `EraPosting` job; for the other clearinghouses with their adapters.

Two ways (question 1):

- **A. Each job moves whole now** (recommended): the job's rule, its runs and its manual run (the program's window asks the API) live in
  the API only, and the API writes the billing rows that job writes, as the owner allowed for Create Adjustments (2026-12-12). The tables
  keep the program as a writer for everything else until their areas move with the billing engine. One billing run in the API keeps
  Open Dental's order: repeating, payment plan, recurring, Family Balancer, then aging and statements.
- **B. Wait for the billing engine:** the jobs move when the payments, procedures and claims areas move whole. Until then the gap stays
  (nothing posts these charges automatically).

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

## 9. Build plan

After the Scheduled Processes packages (owner, 2026-12-12), in this order; each package's API part is written from here into the
specification with a design for the service, which the clearinghouse session builds (owner, 2026-12-12); each program part routes and
retires the program's timer for that job in the same release.

| Package | Jobs | Size |
|---|---|---|
| OS-ALERTS | maintenance reminders, inventory alerts, clock check, radiology, connections; alert recipients and kinds | medium |
| OS-DATA | claim snapshots, ITRANS carrier list, HIE export (the CCD in the API) | medium; HIE large |
| OS-VENDOR | Podium, CareCredit, PaySimple ACH, Transworld; clearinghouse adapters as practices turn them on | medium each; Transworld large |
| OS-EMAIL | the e-mail area (receive, send, attachments, credentials) | large |
| OS-BILLING | repeating, payment plan and recurring charges, Family Balancer, automatic ERA posting; one ordered billing run with SP-STMT's aging and statements | large |
