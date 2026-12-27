# CH-AUTO-3: the attachment prompt at completion, and a claim carrying its procedures' attachments (program part, built)

The design: [clearinghouse-automation-program.md](../specs/clearinghouse-automation-program.md), part D; the owner's answers:
[owner-questions.md](../decisions/owner-questions.md#ch-auto-the-work-list-the-attachment-prompt-its-images-and-payers-2026-12-16)
(2 "Provider only", 3 "Newest, last 12 months (Recommended)", 4 "Both (Recommended)"). The API's part: the specification
OpenPMS-Dental-API `adece29` (the feature `ProcedureAttachments` on `/procedurelogs`), built by OpenPMS-Dental-API-Service `1e672f8`.

The window was changed since by PROC-ATTACH-UX ([port note](PROC-ATTACH-UX.md)): one row for the procedures on one tooth, a preview,
ticks, what is chosen on screen, Refresh, the narrative with spell check and Quick Paste. What follows is the window as CH-AUTO-3 built it.

## Done

- **Attachments for the Claim** (`FormProcedureAttachments`, a new window on the layout grid, themed): the procedures (date, code, tooth,
  description, what the payers need, provider, state), for the one chosen what each payer needs in the specification's words (primary and
  secondary, `OpenPmsApiAttachmentRequirements.GetTypeName`) and what is still missing, the patient's pictures as Attach Images shows them
  (`ThumbnailPicker` with click-to-tick, `ClaimAttachPictures`: images and DICOM files, under the folders chosen for claims), and an empty
  narrative box. **Complete** only for the user linked to the procedure's provider (anyone else reads who completes; the API's 403 is shown
  in its words), **Save Draft** for anyone, **Later**; closing with an unsaved change asks whether to keep it as a draft.
  `ShowForProcedures(owner, patNum, procNums)` is the entry point for the work list's `CompleteAttachments` action.
- **The images ticked are the API's suggestions** (`SuggestedDocNums`, while nothing is chosen), so the window and the API agree; the
  program classifies no picture itself. A draft or a completion opens with its own choice.
- **The prompt at completion** (`ProcedureAttachmentsPromptL`): `InventoryTracking.ProcCompleted`, raised for every procedure completed in
  the program (inventory tracking on or off; `ProcSetComplete` still only while it is on), is collected by `MaterialsUsedL` from every path
  (Chart's Set Complete, Edit Procedure, an appointment set complete, the Account module), which after the Materials used panel calls the
  prompt. With the API set up and the user linked to a provider, the procedures of that provider billed to insurance
  (`ProcedureAttachmentsLogic.HasInsurance`) are read in the background (`ProcedureAttachmentsWindowData.LoadForPrompt`); the window opens
  once per patient for those whose attachments wait (Needed or Draft). Nothing else asks anything or blocks: another user, no insurance,
  the API not set up, not serving the feature or not answering.
- **A new claim carries the completed attachments** (`ProcedureAttachmentsClaim`, called by `ClaimL.CreateClaim` right after
  `AccountModules.CreateClaim`, in a progress window): when the API serves the feature, each procedure's Completed images become the
  claim's `claimattach` rows and files (as Attach Images writes them: `ClaimAttachImage`, a DICOM file as an 8-bit JPEG copy, the kind in
  `ClaimAttachKinds`), each image once, and the narratives the claim's narrative, joined in the claim's procedure order. Copied once, at
  creation; an image of another patient is refused. Not served: the claim is made as before. Not
  answering, or refusing the read: it is made without them, which is said once for the claims of the action ([SILENT-READS](SILENT-READS.md), Claims).
- **No security log is written by the program for a completion**: the API writes it (ProcComplEdit, under the provider).
- **Tests:** `OpenPmsApiTests.ProcedureAttachmentsTests` (get, Save Draft with If-Match and a blank narrative as null, Complete by the
  provider and by someone else, missing items, 412, who is asked, insurance, the starting choice, the payers' words, the carry's rules and
  order, the wiring) with the fake `FakeProcedureAttachmentsApi`; `UiRefreshTests.ProcedureAttachmentsWindowTests` (the provider's and
  someone else's window, a draft, ticking a picture); `BCLAIMTests.ProcedureAttachmentsClaimDbTests` (the files, rows, kind and narrative
  carried; nothing carried); `InventoryTests.ProcedureMaterialsTests.ProcCompleted_IsRaisedAlsoWhileTrackingIsOff`. Gallery G-CH-AUTO-3
  (the window, the provider's and an assistant's, 100% and 150%; `ProcedureAttachmentsGallery`).

## Not done here

- Canadian secondary claims made by CDAnet (`Canadian.cs`, straight into `AccountModules.CreateClaim`) and preauthorizations carry
  nothing.
- Edit Claim's line that a changed attachment or narrative reopens the claim's completion: with the claims move (the API's gate).
