# Port note: FB-2d-2, Commlog, Insurance Plan and Edit Patient beside the program

Step FB-2d-2 of package FB-2d. Design: [fb2d-windows-beside-the-program.md](../specs/fb2d-windows-beside-the-program.md) (sections 3, 4, 5,
7 and 8), approved by the owner on 2026-12-02. It builds on FB-2d-1's registry of windows beside the program
([port note FB-2d-1](FB-2d-1.md)): one window per record, the question before a patient change, log off or close.

## What changed

- **Commlog** (`FrmCommItem`, one of the program's WPF windows): one window per commlog, and each new commlog gets its own window (a new
  record has no key yet: `PatientWindows.GetRecordNumForNew` gives it a number of its own), so several new commlogs can be open at once.
  Its autosave timer and signature box work as before. `FrmCommItem.BesideProgram.cs`: unsaved edits are the fields as shown against what
  they showed after Load, a changed signature, or a new commlog already autosaved (closing it without Save deletes it, as Cancel did);
  **Yes** is the Save button with its checks; **No** is the window's own close.
- **Insurance Plan** (`FormInsPlan`): one window per patient plan. **The save-time check** (section 8): the window keeps the plan's edit
  stamp (`SecDateTEdit`, set by the database on every change) as it opened, and again when another plan is picked from the list; Save
  first reads the stamp again and, when it moved, refuses with the reason ("changed in another window or on another computer after this
  window opened ... open the plan again") and writes nothing (`OpenPmsDental/Logic/InsPlanEditCheck.cs`). This holds for the blocking
  window too (the Insurance Plans list, another computer). After a save beside the program, the patient's plans are read again and a
  conflicting order (two plans with the same ordinal) is fixed as the blocking caller did; Family and Account refresh.
- **Edit Patient** (`FormPatientEdit`): one window per patient. After a save, the main window's title and patient button refresh, and the
  module showing the patient, but only while the main window is still on that patient (a Yes to "Save changes ... before switching
  patients?" saves it on the way to another patient).
- **Unsaved edits of the two large windows** (`OpenPmsDental/Logic/UnsavedEditWatch.cs`): Insurance Plan and Edit Patient hold dozens of
  fields and edit lists in memory through other windows, so instead of comparing every field the watch notes the user's first edit after
  the window was shown: typing, a check box or option, a choice in a list, or a button or grid that opens another window. Buttons that
  change nothing (Save, History, Audit, Label; Show Map, View SS#, View Birthdate) are ignored. Erring to "changed" only asks a question
  that was not needed; it never closes a window with edits.
- **Windows written to be blocking** end by setting `DialogResult`, which closes only a blocking window. `PatientWindowOfForm.Show` with
  `isClosedOnDialogResult` closes them once they set it and are no longer busy (no message or window of theirs open over them); a closing
  the window cancels leaves it open, as before.
- **WPF windows** beside the program: `PatientWindowOfFrm` (the adapter for a Frm, as `PatientWindowOfForm` is for a WinForms window);
  `FrmODBase` gained `TextSuffix` (the patient's name stays after the title whatever the window sets its title to, as Commlog's autosave
  does) and `BringForward`.

## Callers

Changed (nothing waits for the result):

- Family module: double-click on the patient's information and on a family member (Edit Patient); double-click on a plan (Insurance Plan).
- Account module: double-click on a commlog; double-click on the patient's information (Edit Patient).
- Chart module: double-click on a commlog's row in Progress Notes; the patient's information (Edit Patient); the eCW-only Commlog button.
- The main toolbar's **Commlog** button (a new commlog).

Unchanged, still blocking (inside another blocking window, or the caller uses the result to go on): adding a family member; adding a plan
or coverage for the family; opening the plan a pending insurance was converted to; the Insurance Plans list, Plans for Family, the
insurance verification list, the merge and move tools; Edit Appointment, the Recall List, automation and the appointment tools opening a
commlog; Edit Patient from the main window's own new-patient path and from the EHR window. Each module still blocks when it has no
registry (a test).

## Tests

FB2Tests (database tests on the scratch database, `Fb2Db`):

- `FB2d2WiringTests` (from the source): the callers above, the counts of the blocking ones, and that Save checks the plan's stamp before it
  writes anything.
- `UnsavedEditWatchTests`: what Load filled is not an edit; an ignored button is not; a check box in a panel, typing and another button
  are; each new record gets its own window number.
- `FB2d2WindowTests`: `InsPlanEditCheck` refuses only a plan whose stamp moved (not one unchanged, removed, or without a stamp). Each window
  opened beside the program, shown briefly: Commlog (two new commlogs, two windows; the title names the patient; nothing unsaved until a
  note is typed; Yes saves it, No discards the other); Edit Patient (one window per patient; an edit asks; Yes saves); Insurance Plan (an
  edit asks; No saves nothing; the window's own Save closes it beside the program).

## Pictures

None of the three windows changes its layout; the only visible difference is the patient's name after the title. No gallery (design,
section 7).
