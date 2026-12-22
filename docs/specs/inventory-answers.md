# The inventories' answers, built (RULES-A, RULES-B)

Status (2026-12-22): design, being built. The owner answered the open questions of the API inventories on 2026-12-22 ("go with your suggestions for those choices";
[decision](../decisions/owner-questions.md#the-api-inventories-questions-2026-12-22)). This says what the program does for each now, and what comes with the area's move to the OpenPMS API, so that
nothing is built twice. The API builds every rule below from the start of its area. No window's layout changes.

## 1. In the program now: RULES-A, patients and appointments

| # | Rule | Where |
|---|---|---|
| A1 | Moving a family member, Set as Guarantor, Move, and every super family and clone command need **Patient Edit**. Each leaves one Audit Trail line under it on the patient moved, naming what was done by patient numbers | `ControlFamily`, `Patients` |
| A2 | Deleting a planned appointment in the Chart needs **Appointment Delete** and is logged as every other delete is | `ControlChart` |
| A3 | Changing or deleting a patient's referral needs **Referral, Add to Patient** (`RefAttachAdd`), as adding one does. A user without it can still look | `FrmRefAttachEdit`, `FrmReferralsPatient` |
| A4 | Double booking is checked for the provider and hygienist the appointment gets where it is dropped, against all of that provider's appointments of the day, also those the view does not show. The words stay; the preference and the appointment rules decide as today | `ControlApptPanel`, `ControlAppt`, `Appointments.GetDoubleBookedCodes` |
| A5 | A status set from the Confirmation List, and the patient's own check-in at a kiosk of the program, do what the schedule's status change does: the time of arrival, seating or dismissal, and the visit's group note ([autonote-on-arrival.md](autonote-on-arrival.md)) | `FormConfirmList`, the kiosk's check-in, one method in the business layer |
| A6 | A patient who has images or eForms cannot be deleted; the message names both kinds with their counts beside what it names today. Pending insurance is deleted with the patient | `Patients`, the delete's check |
| A7 | An HL7 message whose e-mail address is another patient's is taken without the address, and the message's note says so | `MessageParser`, [unique-patient-email.md](unique-patient-email.md) |

## 2. In the program now: RULES-B, plans, insurance and setup

| # | Rule | Where |
|---|---|---|
| B1 | Scheduled Processes: adding, changing and deleting need **Setup** | `FormScheduledProcesses` |
| B2 | Hiding unused insurance plans and importing an 834 file need **Insurance Plan Edit** | `FormInsPlans` and its tool, `FormEtrans834Import` |
| B3 | X-Charge's Auth Key is high security: changing it needs **Manage High Security Program Properties**, as EdgeExpress's | `FormXchargeSetup`; a stored key is marked when it is next saved |
| B4 | XDR setup leaves Headquarters out for a user restricted to clinics, as the other program link windows do | `FormXDRSetup` |
| B5 | A saved treatment plan signed by the practice alone is locked as one the patient signed, and Clear Signature shows for it | `FormTreatPlanEdit`, `ControlTreat` |
| B6 | The note of a saved plan needs **Treatment Plan Edit**, with its date limit; without it the box is read only. A changed note is logged as the edit window logs it | `ControlTreat` |
| B7 | A signed plan (patient or practice) is not deleted: "Clear the signature first." | `FormTreatPlanEdit`, `ControlTreat` |
| B8 | An 834 file with another group number, filing code or employer than the patient's plan: no plan is made, the patient stays on the present one, and the import's result lists the patient and what differs | `EtransL`, `FormEtrans834Preview` |
| B9 | The typed passwords of Check Insurance Plan Fees and the plan type tool become a plain question; the permission protects them | `FormFeesForIns`, the plan type tool |
| B10 | The note of a discount plan dropped automatically is kept as a commlog when it is not blank | `DiscountPlanSubs.DropForInsurance` |
| B11 | An unused definition of Auto Deposit Account, Task Categories and Operatory Types can be deleted; one in use (`deposit.DepositAccountNum`, `task.Category`, `operatory.OperatoryType`) is refused as in the other categories | `Defs` |

## 3. With the area's move to the API

- **Treatment plans:** a signature at the desk declines the other options and makes its plan Active (only the API writes `treatplandecline`); changes of active and inactive plans are logged.
- **Procedures:** Set Complete in the Chart and in the Appointments module are one operation, with Edit Appointment asked, aging and the billing list brought up to date; a procedure begun and cancelled is never
  written; signatures are sealed; the four code-import tools (CDT, CDA, other codes, XML) go when the area is on. Procedure Code Tools and its T codes
  (`clearTCodes`) stay and move with the area.
- **Setup lists:** Cancel discards everything in Edit Auto Code, Mount, Prescription Template, Patient Field and HL7 Definition; vendor credentials that only the program uses move to the API's key store.
- **Insurance:** the coverage and security logs store patient numbers, not names.
- **HL7 service:** stays direct until patients, appointments and procedures have moved, then a job of the API with its own design.
- **Security and practice (M-K):** orthodontic cases' log line; richer lines for the setup lists.

## 4. Tests

Each rule: allowed with the permission, refused without it with nothing written, and its log line, on a scratch database where data is involved. A4 with an appointment the view does not show, a provider changed by
the new operatory, and one of another day. A5 with each of the three statuses, and a status that is none of them.
