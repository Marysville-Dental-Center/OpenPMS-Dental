# Find a patient by a claim number (CH-CLAIMSEARCH)

Status: designed 2026-12-10 (the owner: "do 1", the roadmap's "finding a claim by that number"); built
([port note CH-CLAIMSEARCH](../port-notes/CH-CLAIMSEARCH.md)), gallery G-CH-CLAIMSEARCH approved by the owner on 2026-12-10. Follows
[payer-claim-number.md](payer-claim-number.md) (CH-PAYERNUM), which keeps the payer's claim number on the claim.

## The job

A payer's letter, website or phone call names a claim by the payer's own claim number (the number CH-PAYERNUM keeps in the claim's
**Original Reference Num**) or by the claim number Open PMS sent (`CLM01`, the claim's **Claim Identifier**). Staff need the patient and
the claim. Today neither number can be searched: staff look the patient up by name and read through the claims.

## Where it goes

**Select Patient** is where staff find a patient by a number the patient's records carry: Patient Number, Chart Number, Subscriber ID,
Invoice Number (a statement's number). A claim number is one more of those, so it goes there (ui-organization.md U3, U12: the job already
has its place). No new window, menu item or button.

- **Search by:** a new box, **Claim Number**, right under **Invoice Number**, in the row of Open Dental's Country box. Country and RegKey
  are always hidden in this program, so that row is empty today; no Open Dental element moves (U11).
- Like the other boxes it combines with them ("Hint: enter values in multiple boxes"), searches on Search (or while typing, when that is
  on), and is cleared with them.
- After the patient is chosen, the claim is in the patient's Account, and Edit Claim shows both numbers, as today.

## The search

- A patient is listed when one of the patient's claims has the number, exactly (letters in any case, spaces around it ignored), as its
  **Original Reference Num** (`claim.OrigRefNum`, the payer's number) or as its **Claim Identifier** (`claim.ClaimIdentifier`, the number
  Open PMS sent). Exact, not "begins with": both are identifiers, and a partial number would match unrelated claims.
- The value goes into the SQL through `POut` (a legacy query string); nothing else is concatenated.
- `claim` has no index on either column, and none is added (Open Dental's tables keep their keys): the search reads the claim table once,
  only when the box has a value (an exact comparison, so even "Refresh while typing", off unless the practice turns it on, stays light).
- Claims are on the database path today, so the search is too (CLAUDE.md: an addition follows its area's path).
- Every computer and every connection mode (direct, Middle Tier): the search argument travels with the others (`PtSearchArgs`).

## Not in this package

- Opening the claim itself from Select Patient. The window chooses a patient for every caller; the Account module lists the claims.
- A display field (grid column) for the number found.

## Tests and gallery

- **Tests:** on a scratch database, the search finds the patient by the payer's number and by the claim identifier, in any letter case
  and with spaces around it; not by part of a number; combined with Last Name; nothing when no claim has it; a value with a quote finds
  nothing and breaks nothing.
- **Gallery** G-CH-CLAIMSEARCH: Select Patient before and after, at 100% and 150% (empty, and with a claim number found), audited first.
- **Docs:** port note; a how-to, [find a patient by a claim number](../how-to/find-a-patient-by-claim-number.md); the release notes.
