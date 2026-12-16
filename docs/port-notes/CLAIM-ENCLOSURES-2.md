# CLAIM-ENCLOSURES-2: radiographs from the attached images, and a By Mail warning (built)

Design: [claim-enclosures.md](../specs/claim-enclosures.md), section "Radiographs from the attached images", from the owner's answers of
2026-12-16 ("Yes, API connection only"; "Yes, warn at send"). Follows [CLAIM-ENCLOSURES](CLAIM-ENCLOSURES.md). For the OpenPMS API
connection only; the API needs no change.

## Done

- **The image's type** (`ClaimAttachKinds`, new, `OpenPmsDentalBusiness/Data Interface`): the fork table `claimattachkind`, created empty by
  the SQL step `db/migrations/2026121601_claim_attach_kinds.sql` (`ClaimAttachKindTables`), keyed by the attachment's file name. Edit
  Claim's **Add** records the type of the image it attached (`FormImageSelectClaimAttach.ImgTypeAttached`: the document's `ImgType`, a
  DICOM file a radiograph). `db/init/new-database.sql` regenerated.
- **The 837** (`X837_5010`): for the API connection, `PWK01` `RB` when an attached image was recorded as a radiograph, unless models
  (`DA`) take it; `OZ` for other images alone, as before.
- **The requirement check** (`OpenPmsApiAttachmentRequirements`): reads the claims' attached images itself (the Send Claims claim list
  carries none, so images alone never counted before) and counts an attached radiograph as radiographs (`RB`).
- **By Mail to a payer that takes attachments electronically** (`OpenPmsApiMailedAttachments`, new): the payer's Electronic channel carries
  `Claims837` and `Attachments`, is not Down or Disabled, and its limits do not say Supported false. Send Claims' Warnings column says so,
  and **Send** asks first, naming each claim; No sends nothing (`FormClaimsSend.ConfirmAttachmentsByMail`). The payers are read once for
  both checks; an API that fails gives no warning.
- **Adoption**: the `TableAdded` rule for `claimattachkind` (`tools/SyntheticData/allowed-differences.adoption.json`) and the runbook's list.

## Choices made

- **The image's type, not its folder.** The Imaging module's categories are the practice's own names; `ImgType` is what the program
  records for every image.
- **Keyed by file name.** `claimattach` rows are written again on every save, so their numbers do not last; the copy's file name does,
  and a secondary claim made from the primary keeps the same files.
- **Any attachment By Mail warns**, not only radiographs: the payer takes or refuses images by mail whatever they are.
- **The question, not only the column.** Open Dental's "Attachments set to Mail" was already in the Warnings column and is easily
  missed; Send asks so the claims can be set to Electronically before they go. It is a standard question box, so no window changes and
  no gallery.

## Tests

- `ForkMigrationTests/ClaimAttachKindStepTests`: the step, its declaration, the fork table, the adoption rule and docs, the step on a
  scratch database.
- `OpenPmsApiTests/MailedAttachmentsTests`: the payer rule, the claims By Mail, the payers read once or not at all, an API that fails,
  the question; the type kept and which attachments are radiographs; radiographs in the report types.
- `GoldenOutputTests/X837AttachGoldenTests`: `PWK*RB*EL` for an attached radiograph, `OZ` for a photo, `DA` with models; other connections
  unchanged.
