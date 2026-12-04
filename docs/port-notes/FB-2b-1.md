# Port note: FB-2b-1, blockouts moved, resized and edited on the schedule

Step FB-2b-1 of package FB-2b. Design: [fb2-blockouts-and-mounts.md](../specs/fb2-blockouts-and-mounts.md) (sections 3, 6, 7 and 8),
approved by the owner on 2026-12-02 with mocks 1 and 3; no "Move blockout?" question (owner, 2026-12-02: "just drag and drop is fine").
Staff request: "On the schedule, allow drag and drop of the Block outs (like that you can do with the appointment blocks). Allow to edit
Blockout by double clicking it."

## What changed

- **Drag to move.** In the Appointments module, a blockout pressed where no appointment covers it and moved 3 pixels follows the pointer
  as a half-transparent copy (its type and new times on it), snapped to the view's increment; the original stays outlined until the drop.
  It keeps its length. In week view it can change day. A blockout in several operatories moves its time in all of them; dropped in another
  operatory, only the operatory it was grabbed in moves there.
- **Resize** from the bottom edge (the up-down pointer, the band an appointment has, scaled with the screen): the stop time changes, never
  shorter than one increment.
- **While dragging**, a drop that would be refused shows the not-allowed pointer: an operatory the blockout already covers, one in another
  clinic, past midnight (no copy is drawn), or over another blockout showing on the schedule (the copy is drawn hatched), unless Replace
  Existing Blockout is on and the type blocks scheduling.
- **The drop**, in the design's order: nothing when it lands where it was; Blockout Edit, or Blockouts Flagged for an NS or DC type
  ("not authorized" otherwise); the refusals above, with their reason; **changed on another computer** (the row read again by its key: gone,
  or its stamp, place, type or operatories differ) refuses and refreshes the schedule; other blockouts overlapping in the database are
  refused ("Blockouts not allowed to overlap."), or replaced after the same question Paste asks when Replace Existing Blockout is on and the
  type blocks scheduling (each replaced blockout's delete permission needed and its delete audited); then one question when a blockout that
  blocks scheduling would newly cover appointments, or appointments of a type that belongs in this blockout type would be left outside it,
  with their count and times and no patient names. Then it is saved (`Schedules.Update`), workstations showing the old or the new place are
  signalled, and one audit entry names both places: "Blockout of type Lunch moved from 2032-05-04 12:00-13:00, operatory OP 2, to
  2032-05-05 12:30-13:30, operatory OP 3" ("resized" for a resize), under the permission that covered it.
- **Double-click to edit.** On a blockout's label band (its top increment, where its type is written) the pointer is a hand and a
  double-click opens Edit Blockout, as its right-click item does; on a blockout that blocks scheduling, anywhere on it (today that
  double-click only refused). Lower in an ordinary blockout a double-click still books an appointment there; on an appointment that sits on a
  blockout it opens the appointment.
- Web Sched ASAP blockouts are not dragged. Edit Blockout is unchanged. No schema change, no new permission, no new preference.

## Code

- `OpenPmsDentalBusiness/Data Interface/BlockoutMove.cs` (new): `Plan` (pure: snapping, length kept, the grabbed operatory replaced, the
  refusals), `CheckFresh`, `GetZone` and `GetHeightBottomBand` (the hit test's zones, pure), the appointment question and the audit text
  (pure), `GetFromDb`, `GetAppointmentQuestion` and `Apply` over the existing `Schedules`, `Appointments`, `Signalods` and `SecurityLogs`.
- `OpenPmsDental/UI/Appt/ControlApptPanel.Blockouts.cs` (new): the rectangle shared with `DrawBlockouts`, the hit test, the pointer, the
  grab, the drag, the ghost and the events `BlockoutDropped` and `BlockoutDoubleClicked`. `ControlApptPanel.cs` calls them from its mouse
  handlers (an appointment is always tested first), its paint and `DrawBlockouts`.
- `OpenPmsDental/Main Modules/ControlAppt.Blockouts.cs` (new): the module's handlers, wired in the constructor.

## Tests

M2APPTTests: `BlockoutMoveTests` (snapping at 5, 10 and 15 minutes, length kept, same place unchanged, past midnight, week view's day,
several operatories, resize to one increment and not below, the fresh check, the zones and the bottom band at 100% and 150%, appointments
newly covered and left outside, the question and the audit text), `M2ApptDbTests.BlockoutMove` on the scratch database (the row and its
operatories saved, the audit entry under Blockout Edit and Blockouts Flagged, a signal for both operatories, changed or deleted elsewhere,
the overlap read from the database, appointments under a blocking blockout) and `BlockoutDragWiringTests` (the panel's hooks, the module's
order of checks, no move question).

## Gallery (G-FB2B-BLOCKOUTS)

`BlockoutGallery` in UiRefreshTests (`OPMS_FB2B_BLOCKOUT_GALLERY` names a folder) draws the Appointments module on DocScreenshots'
fictional practice with two blockout types (Lunch in three operatories, a Staff meeting that blocks scheduling), at 100% and 150%, before
and after: `fb2b-appt-<state>-<before|after>-<100|150>.png` with the states `day`, `hover-label`, `hover-bottom`, `drag-time`, `drag-op`,
`drag-refused`, `resize`, `resize-overlap` and `week-drag`. The drag runs through the panel's own grab, drag and pointer code; the pointer is
drawn on the picture. A "before" picture is the same moment today: the schedule at rest with the arrow, as a press on a blockout today only
clears the appointment selection. At 150% the panel's point sizes are scaled as a 150% screen draws them (its text and line height).
Audited before the owner saw it: the pointer's place, the 150% size, a refused drop now shown while dragging, the copy's label readable over
the original's. **Approved by the owner on 2026-12-03** (the nine "after" pictures at 100% and 150%, gallery G-FB2B-BLOCKOUTS in
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv)). The message boxes are the program's usual ones, with the texts above; they are not drawn.

How-to: [Move, resize and edit blockouts](../how-to/move-resize-and-edit-blockouts.md).
