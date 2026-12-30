# CLAIM-GOLDEN: the files that the program's own claim connections make

`tests/M2CLAIMFORMTests/ClaimFiles` holds the files, byte for byte, that the program makes of a made-up practice's claims, each with what it was made of. They have two uses: a change of a claim writer shows in them, and
another program that is to make the same files (the OpenPMS API) can compare with them without running this one.

Code: `X12/X837_5010.cs`, `Eclaims/Renaissance.cs` with `Forms/FormClaimPrint.cs`, `Eclaims/Dutch.cs`, `X12/X270.cs`, and `XConnect` in `Eclaims/ClaimConnect.cs`. Tests: `ClaimFileTests`, on the practice of `ClaimFileData`.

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
| `A-billing-no-phone`, `C-ordering-no-phone`, `C-ordering-no-name`, `A-pay-to-blank`, `B-no-attachment-number`, `B-signs-only`, `C-replacement`, `D-replacement`, `C-replacement-no-date`, `D-replacement-no-date` | what a segment can't be without isn't there, so the segment isn't either (CF12 to CF18) |
| `A-no-carrier-name`, `B-no-carrier-name`, `A-no-description`, `A-billing-no-first-line`, `A-pay-to-no-zip`, `A-replacement-left-over`, `D-no-code` | something else stands in the place of what is missing, or the segment ends before it (CF20) |
| `B-note-80`, `B-note-lines`; `B-line-note`, `C-line-note`, `D-line-note` | the claim's note, and a procedure's own, with line breaks (CF14): each break or tab is one space, CR LF is one break |
| `C-line-icd9` | a medical line whose own diagnosis is ICD-9 (CF19) |
| `Batch` | three claims, two billing providers; two were treated at places with a provider of their own, the third was not |
| `Ortho`, `Prosthesis-replaced`, `Predetermination`, `Outside-lab` | one claim each |
| `Renaissance-*` | A; eleven procedures, which make two files; a preauthorization with orthodontics, a replaced prosthesis and an accident; a batch |
| `Dutch-*` | under en-US and nl-NL: amounts are written as the computer writes them |
| `Missing-*` | the words in which Send Claims says what is missing, and its warnings |
| `XConnect-*` | what DentalXChange's online check (XConnect) is asked about a claim: the JSON of the request as it is sent, in one line, without the sign-in; or `REFUSED:` and the words in which the program does not ask. A: primary, alone, with an attachment number and note, a billing address, a clinic with its own pay-to address, a clinic with its own billing address and the practice's pay-to address. B: secondary with a payment of the first insurance, also as tertiary and with the setting for payments by procedure. `Full`: a clinic, an accident, orthodontics, missing teeth, diagnoses, a site, modifiers, quadrant, arch and tooth range, a provider with a license and one with numbers of the payer |
| `X270-4010-*`, `X270-5010-*`, `X270-Missing-*` | what a payer is asked about a patient's coverage (`X12/X270.cs`): 4010 for every connection of the practice's own, 5010 for the OpenPMS API's, of the same rows. The patient is the subscriber or a dependent; the provider who bills is the practice's, a person, one with an SSN, the one who treats or the clinic's; the practice's, the clinic's and the billing address; Medicaid without a group number; long names and signs; Emdeon, whose receiver and login differ, with and without Denti-Cal. The day that is asked about is `@DTP03@`. `REFUSED:` and what is missing. The `.json` names the patient, the plan and the subscription in place of a claim |
| `EDS-attachment-*`, `EDS-check-*` | what EDS is told of a claim (`Eclaims/EDS.cs`), without the sign-in: when its attachments are sent, and when it is asked whether it wants any. Primary, secondary, the coverage dropped since; the practice's, the clinic's and the billing address; no date of service, a long identifier, signs in a name; one and two payers. `REFUSED:` and the words in which the program does not ask. The day of the question is `@TODAY@` |
| `Attachment-*` | what DentalXChange is told of a claim when an attachment for it is begun: `.ClaimConnect.txt` is the SOAP envelope (`openAttachment`), `.XConnect.txt` the JSON (`/attachments/create`), both without the sign-in, of the same rows. The practice's, the billing and the clinic's address; a provider without a TIN; no date of service; an identifier over 20 characters; a narrative with line breaks and signs (`Narrative` in the `.json`). `REFUSED:` and the words in which the program does not ask |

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
| CF12 | PER, the practice's telephone (2010AA, 2420E), was written without a number, as for the practice's billing address without a billing phone | no segment |
| CF13 | PWK was written with two spaces for the attachment's number when there was none | no segment; Send Claims warns of it, as before |
| CF14 | The claim's note was cut into pieces of 80 characters before the line breaks were taken out. A piece could be empty; the next piece repeated the first characters after a break; the words before and after a break became one | each break or tab is one space, the note is cut afterwards, and a piece without a word is left out. The same in a procedure's own note (SV101-7, SV202-7, SV301-7), before it is cut to 80 |
| CF15 | A pay-to address of spaces alone, the practice's or a clinic's, made the loop 2010AB without an address | counts as none; the practice's stands in for a clinic's |
| CF16 | A number of which nothing is left once the signs that aren't allowed are gone, made a REF or an NPI without a number | no REF, and the name without an NPI. PS1 of a purchased service has the number without such signs |
| CF17 | A medical or institutional line marked as a replacement had the date of the first placement (DTP 139 or 441), which only the dental format knows, and 00010101 when none was entered | no segment in these two formats, with a date or without |
| CF18 | The ordering provider's address and telephone were written after a name that was left out because it is empty | none of them |
| CF19 | A medical line whose own diagnoses are ICD-9, which aren't sent, had no diagnosis pointer (SV107) | the claim's first diagnosis, as for a line without one |
| CF20 | An element that can't be empty was sent empty | The payer's ID stands for a missing name of the insurance company, the clearinghouse's ID for its description; the second line of a billing address moves up when there is no first (a safeguard: such a claim is held, CF21); without a pay-to zip the segment ends with the state; an institutional line without a code has its revenue code alone; a procedure that is no prosthesis but is marked as a replacement without a date is sent without the mark. Send Claims warns of the others, except the clearinghouse's |
| CF21 | The same, where nothing can stand for it | Held, with the reason: no last name of a subscriber or the patient, a dental or medical procedure without a code, a claim identifier, subscriber ID or revenue code without a character that can be sent (of the subscriber ID, the patient and the insurance company are named), an address whose first line has nothing that can be sent, whatever the second line has (the practice's address or billing address, a clinic's own or its billing address), and the last name of a billing, treating, ordering or site provider without such a character |
| CF22 | The 4010 request about a dependent whose plan has no group number, as Medicaid's can be, had a REF without its number | no segment, as in the subscriber's part and in 5010 |
| CF23 | EDS was told the subscriber of the patient's first coverage: with a secondary claim's attachments went the first insurance's subscriber and number beside the second one's payer. Without a coverage it stopped with an error before its own check | the claim's own subscriber and plan; what is missing is said in words |
| CF24 | A billing zip code written with a dash (97000-1234) was refused as not having nine digits | the dash is left out |
| CF25 | An attachment through ClaimConnect for a claim whose subscriber is gone stopped with an error | said in words |

**Sources for CF2, CF4 and CF8** (public guides of payers; the standard itself is not free): Health Net, [837 Institutional](https://www.healthnetoregon.com/content/dam/centene/healthnet/pdfs/provider/or/837_intitutional_encounters_guide.pdf),
page 45 (2430 SVD04: revenue code, required), and [837 Professional](https://www.healthnetoregon.com/content/dam/centene/healthnet/pdfs/provider/or/837_professional_encounters_guide.pdf), page 46 (2420B NM101 `QB`; REF01 `0B`, `G2`,
`1G`; its NM103 to NM106 "Not Used by HIPAA"). HealthLink's guide names `QB` for 2420B too.

In XConnect's request, corrected with the test `XConnect_IsToldWhatIsStored`:

| | Fault | Now |
|---|---|---|
| XC1 | The name of a practice or of a clinic's billing provider had a backslash before an apostrophe | as it is stored |
| XC2 | Sums and rests were added as fractions: 49.199999999999996, or a co-payment of 0.000000000000002 where nothing is left | in cents |
| XC3 | A claim whose patient, provider, subscriber, procedure or other coverage's plan is gone ended in an error without words; so did a new attachment whose subscriber is gone | everything that is gone is named in one sentence, in the order patient, billing provider, treating provider, subscriber, other coverage, procedures |
| XC4 | A procedure's diagnoses were looked for among its modifiers, so `diagnosisPointers` was always empty | its own diagnoses, by their place in the claim's list and in that list's order, as in the claim's file; without any of its own that is sent, a medical claim's procedure has the claim's first one and a dental claim's none |
| XC5 | `maritalStatus` was always `U` | `M` or `S`, else `U` |

## Seen, and left as it is

**XConnect's request: open questions for DentalXChange.** Its description of the request is not public, so nobody here knows whether these are wanted so:

- A primary claim: each procedure has a co-payment of the whole fee (`PR`, 3), with 0 paid on the day of the procedure.
- Another coverage (`additionalSubscribers`): the patient's own address, birth date and marital status, and the claim's own place (`sequenceCode`) and relationship. Only the member number, the plan and the payer are the other's.
- With the setting for payments by claim, a total payment of the first insurance is counted for each of the patient's other coverages, not only for the one that paid it.
- A procedure's own note (`comment`) is never in it.
- A site (`facilityIdentifier`) is in it only when the site's provider is also the provider of a line.
- The license is the provider's general one, not the one for the clinic.
- The practice's pay-to address is in it only for a claim of a clinic.

**The claim files:**


- An ordering provider who is the procedure's own provider, while the setting for a separate treating provider is off, isn't checked before sending. Without a last name they are left out of the file, with their address and telephone.
- Claim identifiers are cut to 20 characters (17 for Denti-Cal). Two that differ only after that are the same for the payer. The program's own are shorter.
- The dash of a subscriber's number is taken out for the claim's own insurance (2010BA) and stays for the other insurance (2330A).
- The Dutch file has the procedure's fee, always with the quantity 1: neither the units of the procedure nor the fee that the claim bills. Nothing in the code or the notes says whether the format wants it so.
