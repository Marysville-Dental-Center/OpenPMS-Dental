# The provider's pictures and narrative for the claim: one choice per tooth, a preview, help with the narrative (PROC-ATTACH-UX)

Status (2026-12-19): **built** ([port note PROC-ATTACH-UX](../port-notes/PROC-ATTACH-UX.md)), for release 0.5.1; the built gallery
approved with that release (G-PROC-ATTACH-UX, "Approve and release", 2026-12-19). Owner decisions:
[owner-questions.md](../decisions/owner-questions.md#the-providers-pictures-and-narrative-for-the-claim-2026-12-19). It changes the
window **Attachments for the Claim** (CH-AUTO-3, [clearinghouse-automation-program.md](clearinghouse-automation-program.md) part D,
[port note CH-AUTO-3](../port-notes/CH-AUTO-3.md)); what the window is for, when it opens, who completes and what the API keeps stay as
they are.

## Why

The owner asked to make the flow intuitive for a provider who picks X-rays and writes a narrative for the claim. A review of the window as
built (2026-12-19) found:

1. A crown and its build-up on the same tooth, completed together, each need their own pictures and narrative, and **Complete**
   completes one procedure. The provider picks the same pictures and writes the same narrative twice.
2. Which procedure the pictures and the narrative belong to is said only in the line above them; the grid's selection changes it.
3. There is no large view of a picture, so the provider cannot check that an X-ray shows the tooth.
4. The grid lists procedures that need nothing (a cleaning beside the crown).
5. "Still missing: radiographs" stays while the suggested X-rays are ticked: it is the last saved state, not the choice on screen.
6. The narrative box says neither which payer needs a narrative nor for which procedure, and offers no help with typing it.
7. When no X-ray of the tooth was taken in the 12 months before, the window says nothing, and there is no way to take one and come back.

The three buttons (**Complete**, **Save Draft**, **Later**) and the question on closing stay as they are (the owner: "Keep all three").

## The window, changed

- **One row for each tooth** (the owner: "Share, can separate (Recommended)"). Procedures completed together that are waiting for this
  provider and are on the same tooth (or the same area, such as a quadrant), with the same date, are one row: "D2740, D2950", tooth 3,
  what their payers need together, their state. They share one choice of pictures and one narrative, and **Complete** completes them all.
  A **Separately for each procedure** box under the grid splits the selected row into one row for each procedure, each with its own choice
  (starting from the shared one); clearing it joins them again, when their choices are the same. Procedures that differ in their choice
  (a draft saved separately before) start separate.
- **Only what needs something:** procedures whose state is Not needed are not listed. The window's title line says "2 procedures on
  tooth 3 need pictures or a narrative for the claim".
- **What the pictures are for:** the header of the pictures and of the narrative names the row: "Pictures for D2740, D2950 (tooth 3)",
  "Narrative for D2740, D2950 (tooth 3)".
- **A preview:** the picture under the mouse, or the one last clicked, shows large on the right, above the narrative, as in Attach Images
  (its preview and `FormImageSelectClaimAttach.MakeThumbnail`'s drawing). The window grows to make room; it never shrinks.
- **Ticks that show:** a ticked picture has a tick mark in its corner, as well as its frame, and the pictures header says how many are
  ticked ("3 ticked").
- **What the payers need, now:** the needs line lists each need with what is chosen on screen: "Radiographs: 3 pictures ticked",
  "Narrative: not written yet". While the choice is not saved, it says "The payers' check runs when you save the draft or complete", in
  place of the API's "Still missing", which is shown again from what the API answers after **Save Draft** or **Complete**. The program
  does not decide what kind a picture is (the API does).
- **No X-ray to suggest:** when a payer needs radiographs and the API suggests none, the pictures area says "No X-ray of tooth 3 from the
  last 12 months. Take one in Imaging, then click Refresh." **Refresh** reads the procedure's attachments and the patient's pictures
  again, and ticks the API's new suggestions where nothing was chosen yet (the API suggests the newest of the last 12 months up to now, a
  picture taken today included).
- **The narrative** (the owner: "Yes, Quick Paste (Recommended)"): the box is the program's text box with spell check and Quick Paste
  (`ODtextBox`, `QuickPasteType` Claim, the phrases Edit Claim's note uses). Its header says which payer needs it: "Narrative for D2740,
  D2950 (tooth 3), needed by the primary payer". A **Quick Paste** button beside it, and the box's right-click menu, insert the provider's
  own phrases. Nothing is written for the provider.

## What the program writes

- A shared choice is written for each procedure of the row: `putProcedureAttachments` with the same pictures and narrative for each, and
  **Complete** calls `completeProcedureAttachments` for each, in the row's order. When one is refused, the others that succeeded stay
  completed, and the window says which one was refused and why (the API's words); the row splits to show each procedure's state.
- **The claim's narrative:** when the program makes the claim (`ClaimL.CreateClaim`), it follows the API's rule for the claims it makes:
  each procedure's narrative trimmed, an exact duplicate dropped, the rest joined by a line break (`\r\n`) in the claim's procedure
  order, so a shared narrative is on the claim once, on both sides.
- Nothing changes in the API's operations.

## To settle with the API's specification

Asked of the specification session on 2026-12-19, and answered the same day:

1. The API, making a claim, trims the narratives, drops an exact duplicate and joins the rest with `\r\n` in procedure order into
   `claim.Narrative`, which the 837, a mailing and a payer's site all read: a shared narrative is there once. The program does the same.
2. Completing a row's procedures one after another is fine: the claim is held, naming the procedures still waiting, until the last is
   completed, then sent once; each procedure's alert closes by itself. (Between the two calls the held reason changes, so a second
   `claim.held` event is sent; nothing goes out twice.)
3. The suggestion does not depend on the procedure's date: the newest bitewing, periapical and panoramic of its teeth from the last 12
   months up to now, today included, before or after completion. Nothing marks a picture pre-op.

## Tests

- Grouping: same tooth and date together; different teeth, dates, providers or states apart; quadrants and arches; a draft that differs.
- Split and join; a shared choice written to each procedure; a refusal half-way.
- The needs line from the choice on screen; the no-X-ray line; Refresh keeping a choice already made.
- The claim's narrative without duplicates.
- The gallery: the window before and after, at 100% and 150%: a crown and build-up on tooth 3 sharing a row, a split row, and a tooth with
  no X-ray, with fictional patients and pictures.
