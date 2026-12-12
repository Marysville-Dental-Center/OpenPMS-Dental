# Initial or Replacement: one choice, kept on the procedure (CLAIM-PROSTH)

A bug the owner reported on 2026-12-11: "When a claim has a crown/bridge/denture, I need to select of its initial or replacement. I already
selected initial, but it still says I need to select initial or replacement." Asked which of the two places should be the record, the owner
answered: "can we converge to electric claim only? it's the same prodcure. paper or electric is just the mechanism of how it's sent".

## The cause

Open Dental keeps the choice twice, and each way of sending reads only one:

- **Edit Claim**, "Crown, Bridge, or Denture" (`claim.IsProsthesis`: No, Initial, Replacement; `claim.PriorDate`): printed on the paper claim
  form.
- **Edit Procedure**, Prosthesis Replacement (`procedurelog.Prosthesis`: blank, `I`, `R`; `DateOriginalProsth`, `IsDateProsthEst`): sent
  on the electronic claim, each procedure line's SV305 and, for a replacement, its prior placement date (DTP 441, or 139 when estimated).

The electronic claim's check (`X837_5010.Validate`, `X837_4010.Validate`) asks every procedure whose code is a prosthesis
(`ProcedureCode.IsProsth`) for its own choice, so choosing Initial on the claim never satisfies it.

## One record: the procedure

The procedure's choice is the only record, as the electronic claim already has it: a claim is the same procedures however it is sent, and
one claim can hold an initial crown and a replacement bridge. The claim's value is worked out from its procedures wherever it is shown or
printed (`ClaimProsthesis`, business layer):

- **No prosthesis procedure on the claim:** No.
- **Any replacement:** Replacement, with that procedure's original date (the earliest, when there are several).
- **Every prosthesis procedure Initial:** Initial.
- **A prosthesis procedure not chosen yet:** nothing chosen (the claim cannot be sent electronically until it is).

### Where it shows

- **Edit Claim's "Crown, Bridge, or Denture"** shows the value worked out from the claim's procedures, and choosing there is a shortcut that
  writes the procedures: Initial or Replacement (with the Prior Date of Placement) is written to every prosthesis procedure on the claim when
  the claim is saved. No is chosen for a claim with no prosthesis procedure and cannot be chosen for one that has one; Initial and Replacement
  cannot be chosen for a claim without one. A procedure whose own choice differs is overwritten only when the person chooses in the claim.
- **The paper claim form** prints the value worked out from the procedures.
- **The electronic claim** reads the procedures, as it did.
- The claim's own columns (`IsProsthesis`, `PriorDate`; Open Dental's, kept) are written with the worked-out value whenever the claim is
  saved, so a report reading them agrees; nothing reads them for the claim's own work.

### Claims made before this

A claim whose own box says Initial or Replacement while a prosthesis procedure on it has no choice of its own (a claim like the one in the
report) keeps that choice: the claim's box counts for those procedures until it is next saved, which writes it to them. The electronic claim
does the same at its check and when it is written, on a copy of the procedures, so such a claim sends as the person chose without opening it.

### The messages

"D2740 needs Initial or Replacement: choose it in the claim's Crown, Bridge, or Denture or the procedure's Prosthesis Replacement" and "D2740
is a replacement and needs its original date: enter the claim's Prior Date of Placement or the procedure's Original date".

## Not in this change

- Canada's claim fields (`CanadianIsInitialUpper`/`Lower`) are their own and unchanged.
- Edit Procedure keeps its box: it is where a procedure's own choice is made.

## Tests

`tests/BCLAIMTests`: the worked-out value for no, initial, replacement (earliest date), mixed and unchosen procedures; the claim's choice
writing every prosthesis procedure and not others; a claim made before this counting its box for unchosen procedures; the electronic check
passing on such a claim and naming both places otherwise; the list's procedure objects not changed by the check. Gallery G-CLAIM-PROSTH:
Edit Claim's box for a claim with and without a prosthesis procedure, at 100% and 150%.
