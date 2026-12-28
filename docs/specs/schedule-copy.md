# Schedule copy: the day's schedule while the OpenPMS API is away

Status (2026-12-28): **design, not built.** What was decided (owner, 2026-12-27, "Schedule copy"): when the API is away, each computer has a locked copy, for reading only, of the schedule of today and the next working day, with phone numbers and medical alerts.
It is the first row of [api-reads.md, section 6](api-reads.md#6-when-the-api-is-away); where the two differ, this document holds. It comes with the release that moves the program's reads to the API, and is switched off until then.

## 1. What is kept

Two days: today, and the next day on which the practice is open. That is the first day after today with an appointment or with hours of a provider, at most 14 days ahead; a closed day between is left out.

| For each appointment | Not kept |
|---|---|
| time and length, operatory, provider and hygienist, status and confirmation | Social Security number, address, e-mail |
| patient: name, number, birth date, phone numbers | insurance, amounts, balances |
| procedures, the appointment's note | the chart, X-rays, forms |
| medical alerts: problems, allergies and the medical note marked for the schedule, as its bubble shows them, and premedication | patient notes beyond that |

- **As the user may see it.** The copy is the API's answer for the user who is signed in: a birth date that is masked for them is masked in the copy, and appointments of clinics that they may not see are not in it.
- **As the operation names them.** `getAppointmentPeriod` answers all of this for both days in one call, so nothing new is needed in the API but one thing: reading for the copy is asked by the program itself (`Openpms-Background`), and is no opening of a patient's record.

## 2. How it is protected

- **Windows encrypts it for the Windows user** (the Data Protection API, scope of the current user), in the program's data folder of that Windows user. Another Windows user of the computer cannot read it, nor can another computer. This is narrower than section 6 said (for the computer), because the copy has patients in it.
- **What that does not do:** a program that runs as the same Windows user can read it, as it can read the screen. Two people who share one Windows sign-in share the copy. A practice that does not want that turns the copy off on that computer.
- **Shown only to the user of Open PMS it was made for.** The copy says for whom it was made, and by which practice. While the API is away nobody can sign in, so it opens for
  1. the user who is signed in to the program at that moment, when it is theirs;
  2. in the log-on window, the Windows user, when their Windows account is the one linked to that user of Open PMS (8.3 of the reads' design).
- **Somebody else** gets "The copy on this computer was made for another user", without the name.
- **No name and no number in the log,** and none in the file's name.

## 3. When it is written, and when it is thrown away

| | When |
|---|---|
| **Written** | after signing in; then every 15 minutes while the program runs and the API answers; and before the program closes itself when nobody is there. Only when something changed (`304` leaves the file, and only its time is new) |
| **Not written** | while the API does not answer: the last copy stays, with its time |
| **Thrown away** | at the end of the later of its two days, at the next start or by the running program, whichever is first; when another user signs in on the same Windows account; when the right to the schedule is taken away; when the setting is turned off; when the file is damaged, or of another practice or another version of its form |

Written whole or not at all: to a second file first, which then takes the place of the old one. The file is not in backups of the server, as it is on the workstation.

## 4. What the screen says

**The schedule, while the program is open.** The days that are on the screen stay ([READS-S2](../port-notes/READS-S2.md#f-built)). When a day that is not on the screen has no answer, the text in its place gets one button:

> The schedule cannot be shown now. The OpenPMS API does not answer.
> Open PMS keeps trying. The schedule shows here by itself as soon as it is there.
> **[Show the Copy of 10:42 AM]**

**The log-on window** gets the same button when the API or the directory is away and there is a copy for this Windows user.

**The copy is an ordinary window** of its own, "Schedule copy", with a list and no picture of the schedule: one row for each appointment, by operatory or by time, for one of the two days, with Print. At the top, in the colors of a warning:

> Copy of Monday, December 28, 10:42 AM. For reading only. What was changed since is not in it. Write down what you change, and enter it when the schedule is back.

When the API answers again, the line says "The schedule is back." with a button that closes the copy and shows it. The window does not close by itself: somebody may be on the phone with it.

## 5. What cannot be done

Nothing can be moved, confirmed, entered or saved in it, and no patient can be opened from it. It has no search over patients who have no appointment on these two days. It is no backup of the schedule. A computer on which nobody signed in on these days has none.

## 6. Settings

In Setup > Appointments, kept with the practice's preferences: the copy on or off (on), minutes between two copies (15), days ahead (1 working day). On one computer it can be turned off in that computer's own settings.

## 7. The audit trail

Opening the copy is written down on the computer, encrypted in the same way: when, by which Windows user, for which day. The API gets it when it answers again, once, and writes one line for the user. The line says how many patients the copy had, and their numbers, not their names. Printing it is a line of its own.
**Needed from the API:** an operation that takes these lines, as `logPatientFieldView` takes one.

## 8. How it is built

| Part | Where |
|---|---|
| The file: write, read, check, throw away | `OpenPmsDentalBusiness/Api/Appointments/ScheduleCopyStore.cs`, by the example of `ReferenceDataStore` and `CommlogsKept` |
| When it is written; the next open day | `ScheduleCopyKeeper.cs`, with a clock that tests move |
| The window | `OpenPmsDental/Forms/FormScheduleCopy.cs` |
| The button | the notice of the schedule (`PeriodStateChanged` in `ControlAppt.Reads.cs`), the log-on window |

**Tests:** the file of another Windows user, practice, version, and a damaged one are refused and thrown away; what is not to be kept is not in the unpacked file (by the names of its fields, a list that a test holds); the end of the second day; another user signs in; a copy that is older than the last answer is
never written over a newer one; no name in the log; the window at 100% and 150%.

## 9. Open

| | Question | Proposed |
|---|---|---|
| 1 | Encrypted for the Windows user, not for the whole computer? Where several people share one Windows sign-in, the copy is that of whoever signed in to Open PMS last | Yes |
| 2 | May the copy be printed? The paper has phone numbers and medical alerts | Yes, with a line in the audit trail |
