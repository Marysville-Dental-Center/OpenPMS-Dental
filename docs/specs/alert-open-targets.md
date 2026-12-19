# Alerts that open a setup window, an appointment or a patient (ALERT-OPEN)

Status (2026-12-19): design, for the owner's go; to be built in the release after 0.5. The OpenPMS API's specification has the values
since OpenPMS-Dental-API `7b3811e` (additive within v1); the API sets them only once this program side is built.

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

Three more cases in the same switch, nothing else in the window: no new button, column or menu (the Open button is the element's home,
[ui-organization.md](ui-organization.md)). An alert the program cannot open this way (an unknown value, a key missing or 0) keeps today's
Open, by `Resource`, `RunNum` or `JobNum`, with no error.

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
| FrontDeskDevices | Front Desk Devices, **PINs** tab | the tab | Security Admin, with the API's address, as its menu | Setup > Front Desk Devices |
| EmailAddress | Edit Email Address | the address `EmailAddressNum` | Setup | Setup > Manage > E-mail, double-click |
| TimeSynchronization | Time Synchronization (this computer's clock against an internet time server and the database server) | the window | Setup to set the clock (the window checks it) | Setup > Chart > EHR > Time Synchronization |

The line under Open names the window as in the second column. A window opened on a record says so when the record is gone ("The carrier
has been deleted.") and opens nothing. After a window that can settle the alert closes, the alerts are read again soon, as after Edit
Payer today.

### OpenAppointment (ActionKeys.AptNum)

Edit Appointment for the appointment, with its patient selected, as a program alert's appointment opens today; the window's own check
(AppointmentEdit, or AppointmentCompleteEdit for a completed one). A deleted appointment: "The appointment has been deleted."

### OpenPatient (ActionKeys.PatNum)

The Account module on the patient, when the user may open the Account module (the module's own check). A patient not found opens nothing
and says so.

## Back to the specification

Sent to the API's session before the API sets any of these:

- **Clearinghouse:** `ClearinghouseNum` must be the program's `clearinghouse` row of the practice (`HqClearinghouseNum` 0), not a clinic's
  override row; the program opens Edit Clearinghouse on it with the clinic rows, as Clearinghouses does.
- **CommunicationSettings:** the window opens on its list; it cannot select the unsubscribe row by itself. Setup > CRM shows only while the
  CRM is shown; the alert opens the window either way.
- **TimeSynchronization:** the program's only time window is the EHR one (Setup > Chart > EHR > Time Synchronization); the alert opens it
  directly.
- **FrontDeskDevices:** PIN failures open on the **PINs** tab; an alert for another tab would need its own value.
- **Providers:** the list opens with no provider selected.

## Questions for the owner

1. Build the three actions as above, in the release after 0.5?
2. An alert's details lose their line breaks today (the program removes control characters, so two lines run together). Keep them as line
   breaks in the details box, a small change in the same window?

## Building it

One package, ALERT-OPEN: the pin moved to the specification with these values; `AlertOpenKind` and its window names;
`GetOpenTargetByAction` for the three actions; the cases in `OpenWorkflowAlert` with their permission checks and record lookups; unit
tests of the mapping (every SetupWindow value, a missing key, an unknown value); wiring tests of the cases; the how-to's work list section
([use-the-workflow-window.md](../how-to/use-the-workflow-window.md#work-through-the-work-list)); and a gallery of the Alerts window with the
new "Window to open" lines at 100% and 150%.
