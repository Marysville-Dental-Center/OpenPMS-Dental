# Chart notes in place and claim payments in Edit Claim

Package **FB-2a**, two of the staff requests of package FB-2. **Date:** 2026-12-02. **Status:** approved; built, steps 1 to 5 of section 10 (2026-12-03; its how-to guides written the same day; released in 0.3;
[port note FB-2a](../port-notes/FB-2a.md)). **Round 2 (staff's look at the mocks, 2026-12-02):** the note is typed in the Progress Notes list itself, not in a pane under it (3.2);
the doctor signs from the right-click menu, **Sign Note...** (3.4); Group Note's second signature box is hidden by an office setting (3.5).
**Superseded in part by [FB-3a](fb3-revisions.md) (2026-12-11):** notes are typed only in group notes; a procedure's click only selects it
and its double-click opens Procedure Info, whose note is read-only; the double-click setting of 3.3 is removed; the group note's box is
exactly its lines, with no strip under it, and opens with the cursor where the mouse clicked. Sections 3.2, 3.3 and 3.6 below describe
FB-2a as it was built. **And by [FB-4a](fb4-revisions.md) (2026-12-16):** a new group note opens the Group Note window again (it no longer
opens in its row, 3.6), the note looks the same typed or not, and its procedures are listed right above it.
Approved by the owner: every mock of this design, round 2 included ("all approve", 2026-12-02). The owner's decision behind it (2026-12-02, [owner-questions.md](../decisions/owner-questions.md)): staff requests may replace Open
Dental's behaviour, with a design and approval ("Obey what staff wants. change my earlier rule. You can replace OD"); "Design now, build after".

Staff asked:

1. "Chart Notes - allow chart notes to be editable in the main window, without having to double click into it. I want to be able to go back
   and forth between notes and tooth chart, without opening a new window. Right now, double-click opens a new window. Move this function
   into the right click drop down menu, to add/remove procedures and add Autonotes."
2. "When entering a claim is received, and payment and write off needs to be entered into the claim, allow each procedure code to be
   editable in the 'Edit Claim' window directly, rather than clicking 'by procedure' or double clicking each procedure one by one. Also,
   allow to go back to OpenPMS, when Edit Claim is opened."

## Mocks

Pictures for staff to review before anything is built (owner, 2026-12-02: "Don't start implementing. commit and push the design with
mocks. I'll have staff review first."). Each shows the program at 100%, today's window first where there is one, then the change with
numbered callouts explained under the picture. Fictional data only. How they were made: [fb2-mocks/README.md](fb2-mocks/README.md).

**Mock 1. Chart notes typed in the Progress Notes list (round 2).** Approved by the owner (2026-12-02). The selected procedure's note opens for typing in its
own row of the list (titled by the chart view in use, for example "Default View"); the row grows to fit the note; Auto Note in the row;
saved on leaving the row or with Ctrl+Enter; the Signed column says "Unsigned" until the doctor signs.

Today:

![Chart notes typed in the Progress Notes list, today](fb2-mocks/fb2a-chart-note-pane-before.png)

Mock: not built:

![Chart notes typed in the Progress Notes list, mock: not built](fb2-mocks/fb2a-chart-note-inline-after.png)

Round 1's pane under the list, replaced because staff found it too small: [fb2a-chart-note-pane-after.png](fb2-mocks/fb2a-chart-note-pane-after.png).

**Mock 2. Progress notes right-click menu.** Approved by the owner (2026-12-02). Edit Procedure..., Auto Note... and Add Procedure... added above Open Dental's items; Delete stays the way to remove.

Today:

![Progress notes right-click menu, today](fb2-mocks/fb2a-progress-note-menu-before.png)

Mock: not built:

![Progress notes right-click menu, mock: not built](fb2-mocks/fb2a-progress-note-menu-after.png)

**Mock 3. Claim payments typed into Edit Claim.** Approved by the owner (2026-12-02). Deduct, Allowed, Ins Pay, Write-off, Pay Tracking and Remarks typed in the procedure grid; staged rows, live totals and Save Payment.

Today:

![Claim payments typed into Edit Claim, today](fb2-mocks/fb2a-edit-claim-columns-before.png)

Mock: not built:

![Claim payments typed into Edit Claim, mock: not built](fb2-mocks/fb2a-edit-claim-columns-after.png)

**Mock 4. Edit Claim in its own window.** Approved by the owner (2026-12-02). Opened from the Account module (and three reports), Edit Claim is an ordinary window beside the main window instead of a modal one.

Today:

![Edit Claim in its own window, today](fb2-mocks/fb2a-edit-claim-window-before.png)

Mock: not built:

![Edit Claim in its own window, mock: not built](fb2-mocks/fb2a-edit-claim-window-after.png)

**Mock 5. Sign Note... on the right-click menu (round 2).** Approved by the owner (2026-12-02). The approved menu with one more item for the doctor, shown
only to users who may sign notes; several notes may be selected.

![Sign Note on the Progress Notes menu, mock: not built](fb2-mocks/fb2a-progress-note-menu-sign-after.png)

**Mock 6. The Sign Note window (round 2).** Approved by the owner (2026-12-02). One signature, the doctor's; the notes to be signed listed, with the reason
for any that cannot be; mouse or signature pad.

![The Sign Note window, mock: not built](fb2-mocks/fb2a-sign-note-window-after.png)

**Mock 7. Group notes typed in their row (round 3).** Not approved yet. A group note opens for typing in its own row, exactly as a
procedure's note does: the same box, Auto Note, Ctrl+Enter and Esc, "Unsaved"; the Signed column says "Unsigned" until the doctor signs
(section 3.6).

Today (the group note's text under its row, edited only in the Group Note window):

![A group note in Progress Notes, today](fb2-mocks/fb2a-group-note-in-row-before.png)

Mock: not built:

![A group note typed in its row, mock: not built](fb2-mocks/fb2a-group-note-in-row-after.png)

A long group note: the row grows with each line typed to the whole note, and only the Progress Notes list scrolls (as 3.2):

![A long group note typed in its row, mock: not built](fb2-mocks/fb2a-group-note-in-row-long-after.png)

## Contents

- [Mocks](#mocks)
- [1. In short](#1-in-short)
- [2. What Open Dental offers through 26.2](#2-what-open-dental-offers-through-262)
- [3. Chart notes edited in the Chart module](#3-chart-notes-edited-in-the-chart-module)
- [4. Claim payments entered in Edit Claim, and Edit Claim not blocking the program](#4-claim-payments-entered-in-edit-claim-and-edit-claim-not-blocking-the-program)
- [5. The API rule: why these keep the direct path](#5-the-api-rule-why-these-keep-the-direct-path)
- [6. Where it lives](#6-where-it-lives)
- [7. Windows, galleries and the layout grid](#7-windows-galleries-and-the-layout-grid)
- [8. Code structure and tests](#8-code-structure-and-tests)
- [9. Risks](#9-risks)
- [10. Steps](#10-steps)
- [11. Questions for the owner](#11-questions-for-the-owner)

## 1. In short

- **Chart notes.** A procedure's note is **typed in its own row of the Progress Notes list** (round 2: staff found a pane under the list
  too small). Clicking the row's note line, double-clicking the procedure, or F2 or Enter opens the note for typing in place; the row
  grows to fit the whole note, with Auto Note in the row. The note saves when the user leaves it (another row, another patient, another
  module) or presses Ctrl+Enter; Esc puts back the saved text. Clicking the tooth chart and back keeps the draft.
  Every rule of Procedure Info still applies: permissions, locked procedures, signatures cleared by an edit, the Procedure Note Merge
  window when someone else saved first, the note history in `procnote`. Procedure Info moves to the right-click menu (**Edit
  Procedure...**), with **Auto Note...** and **Add Procedure...** beside it.
- **Signing.** Only one signature is needed, the doctor's (owner, 2026-12-02). The doctor signs one or several notes with right-click >
  **Sign Note...** (3.4). Patients never sign notes; their consents and forms are signed on the tablet, designed separately later. Group
  Note's second signature box (26.1) is hidden by an office-wide setting, off by default (3.5).
- **Claims.** Edit Claim's procedure grid takes the payment directly: **Deduct**, **Allowed**, **Ins Pay**, **Write-off**, **Pay
  Tracking** and **Remarks** are typed into the row, as in the By Procedure window. The first edit on a claim not yet received stages the same
  rows By Procedure would take, with the same starting values; totals follow each keystroke; **Save Payment** writes them with every
  check and record By Procedure makes today (one shared class, so the two cannot drift apart). By Procedure, As Total, Supplemental and the
  double-click stay. **Edit Claim opens as an ordinary window** from the Account module and the three insurance reports that are already
  non-modal, so staff can go back to the rest of the program; one window per claim, the Account module refreshed when it saves.
- Both change Open Dental windows on Open Dental's own data through the existing business methods: the direct path, not the API (section 5).

## 2. What Open Dental offers through 26.2

The program re-implements Open Dental's features through 26.2 ([features-26.2.md](features-26.2.md) and the earlier lists). Neither
request is covered by anything Open Dental has shipped:

- **Chart.** Open Dental's manual (Chart Module, Progress Notes): "To edit an item in the Progress Notes, double-click on it." The
  right-click menu has Delete, Set Complete, Set Existing Current, Set Existing Other, Edit All, Group Note, Print Progress Notes, Print
  Day for Hospital, Group for Multiple Visits, View Multivisit Group(s) and Print Routing Slip; nothing edits a note in the grid and Auto
  Notes are only in Procedure Info (its Auto Note and Edit Auto Note buttons). What later releases added around notes is already in the
  program: the Procedure Note Merge window (25.4, [features-25.4.md](features-25.4.md), [port note M2-NOTES](../port-notes/M2-NOTES.md)),
  the group note's second signature and blocking signatures while Auto Note prompts are open (26.1, [features-26.1.md](features-26.1.md)).
- **Edit Claim.** Open Dental's manual (Edit Claim, Receive Claim): payment is entered with As Total, **By Procedure (recommended)** or
  Supplemental; "Double-click a procedure to see details." In the By Procedure window "Click in the cell to edit" Deduct, Allowed, Ins Pay
  and Write-off, Pay Tracking and Remarks; Deductible moves the deductible to the highlighted procedure; Write Off writes off the unpaid
  amounts. The 26.1 and 26.2 release notes change Edit Claim only in what it prompts after a claim is received (26.1) and where Status History
  and Misc sit (26.2, [port note P262-CLAIMS](../port-notes/P262-CLAIMS.md)). Edit Claim is modal in every release; nothing in 25.1 to
  26.2 changes that.

So this package replaces Open Dental's behaviour in both places, as the owner's rule of 2026-12-02 allows, and adds nothing Open Dental
might later ship differently in its schema: no table or column changes (section 9).

## 3. Chart notes edited in the Chart module

### 3.1 Today

- **The grid.** `gridProg` (`OpenPmsDental/Main Modules/ControlChart.designer.cs`, a `GridOld` with `MultiExtended` selection and paging)
  lists procedures, commlogs, tasks, appointments, prescriptions, lab cases, e-mails, sheets, eForms, chart letters and patient forms. With
  **Proc Notes** checked, each row's note is drawn as the row's note line under its cells (`GridRow.Note`, spanning `NoteSpanStart` to
  `NoteSpanStop`; `GridProgRowConstruction`, `ControlChart.cs` about 6868). For a procedure the note is the newest `procnote` row
  (`ChartModules`, `OpenPmsDentalBusiness/Db Multi Table/ChartModules.cs` 126-250); in audit mode every note of the procedure, with date,
  user and "(signed)".
- **Double-click** (`gridProg_CellDoubleClick`, `ControlChart.cs` 2188): by row type, a procedure opens `FormProcEdit` (Procedure Info),
  a group note `FormProcGroup`, a commlog `FrmCommItem`, and so on, all modal except tasks; afterwards the module reloads
  (`ModuleSelected`) and the provider-payment allocator runs. In audit mode procedures are not editable.
- **Right-click** (`menuProgRight`, `menuProgRight_Popup` 1542): Delete, Set Complete, Set EC, Set EO, Edit All, Group Note, Print
  Progress Notes, Print Day, lab fee attach and detach, Print Routing Slip, the two multi-visit items, and the chart letter item; each is
  shown only when it applies to the selection.
- **Procedure Info's note** (`OpenPmsDental/Forms/FormProcEdit.cs`):
  - who may edit (330-348): `ProcedureNoteFull`, or `ProcedureNoteUser` for one's own note or an unsigned one; otherwise the note, the
    signature and the Auto Note buttons are read-only. Only users who may sign notes get the signature box (`Userods.CanUserSignNote`).
  - a completed procedure (`SetControlsEnabled`, 905): the note needs `ProcCompleteNote` at the procedure's date (the date limits and the
    global lock date apply, `Procedures.GetDateForPermCheck`).
  - a locked procedure (`IsLocked`, 199): the note is read-only; **Append** adds text; **Invalidate** marks it invalid (logged).
  - editing the note clears the signature (`textNotes_TextChanged`, 1891); the signature signs key data that includes the note
    (`Procedures.GetSignatureKeyData`). Clearing another user's signature asks for confirmation and raises a `SignatureCleared` alert for
    that user (2695-2724).
  - Auto Notes: **Auto Note** appends a composed note (`FrmAutoNoteCompose`), **Edit Auto Note** completes `[[...]]` prompts, and the
    preference `ProcPromptForAutoNote` prompts on open (651).
  - saving writes the procedure (`Procedures.Update`); a changed note, user or signature adds a `procnote` row (`ProcNotes.IsNoteRowNeeded`),
    so the note keeps its full history. Before writing, the Procedure Note Merge window (25.4, `FormProcEdit.NoteMerge.cs`) shows when
    someone else saved a newer note since the window opened, unless the office uses the older automatic merge (`ProcNoteConcurrencyMerge`).

### 3.2 The note typed in the list

Round 2 (staff, 2026-12-02: the pane under the list "is too small"; owner: "the notes are editable directly in the Default View area",
the list titled by the chart view in use). The note is typed in the procedure's own row of the Progress Notes list; there is no pane.

- **The editor.** The grid's note line is drawn, not a control, so the Chart lays a multi-line note box over the row's note span (from
  the Description column to the list's right edge; the theme's note font, spell check as in Procedure Info) and gives that row the height
  of the whole note while it is edited, however long: the box never scrolls, only the Progress Notes list does (owner, 2026-12-03: "i
  don't want a scrolling box. it shoud grow to it's full size. only the main Progress Notes should scroll"); the list keeps the line being
  typed in view, and the wheel over the box scrolls the list. The rows below move down; leaving the row
  gives it back its normal height. The grid's multi-row selection and paging are unchanged: only one row at a time is edited.
- **In the row, under the text:** **Auto Note...**, **Edit Auto Note** (only while the note has prompts), for a locked procedure
  **Append...**, the hint "Ctrl+Enter saves, Esc reverts", and "Unsaved" while a draft is held. A note that cannot be edited stays
  read-only on the note line, and the row's tooltip says why (the permission, "locked", "audit mode").
- **Signing:** no signature box in the row. The **Signed** column says "Unsigned" or the signer's name; the doctor signs with
  right-click > **Sign Note...** (3.4). An edit in the row still clears a signature as Procedure Info does.

**Which rows.** The note of a **procedure** row is typed in place (status TP, C, EC, EO, R, Cn; not D or an invalidated row). Group
notes are typed in their row too (round 3, section 3.6); commlogs and the other row types keep their window on double-click (question 2 proposes commlogs as a second step). With several
rows selected nothing opens for typing (Edit All covers several procedures).

**Editing and saving.**

| Action | What happens |
|---|---|
| Click a procedure row's cells | The row is selected, as today. Nothing opens, so arrow keys still move through the grid. |
| Click the row's note line, double-click the procedure, or Enter or F2 on it | The procedure is loaded fresh from the database with its newest `procnote` (as Procedure Info's load does); the note opens for typing in the row, the cursor at the end. |
| Type | The draft is held in the row, marked "Unsaved". The first change clears a signature, exactly as Procedure Info does. |
| Click the tooth chart, Enter Treatment, the toolbar, the Images panel | Nothing is saved; the draft stays. If the module reloads (a procedure added from the tooth chart), the draft stays with its procedure. |
| Ctrl+Enter | Saved (below). |
| Esc | The draft is dropped and the saved note shown. |
| Select another row, another patient or another module; close or log off | The draft is saved first. If the save needs a question (a merge, a signature to confirm) the question is asked; Cancel there keeps the previous row selected with its draft. |

**Saving** goes through one business-layer method (section 8), never through Procedure Info's window code, and does what Procedure
Info does for the note and nothing else:

1. The permission checks again, against the procedure as it is now in the database (another workstation may have completed or locked it).
2. The Procedure Note Merge check: when a newer note was saved since the row loaded it, the existing Procedure Note Merge window opens
   (Keep Mine, Keep Theirs, Save Merged, Cancel), with its alerts and audit entries; with `ProcNoteConcurrencyMerge` on, the older
   automatic merge, as today.
3. A cleared signature of another user: the same confirmation and `SignatureCleared` alert as Procedure Info.
4. The note checks of `Procedures.EntriesAreValid`, among them `ProcNoteSigsBlockedAutoNoteIncomplete`: a signature is refused while
   prompts are open, as in 26.1.
5. `Procedures.Update` with only the note, its user and its signature changed, so a new `procnote` row is written and nothing else of the
   procedure changes (no status, fee or estimate change, so no estimates are recomputed).
6. The row is refreshed in place (its note, user and Signed columns), without reloading the whole module.

The procedure's other fields, Set Complete, default notes on completion, codes and teeth stay in Procedure Info.

**Auto Notes.** **Auto Note...** in the row and in the right-click menu open the Auto Note composer, as Procedure Info's
button does; the composed text goes into the row's draft (at the cursor, or at the end). **Edit Auto Note** completes the prompts. The
preference `ProcPromptForAutoNote` prompts when the user first puts the cursor in a note that has prompts, never just because a row was
clicked, so moving through the grid never opens a window.

**Locked, completed and read-only.** A locked procedure shows its note read-only with **Append...** (Open Dental's append, a new
`procnote` row); Invalidate stays in Procedure Info. A completed procedure needs `ProcCompleteNote` at its date. Without
`ProcedureNoteFull`, a user edits only their own or an unsigned note (`ProcedureNoteUser`). Audit mode is read-only and shows every note.
Each refusal says which permission or state stops it (rule U8 of [ui-organization.md](ui-organization.md)).

**Audit trail.** Unchanged in kind: each saved change is a new `procnote` row with user, time and signature (the note's history, shown
in audit mode), as when Procedure Info saves a note; the merge and change-user log entries and the signature-cleared alert are Procedure
Info's. Typing in the row adds no other log entry, and none it writes carries note text or names.

### 3.3 Double-click and the right-click menu

- **Double-click on a procedure row** opens its note for typing in the row. Double-click on every other row type opens its window, as today.
  A setting in **Setup > Preferences**, on its Chart - Procedures page (where Open Dental keeps its other procedure entry settings), kept in the program's own settings table
  ([fork-settings-table.md](fork-settings-table.md)), chooses "Double-click a procedure: edit its note here (default) / open Procedure
  Info", for offices or staff who want Open Dental's behaviour (question 4).
- **New right-click items**, at the top of `menuProgRight`, above Delete:
  - **Edit Procedure...**: Procedure Info, exactly what the double-click did (the same code moved into one method that both call, with the
    same refresh and allocator run afterwards). Shown for one procedure row; for a group note it opens the group note window; for other row
    types the item reads **Open...** and opens that row's window.
  - **Auto Note...**: for one procedure row whose note may be edited; opens the note in the row and puts the composed note into it.
  - **Add Procedure...**: the procedure code list (as Enter Treatment's procedure list), adding the chosen code with the Chart's current
    entry status, date and provider and the teeth selected in the tooth chart. "Remove" is the existing **Delete**, which keeps every rule
    it has (question 3 checks this reading of "add/remove procedures").
  - **Sign Note...** (round 2): see 3.4.
- Open Dental's other items keep their order and rules. The owner approved this menu on 2026-12-02.

### 3.4 Sign Note (round 2)

Only one signature is needed on a note: the doctor's (owner, 2026-12-02). Patients never sign notes; they sign consents and other forms
on the tablet, and how the program and the tablet work together is designed later.

- **Where:** right-click in the Progress Notes list > **Sign Note...**, under Add Procedure.... Shown only to users who may sign notes
  (`Userods.CanUserSignNote`); enabled when the selection holds at least one procedure note.
- **The window** (`FormSignNotes`, new, an ordinary small window, opened for the selection): "Sign n notes as: *user*" with **Change
  User...** (as in Procedure Info, including the domain login of `DomainLoginForSigBoxes`); the notes to be signed (date, code, the start of
  the note); a note that cannot be signed is listed with the reason and skipped (no permission for it, locked, open `[[prompts]]` under
  `ProcNoteSigsBlockedAutoNoteIncomplete`, an unsaved draft in the row); the signature box (mouse or the office's signature pad, as
  Procedure Info's); **Clear**, **Sign**, **Cancel**.
- **Sign** signs each note with the same key data as Procedure Info (`Procedures.GetSignatureKeyData`) and saves it the same way: a new
  `procnote` row with the signer and signature, nothing else of the procedure changed, the merge check when the note changed since it was
  shown. The Signed column then shows the signer's name.
- Signing in Procedure Info stays as it is.

### 3.5 Group Note's second signature, hidden by a setting (round 2)

Open Dental 26.1 added a second signature box to the Group Note window, for a co-signer (a hygienist signs, then the dentist co-signs;
[port note M2-NOTES](../port-notes/M2-NOTES.md)). The owner: only the doctor's signature is needed, so the box is **hidden by an
office-wide setting, off by default** ("Group notes: show a second signature box", Setup > Preferences > Chart - General > Procedures page, in the
program's settings table). Hidden, the window shows one signature box; a note already carrying a second signature keeps it, and the Signed
column still names both signers. Nothing is removed from the program: an office that wants co-signing turns the setting on.

### 3.6 Group notes typed in their row (round 3)

The owner, 2026-12-03: "i want group notes to be edited in the progress notes, same as individual prcedures". A group note (one note for
several procedures, Open Dental's Group Note) behaves in Progress Notes as a procedure's note does in 3.2 to 3.4, with the group note's
own rules where Open Dental has them (Group Note window, `FormProcGroup`; `GroupNoteSignatures`).

- **Opening, typing, saving:** the same as 3.2: click the group note row's note line, double-click it (under the 3.3 setting), or Enter or
  F2; the same box, Auto Note..., Edit Auto Note, Append... for a locked group note, the hint, "Unsaved", Ctrl+Enter, Esc, and save on
  leaving the row, patient or module. Saving writes the group note's `procedure` row and a new `procnote` row, nothing else, through the
  same business method as a procedure's note (section 8) with the group note's checks below.
- **Who may edit:** Group Note's own rule (`GroupNoteSignatures.CanEditNoteText`): a signed group note is edited only by its signer(s) or a
  user with Group Note Edit Signed; plus the procedure rules of 3.2 (locked, audit mode, permissions by date). A refused row is read-only
  with the reason in its tooltip.
- **Signatures:** typing clears the signature, as the Group Note window does, and both signatures when a second one is there (the
  co-signer setting of 3.5), with the same confirmation and `SignatureCleared` alerts to each signer whose signature is cleared.
- **The merge check:** the Procedure Note Merge window when someone saved a newer group note since the row opened, as for a procedure.
- **Signed column:** "Unsigned", or the signer's name; with a second signature, both names ("Dana Devlin, Riley Hughes").
- **Sign Note... (3.4):** signs selected group notes too, in their first signature, with the group note's signature key
  (`GroupNotes.GetSignatureKey`, which covers its procedures). A second signature, when the office uses one, is still signed in the window.
- **Making a group note:** right-click > Group Note makes it as today (the selected procedures, the defaults, the note or the procedures'
  notes when `ProcGroupNoteDoesAggregate` is on) and then opens it **in its row** instead of the Group Note window (question 10).
- **Still in the Group Note window,** opened by right-click > Edit Procedure... on the group note row (3.3): its date, provider and
  clinic, the procedures it covers (Add, Remove), Lock, Invalidate, Delete, and the second signature.
## 4. Claim payments entered in Edit Claim, and Edit Claim not blocking the program

### 4.1 Today

- **Edit Claim** (`OpenPmsDental/Forms/FormClaimEdit.cs`): the procedure grid `gridProc` (a `GridOD`, `MultiExtended`) shows #, Date,
  Prov, Code, Tth, Description, Fee, Billed to Ins, Deduct, Ins Est, Ins Pay, Write-off, Pat Resp (preference), Status, Pmt, Pay Tracking
  (preference) and Remarks, all read-only. The totals under it are the claim's.
- **By Procedure** (`butPayProc_Click`, 1835): needs `InsPayCreate`; refused for Hold for In Process; selects the not-received procedure
  rows (or the unpaid ones) when none are highlighted; refuses rows on a check, already received rows and non-procedure rows; handles
  consolidated ortho payments (the banding claim); copies the rows with status Received, `DateEntry` now, `DateCP` today, Ins Pay set to the
  estimate and the insurance payment plan found (asking when there are several); opens `FormClaimPayTotal` (or `FormClaimPayPreAuth` for a
  preauthorization). On Save it writes each claim procedure at once (`ClaimProcs.Update`), sets the claim to Received with today as Date
  Received, removes supplemental transfers, and offers to mark the remaining rows received.
- **FormClaimPayTotal** (`OpenPmsDental/Forms/FormClaimPayTotal.cs`) is already an editable grid (`OneCell`): Deduct, Allowed, Ins Pay,
  Write-off (only with `InsWriteOffEdit` at the earliest completion date), Pay Tracking, Remarks. Its rules: numbers in 0.00 form; a
  negative write-off only on a supplemental row, and never so the procedure's total write-off goes below zero; the overpayment preferences
  (`ClaimL.AreCreditsGreaterThanProcFee`: initial primary over fee, write-offs over fee, all credits over fee; allow, warn or block); the
  column totals within range; Deductible moves the deductible to the selected row; Write Off writes off each unpaid amount; Pay Labs in
  Canada. On Save: allowed fees saved to the plan's allowed fee schedule (not with Blue Book), a claim snapshot (`ClaimSnapshotEnabled`), a
  claim tracking "received" entry, and an audit entry per changed payment or write-off.
- **Double-click a row** (`gridProc_CellDoubleClick`, 1477): needs `ClaimSentEdit` (or `PreAuthSentEdit`) for a sent or received claim,
  warns once that payments belong to the payment buttons, and opens `FormClaimProc`, whose own rules include `ClaimProcReceivedEdit` (at
  `DateEntry`) and `InsPayEdit` (at `DateCP`) for received rows, and a read-only Ins Pay for a row on a check.
- **Modal everywhere.** All 24 places that open Edit Claim use `ShowDialog`. Some wait for its result: new claims (`IsNew`, Cancel deletes
  the claim; the Account module's unearned-payment allocation after OK; `ClaimL`, `PreAuthL`, the Treatment Plan module), the claim payment
  batch window, the 835 windows, payment plans, the validation windows and the ortho banding claim opened from inside Edit Claim. Others
  only refill afterwards: the Account module (both views) and the Outstanding Insurance, Unfinalized Insurance Payments and Pending
  Supplementals reports, which are themselves non-modal, so today an Edit Claim opened from them blocks the whole program.
- Edit Claim keeps its own patient and family; it reads nothing of the main window's selected patient. Its Cancel asks "Changes will be
  lost"; payments entered with the buttons are already written and stay. It refreshes its claim procedures after each payment window.

### 4.2 Payments typed into Edit Claim's grid

**Columns.** Deduct, **Allowed** (new in Edit Claim; By Procedure has it), Ins Pay, Write-off, Pay Tracking and Remarks become editable
cells; Labs shows in Canada as in By Procedure. Ins Est stays read-only (the estimate is FormClaimProc's). Pat Resp recalculates per row.

**Which rows can be typed into** (per cell, through `GridOD.FuncCellIsEditable`; a read-only cell shows its reason in a tooltip):

| Row | Editable in place |
|---|---|
| Procedure row, not received (including a pending supplemental) | Yes, with `InsPayCreate` (Write-off also `InsWriteOffEdit`). Typing stages the payment (below). |
| Procedure row received or supplemental, not on a check | Yes, with `ClaimProcReceivedEdit` at its `DateEntry` and `InsPayEdit` at its `DateCP` (FormClaimProc's rules); a correction of an entered payment. |
| Row on a check (`ClaimPaymentNum` set) | No: Ins Pay and Write-off read-only, as FormClaimProc has them; Remarks and Pay Tracking editable with `InsPayEdit`. Double-click as today. |
| Total payment row (no procedure), capitation, preauthorization | No. Preauthorizations keep By Procedure's estimates window. |
| Claim on Hold for In Process; sent or received claim without `ClaimSentEdit` | No, with the reason. |
| Ortho auto procedure with consolidated ortho payments | No: the message By Procedure gives, pointing to the banding claim. |

**Staging.** The first edit on a not-received row stages, at once, the rows By Procedure would take with nothing highlighted (every
not-received procedure row of the claim, ortho auto rows excepted), with By Procedure's starting values: status Received, `DateEntry`
now, `DateCP` today, Ins Pay the estimate, the insurance payment plan (asking once when there are several). Staged rows are shaded and
the claim status box shows "Received" in italics until saved. Typed values stay in memory; nothing is written per cell.

**Live totals.** Every keystroke recalculates the row's Pat Resp and the totals under the grid (Deduct, Allowed, Ins Pay, Write-off, Pat
Resp) from the staged values; a total over its range or a row whose credits exceed its fee shows in the theme's warning colour at once.

**Save Payment.** A new button in the Enter Payment group writes the staged rows. It runs By Procedure's Save from the shared class
(section 8), in the same order: number checks, the negative write-off rules, the overpayment preferences (allow, warn, block), the total
ranges, allowed fees (not with Blue Book), the claim snapshot, the claim tracking entry, one audit entry per changed payment or write-off,
`ClaimProcs.Update`, the claim set to Received with Date Received, supplemental transfers removed, and "mark all received?". **Undo**
drops the staged values. **Deductible** and **Write Off Unpaid** in the same group act on the staged rows as By Procedure's buttons do;
**Pay Labs** in Canada. Edit Claim's OK (**Save**) first saves staged payments, then the claim, as today. Closing with staged payments asks
"Save the payment, discard it, or go back"; a forced close (log off, update) discards them, writes nothing half-way, and logs the claim
number.

**Edits after receiving.** An edit to an already received row (correction) is staged the same way and saved with Save Payment: the
same validation, the audit entry (`CreateAuditTrailEntryForClaimProcPayment`), no new snapshot.

**What stays.** As Total, By Procedure (still useful to pay highlighted rows only), Supplemental, Split Claim, the double-click on a row
and its one-time warning, the payment check (Finalize with **This Claim Only** or **Batch**), and every Account module effect. Nothing is
cut.

**Validation summary.** Numbers: the current culture's form, as By Procedure (what staff type); stored values unchanged in kind. Negative:
a write-off only on supplemental rows, never a negative total write-off for the procedure; a negative Ins Pay as By Procedure allows it
today (question 6). Over fee: the office's overpayment preferences at Save, shown live while typing.

### 4.3 Edit Claim in its own window

**Which callers.** Edit Claim opens non-modally where nothing waits for its result: the Account module's double-click on a claim (both
the main and service date views) and the three non-modal reports (Outstanding Insurance, Unfinalized Insurance Payments, Pending
Supplementals). Every other caller keeps `ShowDialog`: a new claim (its Cancel deletes the claim; the unearned-payment allocation follows
OK), the claim payment batch, the 835 windows, payment plans, the validation windows and the banding claim opened from Edit Claim
(question 7).

**One window per claim.** A small registry (`ClaimEditWindows`, in `OpenPmsDental/Logic`) keyed by claim number: opening a claim
already open brings its window forward. A modal caller that finds the claim open in a window says so and brings it forward instead of
opening a second copy. Two different claims may be open at once, of the same or different patients.

**The window.** An ordinary standalone window (minimise, maximise, close, in the taskbar), not owned by the main window, so it can sit
beside it or on another monitor ([visuals-in-own-windows.md](visuals-in-own-windows.md), "Native UI"). Its title names the claim
(patient, date of service, carrier) so staff can tell windows apart. Windows Edit Claim opens itself (By Procedure, FormClaimProc, the
payment check, attachments) stay modal to Edit Claim, as today.

**The main window's patient changes.** Edit Claim closes, asking first to save unsaved payment entries, as every window beside the program
does (owner, 2026-12-02: "Yes, same rule"; [fb2d-windows-beside-the-program.md](fb2d-windows-beside-the-program.md), section 4, rule 5).
This replaces the first answer, which kept Edit Claim on its own patient. Going to the claim's patient from it is not added (question 8).

**Refresh.** When Edit Claim writes (Save Payment, OK, a payment window, delete) it raises one event with the patient and claim numbers.
The main window refreshes the current module if it shows that patient's family (the Account module above all; the Chart and Treatment Plan
modules show claim estimates too); the reports that opened it refill. The provider-payment allocator runs as after the modal window.

**Another workstation.** A window that stays open longer meets other edits more often. Before writing, Edit Claim compares the claim's
and each claim procedure's `SecDateTEdit` with what it loaded; when another workstation changed them, it says so, reloads the rows and
keeps the staged values for the user to review, instead of overwriting (today's checks for a deleted claim stay). This adds no column:
both tables already have `SecDateTEdit`.

**Log off and closing.** The program's close of open windows (`CloseOpenForms`) closes Edit Claim windows; an unforced close asks as
above, a forced close discards staged values only.

## 5. The API rule: why these keep the direct path

CLAUDE.md: "New features take the API path." Both requests are **changes to existing Open Dental windows on Open Dental's own data**, not
new features with data of their own:

- The chart note is Open Dental's `procedure` and `procnote`, written by `Procedures.Update` as Procedure Info writes it; the claim payment
  is Open Dental's `claimproc` and `claim`, written by `ClaimProcs.Update` as By Procedure writes it. The package adds no table, column or
  data, only a second place in the UI that calls the same business methods.
- One writer per table ([openpms-api-mode.md](openpms-api-mode.md), section 1): these tables move to the API only as whole areas, and
  "billing writes stay in the client (completed procedures, claims and claim procedures, payments ...) until the API has its own billing
  engine". Writing a note or a payment through the API while Procedure Info and By Procedure write the same rows directly would make two
  writers.
- When the procedures or claims area moves to the API, these edits move with it, because they call the same business methods the area's
  adapters route.

The two new values, the double-click setting and the Group Note second signature setting (3.5), are the program's own settings in its settings table, edited in the program's Setup (CLAUDE.md,
"Behaviour values are settings").

## 6. Where it lives

Following [ui-organization.md](ui-organization.md), section 6.1:

- **Daily part:** the note typed in its row of the Chart module's Progress Notes list (U3: a patient's record work in its module); the
  right-click items in the Progress Notes menu, Sign Note... among them (U3, an action on the selected rows). Edit Claim's in-place entry in Edit Claim's grid and Enter
  Payment group, beside By Procedure (U3).
- **Setup part:** the double-click setting and the Group Note second signature setting in Setup > Preferences > Chart - General > Procedures page
  (U2), stored in the program's settings table (U9).
- **Attention count:** none (U4). **Shortcut:** none beyond the right-click items (U5). **New module:** none (U6).
- **Names** (U7): "Edit Procedure...", "Open...", "Auto Note...", "Add Procedure...", "Sign Note...", "Save Payment", "Undo",
  "Write Off Unpaid".
- **Visibility** (U8): always shown; a missing permission disables with the reason, never hides.
- **Windows** (U10): no window opens by itself. Edit Claim becomes a standalone window from the callers in 4.3.
- **Open Dental's elements** (U11): the double-click on a procedure and Edit Claim's modality change because staff asked (CLAUDE.md, UI,
  2026-12-02); the right-click items are added above Open Dental's, whose order is kept; Edit Claim's buttons all stay.

## 7. Windows, galleries and the layout grid

| Window | Change | Gallery states (100% and 150%) |
|---|---|---|
| Chart module (`ControlChart`) | The note typed in its row of Progress Notes; five right-click items | A note open in its row (short and long, the row grown and scrolling), unsaved draft, Unsigned and signed rows, locked with Append, read-only with its tooltip, several rows selected; the right-click menu for a procedure and for a commlog |
| Sign Note (`FormSignNotes`, new) | New window | One note, several notes with one refused and its reason, signed with Change User |
| Procedure Note Merge (`FrmProcNoteMerge`) | Opened from the row and from Sign Note too; no layout change | Not re-shot |
| Group Note (`FormProcGroup`) | The second signature box hidden by the setting | The window with the setting off and on |
| Setup > Preferences | Two settings on the Chart - Procedures page | The page |
| Edit Claim (`FormClaimEdit`) | Editable cells; the Allowed column; Save Payment, Undo, Deductible, Write Off Unpaid (and Pay Labs, Canada) in Enter Payment; non-modal, its title | Sent claim before editing; staged rows with live totals; a refused cell with its tooltip; a row on a check; an overpayment warning; received claim after Save Payment; Edit Claim beside the main window |

The Enter Payment group grows by the new buttons; the procedure grid keeps its width and takes the Allowed column within it (`GridColumnFit`
holds the other columns). Both windows stay on the layout grid ([port note UI-12](../port-notes/UI-12.md); `GridRulesTests`,
`FinalSweepTests`): the Chart module's panels never shrink below today's minimums, nothing is cut at 100% or 150%, fonts and colours from
`UiTheme` (the staged shading and the warning colour are theme tokens). The galleries are audited and fixed before the owner sees them;
approvals go to [approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv).

## 8. Code structure and tests

Logic out of the windows, so it is tested without a window or a database where it can be:

- **`ProcNoteEditing`** (`OpenPmsDentalBusiness`, new file, `#nullable enable`): `CanEdit(procedure, user permissions, date rules, isAudit)`
  with the reason; `IsSaveNeeded`; `Save(procedure as loaded, note, user, signature)` (re-read, permission recheck, the merge decision
  through `ProcNoteMerges`, `Procedures.Update` with the note fields only, the log entry). The window part (merge window, confirmation,
  alert) stays in a thin `ControlChart` partial file (`ControlChart.NoteInRow.cs`) with the note box laid over the row. Signing several
  notes is `ProcNoteEditing.Sign(notes, signer, signature)`, which returns each refused note with its reason; `FormSignNotes` only shows it.
- **`ClaimPayEntry`** (`OpenPmsDentalBusiness`, new file): the rows By Procedure takes, their starting values, which cells are editable
  and why, the staged values, Pat Resp and totals, the number and write-off checks, Deductible, Write Off Unpaid, Pay Labs, and the save
  sequence. `FormClaimPayTotal` and Edit Claim both call it; By Procedure's behaviour is unchanged, which its existing tests and new
  parity tests show. Message boxes stay in the windows (the overpayment check returns its result and text).
- **`ClaimEditWindows`** (`OpenPmsDental/Logic`): the registry and the changed event. Not static mutable state: one instance owned by
  the main window and passed to the callers.
- Tests: a new assembly **FB2Tests** (`[assembly: DoNotParallelize]`, it uses scratch databases): note editing rules (each permission,
  locked, completed with date limits, audit mode, signature cleared, merge needed or not, older automatic merge, one new `procnote` row per
  save and nothing else changed); claim payment entry (row editability table of 4.2, staging matches By Procedure's values, totals, each
  validation, the save sequence writes the same rows, snapshot, tracking and audit entries as By Procedure for the same input, concurrency
  refusal); the registry (one window per claim). The existing suites that cover these areas run too: `BCLAIMTests`, `BPROCTests`,
  `GroupNoteTests`, `InsuranceTests`, `M2NOTESTests`, `M2CLAIMRCVTests`, `UiRefreshTests` (`GridRulesTests`, `FinalSweepTests`) and
  `WindowChecksTests`.
  `-Mode Full` at the gate, as for any UI change.

## 9. Risks

- **Data integrity of payments.** Two places entering the same payment could drift; one shared class (`ClaimPayEntry`) and parity tests
  against By Procedure prevent it. Staging writes nothing until Save Payment, and Save Payment writes in By Procedure's order, so a refused
  check leaves the database as it was.
- **Insurance estimates.** Saving a received payment changes what later estimates and secondary claims see (26.1's recalculation after a
  claim is received). The save path is By Procedure's and Edit Claim's OK path, unchanged, so the effects are the same; typing a note in
  its row never changes a procedure's status or fee, so it never recomputes estimates.
- **A longer-open Edit Claim** meets other workstations' edits; the `SecDateTEdit` comparison refuses to overwrite. A claim deleted by
  another workstation is handled as today.
- **Audit.** Every note save is a new `procnote` row; every payment change gets By Procedure's audit entry; the security log entries
  carry IDs and codes only, never note text or names.
- **Signatures.** An edit in the row clears a signature as in Procedure Info; the confirmation and the alert to the signer stay, so a
  signed note cannot be changed silently. Auto-saving on leaving the row could create more `procnote` rows than today; that is the note's
  history working as designed (question 5).
- **The grid control.** Edit Claim needs editable cells with multi-row selection kept (By Procedure, Supplemental and Split Claim use the
  highlighted rows). `GridOD` gets an opt-in property (off by default) letting a click on an editable cell open its editor in
  `MultiExtended` mode; every other grid is unchanged, and the grid's tests cover both modes. It changes a shared control in
  `OpenPmsDentalBusiness`, so it is built first, alone.
- **Habits.** Staff used to Open Dental's double-click lose nothing: Procedure Info is one right-click away, and the setting restores
  the double-click.

No schema change: no table, column, key or row of Open Dental's tables; the two settings are in the program's own settings table
(`SchemaVerifier` unaffected).

## 10. Steps

Each step builds, runs its targeted suites and commits; the gate at the end of each part.

1. **FB-2a.1 Grid.** `GridOD` editable cells in `MultiExtended` mode (opt-in), with tests.
2. **FB-2a.2 Note logic.** `ProcNoteEditing` and its tests.
3. **FB-2a.3 Note in the row.** The note box over the row and the row's height, the save triggers, the draft kept across refreshes, the
   row refresh; the double-click change and its setting; the right-click items (Edit Procedure... from one shared method, Auto Note...,
   Add Procedure..., Open..., Sign Note...); `FormSignNotes`; the Group Note second signature setting.
4. **FB-2a.4 Claim payment logic.** `ClaimPayEntry` taken out of `FormClaimPayTotal`, By Procedure moved onto it with parity tests.
5. **FB-2a.5 Edit Claim in place.** Editable cells, staging, live totals, Save Payment and the buttons, close handling, concurrency checks.
6. **FB-2a.6 Edit Claim non-modal.** `ClaimEditWindows`, the five callers of 4.3, the refresh event, log-off handling.
7. **Galleries** at 100% and 150% for section 7, audited and fixed, then to the owner.
8. **Docs.** A port note in `docs/port-notes/` linking this design; how-to guides with screenshots in `docs/how-to/` (editing chart notes
   in the Chart module; entering a claim payment in Edit Claim), listed in the [how-to index](../how-to/README.md); the release notes; the
   project site's feature page if it lists these modules.

## 11. Questions for the owner

**Round 2, staff's look at the mocks (owner, 2026-12-02):** "Chart Notes: the area to edit notes is too small"; "the notes are editable
directly in the Default View area" (3.2, mock 1); "only one signature is needed and it's the doctors signature"; "patients don't need to
sign any notes. patient only signs consents and other forms through the tablet. we can design openpms and tablet app intergration in the
future"; as cards: the doctor signs with "Right-click > Sign (Recommended)" (3.4, mocks 5 and 6), Group Note's second box "Hide it by a
setting (Recommended)" (3.5). Approved: "Progress notes right-click menu - approved", "Claim payments typed into Edit Claim - approved",
"Edit Claim in its own window - approved"; round 2's mocks: "all approve". This replaces question 1's answer below (the pane).

**From the owner's look at the mocks (2026-12-02):** "the signature window is not useful b/c patient can't sign direclty on the
openpms computer. They sign on the tablet. We should think about OpenPMS program and tablet, but not in this session today". The note
pane has no signature box for now (owner: "remove the signature box for now"; mock 1, callout 2 says so); how signing works between the
program and the practice's tablet is to be designed separately.


**Answered (owner, 2026-12-02, as cards):** the note is edited in a pane under the grid ("A pane under the grid (Recommended)"); the
right-click menu offers Edit Procedure..., Auto Note..., Add Procedure... and Delete ("Edit, Auto Note, Add, Delete (Recommended)");
double-click edits in the pane, with an office-wide setting for the old window ("Edit in the pane, a setting (Recommended)"); a note saves
when the user leaves it ("Save on leaving (Recommended)"). The other questions were not asked and take their recommendations: procedure
notes first, commlogs later; By Procedure's validation kept exactly; the Account module and the three reports open Edit Claim non-modal;
no Go to patient for now; every not-received row staged on the first edit.

The questions as asked:

1. **Where is the note typed: a pane under the grid, or the grid's own note line?** Recommendation: **the pane.** It holds a long note,
   the signature box and the Auto Note buttons, keeps the grid's multi-row selection for its menu, and stays put while staff click the
   tooth chart. Typing on the note line would need a new editor inside the paging grid and still a place for the signature.
2. **Which notes: procedure notes only, or commlogs too?** Recommendation: **procedure notes in FB-2a**, commlog notes (`commlog.Note`,
   with its own signature) as a follow-up if staff ask; group notes keep their window (their second signature has its own rules).
3. **"Add/remove procedures" in the right-click menu:** read as **Edit Procedure...** (the old double-click), **Add Procedure...** (the
   procedure code list for the selected teeth) and the existing **Delete** as remove. Recommendation: **yes, confirm with staff**; if they
   meant something else (for example attaching procedures to a group note), that is a small change to step 3.
4. **The double-click setting: office-wide or per user, and its default?** Recommendation: **office-wide, default "edit the note
   here"**, in the program's settings table; per user later only if staff disagree among themselves.
5. **Save on leaving the note, or ask?** Recommendation: **save on leaving** (another row, patient or module), Esc to drop a draft, no
   question unless a merge or a signature needs one. Asking every time would bring back the window staff want gone.
6. **Claim validation: keep By Procedure's rules exactly, or add a check that Ins Pay is not negative on a non-supplemental row?**
   Recommendation: **keep By Procedure's rules exactly** in FB-2a, so the two entries agree; a stricter check would be a separate decision
   for both.
7. **Which Edit Claim callers become non-modal?** Recommendation: **the Account module (both views) and the three non-modal insurance
   reports**; new claims and the batch, 835, payment plan and validation windows stay modal, because they act on its result.
8. **Edit Claim and the main window's patient:** when the main window moves to another patient, should Edit Claim offer "Go to patient"?
   Recommendation: **no in FB-2a**; the title names its patient and nothing in it depends on the main window. Add it if staff ask.
9. **Edit Claim's in-place entry on a claim not yet received: stage every not-received row on the first edit (as By Procedure with
   nothing highlighted), or only the rows typed in?** Recommendation: **every not-received row**, so the result is the same as By Procedure
   and "mark all received" is rarely needed; By Procedure stays for paying only highlighted rows.

**Round 3 (owner, 2026-12-03):** group notes typed in their row (3.6, mock 7). Asked:

10. **A new group note: open it in its row, or in the Group Note window as today?** Recommendation: **in its row**, the same as typing
    any other note; the window stays one right-click away for the date, provider and the procedures it covers.
11. **The second signature: keep it in the Group Note window only?** Recommendation: **yes**; the row and Sign Note sign the first
    signature (the doctor's), and the co-signer setting stays off by default (3.5).

**Answers (owner, 2026-12-03):** mock 7 approved ("ok, looks good"); 10: a new group note opens for typing in its row; 11: the second
signature is signed only in the Group Note window. Edit Claim shows a staged payment both ways, the shaded rows and the italic Received
status (4.2); the Signed column says "Unsigned" for a note nobody signed.
