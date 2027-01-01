# The inventories' answers, built (RULES-A, RULES-B)

Status: built: RULES-A ([port note](../port-notes/RULES-A.md)) and RULES-B ([port note](../port-notes/RULES-B.md)). The owner answered the open questions of the API inventories on 2026-12-22 ("go with your suggestions for those choices";
[decision](../decisions/owner-questions.md#the-api-inventories-questions-2026-12-22)). This says what the program does for each now, and what comes with the area's move to the OpenPMS API, so that
nothing is built twice. The API builds every rule below from the start of its area. No window's layout changes. Port note of section 2: [RULES-B](../port-notes/RULES-B.md).

## 1. In the program now: RULES-A, patients and appointments

| # | Rule | Where |
|---|---|---|
| A1 | Moving a family member, Set as Guarantor, Move, and every super family and clone command need **Patient Edit**, asked before any question (Disband also its own permission, as before). Each leaves an Audit Trail line under it on the patient moved (where it moves several families or merged charts at once, on each of their patients), naming what was done by patient numbers; synchronizing clones, on each chart it changed; breaking a clone group from the original, one line on the original | `ControlFamily`, `Patients.FamilyCommands.cs`, `FormCloneAdd` |
| A2 | Deleting a planned appointment in the Chart (Delete, and Done, which deletes them all) needs **Appointment Delete** and is logged under it, one line each | `ControlChart`, `Appointments.DeletePlanned` |
| A3 | Changing a patient's referral, also its place in the list (Up, Down), needs **Referral, Add to Patient** (`RefAttachAdd`), as adding one does, and a change is logged under it. A user without it can still look. Detach keeps its own permission, **Referral, Delete from Patient** (`RefAttachDelete`), which it had already | `FrmRefAttachEdit`, `FrmReferralsPatient`, `RefAttaches` |
| A4 | Double booking is checked for the provider the appointment gets where it is dropped (the hygienist of a hygiene appointment, else the provider), against all of that provider's appointments of the day, also those the view does not show. It is asked of the database once, at the drop, after the question about the new provider. Not on the schedule (unscheduled, planned) or broken: not counted. The words stay; the appointment rules decide as today | `ControlAppt`, `Appointments.IsDoubleBookingBlocked` |
| A5 | A status set from the Confirmation List does what the schedule's status change does: the time of arrival, seating or dismissal, and the visit's group note ([autonote-on-arrival.md](autonote-on-arrival.md)). The status an appointment has already, set again, writes nothing: its time stays. The kiosk of the program (`FormTerminal`) only takes forms and sets no status, so it needs nothing; a patient's own check-in is recorded by the OpenPMS API, which follows the same rule (section 3) | `FormConfirmList`, `Appointments.SetConfirmed` |
| A6 | A patient who has images or eForms cannot be deleted; the message names both kinds with their counts beside what it names today (a mount counts as one image). Pending insurance is deleted with the patient | `Patients.GetDeleteBlockers`, `Patients.DeleteFromFamily` |
| A7 | An HL7 message whose e-mail address is another patient's is taken without the address (the patient keeps the one they had), and the message's note says so. The same for the guarantor the message names | `MessageParser`, [unique-patient-email.md](unique-patient-email.md) |

## 2. In the program now: RULES-B, plans, insurance and setup

| # | Rule | Where |
|---|---|---|
| B1 | Scheduled Processes: adding, changing and deleting, and the insurance check's five boxes, need **Setup**; anyone may look | `FormScheduledProcesses`, `FormScheduledProcessesEdit` |
| B2 | Hiding unused insurance plans and importing an 834 file need **Insurance Plan Edit** | `FormInsPlans`, `FormEtrans834Import`, `FormEtrans834Preview` |
| B3 | X-Charge's Auth Key is high security: changing it needs **Manage High Security Program Properties**, as EdgeExpress's | `FormXchargeSetup`, `ProgramProperties.TryEncryptXChargeAuthKeys`; a stored key is marked when it is next saved |
| B4 | XDR setup leaves Headquarters out for a user restricted to clinics, as the other program link windows do | `FormXDRSetup` |
| B5 | A saved treatment plan signed by the practice alone is locked as one the patient signed, and Clear Signature shows for it | `TreatPlanSigning.IsSigned`, `FormTreatPlanEdit`, `ControlTreat` (priorities, rows, note) |
| B6 | The note of a saved plan needs **Treatment Plan Edit**, with its date limit; without it the box is read only. A changed note is logged as the edit window logs it | `ControlTreat`, `TreatPlans.UpdateNote` |
| B7 | A signed plan (patient or practice) is not deleted: "Clear the signature first." The clearing is saved first | `FormTreatPlanEdit`, `TreatPlans.DeleteSaved`; the module itself deletes no saved plan |
| B8 | An 834 file with another group number, filing code or employer than the patient's plan: no plan is made, the patient stays on the present one (also when the file ends the coverage), and the import's result lists the patient and what differs. What the file leaves out differs from nothing | `EtransL`, `FormEtrans834Preview` |
| B9 | The typed passwords of Check Insurance Plan Fees and the plan type tool become a plain question; the permission protects them (Insurance Plan Edit; Security Admin for the tool) | `FormFeesForIns`; the two plan type items of `FormDatabaseMaintenance` |
| B10 | The note of a discount plan dropped automatically is kept as a commlog when it is not blank | `DiscountPlanSubs.DropForInsurance` |
| B11 | An unused definition of Auto Deposit Account, Task Categories and Operatory Types can be deleted; one in use (`deposit.DepositAccountNum`, `task.Category`, `operatory.OperatoryType`) is refused as in the other categories | `Defs` |

## 3. With the area's move to the API

- **Treatment plans:** a signature at the desk declines the other options and makes its plan Active (only the API writes `treatplandecline`); changes of active and inactive plans are logged.
- **Procedures:** Set Complete in the Chart and in the Appointments module are one operation, with Edit Appointment asked, aging and the billing list brought up to date; a procedure begun and cancelled is never
  written; signatures are sealed; the four code-import tools (CDT, CDA, other codes, XML) are kept (owner, 2026-12-22) and move with the area, as do
  Procedure Code Tools and its T codes (`clearTCodes`).
- **Setup lists:** Cancel discards everything in Edit Auto Code, Mount, Prescription Template, Patient Field and HL7 Definition; vendor credentials that only the program uses move to the API's key store.
- **Insurance:** the coverage and security logs store patient numbers, not names.
- **Appointments:** the patient's own check-in at a front desk device stamps the arrival and makes the visit's group note in the API, as A5 does here.
- **HL7 service:** stays direct until patients, appointments and procedures have moved, then a job of the API with its own design.
- **Security and practice (M-K):** orthodontic cases' log line; richer lines for the setup lists.

## 4. Tests

Each rule: allowed with the permission, refused without it with nothing written, and its log line, on a scratch database where data is involved. A4 with an appointment the view does not show, a provider changed by
the new operatory, and one of another day. A5 with each of the three statuses, and a status that is none of them.
