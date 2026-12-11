# CH-CLAIMSEARCH: find a patient by a claim number (built)

Design: [find-patient-by-claim-number.md](../specs/find-patient-by-claim-number.md). Follows [CH-PAYERNUM](CH-PAYERNUM.md), which keeps the
payer's claim number on the claim. Claims are on the database path, so the search is too. No schema change; no index added to `claim`.

## Done

- **Select Patient** (`WpfControlsOD/Frms/FrmPatientSelect.xaml`): a **Claim Number** box and its label at y 315, the row of Open Dental's
  Country box, which the window always hides (as RegKey); nothing of Open Dental's moves. It is a filter control like the others (Refresh
  while typing, Enter, cleared with them).
- **The search** (`Patients.GetPtDataTable`): `PtTableSearchParams.ClaimNumber`, set by `SetClaimNumber` (trimmed, `SOut`), part of
  `Equals`; the query keeps a patient with a claim whose `OrigRefNum` or `ClaimIdentifier` equals it (MySQL's `=` ignores case). The
  positional constructor is unchanged, so its many callers (the API's patient search, CEMT) are not touched.

## Tests

- `M2ERATests`, `PayerClaimNumber277Tests`: by the payer's number, any case and spaces around it, by the claim identifier, with Last Name,
  not by part of a number, none found, a quote (2 tests, one on the scratch database).
- `OpenPmsApiTests`, `ClaimSearchGallery`: the box and label are in the window, and nothing overlaps or cuts the new row (no database).

## Gallery

G-CH-CLAIMSEARCH (`ClaimSearchGallery`, `OPMS_CLAIMSEARCH_GALLERY`): Select Patient empty and with a number typed, at 100% and 150%. The
before pictures are from a build without the box (the number state then has no box to type in). Approved by the owner on 2026-12-10
([owner-questions.md](../decisions/owner-questions.md)).
