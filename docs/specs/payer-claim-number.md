# The payer's claim number saved on the claim (CH-PAYERNUM)

Status: built ([port note CH-PAYERNUM](../port-notes/CH-PAYERNUM.md)). A gap in the 277 import, found with the clearinghouse connection to the
OpenPMS API ([clearinghouse-openpms-api.md](clearinghouse-openpms-api.md)); it applies to every clearinghouse.

## The gap

A payer gives each claim it accepts its own claim control number. It comes back in two places:

- **the 277 claim acknowledgement or status** (loop 2200D `REF*1K`), which the 277 parser (`X277.GetClaimInfo`) already reads;
- **the ERA** (`CLP07`, the payer claim control number), which the 835 parser keeps (`Hx835_Claim.PayerControlNumber`).

The program stored neither on the claim. Staff need the number to find the claim on the payer's site, to match later status and payments, and
for a correction, replacement or void: the 837 sends it as `REF*F8` (`X837_5010`), from the claim's **Original Reference Num**
(`claim.OrigRefNum`), which staff had to type from the report by hand.

## The change

The payer's number goes into `claim.OrigRefNum`, the field the program already has for it. No schema change and no change to the OpenPMS API.
Claims are an existing area still on the database path, so this addition stays on it (owner, 2026-12-10: an addition follows its area's
path; the area moves to the API whole; [owner-questions.md](../decisions/owner-questions.md#clearinghouse-follow-ups-2026-12-10)).

- **From a 277:** every claim status the import matches to a claim (`Etranss.ProcessIncomingReport`), whether matched by the claim identifier
  (`TRN02`) or, when `TRN02` is not the claim's (a payer's unsolicited status carries its own number there), by the patient, the member number,
  the dates of service and the charge (`Claims.GetClaimFromX12`; [status answers](claim-status-answers.md)). A rejected status (STC01-1 `A3`, `A4`, `A6`, `A7` or `A8`, the import's
  ack code `R`) saves nothing.
- **From an ERA:** when an ERA claim is attached to a claim (`Etrans835Attaches.CreateForClaim`), automatically at import or by staff in
  Manage, its `CLP07`.
- **Only an empty number is filled.** A number the claim already has (typed by staff, saved earlier, or filled by a practice's own one-time
  reconciliation) is never replaced: a later 277 or ERA with a different number leaves it and logs the ClaimNum. The number only ever comes
  from what the payer sent for that claim.
- **Untrusted input:** the number is trimmed and taken only when it has at most 50 characters (the 837's `REF02`) of letters, digits, space,
  `-`, `.` and `/`; anything else is refused and logged by ClaimNum. The value is written as a query parameter. Logs (folder `Eclaims`)
  carry ClaimNums and reasons only, never the number.
- **The 837 is unchanged:** it sends `REF*F8` only for a correction, replacement or void (or a bill type ending in 6, 7 or 8), so an original
  claim goes out as before; a later correction finds the number filled in.

## A fix the fallback match needed

The 277 import stored the patient's last name (`NM103`) as the first name and the first name as the last name, so a 277 whose `TRN02` is
not the claim's identifier never matched by name and member number. The import now stores them the right way round.

## An Edit Claim already open

Found by the consistency audit of 2026-12-11 (finding F5): Edit Claim saves the whole claim row, so a number a 277 or ERA import saved while
the window was open was put back to empty at the window's next save. Edit Claim now remembers the number it showed; at save, when it showed
none and the box is still empty, it keeps the number the claim has in the database (`PayerClaimNumbers.GetForEditClaimSave`). A number the
person cleared or typed is saved as it is. The other columns keep Open Dental's save. When the claim is saved through the OpenPMS API, the save's
own comparison (`ClaimSeen`) keeps the stored number, and Edit Claim shows it after the save.

## Tests

`M2ERATests` (`PayerClaimNumber277Tests`): the rule without a database (accepted, pending, rejected, missing, too long, refused characters);
the 277 parsed; and on the scratch database the import by claim identifier, by patient and member number, two claims in one 277, a rejected
status, a refused number, a typed number kept, a later different number not taken, and an ERA claim's `CLP07` once attached.
