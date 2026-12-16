# The claim form's Enclosures box from the claim's attachments (CLAIM-ENCLOSURES)

An owner request of 2026-12-16, about box 39 of the ADA claim form (Enclosures, Y or N): **"Fix this from the openpms. It can infer y/n
based on whether there's attachment or not"** ([owner-questions.md](../decisions/owner-questions.md#claim-enclosures-the-enclosures-box-from-the-claims-attachments-2026-12-16)).

## The cause

The printed claim (`FormClaimPrint`, field `IsEnclosuresAttached`, on the ADA 2012, 2018, 2019 and 2024 forms) prints Y when a count in
Edit Claim's Attachments group is above 0 (Radiographs, Images, Models) or one of its boxes is ticked (EoB, Narrative, Perio Chart, Misc
Support Data), and N otherwise. It never looks at the images attached in Edit Claim's list (`claimattach`, the images that go with the
claim through the OpenPMS API or DentalXChange) nor at the claim's attachment ID. A claim with its images attached but no count typed
prints N, so staff typed a radiograph count only to make the box say Y.

## The rule

Box 39 prints Y when the claim has anything attached, and N when it has nothing:

- as before: a count above 0 (Radiographs, Images, Models) or a ticked box (EoB, Narrative, Perio Chart, Misc Support Data);
- **new:** an image in Edit Claim's attached images list (`claimattach`), for any connection;
- **new:** an attachment ID (`claim.AttachmentID`), which names an attachment already sent (an NEA or DentalXChange number, or the ID the
  program makes for the OpenPMS API while the claim has something attached).

By Mail and Electronically alone are not attachments, as before. The rule is in the business layer (`ClaimEnclosures.IsAttached`), out of
the window, so it is tested without a printer or a window. The printout reads the claim's attached images from the database only when the
counts and boxes have not already decided Y.

Nothing else changes: the counts stay what staff type (Open Dental's columns, no schema change), the older forms' radiograph boxes
(`IsRadiographsAttached`, `RadiographsNumAttached`, `RadiographsNotAttached`) still print the radiograph count, and the electronic claim
(the 837's PWK segment) is unchanged by this rule for every connection, so `X837AttachGoldenTests` still hold. The section below changes
`PWK01` for the OpenPMS API connection only.

## Radiographs from the attached images (CLAIM-ENCLOSURES-2)

The owner, 2026-12-16, on the two questions this design left open: **"Yes, API connection only"** and **"Yes, warn at send"**
([owner-questions.md](../decisions/owner-questions.md#claim-enclosures-2-radiographs-from-the-attached-images-and-a-by-mail-warning-2026-12-16)).
Both are for the OpenPMS API connection only; other connections' 837 and checks are unchanged.

### The image's type, kept when it is attached

Edit Claim's **Add** attaches a copy of one of the patient's images (`FormImageSelectClaimAttach`). The copy keeps no link to its image, and
Open Dental's `claimattach` rows are deleted and written again on every save of the claim, so the program keeps the type of the image each
copy was made from in a fork-only table, keyed by the copy's file name (`ActualFileName`, unique, made by the program):

- **`claimattachkind`** (`ClaimAttachKindNum`, `ActualFileName` varchar(255), `ImgType` tinyint), created empty by the SQL step
  `2026121601_claim_attach_kinds.sql` (level 2026121601; `ClaimAttachKindTables`). Edit Claim writes a row when it attaches an image
  (`ClaimAttachKinds.Upsert`); a file attached again keeps its last type. No schema change to Open Dental's tables.
- **The type** is the image's own, as the Imaging module keeps it (`document.ImgType`: Radiograph, Photo, Document, Attachment, File),
  and Radiograph for a DICOM file (the program attaches its 8-bit copy; DICOM is the radiographs' format). The Imaging module's folders
  (image categories) are the practice's own names, so they are not read. An image pasted, snipped or imported in the picker is saved as
  a claim attachment document (Attachment), so it is not a radiograph; neither is the perio chart.
- Radiographs stays what staff type; Open Dental's **Add** still adds one to it for each image, as before.

### What the electronic claim says

For the OpenPMS API connection, `PWK01` is Open Dental's from the counts and boxes, then **`RB`** (radiology films) when an attached image
was recorded as a radiograph, unless models (`DA`) take it, as a models count does in Open Dental; then `OZ` for other images alone, as
before. The API reads `PWK01` only for wording: `RB` makes the images "radiographs" rather than "attachments" in a mailing's cover letter
and a batch's images-by-mail line; which images go, and how, follows `PWK02` alone, so the API needs no change.

The requirement check in Send Claims (`OpenPmsApiAttachmentRequirements`) counts an attached radiograph as radiographs (`RB`), so "Payer
requires radiographs" no longer shows for a claim whose radiographs are attached. It also reads the claims' attached images itself now:
the claim list Send Claims reads carries none, so before, images alone never counted as support data (`OZ`) in that check (a bug fixed
here).

### Attachments set to Mail for a payer that takes them electronically

Send Claims checks, for each claim validated for the OpenPMS API, whether it has something attached
(`OpenPmsApiClaimAttachments.HasAttachments`: an image, a count or a box) with its attachments set to **By Mail**, while the claim's payer
takes attachments electronically (`OpenPmsApiMailedAttachments`). The payer is the API's (`listClearinghousePayers`, the one listing the
claim's carrier or its electronic ID, as the requirement check finds it; the payers are read once for both checks). It takes them
electronically when its `Electronic` channel carries `Claims837` and `Attachments` in `Transactions`, is not `Down` or `Disabled`, and its
`AttachmentLimits` do not say `Supported` false.

- **The Warnings column** says "Attachments set to Mail, but the payer takes them electronically" (after Open Dental's own "Attachments set
  to Mail").
- **Send** asks before it sends such claims, naming each (the patient, the date of service, the carrier, at most 15 lines): "These claims
  have their attachments set to By Mail, but the payer takes them electronically: ... To send the images with the claim, choose No, open
  each claim and set its attachments to Electronically. Send them by mail anyway?" **No** sends nothing; **Yes** sends them as they are.
- Any attachment counts, not only radiographs: the payer refuses images by mail the same way whatever they are.
- A payer the API does not know, or an API that cannot be reached, gives no warning and no question (the reason is logged, IDs only).

## Tests

- `M2CLAIMFORMTests/ClaimEnclosuresTests`: the rule, each condition alone, By Mail alone, blanks and nulls.
- `M2CLAIMFORMTests/EnclosuresPrintDbTests`: a synthetic claim printed on the installed ADA 2024 form: N with nothing attached, Y with one
  image in its list and no count, Y with only an attachment ID.
- `ForkMigrationTests/ClaimAttachKindStepTests`: step 2026121601 is the SQL file at its level, its statement the table's declaration
  character for character, the table a fork table read whole by `ClaimAttachKind`, the adoption rule, this design, the README and
  `new-database.sql` name it; on a scratch database the table is made as declared, a file has one kind, and a second run changes nothing.
- `OpenPmsApiTests/MailedAttachmentsTests` (no database): which payer channel takes attachments, only the claims By Mail to such a payer, the
  payers read once and not at all with no claim By Mail, an API that fails gives no warning, the question's lines; the type kept (DICOM a
  radiograph), the names that can be kept, which attachments are radiographs, radiographs in the requirement check's report types.
- `GoldenOutputTests/X837AttachGoldenTests`: an attached radiograph writes `PWK*RB*EL` to the API, a photo `OZ`, models still `DA`; another
  5010 clearinghouse writes no PWK for images alone, as before.

Port notes: [CLAIM-ENCLOSURES](../port-notes/CLAIM-ENCLOSURES.md), [CLAIM-ENCLOSURES-2](../port-notes/CLAIM-ENCLOSURES-2.md).
