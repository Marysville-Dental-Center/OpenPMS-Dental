# Type notes in Progress Notes

Write a visit's note as a group note right in the Chart module's Progress Notes list, then sign several notes at once. Notes are typed
only in group notes: a group note covers one procedure or several.

![A group note opened by a click in its note line: it looks as it did closed, its procedures listed right above it](../screenshots/howto-group-note-in-row.png)

## Make a group note

1. In the **Chart** module, select the procedures of the visit in Progress Notes (one, or several with Ctrl+click or Shift+click).
2. Right-click and choose **Group Note** (second on the menu, under Edit Procedure...). The **Group Note** window opens, with **Auto
   Note** and the procedures attached (**Add** and **Remove**). **OK** keeps the note; **Cancel** removes it.

The procedures of a group note are listed right above it. Click the group note's top line (its date and description) to select the note
with its procedures.

## Type in a group note

1. **Click** where you want to type in the group note's text: the cursor goes exactly there, and nothing moves; the note looks the same
   typed or not. A double-click does the same; with the row selected, **Enter** or **F2** puts the cursor at the end.
2. Type. The note grows a line when needed. While you scroll the list, the cursor steps aside and comes back where it was when the
   scrolling stops. Right-click in the note you are typing for **Insert Auto Note...** (the auto note goes in at the cursor) and **Open
   Group Note...** (the Group Note window: the procedures attached, **Auto Note**); the note is saved first. Right-click the note's top line
   for the list's menu: **Open Group Note...**, **Auto Note...** and, while the note has `[[prompts]]`, **Edit Auto Note**.
3. **Ctrl+Enter** saves, and so does clicking another row, another patient or another module, or closing. **Esc** puts the note back as it
   was. The Signed column says **Unsaved** until it is saved. Clicking the tooth chart, the toolbar or Enter Treatment keeps the note
   unsaved.

A note you may not edit shows why when you point at its row. A locked group note opens read-only, with **Append...** on its right-click menu.
Typing in a signed group note clears its signatures; the program asks first and alerts the signers. The date, provider, procedures and the
second signature stay in the Group Note window: right-click the note and choose **Open Group Note...**.

## Procedures

A click on a procedure only selects it; a **double-click** opens **Procedure Info**, which does everything except notes: its note is shown
read-only. A procedure's existing note still shows under its row, and **Sign Note...** still signs it.

## Default notes

A procedure code can have default notes (Lists > Procedure Codes, Edit Procedure Code: **Completed Note** and **TP'd Note**). When a
procedure is set complete, its code's default notes go into the visit's group note, which the program makes if the visit has none: click
the group note and fill in the blanks (`""`). Procedures get no note of their own; Procedure Info says where the visit's note is. A signed
group note is never changed: the texts go into a new one beside it.

![A visit's two procedures set complete: no notes under them, their codes' default notes in the visit's group note](../screenshots/howto-default-notes-in-group-note.png)

## List the visit's procedures with an auto note

An auto note can list the procedures its note is for, one per line, as the appointment shows them (`#4-MO-Comp2`: tooth, surfaces and the
code's abbreviation).

1. **Setup** > **Chart** > **Auto Notes**, open the auto note (or **Add** one). In **Available Prompts**, select **Completed Procedures** (always first)
   and click **Insert**: `[Prompt:"Completed Procedures"]` goes in at the cursor. **Save**.
2. Use the auto note in a group note (**Auto Note...**, or the Group Note window's **Auto Note**). The prompt asks nothing: it is replaced
   by the group note's completed procedures.
3. Written before the procedures are complete (a group note on the appointment's planned procedures), the prompt stays in the note and
   fills itself in when they are set complete. A code's default note can carry it too: the visit's group note then lists every
   procedure completed at the visit, those whose codes have no default note included.

Once filled, the lines are ordinary text you can edit; a procedure completed later is not added. A signed note is never changed.

![Auto Note Edit: Completed Procedures first in Available Prompts, inserted in a fictional Fillings auto note](../screenshots/howto-autonote-prompts.png)

![A visit's group note written while its two fillings were planned: once they are set complete, it lists them, one per line](../screenshots/howto-autonote-completed-procedures.png)

Details: [the Completed Procedures prompt](../specs/autonote-completed-procedures.md).

## The visit's group note when the patient arrives

Give your auto notes the procedure codes they go with, once. When a patient is marked arrived, the program makes the visit's group note and
puts in the auto notes of the appointment's procedures, each one once: three fillings bring the filling auto note once, a crown and its
build-up one crown auto note.

1. **Setup** > **Chart** > **Auto Notes**, open an auto note. In **Procedure codes**, type its codes and ranges separated by commas, as in a code
   group: `D2330-D2394` for composites, `D2710-D2799, D2950` for a crown with its build-up. **Save**. Do this for each auto note that goes
   with procedures.
2. The patient arrives: set the appointment to your arrival status (the **Time Arrived trigger** in Setup > Appointments), or fill in
   **Time Arrived** in Edit Appointment. The visit's group note appears in Progress Notes with the appointment's procedures attached.
3. When you write the note, click it and use **Edit Auto Note** to answer the auto notes' questions. A **Completed Procedures** prompt in
   an auto note fills itself in when the procedures are set complete.

Marking the patient arrived again changes nothing, and a signed note is never changed. A procedure added to the appointment later brings no
auto note: add it with **Auto Note...**.

![Auto Note Edit: a fictional Composite filling auto note with its procedure codes, D2330-D2394](../screenshots/howto-autonote-arrival-codes.png)

![A fictional patient marked arrived for three fillings, a crown and its build-up: one group note with each auto note once](../screenshots/howto-autonote-arrival-note.png)

Details: [the visit's group note made on arrival](../specs/autonote-on-arrival.md).

## Sign notes

1. Select the rows to sign (Ctrl+click or Shift+click), right-click and choose **Sign Note...**.
2. The window lists each note and whether it will be signed, or why not (already signed, empty, unsaved, auto note prompts left). **Change User...**
   signs as another user.
3. Sign once in the box and click **Sign**. The Signed column shows the signer's name; a note nobody signed shows "Unsigned".

![Sign Note: two notes, one signature](../screenshots/howto-sign-notes.png)

## Settings

**Setup** > **Preferences** > **Chart - General** > **Procedures**, group **Chart Notes**: **Group notes: show a second signature box
(co-signer)** (off by default).

## More

The design: [fb4-revisions.md](../specs/fb4-revisions.md), section 2 (one look, the procedures above their note, the Group Note window
for a new note), [fb3-revisions.md](../specs/fb3-revisions.md), section 2 (group notes), and
[fb3g-default-notes.md](../specs/fb3g-default-notes.md) (default notes), after
[fb2-chart-notes-and-claims.md](../specs/fb2-chart-notes-and-claims.md), sections 3 and 3.6.
