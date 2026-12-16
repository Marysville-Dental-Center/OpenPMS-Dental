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
(the 837's PWK segment) is unchanged for every connection, so `X837AttachGoldenTests` still hold.

## Not built: open questions

Two related changes the clearinghouse session offered are left to the owner, since they go beyond the box:

1. **A radiograph count from the attached images.** Edit Claim could fill Radiographs from the attached images, so the 837's `PWK01` reads
   `RB` (radiology films) rather than `OZ` (support data) for images alone, and the OpenPMS API's "payer requires radiographs" warning
   would not show for a claim whose radiographs are attached. The attached image keeps no category (`claimattach` holds a file name and,
   for DentalXChange, its reference), so the count would have to be decided when the image is attached, from the Imaging module's
   category and a mount's films; and it changes the 837 for every connection. Recommended: only for the OpenPMS API connection, deciding
   `PWK01` from the categories at attach time, without writing Radiographs. The API reads `PWK01` only for wording: `RB` makes the
   images "radiographs" rather than "attachments" in a mailing's cover letter and a batch's images-by-mail line; which images go, and how,
   follows `PWK02` alone. The payer's attachment rules are served to the program and enforced by no one else, so the "payer requires
   radiographs" warning is the program's own check (`OpenPmsApiAttachmentRequirements`) and could count the attached radiographs itself.
2. **A warning when radiographs are marked By Mail for a payer that takes them electronically.** Send Claims would warn before sending
   such a claim to the OpenPMS API (the API refuses By Mail for a payer's electronic form).

## Tests

- `M2CLAIMFORMTests/ClaimEnclosuresTests`: the rule, each condition alone, By Mail alone, blanks and nulls.
- `M2CLAIMFORMTests/EnclosuresPrintDbTests`: a synthetic claim printed on the installed ADA 2024 form: N with nothing attached, Y with one
  image in its list and no count, Y with only an attachment ID.

Port note: [CLAIM-ENCLOSURES](../port-notes/CLAIM-ENCLOSURES.md).
