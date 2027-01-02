# READS-SIGNALS: events in place of the refresh signals

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

A refresh signal is a row in `signalod` that says what changed; every program asks for new ones every few seconds. With everything read through the OpenPMS API its events say the same at once, so the program asks for no signal and writes none. Built: it is on where the lists in memory are read through the API (`EventSignals.IsOn`), as they are since version 1.0. What each signal says and which event takes its place: [READS-TASKS, part 2](READS-TASKS.md#part-2-the-signals-without-a-row), and the lists in memory in [READS-L2 and L4](READS-L2-L4.md).

## Where it is

| Part | What it does |
|---|---|
| `Api/EventSignals.cs` | makes the signals that the windows know out of events; one for each sign-in |
| `FormOpenDental.Signals.cs` | gives them to every window that listens (`ProcessSignalODs`), and draws the lights of the messages |
| `Signalods.Insert`, `SetInvalidNoCache` | write nothing while it is on |
| `FormOpenDental.SignalsTick` | tasks and reminders go on with the timer as before. Since 2027-01-01 the way that asked the database for signals is gone from the program (`GetAndProcessSignals`, and the schedule's own question each minute) |

## What a window is told

| Told by | As |
|---|---|
| a list in memory that came anew after its event | the signal of the list (`CacheLists`): the main window's title, menus, module buttons, tool bars, dashboards, message buttons; for `Security` the signed-in user's row |
| `appointment.*` | `Appointment`, with the patient |
| `schedule.*`, `scheduleop.*` | `Schedules` |
| `emailmessage.*` | `EmailMessages`: an open Email Inbox |
| `frontdesk.kiosk.*` | `Kiosk`: the kiosk and Kiosk Manager |
| `sigmessage.*` | the message itself is read (`listSigMessages`), the light goes on or off, its sound is played |

- **What this program saved itself** is drawn by the window that saved it, as before, and not told a second time.
- **A click on a light** acknowledges the messages up to the newest one that this computer has shown. With signals it was the time of the last one.
- **Events lost:** every kind of row is told once, and all messages that are not acknowledged are read, without sounds.

## While the event stream is away

| What | Then |
|---|---|
| "Shutdown Workstations", one program closed | the heartbeat's answer tells it |
| the lights of the messages | asked for once a minute, with the timer of the signals |
| everything else | shows when the stream is back, from where it stopped. Until then the line under the menu bar says that changes of others don't show, with Refresh |

## The main window otherwise

| What | With reading on |
|---|---|
| a patient is chosen: the pop-ups that come up | `listFamilyPopups`, where no module brings them |
| whether the patient is of a clinic that the user may not see | `listAppointments` of the patient, beside the patient |
| another program names a patient by chart number or Social Security number | `listPatients`, `searchPatients`. A deleted chart is no longer found |
| an alert names a payment or a deposit | `getPayment`, `getDeposit`, in the data layer (`Payments.GetPayment`, `Deposits.GetOne`), so for every other window that has only the number too |
| the program's own settings (`ForkSettings.GetValue`, `GetValues`): the CRM's refresh, the user's choices for dictation | nothing: the list in memory, which an event keeps up to date. What this computer saves is in it at once, and a save that another computer was before reads the list again |
| File, User Password | not there once people sign in with Windows accounts only ([api-reads.md](../specs/api-reads.md#86-what-goes), 8.6) |
| Setup, Security Badges | the users come from the list in memory, which is without the numbers of the badges. The box is empty; saved empty, the program asks whether the badge is to be taken away. Whether somebody else has a number the API says when it is saved |
| the program closes | nothing: the end of its session takes it from the list of open copies |

## Corrected on the way

A task or an alert whose patient or appointment is gone says so; going there ended in an error.

## The names of records

In refusals, alerts and texts ("claim #456") what the answer itself names is used first (alerts, runs, refusals, tasks). For the rest of a screen `RecordNameReader` asks once, by `getRecordNames`, up to 500 records.

- A name is shown as it comes, short in a list and whole elsewhere: one that is withheld as "the claim", one that is gone as "a deleted claim". The API leaves names out by the user's rights and clinics, so nothing is hidden here once more.
- Without an answer the numbers stay.
- An image is a `Document` there.

## Tests

`EventSignalsTests` in `tests/OpenPmsApiTests`, without the service and without a database.
