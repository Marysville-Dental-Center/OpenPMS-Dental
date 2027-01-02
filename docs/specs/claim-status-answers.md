# Status answers of payers: which claim each is about (277, 999, 997)

Status: built. What an import makes of a payer's status answers (277) and of acknowledgments (997, 999), and what the window of a 277 shows. The same rules hold wherever an answer is
read: in the OpenPMS API, which imports them for a practice whose claims it keeps, and in the program, which shows them, and still imports them for a practice whose database leaves the claims
to the program ([legacy claims](legacy-claims-sending.md)).

## The rules

1. **Everything in the file is read:** every interchange (ISA), group (GS) and transaction set (ST). A file that holds another kind too, or a group without a transaction set, is filed as a
   text report, as before.
2. **Each answer is read by its place, not by its claim identifier.** Several answers may have one identifier (`TRN02`), and each keeps its own status, day, amount and payer's number. An answer
   is what follows a `TRN` of a patient (`NM1*QC`) up to the next `TRN`, level (`HL`) or service line (`SVC`). Totals that are left out before the first claim (`QTY`, `AMT`) don't matter.
3. **The claim of an answer** is looked for with that answer's own amount. Only when several answers have one identifier, none of them has a claim of its own, and all agree in the patient, the member
   number, the days and the status, they are taken for the parts of a claim that the payer split, and their amounts are added.
4. **Of several answers about one claim in a file,** the last that says accepted or rejected counts, as it does of several files.
5. **A pending answer (`P0` to `P5`), or a code that isn't known, is no status.** It never replaces one: `AckCode` and `AckEtransNum` stay. A claim without a status gets the answer
   to open (`AckEtransNum`), and its `AckCode` stays empty.
6. **A day that is none** keeps nothing else of the file back. The answer then has no day, and no claim is guessed for it. The window shows what the payer wrote.
7. **Each 997 or 999 counts for its own batch (`AK1`).** Several transaction sets about one batch have a code for the whole batch only when all agree; else each transaction (`AK2`) has its own.
   A transaction without a result (`AK5`, `IK5`) gets none, not that of the next. A result that the standard doesn't have is no rejection. Without a batch number that can be read, no claim is
   changed.

The window of a 277 shows each answer with Accepted, Rejected, Denied or Pending, and a code that isn't known as it came. When the file holds the answers of several payers the title names each, and a
day that differs between them is shown as Several.

**Denied** is a claim that the payer took and then denied (`F2`). Only its words differ: its `AckCode` is `A`, as of every claim that was taken, and the window counts it under Accepted. The
history in Send Claims shows the stored `AckCode`, which doesn't tell a denied claim from another one, so it says Accepted there; double-click the 277 in the history to see it.

## Where

`X277`, `ClaimStatus277` (rules 3 to 5), `X12Acknowledgment` (rule 7), `Etranss.ProcessIncomingReport`, `FormEtrans277Edit`.

## Tests

`M2ERATests` (`StatusAnswerImportTests`: the import on the scratch database; `StatusAnswerReadTests`: the reader), `OpenPmsApiTests` (`EtransEditReadTests`: the window), `BCLAIMTests` (`LegacySenderTests`: what an
acknowledgment says of a batch).
