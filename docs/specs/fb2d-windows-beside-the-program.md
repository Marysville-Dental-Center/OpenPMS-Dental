# Windows beside the program (FB-2d)

Package **FB-2d**, part of the staff requests of package FB-2. **Date:** 2026-12-02. **Status:** approved; built ([port note FB-2d-1](../port-notes/FB-2d-1.md), [port note FB-2d-2](../port-notes/FB-2d-2.md), [port note FB-2d-3](../port-notes/FB-2d-3.md)). The owner's
decision behind it (2026-12-02, [owner-questions.md](../decisions/owner-questions.md)): staff requests may replace Open Dental's behaviour,
with a design and approval.

The owner asked, after approving Edit Claim in its own window ([fb2-chart-notes-and-claims.md](fb2-chart-notes-and-claims.md), 4.3):
"can you apply what you did here 'Edit Claim in its own window' to other windows that open. such as perio chart." As cards, the owner chose
all nine windows offered, a window closed (asking to save) when the main window changes patient, and the taskbar as the way to find them.

## Contents

- [1. In short](#1-in-short)
- [2. Today](#2-today)
- [3. The windows](#3-the-windows)
- [4. How a window beside the program behaves](#4-how-a-window-beside-the-program-behaves)
- [5. Which callers change](#5-which-callers-change)
- [6. Where it lives](#6-where-it-lives)
- [7. Code structure and tests](#7-code-structure-and-tests)
- [8. Risks](#8-risks)
- [9. Steps](#9-steps)
- [10. Questions for the owner](#10-questions-for-the-owner)

## 1. In short

- Nine windows that staff work in for a while open **beside the program** instead of blocking it: Perio Chart, Lab Case, Anesthetic
  Record, Commlog, Insurance Plan, Edit Patient, Edit Procedure, Edit Appointment and Payment. Staff can click back into Open PMS, look
  at another module or patient record, and return to the window.
- Each is an ordinary window (minimise, maximise, close, its own taskbar button) titled with its patient, as Open Dental 25.3 made the
  Ortho Chart and as the approved Edit Claim design does.
- **One window per record:** opening a record that already has a window brings that window forward.
- **A change of patient in the main window closes the other patient's windows,** asking first to save unsaved edits (owner, 2026-12-02:
  "Closes, asks to save"). So a window open beside the program always belongs to the patient on screen. Edit Claim and the Ortho Chart
  follow the same rule (section 10).
- Short pick, confirm and print dialogs stay as they are. Windows opened from inside another blocking window stay blocking.
- No data changes: the windows read and write exactly as today.

## 2. Today

- Each of the nine opens with `ShowDialog()`, which in WinForms disables every other window of the program until it closes.
- **Already beside the program:** the Ortho Chart (Open Dental 25.3, `FormOrthoChart.ShowNonModal`, [features-25.3.md](features-25.3.md),
  `v25_3-chart-orthochart-nonmodal`), Exam Sheets, the Waiting Room (25.2), the interactive reports, the task attachment windows (26.1).
  FB-2a adds Edit Claim (approved 2026-12-02).
- Where the nine are opened (the `new` sites in the program, at the time of writing):

| Window | Class | Opened at | From |
|---|---|---|---|
| Perio Chart | `FormPerio` | 1 place | Chart toolbar |
| Lab Case | `FormLabCaseEdit` | 6 places | Chart toolbar, Treatment Plan, the Lab Cases list, Lab Case Select |
| Anesthetic Record | `FormAnestheticRecord` | 1 place | Chart toolbar |
| Commlog | `FrmCommItem` | 12 places | Main toolbar, Account, Chart, Edit Appointment, Recall List, automation, commlog history |
| Insurance Plan | `FormInsPlan` | 10 places | Family module, the insurance plan lists, verification list, merge and move tools |
| Edit Patient | `FormPatientEdit` | 8 places | Family, Account, Chart, main window, EHR, screening |
| Edit Procedure | `FormProcEdit` | 13 places | Chart, Account (and its service date view and sales tax), Treatment Plan, Edit Appointment |
| Edit Appointment | `FormApptEdit` | 19 places | Appointments module, Chart, the appointment lists (ASAP, confirmations, other appointments), dashboard |
| Payment | `FormPayment` | 19 places | Account module, Edit Claim, claim payments, online and CareCredit payments, income transfers |

## 3. The windows

What each window needs beyond section 4, from its own code:

- **Perio Chart.** One window per patient. It has no OK or Cancel: it saves the current exam when another exam is chosen and when it
  closes (`FormPerio_Closing`, "It just always saves"), so a patient change closes it with a save and no question. The voice and keyboard
  entry keep working in the window. Closing refreshes the Chart module (the perio status on the tooth chart). It also opens full screen
  with a larger chart (section 3.1).

### 3.1 Perio Chart: full screen, larger text

The owner, 2026-12-02: "the periochart window is too small, hard to see. make the text bigger and the window full screen."

**Today.** `FormPerio` is 1239 x 747 at 100%; its chart (`ContrPerio`) is a fixed 608 x 685, set in the designer: 11-pixel site cells
(`_widthTooth` 33 for three sites), 15-pixel probing rows, 12-pixel short rows (`ContrPerio.OnResize`), labels in Microsoft Sans Serif 8.25
point and the probing numbers in a 7-point font. Maximising the window does not make the chart larger. The program's Zoom setting enlarges
every window on the computer, not this one alone.

**The change.**

- **Full screen.** Perio Chart opens maximised on the monitor of the main window, every time. Restoring it gives back today's size and
  place; maximise is the default, not a lock.
- **The chart fills the window, wider squares and bigger numbers** (owner, 2026-12-02: "I want the the squares where numbers are entered
  in the perio chart to be winder and the font bigger"). `ContrPerio` gets two fit factors, never below 1:
  - **height:** the window's client height less the margins, over the chart's height at today's scale. Row heights (`_heightProb`,
    `_heightShort`, `_heightTooth`) and the label column grow by it: about 1.4 on a 1920 x 1080 screen;
  - **width:** the room between the left and right panels, less the label column, over the 48 sites. The site width (`_widthTooth`,
    three sites per tooth) grows by it: about 2.1 on a 1920 x 1080 screen, each square about 23 pixels wide instead of 11.
  - **Fonts:** the row labels and tooth numbers grow with the height factor (8.25 point becomes about 11.5). The numbers typed in the
    squares are sized to the taller row, about three quarters of its height: about 13 point instead of 7.
  Resizing the window or moving it to another monitor recomputes both factors; more room gives larger squares and type.
- **Everything else stays:** the exam list, notes and buttons on the left and the number pad, colours and settings on the right keep
  their size and place. Clicking a cell, the keyboard, the number pad and voice entry work on the larger cells, as the hit test uses the
  same position arrays (`FillPosArrays`) that are computed from the scaled sizes.
- **Printing and Save to Images are unchanged:** the printout keeps its page size (`butPrint_Click` sets the chart's size and font for
  the page and puts them back); Save to Images keeps today's picture size, drawn at factor 1, which the step checks against today's output.
- **No setting.** The window always fits the chart to the screen; nothing for an office to tune.

**Tests and gallery.** The fit factors are a small function (`PerioChartFit`, no window): a 1920 x 1080 and a 2560 x 1440 screen at
100% and 150%, a window smaller than today's (factors 1), the margins, and the number font against the row height. `ContrPerio`'s hit
test at factors 1.4 by 2.1 lands on the same site as at 1.
The gallery shows the window maximised at 100% and 150%, and restored. The existing perio suites and the print path test
(`PerioChart_Print`) run unchanged.

**Approved by the owner, 2026-12-02:** "approve perio chart design". The side panels keep their normal size. **Built** in FB-2d-1 part B
([port note](../port-notes/FB-2d-1.md#part-b)); a few spare pixels (factor under 1.05) leave the chart at today's size.

**Mock.** A wireframe (the window cannot be pictured off screen without running the program), at 1920 x 1080, with fictional exams:

![Perio Chart today](fb2-mocks/fb2d-perio-chart-before.png)

![Perio Chart full screen with a larger chart, mock: not built](fb2-mocks/fb2d-perio-chart-full-screen-after.png)
- **Lab Case.** One window per lab case; a new lab case gets its own. Saving refreshes the Chart and Treatment Plan modules.
- **Anesthetic Record.** Found while building FB-2d-1: the program has no such window. Open Dental's Chart handler for it is a
  commented-out stub and no toolbar button calls it, so there is nothing to open beside the program ([port note](../port-notes/FB-2d-1.md)).
- **Commlog.** One window per commlog; several new commlogs may be open. Saving refreshes the module that shows commlogs (Account, Chart,
  Family). The commlog's own timer and signature box work as today.
- **Insurance Plan.** One window per patient plan (`PatPlan`) or plan. Saving refreshes Family and Account (the estimates change). A
  plan edited in two places (this window and the Insurance Plans list) is refused on save when it changed since the window opened, with
  the reason (section 8).
- **Edit Patient.** One window per patient. Saving refreshes the main window's title and patient button and every module showing the
  patient.
- **Edit Procedure.** One window per procedure. The chart note typed in its row (FB-2a) and this window can edit the same note: the
  Procedure Note Merge window (25.4) already handles a note saved by someone else since the window opened, so it handles this too. Saving
  refreshes the Chart, Treatment Plan and Account modules as today.
- **Edit Appointment.** One window per appointment. While it is open, the appointment can still be dragged on the schedule; on save, a
  time, operatory or status changed since the window opened is refused with the reason, and the window offers to reload (section 8).
  Saving refreshes the Appointments module and the pinboard.
- **Payment.** One window per payment. Only the Account module's Payment button and the payment's double-click open it beside the program;
  saving refreshes the Account module. Edit Claim, claim payments, income transfers and the online payment tools act on the result, so they
  keep it blocking (section 5).

### 3.2 Edit Claim: one person at a time

The owner, 2026-12-03: "do not allow another person to edit claim, while someone is already editing claim." Edit Claim moves onto
`PatientWindows` in FB-2d-1 and stays open longer than before, so two people (or one person at two computers) could change the same claim.
Today nothing stops it: the last save wins. **Status: approved by the owner, 2026-12-03** (the four answers below); built in FB-2d-1
part C ([port note](../port-notes/FB-2d-1.md)), with the band in the bottom row.

**The lock.**

- Opening Edit Claim, from any caller (beside the program or blocking), takes the claim's **edit lock**: who (the user), where (the
  computer's name) and since when. Closing the window by any path (OK, Cancel, the close box, a patient change, log off, closing the
  program) gives it back.
- **Anyone else** who opens the claim meanwhile, including the same user at another computer, gets Edit Claim **read-only**: every field,
  the procedure list and the payment buttons are disabled, and a band across the top says *"Being edited by Dana Devlin on FRONT-2 since
  10:42. You can look; editing waits until it is closed."* They can read, print and preview; nothing that writes.
- **When the lock is given back,** the read-only window's band changes to *"Dana Devlin closed the claim."* with **Edit now**, which
  reloads the claim and takes the lock. It never takes it by itself (two waiting people would race).
- **One computer** holds at most one lock per claim: the registry already brings an open claim's window forward (4.3, "one window per
  claim").

**A computer that stops without closing the window** (power loss, crash, the program killed) cannot give the lock back. While Edit Claim is
open its computer marks the lock "still here" every minute; a lock not marked for **5 minutes** counts as free. The 5 minutes is a setting
(Setup > Preferences, Account > Claim Receive), as the common rules ask for behaviour values.
The times are the database server's clock, so the workstations' clocks do not matter.

**Releasing by hand.** A user with **Security Admin** sees **Release** on the read-only band: it frees the lock at once (the security log
records who released whose lock). The holder's window learns it at its next minute and turns read-only, with its typed but unsaved
payments kept on screen to copy, not saved.

**What the lock does not cover.** Other places that write a claim without Edit Claim (the claim payment batch, the 835 windows, Send
Claims' status changes, the claim's procedures changed in the Chart or Account) are not blocked by it. Edit Claim's save-time check of
4.3 ("Another workstation": the claim's and its procedures' `SecDateTEdit`) still catches those.

**Data.** A fork-only table, **`forkrecordlock`** (ForkRecordLockNum, RecordType, RecordNum, UserNum, ComputerName, DateTimeTaken,
DateTimeSeen), one row per locked record, a unique key on (RecordType, RecordNum) so taking a lock is one insert that either succeeds or
finds the holder. RecordType is `Claim` for now, so the same table serves a later lock without a schema change. A fork migration step
(`.sql`) adds it, level 2026120301 (`db/migrations/2026120301_record_locks.sql`); `db/init/new-database.sql` is regenerated. No Open
Dental table changes.

**The API path.** The lock is new data, and CLAUDE.md asks new features to read and write through the OpenPMS API. Edit Claim itself
reads and writes the database directly (section 5 of [fb2-chart-notes-and-claims.md](fb2-chart-notes-and-claims.md)), and the API is
optional for an office, while a lock that only works with the API would protect only some offices. The design keeps the lock beside Edit
Claim on the database (question 4 below).

**Tests.** `ClaimEditLocks` (business layer): taking, refusing with the holder, giving back, the stale lock after the setting's minutes,
the release by hand and its log entry, against the scratch database with two simulated computers. The read-only window: every writing
control disabled (a test walks the controls). Gallery: Edit Claim read-only with the band, and with **Edit now**, at 100% and 150%.

**Questions for the owner (3.2).**

1. **The second person:** Edit Claim read-only with the band (recommended), or refused with a message and not opened?
2. **A stopped computer's lock:** free after 5 minutes without its "still here" (recommended, a setting), or only released by hand?
3. **Release by hand:** users with Security Admin (recommended, logged), or nobody?
4. **Where the lock is kept:** the program's database, beside Edit Claim (recommended), or the OpenPMS API (only offices running it)?

**Answered (owner, 2026-12-03, as cards):** read-only with the band ("Read-only (Recommended)"); free after 5 minutes, a setting ("Free
after 5 min (Recommended)"); Security Admin releases, logged ("Security Admin (Recommended)"); kept in the program's database
("Program's database (Recommended)").

## 4. How a window beside the program behaves

The rules of Open Dental's 25.3 Ortho Chart and of FB-2a's Edit Claim, made one shared behaviour:

1. **Ordinary window.** Not modal; sizable; minimise, maximise, close; in the taskbar and not owned by the main window (an owned window
   stays above its owner and would cover it). Opens where the window opened last on this computer, else centred on the main window.
2. **Title:** the window's own title, a dash and the patient's name, as Edit Claim's ("Perio Chart - Sampleton, Alex").
3. **One window per record.** Opening it again brings the open window forward (restored when minimised).
4. **Saving** is the window's own OK or Save, as today, with every check it makes today. After a save, the modules that show the
   patient refresh (section 3).
5. **Patient change in the main window.** Every open window of another patient closes. A window with unsaved edits asks first:
   "Save changes to *window* for *patient* before switching patients?" **Yes** saves and closes (a refused save keeps the window open and
   cancels the switch), **No** closes without saving, **Cancel** keeps the window and the main window stays on its patient. Windows
   without unsaved edits close silently. The switch happens after the last answer.
6. **Log off, switching user, closing the program:** every window closes, asking as in 5; Cancel stops the log off or close.
7. **Patient merged, deleted or archived** while a window is open: it closes with a message, as the Ortho Chart does.
8. **Dialogs inside the window** (a code picker, a message) stay blocking, as WinForms blocks the whole program while one is open; they
   are short.
9. **Finding them:** each window's taskbar button (owner, 2026-12-02: "Taskbar only"). Nothing new in the main window.

## 5. Which callers change

A window opens beside the program only from places where nothing waits for its result:

- **Changed:** the module toolbars and grids, the main toolbar and the lists that show the record (for example the Chart's Perio button,
  the Account module's Payment button and payment double-click, the Appointments module's double-click, the Family module's plan and
  patient grids, the commlog grids).
- **Unchanged, still blocking:** every caller inside another blocking window (Edit Appointment opening a commlog or a procedure, Edit Claim
  opening a payment), and every caller that uses the window's result to continue (new-record flows that read the saved number, claim and
  income-transfer payments, the merge and move tools, automation). The design lists each caller in its step's port note with the reason.

## 6. Where it lives

Following [ui-organization.md](ui-organization.md): no new element and no new entry point (U5); the windows keep their names, buttons and
menus (U7); they are standalone windows, opened only by the user (U10). The change to Open Dental's own windows is made because staff
asked (CLAUDE.md, UI, 2026-12-02). No setting: this is how the windows behave, not a value an office tunes.

## 7. Code structure and tests

- **`PatientWindows`** (`OpenPmsDental/Logic`, new, `#nullable enable`): the registry of open windows (kind, record, patient), "bring
  forward or open", the patient-change sequence of 4.5 (which windows to close, which to ask, the answer to the switch), log off and close.
  One instance owned by the main window, passed to the callers; no static mutable state. FB-2a's `ClaimEditWindows` becomes one kind in
  it, and the Ortho Chart's own registry moves into it.
- **The main window** asks `PatientWindows` before it changes `PatNumCur` (the select-patient paths go through one method that can be
  cancelled) and before log off and close.
- **Each window** gets a small interface (`IPatientWindow`: its patient, its record, `HasUnsavedChanges`, `TrySave`) and the save-time
  check of section 8 where it needs one.
- **Tests,** a new assembly **FB2dTests**: the registry and the patient-change sequence without a window or database (`[assembly:
  Parallelize]` for those, in their own assembly if the database tests need `DoNotParallelize`): one window per record; the Yes, No and
  Cancel paths; a refused save cancelling the switch; log off. Wiring checks from the source (as `CameraSessionWiringTests`): each changed
  caller uses `PatientWindows`, each unchanged caller still blocks. Database tests for the save-time checks of Insurance Plan and Edit
  Appointment. The existing suites of each window's area run too, and `-Mode Full` at the gate.
- **Galleries:** none of the windows changes its layout; the title change is checked in each window's existing gallery, and the patient-
  change question gets a gallery picture at 100% and 150%.

## 8. Risks

| Risk | How the design handles it |
|---|---|
| Charting or paying on the wrong patient | A window lives only while its patient is the main window's patient (4.5); its title names the patient. |
| A record edited in two windows at once | One window per record (4.3). Edits in other places (the schedule, the plan list, another workstation) are caught on save: Edit Appointment compares the appointment's time stamp (`DateTStamp`) and Insurance Plan the plan's (`SecDateTEdit`) with the values at opening, refusing with the reason and offering to reload; Edit Procedure's note goes through the Procedure Note Merge window. |
| A module showing old data after a save in a window | Each window refreshes the modules that show its patient (section 3). |
| A caller that waited for the result now continues at once | Only callers that wait for nothing change (section 5); a wiring test lists them. |
| Edit locks held by a forgotten window (the Ortho Chart's per-patient lock) | Windows close on a patient change and on log off; the Ortho Chart's lock is released on every close, as in 25.3. |
| Plug-in hooks | Unchanged: the windows keep their `Plugins.HookAddCode` calls. |

## 9. Steps

Each step: its port note in [docs/port-notes/](../port-notes/) linking this design, its tests, a full build and the suites passing, a
how-to guide update where staff see a difference.

1. **FB-2d-1:** `PatientWindows`, the main window's patient-change question; Perio Chart (with 3.1, full screen and the larger chart),
   Lab Case and Anesthetic Record; Edit Claim and the Ortho Chart moved onto `PatientWindows`.
2. **FB-2d-2:** Commlog, Insurance Plan, Edit Patient. Built ([port note](../port-notes/FB-2d-2.md)).
3. **FB-2d-3:** Edit Procedure, Edit Appointment, Payment, with the save-time checks. Built ([port note](../port-notes/FB-2d-3.md)).

A how-to guide, "Work in a window beside the program", in [how-to](../how-to/README.md), with screenshots on synthetic data: written,
[work in a window beside the program](../how-to/work-in-a-window-beside-the-program.md).

## 10. Questions for the owner

**Answered (owner, 2026-12-02, as cards):** all nine windows ("Chart: Perio, Lab Case, Anesthetic Record", "Commlog", "Insurance Plan,
Edit Patient", "Edit Procedure, Edit Appt, Payment"); a window closes when the main window changes patient, asking to save ("Closes, asks
to save"); found from the taskbar ("Taskbar only (Recommended)").

**Also answered (owner, 2026-12-02, as cards):**

1. **Edit Claim and the Ortho Chart on a patient change** follow the same rule as the nine: they close, asking to save ("Yes, same rule
   (Recommended)"). This changes the approved Edit Claim design (FB-2a, 4.3) and Open Dental's 25.3 Ortho Chart, which kept their patient;
   it is a change to Open Dental's behaviour under the owner's rule of 2026-12-02.
2. **More windows later:** a window is added when staff ask, by the rule of section 5, with the owner's approval each time ("When staff
   ask (Recommended)").
