# Port note: FB-2a, chart notes in the Progress Notes list and claim payments in Edit Claim

Package FB-2a of the staff feedback package FB-2. Design: [fb2-chart-notes-and-claims.md](../specs/fb2-chart-notes-and-claims.md), approved by the
owner on 2026-12-02. Built in the steps of the design's section 10; each step is its own commit on `main`.

| Step | What | State |
|---|---|---|
| FB-2a.1 | `GridOD.EditableInMultiSelect`: a click on an editable cell opens its editor while several rows can be selected (opt-in) | Built |
| FB-2a.2 | `ProcNoteEditing`: Procedure Info's note rules, the save with the merge check, Sign Note | Built |
| FB-2a.3 | The note typed in its row, the right-click items, Sign Note, the two Chart - Procedures settings | Built |
| FB-2a.4 | `ClaimPayEntry` out of the claim payment window | Built |
| FB-2a.5 | Edit Claim's in-place payment entry | Built |

## FB-2a.3: the note in its row

- `OpenPmsDental/Main Modules/ControlChart.NoteInRow.cs` (new partial of the Chart module). A procedure's note opens for typing over its row's note
  line (`GridOld.SetRowNoteEditing` grows the row to the whole note, with no limit: the box never scrolls, the list does and keeps
  the typed line in view; `GridOld.GetRowNoteBounds` places the box, `VertScrollChanged` moves it with the list, `GetRowsArea` clips it): on a double-click when the setting is on, a click
  on the note line, Enter or F2, or the menu's Auto Note.... Under the box a strip with Auto Note..., Edit Auto Note (when the note holds
  `[[prompts]]`), Append... (a locked note, read-only), the hint "Ctrl+Enter saves, Esc reverts" and "Unsaved".
- Drafts are kept per procedure while the list refills, and saved on Ctrl+Enter, on a click in another row, another patient, leaving the module,
  log off and closing. Esc drops the draft. The save is `ProcNoteEditing.Save`, with Procedure Info's questions: another user's signature
  cleared (OK/Cancel, then the SignatureCleared alert for subscribed signers) and Procedure Note Merge with its audit entry.
- A note that may not be edited shows the reason in a tooltip over the row.
- The Signed column says "Unsigned" for an unsigned note and the signer's name for a signed one; a group note with a second signature shows
  both names. Other rows are as before.
- Group notes (3.6) are typed in their row like a procedure's note, with the Group Note window's rules (`ProcNoteEditing`: the note
  permission of its procedures at its date, Group Note Edit Signed for another user's signed note, both signatures cleared by an edit with
  both signers asked about and alerted, the window's audit entry for a cleared second signature, its merge rule). Sign Note signs the first
  signature with the group key and refuses the co-signer; the second signature is signed only in the Group Note window (Edit Procedure...).
  A new group note (right-click, Group Note) opens for typing in its row: Esc removes it, as the window's Cancel did; saving or leaving it
  keeps it, and with ProcGroupNoteDoesAggregate the notes copied into it leave their procedures.
- `ControlChart.cs` only gains one-line hooks: the double-click (Open Dental's double-click moved into `OpenProgNotesRow`, which the menu's
  Edit Procedure... / Open... also uses), MouseDown, KeyDown, the menu popup, startup, `FillProgNotes`, `ModuleSelected`, `ModuleUnselected`
  and the Signed cell.
- Right-click menu, above Open Dental's items: Edit Procedure... (Open... for other rows), Auto Note..., Add Procedure... (the Chart's own
  procedure list button), Sign Note... (only for users who may sign notes).
- `OpenPmsDental/Forms/FormSignNotes.cs` (new): "Sign n notes as: user", Change User..., the notes with what Sign does to each ("Will be
  signed" or the reason it is skipped), one signature box (mouse or the signature pad), Sign and Cancel. `ProcNoteEditing.Sign` signs each.
  On the layout grid (`grid-windows/6.tsv`; the signature box's own buttons in `grid-known/6.tsv` as for every window with it).
- Settings (`OpenPmsDentalBusiness/Data Interface/ChartNoteSettings.cs`, the program's settings table): `GroupNoteShowSecondSignature`, off
  by default, which hides Group Note's second signature box (`FormProcGroup`), on Setup > Preferences, Chart - Procedures, group Chart Notes.
  The double-click setting `ChartDoubleClickEditsNote` was removed by FB-3a ([port note FB-3](FB-3.md)): a procedure's double-click opens
  Procedure Info, and notes are typed only in group notes.

## FB-2a.4: ClaimPayEntry

- `OpenPmsDentalBusiness/Data Interface/ClaimPayEntry.cs` (new): By Procedure's rules taken out of `FormClaimPayTotal`: Pat Resp and the
  totals, the checks on typed rows (numbers, a negative write-off only on a supplemental payment and never below zero for the procedure),
  the overpayment check's input (`GetHypothetical`), applying the rows, Deductible, Write Off Unpaid, Canada's labs total payment, and the
  save's side effects (allowed fees through the window's `FeeL`, snapshot, claim tracking, audit entries). Message boxes stay in the window.
- `FormClaimPayTotal` calls it; what it does is unchanged. One difference: the negative write-off check reads the row's status instead of
  comparing the Status cell with the English `Supp`, so a translated program no longer refuses a negative write-off on a supplemental row.

## FB-2a.5: payments typed into Edit Claim

- `OpenPmsDental/Forms/FormClaimEdit.PayInPlace.cs` (new partial): Deduct, the new **Allowed** column, Ins Pay, Write-off, Remarks and Pay
  Tracking are typed into the procedure grid (`GridOD.EditableInMultiSelect`, so the multi-row selection stays). Which cells take typing is
  `ClaimPayEntry.GetCellRefusal` (the table of design section 4.2); a click on a refused cell shows the reason in a tooltip.
- The first edit of a not-received row stages the rows By Procedure takes with nothing highlighted, with its starting values and payment
  plan; a received row is staged alone (a correction). Staged rows are shaded; totals (with the new Allowed total) and Pat Resp follow each
  keystroke; a row whose credits exceed its fee and a total over its range show in the warning colour.
- Enter Payment has two columns, as in the approved mock: As Total, By Procedure, Supplemental, Deductible; Save Payment, Undo, Write Off
  Unpaid. Split Claim and Pending Payment sit under it, and the window is 54 px taller (everything under the top area moved down by that).
- Save Payment runs By Procedure's checks and save from `ClaimPayEntry` (corrections: their audit entry, no snapshot), then what Edit Claim
  does after By Procedure. Save (OK) saves typed payments first; closing asks to save, discard or go back.
- While rows are staged, the claim status box reads Received in italic (and the rows are shaded); Undo puts the status back (owner,
  2026-12-03: both).
- Not as the design says yet: when another workstation changed a staged row, Save Payment reloads the claim and the payment is typed again (the owner chose, 2026-12-03, that only one
  person edits a claim at a time; that hold comes with FB-2d-1);
  Pay Labs (Canada) stays in By Procedure. The forced close (log off, update) comes with Edit Claim's own window (FB-2d-1).

## Tests

- `tests/FB2Tests` (new assembly, `DoNotParallelize`): the grid editor with multi-row selection, the note rules, the save and Sign against a
  scratch database (`fb2_` prefix); `ClaimPayEntryTests`, By Procedure's results for the same input; `ClaimPayCellTests`, the editability table and staging.
- Run with GroupNoteTests, M2NOTESTests, UiRefreshTests and WindowChecksTests (step 3) and BCLAIMTests, InsuranceTests, M2CLAIMRCVTests and
  P262ClaimsTests (steps 4 and 5); all pass.

## Still to do in FB-2a

The before/after gallery at 100% and 150%; the how-to guides with screenshots (editing a chart note in the list, signing
notes) and the release notes.
