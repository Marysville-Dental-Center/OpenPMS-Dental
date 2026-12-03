# Port note: FB-2a, chart notes in the Progress Notes list and claim payments in Edit Claim

Package FB-2a of the staff feedback package FB-2. Design: [fb2-chart-notes-and-claims.md](../specs/fb2-chart-notes-and-claims.md), approved by the
owner on 2026-12-02. Built in the steps of the design's section 10; each step is its own commit on `main`.

| Step | What | State |
|---|---|---|
| FB-2a.1 | `GridOD.EditableInMultiSelect`: a click on an editable cell opens its editor while several rows can be selected (opt-in) | Built |
| FB-2a.2 | `ProcNoteEditing`: Procedure Info's note rules, the save with the merge check, Sign Note | Built |
| FB-2a.3 | The note typed in its row, the right-click items, Sign Note, the two Chart - Procedures settings | Built |
| FB-2a.4 | `ClaimPayEntry` out of the claim payment window | Built |
| FB-2a.5 | Edit Claim's in-place payment entry | Not built |

## FB-2a.3: the note in its row

- `OpenPmsDental/Main Modules/ControlChart.NoteInRow.cs` (new partial of the Chart module). A procedure's note opens for typing over its row's note
  line (`GridOld.SetRowNoteEditing` grows the row; `GridOld.GetRowNoteBounds` places the box): on a double-click when the setting is on, a click
  on the note line, Enter or F2, or the menu's Auto Note.... Under the box a strip with Auto Note..., Edit Auto Note (when the note holds
  `[[prompts]]`), Append... (a locked note, read-only), the hint "Ctrl+Enter saves, Esc reverts" and "Unsaved".
- Drafts are kept per procedure while the list refills, and saved on Ctrl+Enter, on a click in another row, another patient, leaving the module,
  log off and closing. Esc drops the draft. The save is `ProcNoteEditing.Save`, with Procedure Info's questions: another user's signature
  cleared (OK/Cancel, then the SignatureCleared alert for subscribed signers) and Procedure Note Merge with its audit entry.
- A note that may not be edited shows the reason in a tooltip over the row.
- The Signed column says "Not signed" for an unsigned procedure note and the signer's name for a signed one; group notes and other rows are as
  before.
- `ControlChart.cs` only gains one-line hooks: the double-click (Open Dental's double-click moved into `OpenProgNotesRow`, which the menu's
  Edit Procedure... / Open... also uses), MouseDown, KeyDown, the menu popup, startup, `FillProgNotes`, `ModuleSelected`, `ModuleUnselected`
  and the Signed cell.
- Right-click menu, above Open Dental's items: Edit Procedure... (Open... for other rows), Auto Note..., Add Procedure... (the Chart's own
  procedure list button), Sign Note... (only for users who may sign notes).
- `OpenPmsDental/Forms/FormSignNotes.cs` (new): "Sign n notes as: user", Change User..., the notes with what Sign does to each ("Will be
  signed" or the reason it is skipped), one signature box (mouse or the signature pad), Sign and Cancel. `ProcNoteEditing.Sign` signs each.
  On the layout grid (`grid-windows/6.tsv`; the signature box's own buttons in `grid-known/6.tsv` as for every window with it).
- Settings (`OpenPmsDentalBusiness/Data Interface/ChartNoteSettings.cs`, the program's settings table): `ChartDoubleClickEditsNote`, on by
  default; `GroupNoteShowSecondSignature`, off by default, which hides Group Note's second signature box (`FormProcGroup`). Both on Setup >
  Preferences, Chart - Procedures, group Chart Notes.

## FB-2a.4: ClaimPayEntry

- `OpenPmsDentalBusiness/Data Interface/ClaimPayEntry.cs` (new): By Procedure's rules taken out of `FormClaimPayTotal`: Pat Resp and the
  totals, the checks on typed rows (numbers, a negative write-off only on a supplemental payment and never below zero for the procedure),
  the overpayment check's input (`GetHypothetical`), applying the rows, Deductible, Write Off Unpaid, Canada's labs total payment, and the
  save's side effects (allowed fees through the window's `FeeL`, snapshot, claim tracking, audit entries). Message boxes stay in the window.
- `FormClaimPayTotal` calls it; what it does is unchanged. One difference: the negative write-off check reads the row's status instead of
  comparing the Status cell with the English `Supp`, so a translated program no longer refuses a negative write-off on a supplemental row.

## Tests

- `tests/FB2Tests` (new assembly, `DoNotParallelize`): the grid editor with multi-row selection, the note rules, the save and Sign against a
  scratch database (`fb2_` prefix); `ClaimPayEntryTests`, By Procedure's results for the same input.
- Run with GroupNoteTests, M2NOTESTests, UiRefreshTests and WindowChecksTests (step 3) and BCLAIMTests, InsuranceTests, M2CLAIMRCVTests and
  P262ClaimsTests (step 4); all pass.

## Still to do in FB-2a

Step 5; the before/after gallery at 100% and 150%; the how-to guides with screenshots (editing a chart note in the list, signing
notes) and the release notes.
