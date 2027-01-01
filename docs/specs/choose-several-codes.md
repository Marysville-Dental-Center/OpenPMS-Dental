# Several procedure codes chosen at once (CODES-SEVERAL)

Status (2026-12-31): built, on a staff request ([port note CODES-SEVERAL](../port-notes/CODES-SEVERAL.md)). Staff asked for a button
that opens the Procedure Codes list where an auto note's codes are typed, and for several codes at once from that list, for example when
procedures are added to the treatment plan in the Chart.

## 1. The list

Where a window takes several codes, the Procedure Codes list works like every list: a click takes one row, **Ctrl** adds or takes away one,
**Shift** and dragging take all between. A double click takes that row at once.

The list shows only what is searched for, and before this a new search or another category dropped what was selected. Now what was chosen
stays, and a line under the list names it, in the order of choosing: **Chosen (3): D0120, D0274, D1110**, with **Clear** beside it. With
Ctrl or Shift the next ones are added to it. A click or a double click without them takes that row alone and gives up all else, also what
the list does not show: who has clicked a wrong code, and searches again for the right one, enters the right one alone.

Where a window takes one code, nothing changes.

## 2. The Chart: Procedure List in Enter Treatment

One code goes in as before. Several go in as one click on a procedure button with the same codes, in the order they were chosen: teeth,
surfaces, tooth ranges, arches, the priority, the entry status (TP, C, EO, EC, R, Cn), the treatment plan and the questions behave the same,
and the procedures go to the OpenPMS API in one save, so a lost answer never leaves half of them. Edit Procedure opens for a code that needs
a tooth, surface or area nobody has marked; what was chosen before it is saved first. A tooth range code with teeth marked goes in without
its window, as with a button; alone it opens Edit Procedure, to look at the range.

When one step gets no answer, nothing after it is entered, and a message names those codes. It is the same when the program logs the user
off while Edit Procedure is open: the message comes at the same user's next sign-in, and nothing goes in under another name.

**One difference from a button:** a quadrant code without a marked tooth opens Edit Procedure. A button enters its first quadrant code as
UR, the next as UL, LL and LR, because it is set up with all four. In the list nobody has said which quadrant is meant, and UR by itself
would be a wrong charge.

## 3. Edit Appointment: Add

One code opens Edit Procedure, as before. Of several, those that need no tooth or area (exams, cleanings, bitewings) go onto the appointment
at once in one save, as a click in the window's quick list does. Then Edit Procedure opens for each of the others, in the order chosen.
Cancel there leaves that one out, and the next one opens. When the save is refused or gets no answer, no window opens, and the others are
named.

## 4. Where codes are added to a list

- **Auto Note Edit:** the button **...** at the end of the Procedure codes box. The chosen codes come after what the box has; one that is
  there already, alone or inside a range, is not added again. Typing stays. Without the permission to edit auto notes the button is not there.
- **Edit Procedure Button** (the new codes stay selected, so that a visit can be set for them), **Edit Recall Type** (procedures and
  triggers), **Edit Automation**, **Default Credit Card Procedures** and the placement codes in Preferences > Ortho.
- The windows that took several before (Add Procedures of a treatment plan, appointment types, code groups, the carriers' pre-authorization
  codes and others) have the kept choice too.

A field that holds one code takes one, as before.

## 5. Tests

The list: the choice over a search and a category, its order, Clear, the double click, and the window for one code as it was. The Chart: the
same request as a button's with the same codes, in one save; a quadrant code asks; no answer, and a log-off, stop it there. Edit Appointment: one save, then a window for each other
code. Each window of section 4.
