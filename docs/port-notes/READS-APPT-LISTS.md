# READS-APPT-LISTS: what the appointment lists and the texts of messages ask beside the lists

Off in this build, as all reads through the OpenPMS API. The lists themselves (Confirmation List, Unscheduled List, ASAP List, Planned Appointment Tracker) are in [READS-APPT](READS-APPT.md); the recalls and one e-mail message in [READS-RECALLS](READS-RECALLS.md). No operation was made for what is here.

| What | Where | Through the API |
|---|---|---|
| The appointments to come of a patient, or of several | `Appointments.GetFutureSchedApts`: the next appointment in an e-mail template, in a sheet's texts, in a dictated letter; the question when a patient dies | `listAppointments` by patients, status and date; sorted here |
| The appointment made of a planned one | `Appointments.GetScheduledPlannedApt`: ASAP List, to the pinboard | `listAppointments` by `NextAptNum` |
| The recalls of patients, or some by number | `Recalls.GetList`, `Recalls.GetMultRecalls`: `[DueDate]` in a text, ASAP List | `listRecalls` |
| The monthly cards | `CreditCards.GetMonthlyCardsOnFile`: `[MonthlyCardsOnFile]` in an e-mail or a statement | `listCreditCards`; the rule of which ones count is the program's |

**The clock:** the program's query compares with the database's clock, this one with the practice's.

**A user limited to clinics** is not told that the appointment made of a planned one is in another clinic: `listAppointments` leaves it out. ASAP List asks this only before it puts a planned appointment on the pinboard, to warn that it is on the schedule. The list itself has no planned appointment that was scheduled, in whatever clinic (`listAppointmentWorklist`, `Asap`), so the warning is missing only for one that another clinic scheduled while the list was open.

**Rights.** The program asks the database for these whoever is signed in; the service asks for a right. Somebody without it is told so in words, and the message stays as it was: the program asks and shows the refusal, it doesn't judge by the published right before.

| What | The service wants |
|---|---|
| One e-mail, its attachments and their files | Send e-mail, Chart Module, or Account Module for a message that is filed under a patient, whoever's mailbox it is in. One without a patient is refused to somebody with the Account Module alone |
| A template filled in for a patient: the next appointment | FALLBACK: Appointments Module |
| `[DueDate]` in a text | FALLBACK: Appointments Module or Family Module |
| `[MonthlyCardsOnFile]` in a text; the text never says that there is no card | FALLBACK: Account Module |

**FALLBACK:** these three stay until `getPatient` has a part with what a template says of one patient (the next appointment, the date of `[DueDate]`, the text of `[MonthlyCardsOnFile]`), for whoever may write the message. No right is widened for them.

Tests: `AppointmentListsRestTests` (`OpenPmsApiTests`); the comparisons are in `AppointmentListsRestReads` (`ApiTrialTests`).
