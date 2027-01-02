# Alerts that open a setup window, an appointment or a patient (ALERT-OPEN)

Status (2026-12-19): built ([port note ALERT-OPEN](../port-notes/ALERT-OPEN.md)), its gallery G-ALERT-OPEN approved by the owner, for the
release after 0.5, after the owner's go for
the three actions, line breaks kept and tabs by what to do
([owner-questions.md](../decisions/owner-questions.md#alerts-that-open-a-setup-window-an-appointment-or-a-patient-the-alerts-windows-tabs-2026-12-19))
and the [mocks](alert-open-mocks/README.md). The OpenPMS API's specification has the values since OpenPMS-Dental-API
`7b3811e`, with the clearinghouse and Front Desk Devices answers in `b63bd9c` (additive within v1); the API sets them only once this
program side is in a release.

Why: the owner asked to "Improve alert messaging so they are more actionable by staff" (2026-12-19). The API's own session is rewriting
the API's alert texts (the step to take in the first sentence, the record in `Resource` where one settles the alert) and proposed three
new actions for the program's Alerts window: **OpenSetup**, **OpenAppointment** and **OpenPatient**.

## Today

The Alerts window is the one work list ([port note ALERTS-ONE](../port-notes/ALERTS-ONE.md), [port note CH-AUTO-2](../port-notes/CH-AUTO-2.md)).
A workflow alert's **Open** button goes where `AlertList.GetOpenTarget` says: first the alert's `Action` with the number it needs from
`ActionKeys` (OpenDelivery, OpenMailing, OpenClaim, OpenEra, OpenTask, CompleteAttachments), then its `Resource` (a delivery or batch, a
payer, a run, a job, a maintenance item, a supply, a provider, a payment, a program link, CareCredit), then its `RunNum` or `JobNum`; with
none of them the row has no Open button. The line under the button names the window ("Window to open: ..."). Open closes the Alerts window,
and the main window opens the target (`FormOpenDentalWorkflow.OpenWorkflowAlert`), each case checking the permission its menu checks and
saying so when the record is gone.

## What changes

Three more cases in the same switch, no new button, column or menu for them (the Open button is the element's home,
[ui-organization.md](ui-organization.md)); the list gets tabs (below) and the details keep their line breaks. An alert the program cannot
open this way (an unknown value, a key missing or 0) keeps today's Open, by `Resource`, `RunNum` or `JobNum`, with no error.

### Tabs by what to do

The owner, 2026-12-19: "can those be different tabs in the alert window?", then "By what to do". The grid gets tabs over it: **All**,
**Claims**, **Patients and appointments**, **Setup**, **Jobs and system**, each with its count of open alerts ("Setup (3)"); All is first
and is selected when the window opens. **Mine** stays a check box and filters every tab. An alert is on the tab of the window its Open
button opens:

| Tab | The API's alerts that open | The program's own alerts |
|---|---|---|
| Claims | a delivery or batch, a mailing, a claim, an ERA, Attachments for the Claim, Payer Site Needs a Person, Edit Payer | those whose window is a claim window |
| Patients and appointments | an appointment, a patient's account, a payment, CareCredit Transactions, the radiology order list, a medical lab; once the ledger is on the API also Card Transactions and Charges Not Finished | those whose window is a patient's or an appointment's |
| Setup | OpenSetup's windows, a program link's setup | those whose window is a setup window |
| Jobs and system | a run or a job, maintenance, supplies, a task, nothing (no Open button) | the rest, and this computer's update notice |

The mapping is one function in `AlertList` (the tab of each `AlertOpenKind` and of each `FormType` of Open Dental's alerts), tested for
every value. The buttons, the details box and the line under Open stay as they are and act on the selected tab's rows.

Mocks: [alert-open-mocks](alert-open-mocks/README.md) (today's window, the All tab and the Setup tab, at 100% and 150%).

### Line breaks in the details

The owner, 2026-12-19: "Keep line breaks". An alert's Title and Detail keep their line breaks in the details box and in View Details (a
CR, LF or CRLF becomes the box's new line); every other control character is still removed, and the lengths stay 200 and 2000. The grid's
Description stays on one line (a break there becomes a space).

### OpenSetup (ActionKeys.SetupWindow)

| SetupWindow | Window opened | On what | Permission (as its menu) | Where its menu is |
|---|---|---|---|---|
| Clearinghouses | Clearinghouses (its **Claims** group holds the claims' time) | the window | Setup | Setup > Family / Insurance > Clearinghouses |
| Clearinghouse | Edit Clearinghouse | the clearinghouse `ClearinghouseNum`, with its clinics' rows as Clearinghouses passes them | Setup | Clearinghouses, double-click |
| ClearinghousePayers | Payers | the window | Setup | Setup > Family / Insurance > Payer IDs |
| WorkflowSetup | Workflow Setup, Jobs | the job `JobNum` (as an alert with only a JobNum opens today) | the API's, as today | Setup > Manage > Workflow |
| ElectronicBilling | Electronic Billing (the statement service) | the window | Billing | Manage > Billing > Defaults > Electronic Billing |
| PreferencesAccount | Preferences, **Account - General** (the automated aging time) | the page | Setup | Setup > Preferences |
| PreferencesFamily | Preferences, **Family - General** (the claim snapshot time) | the page | Setup | Setup > Preferences |
| ScheduledProcesses | Scheduled Processes (the insurance check, Recall Sync) | the window | Setup | Setup > Advanced Setup > Scheduled Processes |
| PaymentTypes | Definitions, **Payment Types** | the category | DefEdit | Setup > Definitions |
| PracticeInfo | Practice | the window | Setup | Setup > Practice |
| Providers | Providers | the window, no provider selected | as Lists > Providers | Lists > Providers |
| Carrier | Edit Carrier | the carrier `CarrierNum` (read-only without CarrierEdit, as from the carrier list) | CarrierEdit | Lists > Insurance Carriers, double-click |
| CommunicationSettings | CRM settings (the e-mail unsubscribe page is one of its rows) | the window | Setup | Setup > CRM |
| HieSetup | HIE | the window | Setup | Setup > Advanced Setup > HIE |
| FrontDeskDevices | Front Desk Devices, **PINs** tab | the tab | Security Admin, with the API's address, as its menu | Setup > Users and Security > Front Desk Devices |
| EmailAddress | Edit Email Address | the address `EmailAddressNum` | Setup | Setup > Manage > E-mail, double-click |
| TimeSynchronization | Time Synchronization (this computer's clock against an internet time server and the database server) | the window | Setup to set the clock (the window checks it) | Setup > Chart > EHR > Time Synchronization |
| WindowsAccounts | Windows Accounts (after a practice has moved: [users without one](move-an-existing-practice.md#52-what-is-left-to-do-in-the-alerts-window)) | the window | Security Admin | Setup > Users and Security > Security, Windows Accounts |

The line under Open names the window as in the second column. A window opened on a record says so when the record is gone ("The carrier
has been deleted.") and opens nothing. After a window that can settle the alert closes, the alerts are read again soon, as after Edit
Payer today.

### OpenAppointment (ActionKeys.AptNum)

Edit Appointment for the appointment, with its patient selected, as a program alert's appointment opens today; the window's own check
(AppointmentEdit, or AppointmentCompleteEdit for a completed one). A deleted appointment: "The appointment has been deleted."

### OpenPatient (ActionKeys.PatNum)

The Account module on the patient, when the user may open the Account module (the module's own check). A patient not found opens nothing
and says so.

### OpenMedLab (ActionKeys.MedLabNum)

Medical Lab Edit on the lab, with the other orders of its specimen and its patient selected, as the program's own alert for a lab with another name or birth date than its chart opens it
([api-hl7.md](api-hl7.md), number 45); the Chart module's permission. Without the action or its number, the lab of the alert's `Resource`, `/medlabs/{n}`. A deleted lab: "This medical lab was deleted." It is on
Patients and appointments (2026-12-24).

### A claim on hold, and a change of supplies that was not finished

Two alerts of the API since the specification `b1486fa` (2026-12-25); neither has an action of its own:

- `claim_on_hold.<ClaimNum>` has `OpenClaim`: Edit Claim, on the **Claims** tab, with the permission to view claims, as every way to Edit Claim; without it the alert stays as it is.
- `stock_change_unfinished.<n>`: a change of supplies stopped with something written, more than an hour ago, and what is on hand may be wrong. It opens **Supply Inventory** on the supply of its `Resource`, `/supplies/{n}` (the first, when it
  names several), on **Jobs and system** with the other alerts about supplies. It goes away by itself.

### A service that the server asks in place of the program

Three alerts of the API have a code with the record's number and no action. They open their window once the program links are read through the API, which no build does yet ([READS-L1](../port-notes/READS-L1.md)); until then they open as any other alert:

- `quickbooks_send_in_doubt.<DepositNum>`: **Edit Deposit Slip** on the deposit, where Check QBO asks whether QuickBooks Online has it; the permission of Manage > Deposits, on **Patients and appointments** as a payment. A deleted deposit: "This deposit no longer exists."
- `postcards_order_in_doubt.<PostcardOrderNum>`: **Postcards** on the alert's clinic, where the order is the first one under Recent Orders with Settle; its menu's checks, on **Jobs and system**.
- `pdmp_certificate_ends.<ClinicNum>`: **Client Certificate** of that clinic (0: the default); Setup and the permission for the settings of program links with high security, on **Setup**.

Supplies are named by their description, not by number: `Supply` is a kind of record that the API's texts name ([record-names.md](record-names.md#4-how-each-record-is-named)), and a double-click on the name opens Supply Inventory as well.

## Back to the specification

Sent to the API's session before the API sets any of these, and answered (2026-12-19): the first and fourth are in the specification since
`b63bd9c`; the unsubscribe alert's Detail names Setup > CRM and "Email > Unsubscribe page"; the others stand as written.

- **Clearinghouse:** `ClearinghouseNum` must be the program's `clearinghouse` row of the practice, not a clinic's override row; the program
  opens Edit Clearinghouse on it with the clinic rows, as Clearinghouses does. The practice's row is the one with `ClinicNum` 0, whose
  `HqClearinghouseNum` is its own number (found in the build, [port note ALERT-OPEN](../port-notes/ALERT-OPEN.md)); the specification
  was told.
- **CommunicationSettings:** the window opens on its list; it cannot select the unsubscribe row by itself. Setup > CRM shows only while the
  CRM is shown; the alert opens the window either way.
- **TimeSynchronization:** the program's only time window is the EHR one (Setup > Chart > EHR > Time Synchronization); the alert opens it
  directly.
- **FrontDeskDevices:** PIN failures open on the **PINs** tab; an alert for another tab would need its own value.
- **Providers:** the list opens with no provider selected.

## The owner's answers

Build the three actions ("Build all 3"), keep the line breaks ("Keep line breaks (Recommended)"), and tabs "By what to do
(Recommended)" (2026-12-19). Mocks of the tabs at 100% and 150% go to the owner before the build.

## Building it

One package, ALERT-OPEN: the pin moved to the specification with these values; `AlertOpenKind` and its window names;
`GetOpenTargetByAction` for the three actions; the cases in `OpenWorkflowAlert` with their permission checks and record lookups; unit
tests of the mapping (every SetupWindow value, a missing key, an unknown value) and of the tabs; wiring tests of the cases; the line
breaks in the details; the how-to's work list section
([use-the-workflow-window.md](../how-to/use-the-workflow-window.md#work-through-the-work-list)); and a gallery of the Alerts window with the
new "Window to open" lines at 100% and 150%.
