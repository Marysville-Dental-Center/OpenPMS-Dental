# CLAIM-PROSTH: Initial or Replacement kept on the procedures (built)

Design: [claim-prosthesis-choice.md](../specs/claim-prosthesis-choice.md), from a staff report of 2026-12-11 (Initial chosen in Edit Claim,
the electronic claim still asking for it) and the owner's answer the same day: one record, since the paper and the electronic claim send the
same procedures.

## Done

- **The rule** (`ClaimProsthesis`, new, `OpenPmsDentalBusiness/Misc`): the claim's value worked out from its procedures (No, Initial,
  Replacement with the earliest original date, or nothing when one has no choice); a claim made before this counts its own Initial or
  Replacement for a procedure with none (`ForClaim`, on a copy); the procedures a choice in Edit Claim changes (`GetChanges`); the messages.
- **Edit Claim** (`FormClaimEdit`): the Crown, Bridge, or Denture box filled from the procedures (`Prosth_Fill`), No offered only without a
  prosthesis and Initial and Replacement only with one; saving writes the choice to every prosthesis procedure on the claim (a new Prior Date
  alone to the replacements; a claim made before this, its own box to the procedures with none), one security log entry (Claim Edit) for each
  procedure changed, and the claim's own columns set to the worked-out value. Not in Canada (its own fields) nor for a medical clinic.
- **The paper claim** (`FormClaimPrint`): the prosthesis fields and the prior date printed from the worked-out value.
- **The electronic claim** (`X837_5010`, `X837_4010`): each procedure as `ForClaim` gives it, in the file and in the check before sending;
  the messages name the procedure code and both places to choose it.

## Choices made

- **No schema change:** `procedurelog.Prosthesis` and `DateOriginalProsth` are the record; `claim.IsProsthesis` and `PriorDate` stay, written
  with the worked-out value, so Open Dental's reports and anything else reading them agree.
- **A claim made before this sends as chosen** without being reopened; its next save moves the choice onto the procedures.
- **Edit Procedure is unchanged**: its Prosthesis Replacement is the same record.

## Tests

- `BCLAIMTests` `ClaimProsthesisTests` (6): the worked-out value, a claim made before this, the copy for sending leaving the procedure
  unchanged, the writes (every prosthesis, only those; blank only), the claim's procedures each once, the messages.
- Gallery G-CLAIM-PROSTH (`ClaimProsthesisGallery`, `OPMS_CLAIMPROSTH_GALLERY`): the box before and after for the reported claim, and after for
  no prosthesis, not chosen and a replacement, at 100% and 150%. Approved by the owner on 2026-12-11 (`approved.tsv`).
- How-to: [Choose Initial or Replacement on a claim](../how-to/choose-initial-or-replacement-on-a-claim.md).
