# Schedule copy: the day's schedule while the OpenPMS API is away

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Status: **in version 1.0**, with the reading of the schedule through the API ([READS-S2](../port-notes/READS-S2.md)). What was decided (owner, 2026-12-27, "Schedule copy"): when the API is away, each computer has a locked copy, for
reading only, of the schedule of today and the next working day, with phone numbers and medical alerts. It is the first row of [api-reads.md, section 6](api-reads.md#6-when-the-api-is-away); where the two differ, this document holds. For staff: [the schedule while the server does not answer](../how-to/schedule-copy.md).

## 1. What is kept

Two days: today, and the next day on which the practice is open. That is the first day after today with an appointment or with hours of a provider that is no holiday of the practice, at most 14 days ahead; a closed day between is left out. A practice with nothing in those 14 days has a copy of one day.

| For each appointment | Not kept |
|---|---|
| time and length, operatory, provider and hygienist, status and confirmation | Social Security number, address, e-mail |
| patient: name, number, phone numbers; the birth date only when a view of the practice's schedule shows it, and for a user who may see birth dates | insurance, amounts, balances |
| procedures, the appointment's note | the chart, X-rays, forms |
| medical: active allergies with their reactions, active problems, of a problem under "Other" the note that says which, the urgent medical note, premedication | patient notes beyond that |

- **As the user may see it.** The copy is the API's answer for the user who is signed in. For a user from whom birth dates are masked (`PatientDOBView`, or the practice's setting "Mask patient date of birth") it has none: not in the window, not in the file, not on paper. When that changes while they are signed in, the copy is made new at once.
- **Every operatory that they may see,** whatever view and clinic is on the screen. The question says so with the view "none" (`ApptViewNum` 0: every operatory that is not hidden); without a view or operatories the API would answer with no appointments. For a user who is limited to clinics it names the operatories of
  their clinics, those of no clinic and those in a view of either, 500 in a question at most, and nothing of another operatory is kept. Operatories that the answer names as not shown to the user (`OperatoriesNotShown`) stand in
  one line under the list: "Not shown to you: Room 3".
- **One operation.** `getAppointmentPeriod` answers all of this, the allergies and problems in its part `MedicalAlerts`. Reading for the copy is asked by the program itself (`Openpms-Background`), and is no opening of a patient's record.

**What the list says of allergies and problems.** Nothing may be read as "no allergies" that does not mean it. For each of the two lists:

| The API says | The copy says |
|---|---|
| Listed | the entries, an allergy with its reaction, a problem under "Other" with its note: on the screen always, on paper only when it is exactly what the patient wrote (`IsPatientsWords`); an entry whose definition is gone: "unknown entry, see the chart" |
| None | "None": the chart says so. An active entry beside it is listed instead |
| NoneActive | "None active": there were some, all resolved or inactive |
| NotEntered | "Not entered": nobody ever entered anything |
| not shown to this user (neither the Chart nor the Family Module) | "Allergies and problems: not shown to you" |
| a word that this version does not know | "see the chart" |

An API that does not have the part yet is asked without it. Then the copy says "Problem or allergy on file" where the schedule's mark is set, nothing for everybody else, and under the list: "This copy does not name allergies and problems. An empty field under Medical does not mean that there are none: ask the patient."

## 2. How it is protected

- **Windows encrypts it for the Windows user** (the Data Protection API, scope of the current user), in the program's data folder of that Windows user. Another Windows user of the computer cannot read it, nor can another computer.
- **What that does not do:** a program that runs as the same Windows user can read it, as it can read the screen. Two people who share one Windows sign-in share the file. A practice that does not want that turns the copy off on that computer.
- **Shown only to the user of Open PMS it was made for.** The copy has the user and the practice in it. While the API is away nobody can sign in, so it opens for
  1. the user who is signed in to the program at that moment, when it is theirs;
  2. in the log-on window, the Windows user, when their Windows account was the one linked to that user of Open PMS when the copy was made (the rule by which the program signs somebody in at its start; the domain need not answer later).
- **Everybody else** is shown nothing: no button, and no word that there is a copy.
- **No name and no number in the log,** and none in the file's name.

## 3. When it is written, and when it is thrown away

| | When |
|---|---|
| **Written** | after signing in, in the background, once the first screen is drawn and 20 seconds have passed; then every 15 minutes while the program runs and the API answers; at once when a new day begins. Nothing changed (`304`): only its time is new |
| **Not written** | while the API does not answer: the last copy stays, with its time, and the API is asked again every 2 minutes |
| **Thrown away** | at the end of its last day, at the next start or by the running program, whichever is first; when another user signs in to Open PMS under the same Windows account; when the right to the schedule is taken away; when the setting is turned off; when the file is damaged, or of another practice or another version of its form |

- Written whole or not at all: to a second file first, which then takes the place of the old one. The file is not in backups of the server, as it is on the workstation.
- With two programs open under one Windows account, the one whose user signed in last keeps the file, and an older copy is never written over a newer one.
- Cost: one question for today and the next open day each time. Only the first copy after signing in may take up to three, of 7 days each, when the practice is closed for longer.

## 4. What the screen says

**The schedule, while the program is open.** The days that are on the screen stay ([READS-S2](../port-notes/READS-S2.md#f-built)). When a day that is not on the screen has no answer, the text in its place gets one button:

> The schedule cannot be shown now. The OpenPMS API does not answer.
> Open PMS keeps trying. The schedule shows here by itself as soon as it is there.
> **[Show the Copy of 10:42 AM]**

It is there only when the API is away or not itself (no answer, not ready), never after a refusal, and only when the copy can be opened. A copy of another day has the day in the button.

**The log-on window** has the same button, under "Open PMS cannot reach its server now. This computer has a copy of your schedule, for reading only.", when it opens for signing in, the API or the domain does not answer, and there is a copy for this Windows user (section 2). Otherwise it looks as always. It looks again every 15 seconds. Everything that this needs is asked in the background: with Windows accounts only, the domain's path is the service's to say, and a service that does not say it is away.

**The program's start** asks the API before the log-on window can come. Without an answer its message has three buttons: Retry, the copy's own (as above, by the same rule for whose it is), and Close Open PMS (`StartAgainL`). The copy can be looked at as often as wanted; when the API answers while it is open, the start goes on once it is closed. Nobody is signed in there, so it prints on Windows' default printer.

**The copy is an ordinary window** of its own, "Schedule Copy", with a list and no picture of the schedule: one row for each appointment, by operatory or by time, for one of the days, with Print. The program can be worked in beside it. At the top, in the colors of a warning:

> Copy of Monday, December 28, 10:42 AM. For reading only. What was changed since is not in it. Write down what you change, and enter it when the schedule is back.

When the schedule answers again, the line says "The schedule is back. Enter there what you wrote down." with a button that closes the copy and shows it. The window does not close by itself: somebody may be on the phone with it.

## 5. What cannot be done

Nothing can be moved, confirmed, entered or saved in it, and no patient can be opened from it. It has no search over patients who have no appointment on these two days. It is no backup of the schedule. A computer on which nobody signed in on these days has none.

## 6. Settings

In Preferences > Appointments > General, group "Copy of the Schedule", there in a version that reads the schedule through the API:

| Setting | Default | Kept |
|---|---|---|
| Keep a copy on each computer, to read while the server is away | on | for the practice (`ScheduleCopyOn` in `forksetting`) |
| Minutes between two copies (5 to 240) | 15 | for the practice (`ScheduleCopyMinutes`) |
| Working days after today (1 to 5) | 1 | for the practice (`ScheduleCopyDaysAhead`) |
| Don't keep a copy on this computer for my Windows account | off | on the computer, for the Windows user |

A setting of this computer that cannot be read counts as "no copy on this computer".

## 7. The audit trail

Each use of the copy is written down on the computer, encrypted in the same way, and handed over to the API by `logScheduleCopyUse` (`POST /appointments/LogScheduleCopyUse`, answer `204`): opened or printed, when, the time of the copy, which day, the numbers of its patients and not their names, and the computer's name. The API writes the lines of the audit trail.

- **One use:** openings of the same copy and the same day within 10 minutes are one; each printing is one.
- **Who hands over:** the copy's own user, when they are signed in again. After 7 days anybody who signs in under the same Windows account does (nobody else could decrypt it), with `CopyUserNum`, the user of the copy.
- **Until the API has it.** A record is deleted only by the `204`. It always goes with the same `Idempotency-Key`, so it is written once whatever gets lost on the way. Throwing away the copy never throws away its records. A refusal is told in the log, and the record is sent again 12 hours later.
- **Bounds:** 20 records at a time; a use of more than 500 patients goes as several uses in one call; 5,000 patients in a record; 2,000 records on a computer. What cannot be written down (a full disk) is told in the log with numbers, and the copy is shown nevertheless: somebody waits for it.
- **A record that cannot be read** is told in the log, once, and is set aside beside the others.

## 8. How it is built

| Part | Where |
|---|---|
| What is in the copy, the words of the lists | `OpenPmsDentalBusiness/Api/Appointments/ScheduleCopy.cs` |
| The files: write, read, check, throw away; the uses | `ScheduleCopyStore.cs` |
| When it is written; the next open day; the settings; who may be shown it; `IsPrintAllowed`, the one place for printing | `ScheduleCopyKeeper.cs`, with a clock that tests move |
| The window | `OpenPmsDental/Forms/FormScheduleCopy.cs` |
| The button | `ControlAppt.ScheduleCopy.cs` (under the notice of the schedule), `FormLogOn.ScheduleCopy.cs` |
| The thread | `FormOpenDentalScheduleCopy.cs` |

**Tests:** `ScheduleCopyTests` (the days, midnight, holidays, 14 days with nothing, another user, a file that is damaged or of another practice or version, the names of the fields kept, each word of section 1, the uses), `AppointmentsModuleTests` (the button of the schedule, the list, the log-on window), `ScheduleCopySettingsTests` (the
page of Preferences).

## 9. Decided (owner, 2026-12-28)

The questions said that the copy has names, phone numbers, and the names of allergies and medical problems.

| | Question | Answer |
|---|---|---|
| 1 | Who can open the copy on a computer? | "Only that Windows user": the one it was made for. Where several people share one Windows sign-in, the copy is that of whoever signed in to Open PMS last |
| 2 | May it be printed? | "Yes, and record it": each printing is a line in the audit trail |
