# Port note: FB-2d-3, Edit Procedure, Edit Appointment and Payment beside the program

Step FB-2d-3 of package FB-2d. Design: [fb2d-windows-beside-the-program.md](../specs/fb2d-windows-beside-the-program.md) (sections 3, 4, 5,
7 and 8), approved by the owner on 2026-12-02. It builds on the registry and adapters of [FB-2d-1](FB-2d-1.md) and [FB-2d-2](FB-2d-2.md).

## What changed

- **Edit Procedure** (`FormProcEdit`): one window per procedure. A note saved meanwhile by someone else, or typed in the chart note's row
  (FB-2a), goes through the Procedure Note Merge window as before. Saving refreshes the module it was opened from (Chart, Treatment Plan,
  Account); the Treatment Plan selects the plan and the procedure's row again, as after the blocking window. In the Chart, the plug-in hooks
  around the window run before it opens and after it closes.
- **Edit Appointment** (`FormApptEdit`): one window per appointment. **The save-time check** (section 8): the window keeps the time,
  operatory and status the appointment had in the database when it opened, and again after each of its own saves; Save first reads them
  again and, when another person or the schedule moved it, broke it or changed its operatory meanwhile, refuses with the reason. Beside the
  program the window offers to open the appointment again with its current values (Yes closes it without keeping its changes and opens a
  fresh one); the blocking window says to close and open it again (`OpenPmsDental/Logic/ApptEditCheck.cs`). Other fields changed elsewhere
  (a note, a colour) are not a move and do not refuse. After a save beside the Appointments module, the checks the blocking caller made run
  (a blockout of the wrong type sends it to the pinboard; one too long is shortened), then the schedule and the pinboard refresh. Its own
  title already names the patient, the date and the operatory, so the patient is not added again.
- **Payment** (`FormPayment`): one window per payment, only from the Account module's **Payment** button and a payment's double-click (the
  account grid, the service-date view, the unearned splits). A new payment is inserted first, as before, and deleted when closed without
  saving. A card already charged in the window counts as unsaved: closing it without Save asks to void the charge, as before.
- Unsaved edits of the three windows: the watch of FB-2d-2 (`UnsavedEditWatch`). Yes is each window's Save with every check; No is its own
  close.

- **What follows the closing** (`BesideProgramWindows.RunAtClosing`, for all nine windows): the module or list behind the window is read
  again in the window's FormClosed. When that gets no answer, or is refused, the window goes all the same, and the failure is said right
  after. Before, the exception kept the window open for good: a saved lab case looked unsaved, and the X on it deleted it. During the
  program's own log-off the failure goes to the log alone.

## Callers

Changed (nothing waits for the result): the Account module's procedure and payment rows (account grid and service-date view), its unearned
splits and its Payment button for a plain payment; the Chart's Progress Notes rows for a procedure and an appointment, and its planned
appointments; the Treatment Plan's procedure rows; the Appointments module's double-click on an appointment.

Unchanged, still blocking: a prepayment, an income transfer and a Transworld payment (the module goes on with the result); a new procedure
(the Chart's procedure buttons and quick buttons, sales tax, the Account's new procedure); making an appointment and scheduling a planned
one; Edit Appointment in the Chart when eCW is on (its Complete button closes the program); Edit Claim, claim payments, income transfers and
the online payment tools (they act on the result); every caller inside another blocking window.

## Tests

FB2Tests: `FB2d3WiringTests` (the callers above from the source, and that Save checks the appointment's place before writing anything) and
`FB2d3WindowTests` on the scratch database: `ApptEditCheck` refuses an appointment dragged to another time, moved to another operatory or
broken since opening, and not one unchanged, with another field changed, deleted, or new; Edit Procedure beside the program (one window per
procedure, an edit asks, Yes saves the note); Edit Appointment and Payment beside the program (their titles name the patient, nothing is
unsaved until the user edits, No closes, an existing payment stays). `PatientWindowsWiringTests` counts the Chart's nine windows.

## Pictures

None of the three windows changes its layout; Edit Procedure and Payment show the patient's name after their title. No gallery (design,
section 7).
