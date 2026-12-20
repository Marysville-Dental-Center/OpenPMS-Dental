# The payer's history and frequency limits before a visit, the program's part (PAYER-FREQ)

Before a visit, the OpenPMS API reads from the payer's site what it has on record of the patient's past services
(X-rays, exams, cleanings, fluoride and sealants, crowns, scaling and root planing) and the plan's frequency limits, and
writes them into the program's own model: Insurance History records and the plan's frequency rows. It then recomputes
the estimates, so the treatment plan shows what the patient will owe: nothing when no limit is met, the fee (less a PPO
write-off) for a line over its limit. This is the design of the program's part: what staff see and do.

## Status: designed 2026-12-20, confirmed by the owner 2026-12-20, building for 0.5.2

- **The API's part** is designed in OpenPMS-Dental-API-Service `docs/delta-history-frequencies.md` (section 16 is this
  document's brief, section 17 the owner's answers); the specification is OpenPMS-Dental-API c292bee and 29015f8:
  feature `PayerHistory` on `/workflow/jobs`, `listWorkflowFrequencyChecks`, `readWorkflowFrequencyCheck`, the alerts
  `frequency_patient_owes.<AptNum>`, `payer_history_unread.<AptNum>`, `frequency_set.<PlanNum>`,
  `frequency_differs.<PlanNum>` and `frequency_checks_off`, `Action` `OpenTreatPlan`, `SetupWindow`
  `PreferencesTreatPlan`, the settings `Workflow.PayerHistory.*`. The API builds it in packages DF-1 to DF-4, after
  SEAT-DATE ([seat-date-claims.md](seat-date-claims.md)).
- **The owner's answers for the program's part** were given in the API's session (2026-12-19): asked what the two
  options for the program meant, and given an explanation, "Leave (a), button now". Confirmed here on 2026-12-20 and recorded in
  [owner-questions.md](../decisions/owner-questions.md); the package ships in release 0.5.2 with SEAT-DATE.
- **Labels name "the payer"**, never a payer's name: the program is public and practice-neutral, and the alerts' words
  are the API's.

## 1. What changes in the program

The estimate itself does not change. The Treatment Plan module already computes each planned procedure with Insurance
History and the plan's frequency rows when Setup > Preferences > Treatment Plan's **Freq Limit**
(`InsChecksFrequency`) is on: a met limit gives insurance $0 with the note "Frequency Limitation", and the patient's
portion is the fee less any PPO write-off. Edit Appointment's frequency check (`Procedures.CheckFrequency`) finds the
same records. **Show Max/Ded stays as it is** (the owner, "Leave (a)"). The program gets three things:

### 1.1 The Alerts window opens the Treatment Plan (`Action` `OpenTreatPlan`)

One more case in `AlertList.GetOpenTarget` and `FormOpenDentalWorkflow.OpenWorkflowAlert`, beside `OpenAppointment` and
`OpenPatient` ([alert-open-targets.md](alert-open-targets.md)):

- **Open** selects the patient `ActionKeys.PatNum` and shows the Treatment Plan module on the patient's active plan,
  with the module's own permission check (`TPModule`). The module needs no more than the patient: it dates each
  planned procedure as of its appointment.
- The line under Open reads "Window to open: Treatment Plan". A patient not found opens nothing and says "This patient
  was not found. It may have been deleted or merged."
- The alert is on the **Patients and appointments** tab. `ActionKeys.AptNum` names the appointment it is about (shown
  in the alert's names, record-names.md).
- An unknown action, or `OpenTreatPlan` without a `PatNum`, keeps today's Open by `Resource`.
- Raised by the API as `frequency_patient_owes.<AptNum>` ("Patient owes $508.00 at a visit: ...").

### 1.2 Setup > Preferences on the Treatment Plan page (`SetupWindow` `PreferencesTreatPlan`)

The same switch, under `OpenSetup`, as `PreferencesAccount` and `PreferencesFamily` already open their pages: Preferences
on its Treatment Plan page, where Freq Limit is (`UserControlTreatPlanFreqLimit`), with Preferences' own permission
check. The line under Open: "Window to open: Setup > Preferences > Treatment Plan". Raised as `frequency_checks_off`.

### 1.3 Edit Appointment's "Read Payer History" button

In Edit Appointment (`FormApptEdit`), beside the appointment's insurance and procedures (its place by
[ui-organization.md](ui-organization.md): an action on this appointment's insurance, in the window of the appointment),
a button **Read Payer History** with a status line under it:

| `listWorkflowFrequencyChecks?AptNum=` | The line |
|---|---|
| `State` `Read` or `ReadEarlier` | "Payer history: read {DateTimeRead, short date and time}; patient owes {PatientOwes, currency}" |
| `Waiting` | "Payer history: waiting for the payer" |
| `Unread` | "Payer history: not read (the payer could not be read)" |
| not listed | no line |

- The line is read off the UI thread when the window opens and after each event below; a failure to read leaves no
  line and is logged with its code only.
- **The button** calls `readWorkflowFrequencyCheck` (`POST /workflow/frequencychecks/{AptNum}/Read`, no body) and sets
  the line to "Payer history: waiting for the payer". `409` `payer_history_off` and `422` `nothing_to_read` show the
  problem's detail (the API's words); other refusals as every API refusal.
- **When the API is done:** on the event `workflow.frequencycheck.updated` for the appointment (the API's event stream,
  API-EVENTS), the window reads the line again and refreshes its procedure grid's estimates, which the API has
  recomputed. Nothing else in the window changes; unsaved edits stay.
- **Enabled** for a user with `InsuranceVerification` (the operation's permission), on a saved, scheduled appointment;
  disabled otherwise, with a tooltip saying why. **Hidden** when `/capabilities` does not list the operation.
- **One home:** the not-read alert (`payer_history_unread.<AptNum>`) opens Edit Appointment, so the button is there and
  nowhere else; the Treatment Plan module gets no second button.

### 1.4 The settings

`Workflow.PayerHistory.*` appear in Workflow Setup's Settings by themselves, from the API's settings catalog; nothing to
add.

## 2. Only with the API that has it

Each part is used only when `/capabilities` lists what it needs: `OpenTreatPlan` and `PreferencesTreatPlan` are only
raised by an API that has them, and the button is shown only when `readWorkflowFrequencyCheck` is listed. With an older
API, the program is as today.

## 3. Package and tests

One package, PAYER-FREQ, built against the specification on the fake API once the owner has confirmed section "Status"
and the API's session says DF-1 to DF-4's operations are final (it did, 2026-12-20: build against the specification
edad3af or later).

- **Tests** (`OpenPmsApiTests` on the fake API; `WindowChecksTests` for Edit Appointment on the grid at 100% and 150%):
  `OpenTreatPlan` opens the module on the patient, refuses without `TPModule`, a missing patient, an unknown action;
  `PreferencesTreatPlan`; the status line for each state and none; the button's call, the waiting line, the two
  refusals, the event's refresh; enabled and hidden by permission, appointment and capabilities.
- **Gallery:** Edit Appointment with the button and each line, the Alerts window's line under Open, at 100% and 150%,
  audited before the owner sees it. A port note; the how-to guide on insurance checks gains the button and the alert.
