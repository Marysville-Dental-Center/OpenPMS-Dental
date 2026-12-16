# CLAIM-ENCLOSURES: the Enclosures box from the claim's attachments (built)

Design: [claim-enclosures.md](../specs/claim-enclosures.md), from the owner's request of 2026-12-16 ("It can infer y/n based on whether
there's attachment or not"). No schema change, no window change, the electronic claim unchanged.

## Done

- **The rule** (`ClaimEnclosures`, new, `OpenPmsDentalBusiness/Misc`): Open Dental's counts and boxes (`HasCountOrBox`), and the claim
  is also attached when it has an image in Edit Claim's attached images list or an attachment ID (`IsAttached`).
- **The paper claim** (`FormClaimPrint`, `IsEnclosuresAttached`, box 39 of the ADA 2012 to 2024 forms): Y by the rule, N otherwise. The
  claim's attached images are read from the database only when the counts and boxes have not decided.

## Choices made

- **Every connection.** The box is on the paper claim, whatever the clearinghouse; an image attached in Edit Claim is an enclosure for all
  of them.
- **The counts are not filled in.** Radiographs, Images and Models stay what staff type, so the older forms' radiograph boxes are
  unchanged. Radiographs from the attached images and a warning for attachments By Mail followed, for the OpenPMS API connection, in
  [CLAIM-ENCLOSURES-2](CLAIM-ENCLOSURES-2.md).

## Tests

- `M2CLAIMFORMTests/ClaimEnclosuresTests` (no database): each condition alone, By Mail, Electronically, Submitted and Unsup alone, blanks
  and nulls.
- `M2CLAIMFORMTests/EnclosuresPrintDbTests`: a synthetic claim on the installed ADA 2024 form prints N with nothing attached, Y with one
  image in its list and no count, Y with an attachment ID alone, and Y with a radiograph count as before.
- Unchanged and passing: `GoldenOutputTests` (the 837 golden files, `X837AttachGoldenTests` among them), `M2CLAIMFORMTests`, `NoHqTests`.
