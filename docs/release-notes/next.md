# Open PMS - Dental, next version: release notes (unreleased)

Open PMS - Dental is a fork of Open Dental (c) Open Dental Software, Inc. and contributors, licensed under the GNU GPL v2. It is not affiliated with or endorsed by Open Dental Software, Inc.

This file collects the notes of the version after 0.2.1 until it is released; the release renames it to `v<version>.md`. The notes of
0.2.1 are [v0.2.1.md](v0.2.1.md).

## So far

What this version brings since 0.2.1:

- **Notes typed in Progress Notes** (staff feedback package FB-2a): a procedure's note, or a group note, opens for typing in its own row of
  the Chart module's Progress Notes (double-click, a click on the note line, Enter or F2), with Auto Note under it; Ctrl+Enter or leaving
  the row saves, Esc reverts. Procedure Info's and the Group Note window's rules apply (permissions, signatures, the merge when another user
  saved first). A new group note opens in its row. The right-click menu gains Edit Procedure..., Auto Note..., Add Procedure... and Sign
  Note..., which signs several notes with one signature. The Signed column shows the signer, or "Unsigned". Two settings in Setup >
  Preferences > Chart - Procedures: a double-click edits the note (on), a group note's second signature box (off).
  [How-to](../how-to/type-notes-in-progress-notes.md).
- **Insurance payments typed into Edit Claim** (FB-2a): Deduct, a new Allowed column, Ins Pay, Write-off, Remarks and Pay Tracking take
  typing in the claim's procedure list, with By Procedure's starting values and checks; the typed rows are shaded and Claim Status reads
  Received in italic until Save Payment. New buttons: Save Payment, Undo, Deductible, Write Off Unpaid. By Procedure and the other payment
  windows stay. [How-to](../how-to/enter-a-claim-payment.md).

No database step so far: the two settings are rows of the program's own settings table.
