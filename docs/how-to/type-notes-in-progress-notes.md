# Type notes in Progress Notes

Write a procedure's note, or a group note, right in the Chart module's Progress Notes list, without opening the procedure; then sign
several notes at once.

![A procedure's note open for typing in its row of Progress Notes](../screenshots/howto-note-in-row.png)

## Type a note

1. In the **Chart** module, open the note of a procedure in Progress Notes: **double-click** its row, click its **note line**, or select
   the row and press **Enter** or **F2**.
2. Type. The row grows to the whole note; the list scrolls, the box never does. **Auto Note...** under the box puts an auto note in at the
   cursor; **Edit Auto Note** fills in a note's `[[prompts]]`.
3. **Ctrl+Enter** saves, and so does clicking another row, another patient or another module. **Esc** puts the note back as it was.
   "Unsaved" shows until it is saved.

A note you may not edit shows why when you point at its row. A locked note opens read-only with **Append...**.

## Group notes

A group note (one note for several procedures) is typed in its row the same way, with the Group Note window's rules.

![A group note open for typing in its row](../screenshots/howto-group-note-in-row.png)

- To make one, select the procedures, right-click and choose **Group Note**: the new note opens for typing in its row. **Esc** removes it.
- Typing in a signed group note clears its signatures; the program asks first and alerts the signers.
- The date, provider, the procedures it covers and a second signature (co-signer) stay in the Group Note window: right-click the row and
  choose **Edit Procedure...**.

## Sign notes

1. Select the rows to sign (Ctrl+click or Shift+click), right-click and choose **Sign Note...**.
2. The window lists each note and whether it will be signed, or why not (already signed, empty, unsaved, auto note prompts left). **Change User...**
   signs as another user.
3. Sign once in the box and click **Sign**. The Signed column shows the signer's name; a note nobody signed shows "Unsigned".

![Sign Note: two notes, one signature](../screenshots/howto-sign-notes.png)

## Settings

**Setup** > **Preferences** > **Chart - Procedures**, group **Chart Notes**:

- **Double-click a procedure to edit its note in Progress Notes** (on by default). Off: a double-click opens the procedure, as before.
- **Group notes: show a second signature box (co-signer)** (off by default).

## More

The full design: [fb2-chart-notes-and-claims.md](../specs/fb2-chart-notes-and-claims.md), sections 3 and 3.6.
