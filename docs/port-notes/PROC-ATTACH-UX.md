# PROC-ATTACH-UX: the provider's pictures and narrative for the claim, one choice per tooth (built)

The design: [procedure-attachments-flow.md](../specs/procedure-attachments-flow.md); the owner's decisions of 2026-12-19
([owner-questions.md](../decisions/owner-questions.md#the-providers-pictures-and-narrative-for-the-claim-2026-12-19)). It changes
Attachments for the Claim of [CH-AUTO-3](CH-AUTO-3.md). For release 0.5.1. No schema change; the API's operations and the generated client
are unchanged.

## Done

- **The rows** (`ProcedureAttachmentsRows`, business library, no database or window): a procedure's place from its tooth, range and surface
  fields (`GetPlace`: a tooth, teeth, or an area such as a quadrant, an arch or a sextant; kept on `ProcedureAttachmentsEntry.PlaceKind`
  and `PlaceKey`, read by `ProcedureAttachmentsWindowData`). Procedures read, waiting for their provider (Needed or Draft), with the same
  place, date and provider are one family; `Build` leaves out the Not needed ones, gives the family's Needed procedures the API's
  suggestions of all of them (once each), and puts the family on one row when their choices are the same (else one row each, still one
  family). `Split`, `Join` (only when the choices are the same), `SetPictures` and `SetNarrative` (written to each procedure of the row),
  `SplitWhereTheyDiffer` (after Save Draft, Complete or Refresh). The words: the title line, the pictures' and the narrative's headers,
  what the payers require with what is chosen on screen (`GetNeedsNowText`: every picture kind counted as the pictures ticked, the program
  classifies none), the check line (`GetCheckText`: "The payers' check runs when you save the draft or complete" while unsaved, else the
  API's Still missing), the no-X-ray line (radiographs required, no suggestion). `Complete` (each procedure of the row the user may
  complete, in order, with `ProcedureAttachmentsLogic.Complete`; one line per refusal naming the procedure, in the API's words) and
  `Refresh` (each procedure read again; the new suggestions ticked only where the row had no picture chosen; the narrative on screen kept).
- **`ProcedureAttachmentsLogic`:** `GetNeedsText` and `GetNeedsShort` for several procedures together (each payer's types once);
  `NormalizeNarrative` and `NormalizeLineBreaks` (the program's text box gives "\n"; the narrative is compared and sent with "\r\n").
- **`ProcedureAttachmentsWindowData.ReadPicturesAgain`:** the patient's pictures read again for Refresh, the choices left alone.
- **The window** (`FormProcedureAttachments`, 1232 x 736, was 1008 x 640; on the layout grid): the grid's title is the title line ("2
  procedures on tooth 3 need pictures or a narrative for the claim") and its rows are `ProcedureAttachmentsRow`s; **Separately for each
  procedure** under it; the needs; "Pictures for D2740, D2950 (tooth 3): 3 ticked" over the pictures with the no-X-ray line under it and
  **Refresh** beside it; the preview on the right (the picture under the mouse, or the one last clicked; `FormImageSelectClaimAttach.MakePreview`,
  now internal, read off the UI thread, only the newest shown) with its date and teeth above it; "Narrative for D2740, D2950 (tooth 3),
  needed by the primary payer" with **Quick Paste** beside it; the narrative in an `ODtextBox` (`QuickPasteType` Claim, spell check, its
  own right-click menu; `ODtextBox.ShowQuickPaste` is now public for the button). **Complete**, **Save Draft**, **Later** and the question
  on closing are as they were.
- **`ThumbnailPicker`:** a ticked picture (`IsClickToggling`) has a tick in its corner (an Accent disc with a TextOnAccent check mark,
  `SIZE_TICK_96`), as well as its frame. Attach Images, which selects rather than ticks, is unchanged.
- **The claim's narrative:** `ClaimL.CreateClaim`'s copy (`ProcedureAttachmentsClaim.GetCarried`) already followed the API's rule
  (trimmed, an exact duplicate dropped, joined with "\r\n" in the claim's procedure order); no code change, tests added for a shared
  narrative.
- **Tests:** `OpenPmsApiTests.ProcedureAttachmentsRowsTests` (grouping by tooth and date, other teeth, dates, providers and states apart,
  quadrants and arches, a draft that differs; split and join; a shared choice written to each procedure and Complete one after another with
  a refusal half-way, against `FakeProcedureAttachmentsApi`; the needs line, the headers, the check line, the no-X-ray line; Refresh keeping
  a choice made; the line breaks; a shared narrative once); `UiRefreshTests.ProcedureAttachmentsWindowTests` (the shared row, someone else,
  a tick and a narrative written to both, split and join, a draft that differs, no X-ray, the narrative box);
  `BCLAIMTests.ProcedureAttachmentsClaimDbTests.ApplyToClaim_ASharedChoice_IsOnTheClaimOnce`.
- **Gallery G-PROC-ATTACH-UX** (`ProcedureAttachmentsGallery`, FitGallery): `pa-provider` (a crown and its build-up on tooth 3 sharing a
  row, a periapical previewed), `pa-split` (the row split, the build-up with its own choice and narrative), `pa-noxray` (a crown on tooth
  19 with no X-ray from the last 12 months), `pa-assistant` (someone else), before and after, at 100% and 150%, fictional patients and
  drawn films. Approved by the owner with release 0.5.1 (G-PROC-ATTACH-UX, 2026-12-19, "Approve and release"; rows of approved.tsv at
  26224aeac, replacing G-CH-AUTO-3's pa-provider and pa-assistant rows).
- **Docs:** the how-to [Send claims through the OpenPMS API](../how-to/send-claims-through-the-openpms-api.md#attachments-chosen-when-the-procedure-is-completed)
  and its picture `howto-procedure-attachments.png`, [ui-organization.md](../specs/ui-organization.md) row 69,
  [clearinghouse-automation-program.md](../specs/clearinghouse-automation-program.md) part D, the release notes, the roadmap; the layout
  snapshot and the element inventory.

## Differences from the design

- **The title line** is the grid's title bar (the window's top line), not a label of its own.
- **Complete tries every procedure of the row:** a refusal does not stop the ones after it; those that succeed stay completed, and the
  message names each one refused. The design says the others stay completed; trying the rest saves the provider a second click when the
  refusal is about one procedure only.
- **What shares a row:** procedures still Needed share the API's suggestions of all of them; a Needed and a Draft procedure share only when
  their choices are the same. A completed procedure is always on its own row.
- **Joining** procedures whose choices differ is refused with a message ("Make them the same to share them, or keep them separate"), and
  the box stays ticked.
- **The preview** has a caption above it (the picture's date and teeth, as under its tile), so the provider sees which picture it is.
- **The needs** keep each payer's line ("Primary payer: radiographs, a narrative") above the line of what is chosen on screen.
- **The hint** says the suggestions are from the last 12 months (the specification's answer of 2026-12-19), not the 12 months before the
  procedure; part D of clearinghouse-automation-program.md says so too.
- **A window for procedures that all need nothing** says so in a message instead of opening empty (the work list's entries all wait, so it
  is not expected to happen).
- **Refresh's "nothing chosen"** is no picture chosen: a narrative typed while waiting for the X-ray does not stop the new X-ray being
  ticked.
