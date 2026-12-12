# Move, resize and edit blockouts

Move a blockout on the schedule by dragging it, change its length from its bottom edge, and open it with a double-click, as you do with
appointments.

![A Lunch blockout in three operatories dragged half an hour later](../screenshots/howto-blockout-drag.png)

## Steps

1. In **Appointments**, press on the blockout where no appointment covers it and drag. A see-through copy shows where it will land and its
   new times; it snaps to the view's time increment and keeps its length. In week view you can drag it to another day.
2. Let go. It moves at once, with no question. A blockout in several operatories changes its time in all of them; dropped in another
   operatory, only the operatory you grabbed it in moves there.
3. To change its length, point at its bottom edge (the up-down pointer) and drag.
4. To edit it, double-click its top band, where its type is written (the pointer turns into a hand). On a blockout that blocks scheduling
   you can double-click anywhere on it. Lower in an ordinary blockout, a double-click still books an appointment there.

The not-allowed pointer means the drop would be refused: an operatory the blockout already covers, past midnight, or over another
blockout. Some drops ask first: replacing other blockouts (when the practice's Replace Existing Blockout preference is on, as Open Dental
keeps it in the database, and the type blocks scheduling), or a blocking blockout moved over appointments. If someone changed the blockout on another computer, the move is refused and the schedule
refreshes.

Moving or resizing needs **Blockout Edit**, or **Blockouts Flagged** for a type marked NS or DC. Each move is recorded in the audit trail
with both places. There is no undo: drag it back, or use **Edit Blockout**.

## More

The design: [fb2-blockouts-and-mounts.md](../specs/fb2-blockouts-and-mounts.md), section 3.
