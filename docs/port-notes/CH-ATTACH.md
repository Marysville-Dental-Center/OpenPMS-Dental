# CH-ATTACH: claim images through the OpenPMS API (built)

Design: [clearinghouse-followups.md](../specs/clearinghouse-followups.md), section 9, decided by the owner on 2026-12-10 ("Claim window",
question 5: the claim window stays the one place a claim's images are attached, and changes for the API connection only). It follows
[CH-API](CH-API.md) and [CH-270](CH-270.md). No schema change; the API client is not touched (no operation is called).

## Done

For a claim whose clearinghouse is the OpenPMS API (`CommBridge` `OpenPmsApi`); every other connection is unchanged.

- **The rules, out of the window** (`OpenPmsDentalBusiness/Eclaims/OpenPmsApiClaimAttachments.cs`): the connection test, the attachment ID
  (`OPMS` and the claim number, written invariantly), the files the API prints (JPEG, PNG, BMP and GIF, by extension), the refusal's
  reason, the Send Claims warning, and when a claim has something attached (an image, a count, or the EoB, Narrative, Perio Chart or Misc
  Support Data box; By Mail and Electronically alone are not attachments).
- **The 837's PWK** (`X837_5010`): written when the claim has an image attached in Edit Claim or, as before, a count or a box; `PWK01`
  from the boxes and counts as Open Dental writes it, `OZ` (support data) for images alone; `PWK02` `EL`, or `BM` with By Mail; `PWK06`
  always the program's ID (never `00`). A stored attachment ID alone writes no PWK, and is not put at the start of the claim note.
- **Send Claims' checks** (`X837_5010.Validate`, the Warnings column): images count as attachments, so By Mail warns as for counts; a
  file the API cannot print is a warning naming its kind, never the file (`Attached file the OpenPMS API cannot print (.pdf)`); "Attachment
  ID missing" and "Attachment type missing" never come for this connection. A warning never blocks the send.
- **Edit Claim's Attachments tab** (`FormClaimEdit.Attach_ShowOpenPmsApi`): the NEA/Manual page is shown and DentalXChange and EDS are
  disabled; the attachment ID shows the program's, read only, labelled "(made by Open PMS)"; the Attached Images line reads "Images in this
  list go to the payer with the claim through the OpenPMS API (by mail when the claim is faxed)."; **Add** refuses a file the API cannot
  print, with the reason. On save, the claim keeps the program's ID while it has something attached, else none.
- **The tab's layout, for every connection:** the Attached Images group was cut at the attachment tab control's right edge (its Perio and
  Export buttons hidden, its line cut at 150%). The tab control is 241 px wider and the group, its line, its list and its buttons 112 px
  wider or further right, so the whole group shows; the window's size is unchanged.

## Choices made

- **Electronically by default:** a claim with neither By Mail nor Electronically saved shows Electronically for this connection (Open
  Dental's default is By Mail), so the images go unless staff choose to mail them.
- **Images only:** the allowed files are the image kinds the API prints; Open Dental's image picker also offers TIFF, TGA, EMF, WMF and
  others, which are refused with the reason. The picker has copied the file to the A to Z folder's `EmailAttachments` by then; the copy
  stays, unattached, as for a cancelled attachment in Open Dental.
- **The ID is shown, not stored, until there is something attached:** the window shows `OPMS` and the claim number at once; the claim's
  `AttachmentID` holds it only while the claim has an attachment, and the 837 writes the ID from the claim number in any case, so an
  older claim with an ID typed for another service still sends the program's.
- **The page's first line stays** ("The attachments indicated here must be sent separately."): it is still true of the counts and boxes,
  which describe what the practice sends itself.

## The requirement warnings (2026-12-10, after the service built the operation)

- **The client:** `getClearinghousePayerAttachmentRequirements` added to `tools/api-client/operations.txt` and `ApiModels.g.cs`
  regenerated at the same specification pin (the operation was already in it); `ClearinghouseApiClient.GetAttachmentRequirements`, with its
  own served check (an API without it gives no warning).
- **The rules** (`OpenPmsDentalBusiness/Eclaims/OpenPmsApiAttachmentRequirements.cs`, new): the report types a claim shows (EoB `EB`, Perio
  Chart `P6`, Narrative box or narrative text `03`, Misc Support Data, images in the list or an image count `OZ`, an image count `XP`,
  radiographs `RB`, models `DA`); the API payer of the claim's carrier (the payer listing the CarrierNum, else its electronic ID, ignoring
  case); the warning ("Payer requires radiographs for D2740/D2750; a narrative for D2750"), required types only, never the recommended ones
  or the note; one call per payer and code set (codes sent upper case, sorted); a refusal, an unreachable API or an API without the
  operation ends the checks with the warnings found so far, logged with IDs only.
- **Send Claims** (`FormClaimsSend.ValidateClaims`): for the API connection, the claims that passed validation get the warning appended to
  their Warnings, after XConnect's place in the same loop; never a Missing Info, never blocking the send.
- No visual change: text in the existing Warnings column, so no gallery.

## Left

- The payer's `AttachmentLimits` could replace the fixed list of printable kinds; not served yet.
- Images bound for a payer's site wait for the service (its C3); the API fails such a claim with its reason today.

## Tests

- `OpenPmsApiTests` `AttachmentRequirementsTests` (5): the types a claim shows, the payer found by carrier then ID, the warning's words, the
  calls to the fake API (one per payer and code set, the query `ProcCodes=D1110%2CD2740`, a payer the API does not know, a claim without
  codes), and an API without the operation, refusing or failing.
- `OpenPmsApiTests` `ClaimAttachmentsTests` (6): the connection test, the ID in two cultures, the printable kinds in any case (PDF, TIFF,
  TGA, EMF, no extension and empty names refused), the refusal's reason for each kind, the warning naming kinds and never files, and when a
  claim has something attached.
- `GoldenOutputTests` `X837AttachGoldenTests` (4), on the fixture claim, put back after each: images alone write `PWK*OZ*EL***AC*OPMS<n>`
  for the API and no PWK for another 5010 clearinghouse; radiographs by mail write `PWK*RB*BM***AC*OPMS<n>` for the API and `...AC*00` for
  the other; nothing attached writes no PWK for the API even with an ID stored (and none in the claim note), while the other still writes
  its PWK for a typed ID; the checks warn of a PDF without its name and never ask the API connection for an ID, while the other connection's
  checks are as before. The 837 goldens (`X837GoldenTests`) pass unchanged.
- The gate (2026-12-10, a full build with analyzers, with CH-270): the same suites and counts as [CH-270](CH-270.md#tests), none failed;
  `LayoutSnapshotTests` with the snapshot rewritten for the tab's new sizes (`Data/layout-snapshot/pilot.tsv`).

## Gallery

G-CH-ATTACH: Edit Claim's Attachments tab on its NEA/Manual page with two fictional images and two radiographs, for another connection
and for the API connection, before and after, at 100% and 150% (`FormClaimEdit#attach`, `OPMS_UI_CHATTACH_GALLERY_STATE`,
`tests/UiRefreshTests/ClaimAttachGallery.cs`). The how-to's picture is the after picture for the API at 100%, cropped to the tab
([how-to](../how-to/send-claims-through-the-openpms-api.md#attachments)). Approved by the owner on 2026-12-10 (`approved.tsv`, after at
b998ed67c).

No new UI element ([ui-organization.md](../specs/ui-organization.md)): the texts and states of Edit Claim's existing attachment controls
change for this connection.
