# CLAIM-GOLDEN: the files that the program's own claim connections make

`tests/M2CLAIMFORMTests/ClaimFiles` holds the files, byte for byte, that the program makes of a made-up practice's claims, each with what it was made of. They have two uses: a change of a claim writer shows in them, and
another program that is to make the same files (the OpenPMS API) can compare with them without running this one.

Code: `X12/X837_5010.cs`, `Eclaims/Renaissance.cs` with `Forms/FormClaimPrint.cs`, `Eclaims/Dutch.cs`. Tests: `ClaimFileTests`, on the practice of `ClaimFileData`.

## The files

`Rows.json` has the practice: the settings that the writers read, the numbers of the claims, and every row of the tables, by the names of the database. A column that is empty, 0 or without a date is left out.

Each case has `<name>.json` and `<name>.txt`. The `.json` names the claims, the receiver and, under `Settings` and `Changed`, what differs from `Rows.json` in this case alone. In an X12 file the moment at which it is written is
replaced: `@ISA09@`, `@ISA10@`, `@GS04@`, `@GS05@`, `@BHT04@`, `@BHT05@`. The files of a folder (Renaissance, Dutch) follow one another, each under a line `== <file name>`.

| Cases | What they show |
|---|---|
| `A-*`, `B-*` | X12 5010 dental, one for the standard and one for each of the 15 receivers with a branch of its own. A: primary, the patient is the subscriber. B: secondary, a dependent and student, in a hospital, with an attachment, a note, a claim identifier over 20 characters, three procedures of which one has another provider and day, and what the first insurance paid for each and in all |
| `C-*`, `D-*` | X12 5010 medical and institutional, as B, with each procedure's own provider (`EclaimsSeparateTreatProv`) |
| `A-no-payer-id-*` | the payer has no electronic ID |
| `B-paid-by-claim-*`, `B-paid-by-procedure-*` | the setting for other insurance's payments (`ClaimCobInsPaidBehavior`); elsewhere it is Both |
| `C-no-license`, `D-no-license` | medical and institutional: the line's own provider has no state license at that clinic, so REF `0B` is left out |
| `Batch` | three claims, two billing providers; two were treated at places with a provider of their own, the third was not |
| `Ortho`, `Prosthesis-replaced`, `Predetermination`, `Outside-lab` | one claim each |
| `Renaissance-*` | A; eleven procedures, which make two files; a preauthorization with orthodontics, a replaced prosthesis and an accident; a batch |
| `Dutch-*` | under en-US and nl-NL: amounts are written as the computer writes them |
| `Missing-*` | the words in which Send Claims says what is missing, and its warnings |

No CDT or CPT code is in them: the dental codes are made up, and the two medical ones (`10001`, `ZZ901`) are chosen because Emdeon Medical gets an operating physician for a code from 10000 to 69990.

To record them anew after a deliberate change: `OPMS_CLAIMFILES_RECORD=1`, then run `ClaimFileTests`; the commit says what changed and why.

## Faults that were corrected first

None of them is in the files; each has its test in `ClaimFileTests`.

| | Fault | Now |
|---|---|---|
| CF1 | In a batch, a claim without a place of its own got the place (loop 2310, NM1\*77) of the claim before it, when that had one with a provider of its own | each claim its own, or none |
| CF2 | What the other insurance paid (loop 2430, SVD03) was always marked as a dental code (`AD`), in medical and institutional claims too, whose own lines say `HC` | as the line itself (SV1, SV2, SV3). For institutional claims SVD04 has the revenue code, which it lacked |
| CF3 | The same segment named the procedure code, while the line has the code that is sent: they differ for a code with a suffix, or one sent in place of another | the code that is sent |
| CF4 | An outside laboratory (loop 2420B) was written as a rendering provider (`82`) | `QB`, purchased service provider. The line's own rendering provider (2420A, `82`) still stands before it. REF `0B`, its state license, is right there |
| CF5 | The pay-to address of a clinic (loop 2010AB, N301) wasn't cut at 55 characters | cut |
| CF6 | No claim could be sent through Renaissance: the program stopped with an error, since the claim form's list has no first entry there | they are made again |
| CF7 | The Dutch file had a space before the prefix of a last name ("Berg, van der") | none |
| CF8 | The purchased service's provider (2420B) had a name | the number alone: NM103 to NM107 are not used there |
| CF9 | A claim without procedures made no file for Renaissance and only a heading in the Dutch format, one whose procedure is gone an empty line, and was marked sent | refused with its name, before anything of the batch is written; the claims stay as they were |
| CF10 | A tab or line break inside a value moved the columns of the Dutch file; in Renaissance's, the words before and after a line break of the claim's note became one | a space |
| CF11 | A line's own provider without a state license at that clinic got REF `0B` without a number in medical (2420A) and institutional claims (2420C), where the number is required | no segment, as in the other loops |

**Sources for CF2, CF4 and CF8** (public guides of payers; the standard itself is not free): Health Net, [837 Institutional](https://www.healthnetoregon.com/content/dam/centene/healthnet/pdfs/provider/or/837_intitutional_encounters_guide.pdf),
page 45 (2430 SVD04: revenue code, required), and [837 Professional](https://www.healthnetoregon.com/content/dam/centene/healthnet/pdfs/provider/or/837_professional_encounters_guide.pdf), page 46 (2420B NM101 `QB`; REF01 `0B`, `G2`,
`1G`; its NM103 to NM106 "Not Used by HIPAA"). HealthLink's guide names `QB` for 2420B too.

## Seen, and left as it is

- Claim identifiers are cut to 20 characters (17 for Denti-Cal). Two that differ only after that are the same for the payer. The program's own are shorter.
- The dash of a subscriber's number is taken out for the claim's own insurance (2010BA) and stays for the other insurance (2330A).
- The Dutch file has the procedure's fee, always with the quantity 1: neither the units of the procedure nor the fee that the claim bills. Nothing in the code or the notes says whether the format wants it so.
