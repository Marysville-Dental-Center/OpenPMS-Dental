# Port note: B-ERA (ERA processing and ERA display fields)

Branch `port/b-era`, cut from `m1/integration-a2-patch`. Backlog section: [port-backlog.md, B-ERA](../specs/port-backlog.md). Built in the single-wave run, at the same time as the other packages, so the hooks into shared files are kept to a few lines and the logic lives in new files.

Sources: public only. The Open Dental release notes for 24.4, 25.1, 25.2 and 25.4 (the ERA display fields were backported to 25.3.78) and the published database documentation (`DisplayFieldCategory.ERA = 23`). Nothing below copies Open Dental text. Where the public sources say nothing, the behaviour is this fork's choice and is marked **INFERRED**.

## Features

| Feature ID | Status | Summary |
|---|---|---|
| `v24_4-manage-era-mismatch-match` | built | Already allowed in our 24.3.43 code (OK/Cancel instead of a hard stop). The warnings now show the claim's value and the value the ERA expects. Payment entry for a mismatched claim checked by test. |
| `v25_1-manage-era-autosplit-carc` | built | New option "Auto split ERAs with CARC denial codes listed above" (off by default). Automatic processing moves the denied procedures to a new unsent claim and processes the rest. |
| `v25_2-manage-era-carc-logic` | built (design is ours) | GROUP-CODE entries (`CO-97`), $0.00 adjustments never hold a claim back, the check runs on each claim after a split, and the message and the report name the matching entry ("CO-97 on procedure Z0220"). Save-time validation and a tooltip. |
| `v25_3-account-era-displayfields` | built | Setup, Display Fields, category ERA (23): the office chooses, orders, sizes and renames the columns of the Claims Paid grid of the ERA window. |
| `v25_4-claims-era-displayfields` | built here (implement once) | The 25.4 detail: the 24.3 columns are the defaults; Recd and Patient can't be removed; fork extras Subscriber ID, Allowed and Matched Claim. M2-VERIFY only needs to compare. |

### v24_4-manage-era-mismatch-match

- `FormEtrans835ClaimSelect.butOK_Click` uses `EraClaimMismatch` (new, `OpenDentBusiness/X12/EraClaimMismatch.cs`) for the fee and date checks and the warning texts. The fee warning shows the claim fee and the ERA's CLP03; the date warning shows the claim's date and the ERA's service date range; a split ERA claim (several CLP segments) shows the ERA fee its procedures should add up to.
- The checks are the 24.3 ones, moved into the business layer so they can be tested: a reversal's fee compares by absolute value; a preauthorization whose ERA reports 01/01/1900 never mismatches.
- Verified, not changed: `FormEtrans835ClaimSelect.FillClaimDetails` shows ERA lines that match no procedure in red with IsMatch "N". Payment entry (`Etranss.TryImportEraClaimData`, manual mode) leaves an unmatched procedure at zero and puts the unmatched ERA line's money on a By Total row the user must allocate; automatic mode refuses such a claim. Both are covered by `MismatchedClaim_ManualEntryPutsUnmatchedLinesOnATotalRow_AutomaticRefuses`.
- The window marks a claim (red and bold, and selected when it is the only one) by its fee only when the amounts are equal to the cent (`EraClaimMismatch.IsFeeOfClaim`, 2026-12-27). Before, the text of the claim's fee had to contain the box's, so 100 also fit 1100.00. With an empty box the date alone decides, as before.

### v25_1-manage-era-autosplit-carc

- **Preference.** A checkbox under "Don't auto-process claims w/ these CARCs" in Setup, Preferences, Manage (`UserControlManageGeneral`). It is disabled while the code list is empty, and saving with an empty list turns it off.
- **Storage (deviation).** Open Dental's real preference name is not public, and `tests/RegistryTests/PrefNameTests` forbids registering the proposed name `EraAutoSplitCarcDenials` in `PrefName` until it is confirmed. So the setting is a fork-owned preference row, `ForkEraAutoSplitCarcDenials`, outside the `PrefName` enum (the same pattern as `ForkDxcPartnerClient`): the row is written the first time the office saves the setting, and a missing row reads as off. No migration step and no `Pref.cs` or `PrefInfos.xml` change was needed, so the assigned level range 2027000401 to 2027000499 is unused. An office that turned the option on in Open Dental 25.1 or later has to turn it on again here.
- **Rules** (`EraAutoSplit.GetPlan` and `EraAutoSplit.SplitDeniedProcsIfNeeded`, new file `OpenDentBusiness/X12/EraAutoSplit.cs`), for each matched ERA claim during automatic processing (Auto Process button and automatic processing at import):
  - no listed CARC: processed as before;
  - option off: not processed, as in 24.3;
  - a listed CARC on a claim-level adjustment: not split, not processed;
  - every procedure line carries a listed CARC: not split, not processed;
  - a preauthorization, a reversal, or a claim the payer reported in several CLP segments: never split;
  - the claim is already received, or a procedure on it is already received, or it is a preauth or capitation claim: never split;
  - posting the rest of the claim would need a By Total row, which automatic processing refuses (for example an adjustment on the claim itself that is not listed, such as OA-23 $5, so the claim payment differs from the sum of the lines): not split, not processed;
  - a line with a listed CARC has no number of ours, and a procedure that would stay on the claim has the same code and fee (2026-12-27): not split, not processed, because the wrong one of the two could be moved and the other one paid;
  - otherwise the lines with listed CARCs are split off.
- **A line without our number never takes a procedure that another line names** (2026-12-27), for the split (`EraAutoSplit.MatchClaimProcs`), for a claim that the payer split into several loops (`Hx835_Claim.FindClaimProc`, also in the window Select Claim) and for whether a payment was entered (`Hx835_Proc.TryGetMatchedClaimProc`); and a line with a number finds that procedure before one that is only alike. Before, of two procedures with the same code and fee the first was taken for the denied line, even when the paid line had its number.
- **Split.** `Claims.InsertSplitClaimForEra` (new, in `Claims.cs`) runs the same steps as the Split Claim button of the ERA payment window: `Claims.InsertSplitClaim`, an `etrans835attach` row for the new claim on the same CLP, and the multi-visit groups of the claim's procedures. The new claim is set to Unsent (U). The rest of the claim is then posted from a copy of the ERA claim without the split lines (`EraAutoSplit.GetRemainingClaim`), so the denied lines are not looked for on it and the claim totals still balance.
- **Notes and audit.** One line per split ("Auto split: patient, claim #A: Z0220 moved to new unsent claim #B (CO-97 on procedure Z0220).") goes into the automatic processing message (`Claims Split Automatically: n`), on top of the etrans note (the Note column of the ERA list), and into a `ClaimEdit` security log entry with the original ClaimNum as FKey.
- **When a split is refused,** the CARC message says why ("Auto split was not possible: ...").

### v25_2-manage-era-carc-logic

Only "additional logic" is public. Built as proposed in the spec (`OpenDentBusiness/X12/EraCarcRules.cs`):

1. **GROUP-CODE entries.** A bare entry (`97`) matches the reason code under any group code, as in 24.3; `CO-97` matches only that pair. Group codes CO, PR, OA, PI and CR. Entries are trimmed and compared without regard to case (24.3 compared them exactly). An entry that is not GROUP-CODE is kept whole, so every value 24.3 accepted matches what it matched before.
2. **$0.00 adjustments** never hold a claim back. Note: our 24.3 835 parser (`X835.ProcessCAS`) already drops CAS amounts of zero, so this rule only matters for adjustments built some other way.
3. **Each resulting claim is checked on its own.** After a split, the no-auto-process check and every other automatic processing check run on the remaining claim. A split happens only when the remaining claim passes all of them, all its lines match a procedure, and its payment needs no By Total row (`EraAutoSplit.WouldNeedByTotalPayment`, the same arithmetic as `Etranss.TryImportEraClaimData`), so a split is always followed by its payment. All these checks run before anything is written to the database.
4. **The matching entry is named:** in the automatic processing message ("CO-97 on procedure Z0220", "PR-16 on the claim") and in a new last column, "CARC Hold", of the claims grid in the ERAs Automatically Processed report (filled for claims that are not received).
- **UI.** A tooltip on the text box explains the syntax. Saving checks every entry: 1 to 5 letters or digits, optionally preceded by CO, PR, OA, PI or CR and a dash.

### v25_3-account-era-displayfields and v25_4-claims-era-displayfields

- `DisplayFields` is now `partial`; the ERA lists and helpers are in the new `OpenDentBusiness/Data Interface/DisplayFields.Era.cs`, reached from `GetDefaultList` and `GetAllAvailableList` through two early returns.
- Internal names are the 24.3 column titles (`Recd`, `Patient`, `DateService`, `Claim Identifier`, `Payor Control#`, `Status`, `ClaimFee`, `InsPaid`, `PatPort`, `Deduct`, `Writeoff`); the default list is that set in 24.3 order and widths. Extras: `Subscriber ID`, `Allowed`, `Matched Claim`.
- Recd and Patient can't be removed: `FormDisplayFields` refuses (through the category-neutral `DisplayFields.IsRequiredField`), and the ERA window puts them back if a stored list lacks them.
- Rows are stored like every other category (`displayfield` with `Category=23`). In this version display fields are not per clinic or per user, so neither are these.
- `FormEtrans835Edit` builds `gridClaimDetails` from the list (description, width, order) and fills cells by internal name. Patient and Status take up the free width as in 24.3; when the chosen columns are wider than the grid, the grid scrolls sideways instead. The window's "is everything received" check on close now finds the Recd column by name, because the office can move it.
- `FormDisplayFieldCategories` no longer lists a category that has no fields in this program (today only placeholder 22, the 25.4 Account service date view), and lists it as soon as its package adds fields.

## Files

Owned by B-ERA: `OpenDentBusiness/Data Interface/Claims.cs` (two methods added after `InsertSplitClaim`), `OpenDentBusiness/Data Interface/DisplayFields.cs` (`partial` and two early returns), `OpenDentBusiness/X12/X835.cs` (CARC check, `partial` on `EraAutomationResult`, one line each in the CARC message and the automatic processing message), `OpenDental/Forms/FormDisplayFieldCategories.cs`, `FormDisplayFields.cs`, `FormEtrans835ClaimSelect.cs`, `FormEtrans835Edit.cs`, `FormRpEraAutoProcessed.cs`, `OpenDental/User Controls/Preferences/UserControlManageGeneral.cs` and `.Designer.cs`. `FormEtrans835ClaimPay.cs` is owned but unchanged.

New: `OpenDentBusiness/X12/EraCarcRules.cs`, `EraAutoSplit.cs`, `EraClaimMismatch.cs`, `OpenDentBusiness/Data Interface/DisplayFields.Era.cs`, `tests/BERATests/` (new test project), this note.

Outside the owned list:

- `OpenDentBusiness/Data Interface/Etranss.cs`: one statement in `TryAutoProcessEraEob`, just before `CanClaimBeAutoProcessed`, that calls `EraAutoSplit.SplitDeniedProcsIfNeeded` and replaces the ERA claim with the remaining copy. The automatic processing loop lives there, so the feature can't work without it. B-CLAIM owns this file later (B2).
- `OpenDentBusiness/OpenDentBusiness.csproj`: four `Compile` lines for the new files, next to `X12\X835.cs` and `Data Interface\DisplayFields.cs`.
- `OpenDental.sln` and `OpenDental.Local.slnf`: the new test project.

Not changed: `Pref.cs`, `PrefInfos.xml`, `DisplayField.cs` (the enum value 23 was already there from M1-01), CRUD, migrations.

## INFERRED behaviours

- The auto split never splits a line that has a listed CARC but still carries an insurance payment (not a plain denial; splitting it would lose the payment and the ERA total would no longer match the claim payment). Such a claim is held back as in 24.3, with the reason.
- The new claim is Unsent (U), as the spec says; its date sent and other fields are whatever `InsertSplitClaim` copies (the same as a manual split). Its claim identifier is a new one (`ClaimIdPrefix` plus ClaimNum), as for a manual split.
- A split is made only when the remaining claim passes every other automatic processing check; otherwise nothing changes and all the reasons are reported for the whole claim.
- The By Total check before a split repeats the arithmetic of `TryImportEraClaimData` for an original payment where every line matches a procedure: the remaining claim's deductible, allowed amount and insurance payment, less the sums of its lines, must each round to $0.00, and so must the write-off when `EraAutoPostWriteOff` posts write-offs for the claim (`EraAutoSplit.CanAutoPostWriteOff`; a negative difference counts as zero, as there). Because the split lines' amounts are taken out of both the claim totals and the lines, this is the same as asking whether the whole ERA claim balances. When it does not, the claim is held back with "Auto split was not possible: the rest of the claim would need a By Total payment." The arithmetic is copied, not shared, because `Etranss.cs` is B-CLAIM's file; if B-CLAIM changes the By Total rule in `TryImportEraClaimData`, `WouldNeedByTotalPayment` must follow.
- Security log: `ClaimEdit` (the spec's proposal), FKey = original ClaimNum, new ClaimNum in the text.
- `etrans835attach` rows are ordered by `DateTimeEntry` and the first row of a CLP is the claim the ERA pays. An automatic split inserts its row within the same second as the original attach, so `Claims.MoveEraSplitAttachAfterOriginal` moves the split row one second later when needed. The split in the ERA payment window does the same since 2026-12-26 (`Claims.InsertEraSplitAttach`, both), and rows of one second are read by their number (`Etrans835Attaches`): the table gives a new row the place of a deleted one, so without the number the later row could come first. Tests: `SplitInTheWindow_InTheSecondOfTheAttach_IsBehindTheOriginalClaim`, `AttachesOfOneSecond_AreInTheOrderTheyWereEntered`.
- An ERA claim is a supplemental payment when another ERA of the same claim came earlier (`Hx835_Claim.GetIsSupplemental`, `etrans.DateTimeTrans`). The ERAs of one file have one time; since 2026-12-26 the lower `EtransNum` is the earlier one then. For stored ERAs only this changes: the Supplemental column of ERAs Automatically Processed, and the status of an ERA whose payment is in no row, where the claim's rows name no ERA. Automatic processing refuses a supplemental ERA when the claim has a payment of unknown origin (`EraClaimProcLinks.HasPaymentOfUnknownOrigin`: typed by hand, or older than `claimproc.Etrans835AttachNum`), also when the two came at different times: until then it posted it, and a payment that had been typed with both amounts was counted twice. A payment of unknown origin is a received or supplemental row with an amount paid, a write-off or (since 2026-12-27) a deductible, so that a payment of 0.00 that went to the deductible is not entered again. A reversal is refused only when an amount or a deductible was taken back already. Tests: `EraSameTimeDbTests`. The OpenPMS API's posting needs both rules.
- ERA display fields: the internal names are the 24.3 column titles (Open Dental's names for 25.3.78+ are not public). A stored row with a name this program does not know is ignored when the grid is drawn (never deleted); if nothing usable is left the defaults are used.
- The extras' content: Subscriber ID is the NM1*IL ID (or NM1*QC when there is none); Allowed is the claim's insurance paid plus patient responsibility; Matched Claim is the attached ClaimNum, or "Detached".
- CARC entries are compared without regard to case and trimmed. An entry `PI-45` will not match a payer's PI-45, because the 24.3 parser already rewrites group PI with reason 45 to CO.

## Interplay with packages built in parallel

- **B-CLAIM** (owns `Etranss.cs`, `ClaimProcs.cs`, `FormEtrans835ClaimPay.cs` in B2): keep the one-statement hook in `TryAutoProcessEraEob` (a wiring test checks it runs before `CanClaimBeAutoProcessed` and the import). `EraAutoSplit.WouldNeedByTotalPayment` and `CanAutoPostWriteOff` repeat the By Total and write-off rules of `TryImportEraClaimData`; a change to those rules there must be made in both places (or `TryImportEraClaimData` can call the two helpers). If B-CLAIM wants the manual Split Claim button to share code with the automatic one, `butSplitProcs_Click` can call `Claims.InsertSplitClaimForEra(_claim,listClaimProcsSelected,ListClaimProcs,_x835.EtransSource.EtransNum,_hx835_Claim.ClpSegmentIndex,isUnsent:false,out _)`; I left that window untouched to avoid a collision. If B-CLAIM adds claim-procedure audit entries, the automatic split already writes a `ClaimEdit` entry.
- **M2-ERA** (X835, `FormRpEraAutoProcessed`, the ERA forms, `Etrans835Attaches`): the report's claims grid has a new last column "CARC Hold"; add new filters around it. The 26.1 claimproc-to-ERA link should also be written for the claimprocs posted after an auto split (they are posted by the same `TryImportEraClaimData` call). `GetCarcCodesNoAutoProcessForClaim` now returns match descriptions, not bare codes.
- **M2-02** (DisplayFields.cs available lists, 25.4/26.1 preferences): `DisplayFields` is now `partial`; put new categories' lists in the existing switch as usual (the ERA early returns sit before the switch). When the census or the owner confirms Open Dental's name for the auto split preference, register it in `PrefName`, seed it, and switch `EraAutoSplit.IsEnabled`/`SetEnabled` to it (copying the fork row's value once). The comment on `DisplayFieldCategory.ERA` in `DisplayField.cs` ("No fields yet in this program") is now stale; it is a foundation file, so I left it.
- **M2-SDV** (`FormDisplayFieldCategories`, `FormDisplayFields`, category 22): category 22 is hidden until `GetAllAvailableList` returns fields for it. `FormDisplayFields.butRight_Click` now refuses to remove fields for which `DisplayFields.IsRequiredField` is true; add category 22's required fields there if it has any.
- **M2-CLAIMRCV** (`Claims.cs`): two new methods after `InsertSplitClaim`, nothing else changed.
- **M2-VERIFY**: `v25_4-claims-era-displayfields` is implemented here with the 25.4 detail.

## The claim that an ERA finds by its last step (2027-01-01)

`Claims.GetClaimFromX12` looks for an ERA's claim by our procedure numbers and by the identifier, each among the claims of the same total, and last by the patient's name, the subscriber, the day and the total. A claim that was split after
it was sent has another total than the ERA, so the last step could take a second claim of the same day and total for it, and automatic processing booked and finalized the payment there. Now the last step takes no claim when the ERA's
identifier is exactly that of another claim of the patient of the same day, whatever its total, unless the ERA's procedures stand on the claim that was found and on none with that identifier (the rest of a split claim comes back with the number of
the first part); or when the ERA names procedures of ours that stand on claims of the patient and none of them on the one that was found.
A person matches it then, and the ERA window and the message of Auto Process say why. The steps before it are as they were. Status
answers (277) go the same way. It takes one query more, for all identifiers of the message together, and only when the last step has found a claim. `ClaimMatchLastStepDbTests`.

**A limit that is known:** a split claim of the primary insurance beside the secondary's claim, which has the same procedures, when the ERA's identifier is not ours and both have one subscriber number. The secondary's claim is taken, as before.
"Processed as primary" (CLP02) doesn't tell them apart: payers say it of their own first processing on a secondary claim too.

## An ERA whose payment no row shows (2026-12-26)

Rows that were entered from an ERA name it (`claimproc.Etrans835AttachNum`). For rows that name none (typed by hand, or older than the link) `Hx835_Claim.IsProcessed` asked only whether a row of the procedure has any amount, so an ERA counted as entered when its payment was in no row: a second payment after a first one typed by hand, or a payment of another amount.

`EraUnlinkedPayments.IsPaymentMissing` is asked last, when the matching so far says "entered". The ERA claim stays entered when the rows without an ERA show

- its amount: the sum of all of them, of the received ones, of the supplemental ones or of those of one insurance payment; or one By Total row; or, when the ERA pays exactly one procedure, the row of that procedure. Another single row does not count, since its amount can be the same by chance. Of a claim that has an earlier ERA attached only the supplemental rows count, because the received ones are that ERA's payment. This is asked for each row's own claim, since the rows can be on several (below). When the ERA's own claim has an earlier ERA, its supplemental rows are also compared alone, because a received row on a claim that was split off can be in the same insurance payment;
- its check or EFT number, in the insurance payment that a row is in, unless less was typed than the ERA pays ([era-typed-before.md](../specs/era-typed-before.md), 2027-01-01; before, the number alone was enough); or
- the same payment received twice: an earlier ERA of the claim with the same number and payer.

Where the matching so far says "not entered", the sum decides since 2027-01-01 (`EraUnlinkedPayments.IsAllThere`): rows that belong to no other ERA and come to what this one pays, or have its check number and not less, are its payment, whatever their day
and write-offs. A row on a check with another number than the ERA's never counts by its amount, here and above: two checks are two payments, and staff look.

When the payer split the claim over several CLP loops, the loops are entered together: the money of all of them is compared with the rows on the claims of all of them, those that staff attached to a loop and those they split off from one, whichever loop it was. An example: the claim has an earlier ERA and a supplemental row of 5.00, the claim split off from it has none and a received row of 20.00, and the ERA pays 25.00: entered. A claim that was split off is new, so an earlier ERA of the original claim did not pay it, unless that ERA is attached to it as well, as the one is in whose payment window it was split off. The matching before it does the same when a loop's procedures are not all on its own claims (so also `MayBeProcessed`). Rows that only wait for a payment (Not Received, on a claim that was split off) show none. Numbers and payer names are compared as far as the record holds them: 25 characters in an insurance payment, 50 and 60 in `etrans835`.

A procedure without its number in the ERA is matched as before: by the code, and in a loop whose claim has an earlier ERA only with a supplemental row, whichever claim the row is on. So an ERA with codes only can stay Unprocessed when its payment is a received row on a claim that was split off.

**An open claim is not entered by a row on the claim that was split off from it** when a line of the ERA has no procedure number of ours and its code and fee fit both: a procedure that still waits on the claim, and the one that was split off. Whether the row there waits, or was received with just this amount, it does not say whose the line is (also when the ERA pays nothing); only the ERA's number in the insurance payment does. Once the claim is received, the amounts decide as above, and the ERA shows as entered. With our procedure number in the ERA there is no doubt, and the row counts.

Otherwise it is Unprocessed. Reversals, preauthorizations and ERA claims that pay nothing are as before. Such an ERA claim is never posted by itself: automatic processing leaves it to staff with one reason, "A payment on the claim was not entered from an ERA, and may already include this one.", whether the ERA is the claim's first payment or a supplemental one (`Etranss.TryAutoProcessEraEob` also reads the rows of the claims that were split off; before, a payment entered there was not seen, and the reason given was another one). Since its claim is not entered, the ERA gets no insurance payment by itself either; before, one that counted as entered and was in no insurance payment (Not Finalized) got one with the typed rows when their amount together was the ERA's, for example the money of an earlier ERA of the same amount.

**Before posting, one more question** (`EraUnlinkedPayments.HasPaymentOnClaimSplitOff`, 2026-12-27): has a claim that was split off from this one a payment that was not entered from an ERA? Then nothing is posted, whatever its amount, and the reason is "A payment on a claim that was split off from this one was not entered from an ERA, and may already include this one. Check both claims." (it stands in place of the one above). Without the question the ERA was posted a second time, to the procedure left on the claim, when that has the same code and fee as the one that was split off and the ERA has no procedure numbers: a supplemental payment always, since codes find only supplemental rows. Split off means in the ERA payment window of this ERA or of any other that is attached to the claim (one read of these ERAs' attaches, and one of the rows, for all claims of the ERA). A split in Edit Claim leaves no trace of where the new claim came from, so it cannot be asked about.

**A line that may be for the claim that was split off is not posted either** (`EraUnlinkedPayments.HasLineForClaimSplitOff`, 2026-12-27), whether the procedure there still waits or was paid by another ERA. A line is for it when it has its procedure number, and may be for it when it has no number of a procedure on this claim, but the code and the fee of the one that was split off. The reason is "The payment may be for a procedure that is on a claim that was split off from this one. Check both claims, and enter the payment from the ERA by hand on the one that it is for." Before, such a line was posted by its code and fee to the procedure left on the claim, also when it had the other one's number. A line with the number of a procedure on the claim is certain and posted. The fee of a reversal is compared below zero. A claim that was split off in the payment window of another ERA only, and that this ERA pays in a claim loop of its own, is not looked at, by its code and fee or its payments: what is for it stands in its own loop. The number of its procedure in this claim's loop still counts.

**Amounts of an ERA that can't be read** (2026-12-27). The API names them (`UnknownAmounts`) and answers 0 in their place. The generated types ask at every read (`UnknownAmount`): the member itself throws for such an amount, and its `...IfKnown` is null, so no
code can take the 0 for the ERA's. The payment window shows them as the program's own reading does (`EraRowsNotRead`, below).

**Lines of the ERA without a row** (2026-12-27). In the ERA payment window, and before automatic processing posts, some lines are not put on a procedure of the claim although one with the same code and fee waits there (`EraLinesWithoutRow`, `Etranss.TryImportEraClaimData`):

| Reason | The line |
| --- | --- |
| Received | has the number of a procedure of the claim that is received already, while the claim is not. Before, it was put on the like procedure, and in a claim that the payer split into several loops its amounts replaced the ones in the received row |
| OnSplitOffClaim | has the number of a procedure on a claim that was split off, or no number and a code and fee that only such a procedure has |
| Unclear | has no number, and its code and fee fit a procedure here and one on a claim that was split off. A procedure that another line of the ERA names is not meant |
| NoProcedure | fits no procedure of the claim, as before |

The money of a line that fits no procedure is in the Total Payment row, as before. That of the others is in no row: it may be entered already or be for another claim, and a window that was saved unchanged would pay it twice or on the wrong claim. Automatic processing posts nothing when there is any of these lines, as it always did for one that fits no procedure. The window has a strip above its rows: each of these lines with code, fee, paid amount and reason (three, then how many more; all are marked in EOB Procedure Breakdown), how much of the ERA's payment is entered, and how much is not entered yet. It follows what is typed; what a row had before this payment does not count. Save asks its question about the totals once when they differ. Without such a line the window is as before. A further payment on a received claim is still entered in new supplemental rows. With the claims area served, the lines come with the preview (`WithoutRow`, `EraLineWithoutRow.FromApi`), and the window finds each in its own reading of the ERA by its position in the message.

Two lines of one procedure, in a claim that the payer split into several loops, are added up in its row. Before, the row was counted twice and lost the payment to the Total Payment row. A remark that both lines have is in the row once, in every claim.

**An ERA of which a part is entered** (`EraAmountMissing`, 2026-12-27). When the payment window is saved, the claim has a row that is linked to the ERA and no waiting procedure, which used to be enough for "entered", although the money of a line for a claim that was split off is in no row. Now such an ERA claim is not entered while

missing = what its loops say minus what is entered

is above 0. What the loops say is the paid sum of the loops that are entered together (the claim's own and those the payer split it over), by the claims or by their lines, whichever is less: staff may have left out the payer's amounts on the claim itself. What is entered: the rows linked to one of these loops, with their sign, and typed payments above 0, so that a payment that was given back later is not missed again. Rows linked to another ERA or another loop are left out. What they took back from the claim, beyond what other ERAs had paid on it, is taken off the typed payments first: a correction comes after a reversal, and the payment before it was often typed.

Never more is missing than the paid lines that are for, or may be for, a procedure on a claim that was split off (OnSplitOffClaim, Unclear), less what is entered for them there or elsewhere. So a line that staff entered with another amount never keeps an ERA open. For them count: on the claims that were split off, the rows of the procedures that the lines can mean, and total payments; and the rows of the same patient on any other claim that are in an insurance payment with the ERA's check or EFT number. A procedure's rows on another claim, such as the other insurance's, are not looked at. Deductibles do not count. A reversal or a predetermination is never held back, and a claim with typed rows only keeps the rule above. The table of cases is in `EraAmountMissingTests`; the OpenPMS API works by the same one.

The ERA then stays Unprocessed or Partial, also after Finalize Payment. The empty Recd cell says how much is missing and the three ways out, and so does a double click, which then opens the claim: the payment window would enter the same lines again. The ways out: enter the rest on the claim that it is for; put the ERA's check number on the insurance payment that has it; or Detach Claim. Automatic processing posts nothing and says how much is missing, and the ERA cannot be deleted.

**A paid amount that can't be read** (`EraPaidNotRead`, 2026-12-27). `X835.ListNotRead` names it, and 0 stands in `InsPaid`. That 0 is never taken for the payment:

- *The claim's own amount (CLP04) can be read.* The lines whose amount (SVC03) can't be read are worth, together, what the other lines leave of the claim's payment, never below 0. With that number every rule above is the same as without them: what is missing has an amount, and typed payments must have it all.
- *CLP04 can't be read either.* Nobody knows what those lines paid, so only what staff entered closes them, 0 too. Each of them needs a received row of its procedure, linked to this ERA or typed, on the claim or on a claim that was split off; two lines alike need a row each. A line that fits no procedure is closed by a row of a procedure that no other line is for. A total row on the claim closes all of them, but only one whose paid amount is above 0: the payment window also makes a total row for a deductible, an allowed amount or a write-off alone, and staff who may not save total payments empty it, so 0.00 there doesn't say that anybody saw the line. A total row on the claim that was split off closes the lines for that claim, 0 too: staff entered that claim itself. A claim without lines is closed by any received row. Until then the ERA is open, and what is missing is said without a number. The rows of those procedures don't count for the other lines, a total row does.
- *Only CLP04 can't be read.* The lines say what was paid.
- *CLP04 can't be read, and the claim was set to Received by hand:* rows that are 0.00 in all, without a link to this ERA and not in a payment with its check number, are never its payment, whether its lines can be read or not. A typed deductible or write-off changes nothing. Of a claim that the payer split into parts, one such amount is enough. Such rows aren't the payment of an earlier ERA with the same check number and payer either, so this one stays open too; without a received row, or when one of the rows was entered from another ERA, the earlier ERA is the open one, as always. A payment that really was 0 is entered from the ERA with 0, or is put in an insurance payment with its check number; the empty Recd cell says so.
- *Payments typed by hand* that name no ERA: with CLP04 unread, the rows beside the ones that closed the lines must have at least what the readable lines paid. A total row is compared with the lines in all four amounts; one that can't be read isn't compared (the deductible, the write-off, the allowed amount). The check number of the insurance payment decides as before, whatever the amounts: how much is missing is not known here.
- *The fee, the reasons and the other amounts* never keep an ERA open.

In the payment window the cells of what can't be read are blank, and the strip above the rows says what it is: of the payment itself, and of the claim with its other parts, each sentence once. `EraRowsNotRead` holds both, filled by the program's own reading or by `previewEraClaim`'s answer. What such an amount leaves over is in no row, but for the payment: where CLP04 can be read, the Total Payment row begins with what the rows leave of it, except when the line has no row for another reason than that it fits no procedure (received already, on a claim that was split off, or unclear). Of a claim that the payer split into parts, this holds for each part by itself, and the row begins with the sum of what is left of the parts. An allowed amount with a part that can't be read is stored as none, so that no wrong one gets on the allowed fee schedule. Saving always asks about the totals. A total of the rows (`EraRowsNotRead.GetTotalText`) is blank while such a cell is blank, unless the sum is the ERA's own total, because the Total Payment row then has what the cell lacks; the strip says that it stays empty until the amount is entered. The Total Payment row's own cells are blank for what can't be read of the claim itself (`GetNamesTotalRow`), and the two audit trail entries of the ERA window say `not known` instead of 0. In the grids, the EOB totals and ERAs Automatically Processed the amount is empty and never 0.00 (`EraShown`), also an allowed amount that would be worked out from it, and the line is marked as one without a row. The stored amount of such a payment is 0 (`etrans835.InsPaid`), so the list of ERAs and ERAs Automatically Processed find it by reading the files of those with 0 (`Etrans835s.GetEtransNumsAmountNotRead`; the OpenPMS API names it in `UnknownAmounts`), and it passes the list's filter by amount. A write-off that can't be read is blank only when the ERA's write-offs are entered with the payment, not with a supplemental one. The cases are in `EraAmountMissingTests` (9 and 10) and `EraUnlinkedPaymentsDbTests.NotRead.cs`.

**What the payment in the claim decides.** `Hx835_Claim.MayBeProcessed` is the matching without this rule, and of two ERAs of one time also the one from before the second was a supplemental payment. It stands where the status would open or close something although a payment is in the claim, whichever ERA it is from:

| What | Goes by |
| --- | --- |
| Recd in the ERA window and in ERAs Automatically Processed, the lists of ERAs, the stored status | `IsProcessed`, `GetStatus` |
| A double click in the ERA window: Edit Claim, or the ERA payment window with its question about a supplemental payment | `IsProcessed`; Edit Claim also when only a part is entered |
| Auto Process may start, and which claims it tries | `GetStatus`, `IsProcessed` |
| Auto Process enters the claim | not when `MayBeProcessed` |
| Delete in the ERA window | `GetStatusForDelete` (`MayBeProcessed`): refused as before while the claim is received, since the ERA may be the only paper of a payment typed by hand |
| Process Unsent Claims of the Next Insurance in ERAs Automatically Processed | `MayBeProcessed`: the payment before the next insurance is in the claim |
| Detach Claim, Finalize Payment | the claims' own status, as before |

**When the typed payment is the ERA's after all** (typed with another split): the ERA's check or EFT number in the insurance payment, or the amounts corrected in the claim, or the claim detached from the ERA. Finalize Payment in the ERA window writes the number itself when the typed payment is in no insurance payment yet. The empty Recd cell of such a claim says so in its tool tip, in both windows.

**The stored status follows the insurance payment** (`Etrans835s.UpdateStatusesForPayment`, `UpdateStatusesForDetached`). It gets the value that closing the ERA window would store, for the ERAs of the payment's claims whose number, compared as above, is

| After | the number is | which ERAs |
|---|---|---|
| the payment is saved with another check number; claims are attached to it in the batch window; Finalize Payment in the ERA window | the payment's | those not finalized |
| the payment is saved with another check number | the one it had before | all, since only that number may have shown the payment |
| claims are detached in the batch window; the payment is deleted | the payment's | all |

It takes one query (deleting a payment a second one, for its claims), none when the number stays the same or there is none, and a failure is logged without touching the payment. A payment that Finalize Payment in Edit Claim makes has no number while it gets its claims; the status follows when the number is saved. No window puts a single row on a payment with a number or takes one off. The OpenPMS API does the same in its own saves of a payment.

What can still be shown as Unprocessed without need: a payment typed by hand that holds two ERAs' money, without either check number. Telling it for certain takes the earlier ERA's amount for the claim, which is only in its file.

**Since when:** all ERAs, however old (owner, 2026-12-27: "Yes, all of them"). The list shows the stored status and works nothing out, so an older ERA changes there when its status is worked out again: when the ERA is opened and closed, when its insurance payment is saved (above), or by the one pass of the OpenPMS API over the stored statuses (below), where the API has done it. Nothing is posted by a new status: an old ERA that turns to Unprocessed is refused by automatic processing as any other whose claim has a payment (`OldEra_IsNotEntered_AndPostsNothingByItself`), and the fully automatic processing takes only the ERAs that are being imported.

**The order of the rule,** the same in the program and in the OpenPMS API, for each claim of the ERA (CLP loop):

1. Not attached to a claim, or the claim is not received: not entered, as before.
2. A row names this ERA claim (`claimproc.Etrans835AttachNum`): entered. Nothing below is asked.
3. Rows that name another ERA's claim are left out. When the rest does not match the ERA's procedures (first the loop alone, then all loops of the claim together): not entered, as before.
4. A reversal, a preauthorization, or a claim whose loops together pay 0.00: entered.
5. The amount is in the rows (the first point of the list above): entered.
6. The ERA's check or EFT number is that of an insurance payment one of the rows is in: entered.
7. The claim has an earlier ERA with the same number and payer: entered.
8. Otherwise not entered.

The date of the ERA is in none of them. The ERA's status then follows from its claims as before: Unprocessed when none is entered, Partial when some are, Not Finalized when one of them is in no insurance payment, else Finalized.

**The one pass over the stored statuses** is a job of the OpenPMS API, once after its deploy, in small portions. The program has none. It

- takes the rows of `etrans835` whose `Status` is Partial (2), Not Finalized (3), Finalized with detached claims (4) or Finalized (6), of any date. Unprocessed cannot become less, and an ERA whose claims are all detached (5) has none to ask;
- works the status out as the closing ERA window does, from the ERA's file and what the claims have now. An ERA whose file cannot be read, or whose file has another number than the row, is left alone and counted;
- stores it only when it is Unprocessed (1), Partial (2) or Not Finalized (3) and less than the stored one, and changes no other column: an ERA is put before people again, and none is taken out of the list without anyone having looked;
- posts nothing, splits nothing and finalizes nothing, and logs how many ERAs it looked at, changed and could not read, by number only.

**Reads:** nothing while amounts are found; else one read each for all claims of the ERA (insurance payments, other ERAs, claims that were split off), kept by the `X835` (`EraPaymentLookups`). Measured with one ERA of 400 claims: 30 ms for the status of all when the amounts are found, 50 to 70 ms when none is, with two reads. The list of 400 ERAs takes 10 ms, since it reads the stored status only; working out the status of all 400, two years old and half of them without their payment in a row, takes 1.3 seconds, with and without the older ERAs in the rule.

**Tests:** `EraUnlinkedPaymentsDbTests`. The OpenPMS API needs the same rule for the status of an ERA and for its posting.

**How many stored ERAs turn.** The query reads only and gives one line of numbers: all ERAs, those with a status that can become less, those whose file could be read, and of these the ones that would turn to Unprocessed or Partial, by age, with the ERA claims whose payment is in no row. Replace `practice` by the name of the database. The time follows the number of ERA claims: 13 seconds for 21,000 in 2,500 ERAs, 34 seconds for 48,000 in 6,000 (45 MB of files, MariaDB 10.11).

It follows the rule above. Where it differs from the program, it mostly counts too few:

- Too few: the ERA's procedures are not matched with the rows. A claim whose rows have the ERA's amount but another deductible, write-off or allowed amount counts as entered here, and so does a received claim with a reversal, a preauthorization or a payment of 0.00.
- Too few: a file that cannot be read is left out (the difference between `ErasAsked` and `ErasRead`), and an ERA that would only go from Finalized to Not Finalized is not counted.
- Too many, rarely: when the payer took a payment back in the same ERA and left out its own number of the claim in some of the CLP loops, loops that the program takes together can be judged alone.
- `TurnedForAnotherReason` are ERAs in which no payment is missing by this rule, but a claim is attached to none or is not received any more: they would have turned without the rule too, once their status was worked out.

```sql
-- Counts only, changes nothing: stored ERAs that go back to Unprocessed or Partial because no row of a claim shows the payment. One line of numbers.
-- An ERA with a stored status Partial (2), Not Finalized (3) or Finalized (4, 6) turns when fewer of its claims are entered by the rule than the status says.
-- If it takes too long: put AND e.EtransMessageTextNum % 2=0 after e.Etype=27 in the first part (filepart), run it again with =1, and add the numbers from ErasRead on.
WITH filepart AS (
	-- Each file split where a claim payment (CLP) begins and, in it, where a procedure (SVC) begins: LoopNo 1 is what stands before the first claim. One line for each part.
	SELECT f.EtransMessageTextNum,j.LoopNo,j.PartNo,
		CAST(1+(CHAR_LENGTH(j.Part)-CHAR_LENGTH(REPLACE(j.Part,f.Term,'')))/CHAR_LENGTH(f.Term) AS UNSIGNED) AS Segments,
		CAST((CHAR_LENGTH(j.Part)-CHAR_LENGTH(REPLACE(j.Part,CONCAT(f.Term,'GS',f.Sep),'')))/CHAR_LENGTH(CONCAT(f.Term,'GS',f.Sep)) AS UNSIGNED) AS Groups,
		CAST((CHAR_LENGTH(j.Part)-CHAR_LENGTH(REPLACE(j.Part,CONCAT(f.Term,'ST',f.Sep),'')))/CHAR_LENGTH(CONCAT(f.Term,'ST',f.Sep)) AS UNSIGNED) AS Sets,
		CAST(IF(INSTR(j.Part,CONCAT(f.Term,'ST',f.Sep)),SUBSTRING_INDEX(SUBSTRING_INDEX(SUBSTRING_INDEX(SUBSTRING_INDEX(j.Part,CONCAT(f.Term,'ST',f.Sep),-1),f.Term,1),f.Sep,2),f.Sep,-1),'') AS CHAR(20)) AS TranSet,
		CAST(IF(j.PartNo=1,SUBSTRING_INDEX(SUBSTRING_INDEX(CONCAT(SUBSTRING_INDEX(j.Part,f.Term,1),REPEAT(f.Sep,8)),f.Sep,1),f.Sep,-1),'') AS CHAR(50)) AS Clp01,
		CAST(IF(j.PartNo=1,SUBSTRING_INDEX(SUBSTRING_INDEX(CONCAT(SUBSTRING_INDEX(j.Part,f.Term,1),REPEAT(f.Sep,8)),f.Sep,2),f.Sep,-1),'') AS CHAR(5)) AS Clp02,
		CAST(IF(j.PartNo=1,SUBSTRING_INDEX(SUBSTRING_INDEX(CONCAT(SUBSTRING_INDEX(j.Part,f.Term,1),REPEAT(f.Sep,8)),f.Sep,7),f.Sep,-1),'') AS CHAR(50)) AS Clp07,
		CAST(IF(j.PartNo=1 AND INSTR(j.Part,CONCAT(f.Term,'NM1',f.Sep,'QC',f.Sep)),
			CONCAT(SUBSTRING_INDEX(SUBSTRING_INDEX(CONCAT(SUBSTRING_INDEX(SUBSTRING_INDEX(j.Part,CONCAT(f.Term,'NM1',f.Sep,'QC',f.Sep),-1),f.Term,1),REPEAT(f.Sep,4)),f.Sep,2),f.Sep,-1),'|',SUBSTRING_INDEX(SUBSTRING_INDEX(CONCAT(SUBSTRING_INDEX(SUBSTRING_INDEX(j.Part,CONCAT(f.Term,'NM1',f.Sep,'QC',f.Sep),-1),f.Term,1),REPEAT(f.Sep,4)),f.Sep,3),f.Sep,-1)),'') AS CHAR(100)) AS PatName,
		CAST(IF(j.LoopNo=1,'0',IF(j.PartNo=1,SUBSTRING_INDEX(SUBSTRING_INDEX(CONCAT(SUBSTRING_INDEX(j.Part,f.Term,1),REPEAT(f.Sep,8)),f.Sep,4),f.Sep,-1),SUBSTRING_INDEX(SUBSTRING_INDEX(CONCAT(SUBSTRING_INDEX(j.Part,f.Term,1),REPEAT(f.Sep,8)),f.Sep,3),f.Sep,-1))) AS DECIMAL(12,2)) AS Paid,
		CAST(IF(j.PartNo=1,'',SUBSTRING_INDEX(SUBSTRING_INDEX(IF(SUBSTRING_INDEX(SUBSTRING_INDEX(CONCAT(SUBSTRING_INDEX(j.Part,f.Term,1),REPEAT(f.Sep,8)),f.Sep,6),f.Sep,-1)='',SUBSTRING_INDEX(SUBSTRING_INDEX(CONCAT(SUBSTRING_INDEX(j.Part,f.Term,1),REPEAT(f.Sep,8)),f.Sep,1),f.Sep,-1),SUBSTRING_INDEX(SUBSTRING_INDEX(CONCAT(SUBSTRING_INDEX(j.Part,f.Term,1),REPEAT(f.Sep,8)),f.Sep,6),f.Sep,-1)),f.Sub,2),f.Sub,-1)) AS CHAR(30)) AS ProcCode,
		CAST(IF(j.PartNo>1 AND INSTR(j.Part,CONCAT(f.Term,'REF',f.Sep,'6R',f.Sep)) AND SUBSTRING_INDEX(SUBSTRING_INDEX(SUBSTRING_INDEX(j.Part,CONCAT(f.Term,'REF',f.Sep,'6R',f.Sep),-1),f.Term,1),f.Sep,1) RLIKE '^(p[0-9]+|[xy][0-9]+/[^/]*/[^/]*)$',
			SUBSTRING(SUBSTRING_INDEX(SUBSTRING_INDEX(SUBSTRING_INDEX(j.Part,CONCAT(f.Term,'REF',f.Sep,'6R',f.Sep),-1),f.Term,1),f.Sep,1),2),'0') AS UNSIGNED) AS ProcNum
	FROM (
		SELECT t.EtransMessageTextNum,t.Sep,t.Sub,t.Term,
			CONCAT('[["',REPLACE(REPLACE(SUBSTRING(JSON_QUOTE(t.Txt),2),CONCAT(t.Term,'CLP',t.Sep),'"],["'),CONCAT(t.Term,'SVC',t.Sep),'","'),']]') AS Json
		FROM (
			SELECT x.EtransMessageTextNum,REPLACE(REPLACE(x.MessageText,'\r',''),'\n','') AS Txt,SUBSTRING(x.MessageText,4,1) AS Sep,
				SUBSTRING(REPLACE(REPLACE(LEFT(x.MessageText,120),'\r',''),'\n',''),105,1) AS Sub,SUBSTRING(REPLACE(REPLACE(LEFT(x.MessageText,120),'\r',''),'\n',''),106,1) AS Term
			FROM `practice`.etransmessagetext x
			WHERE LEFT(x.MessageText,3)='ISA' AND x.EtransMessageTextNum IN (SELECT e.EtransMessageTextNum FROM `practice`.etrans e
				INNER JOIN `practice`.etrans835 s ON s.EtransNum=e.EtransNum AND s.Status IN (2,3,4,6) WHERE e.Etype=27)
		) t
	) f
	INNER JOIN JSON_TABLE(f.Json,'$[*]' COLUMNS(LoopNo FOR ORDINALITY,NESTED PATH '$[*]' COLUMNS(PartNo FOR ORDINALITY,Part LONGTEXT PATH '$'))) j
),
fileloop AS (
	SELECT EtransMessageTextNum,LoopNo,SUM(Segments) AS Segments,SUM(Groups) AS Groups,SUM(Sets) AS Sets,
		SUBSTRING(MAX(IF(Sets>0,CONCAT(LPAD(PartNo,8,'0'),TranSet),'')),9) AS TranSet,
		MAX(Clp01) AS Clp01,MAX(Clp02) AS Clp02,MAX(Clp07) AS Clp07,MAX(PatName) AS PatName,SUM(IF(PartNo=1,Paid,0)) AS ClpPaid,
		SUM(IF(PartNo>1,Paid,0)) AS ProcsPaid,SUM(PartNo>1 AND Paid<>0) AS CountPaid,MAX(IF(PartNo>1 AND Paid<>0,ProcCode,'')) AS PaidCode,MAX(IF(PartNo>1 AND Paid<>0,ProcNum,0)) AS PaidProcNum
	FROM filepart
	GROUP BY EtransMessageTextNum,LoopNo
),
fileclaim AS (
	-- What stands before a claim tells its segment index (as in etrans835attach.ClpSegmentIndex) and its transaction set.
	SELECT l.EtransMessageTextNum,l.LoopNo,l.Clp01,l.Clp02,l.Clp07,l.PatName,l.ClpPaid,l.ProcsPaid,l.CountPaid,l.PaidCode,l.PaidProcNum,
		SUM(l.Segments) OVER w AS ClpSegmentIndex,SUM(l.Groups) OVER w AS GsNo,SUM(l.Sets) OVER w AS StNo,
		SUBSTRING(MAX(IF(l.Sets>0,CONCAT(LPAD(l.LoopNo,8,'0'),l.TranSet),'')) OVER w,9) AS TranSet
	FROM fileloop l
	WINDOW w AS (PARTITION BY l.EtransMessageTextNum ORDER BY l.LoopNo ROWS BETWEEN UNBOUNDED PRECEDING AND 1 PRECEDING)
),
eraclaim AS (
	-- The claims of each ERA, with the claim they are attached to: the first attach. ClaimNum 0: detached by a person; NULL: attached to none.
	SELECT e.EtransNum,e.DateTimeTrans,s.Status,TRIM(s.TransRefNum) AS CheckNum,TRIM(s.PayerName) AS PayerName,c.*,
		MIN(IF(c.TranSet=e.TranSetId835,c.StNo,NULL)) OVER (PARTITION BY e.EtransNum) AS StNoOfSet,
		a.ClaimNum
	FROM `practice`.etrans e
	INNER JOIN `practice`.etrans835 s ON s.EtransNum=e.EtransNum AND s.Status IN (2,3,4,6)
	INNER JOIN fileclaim c ON c.EtransMessageTextNum=e.EtransMessageTextNum AND c.LoopNo>1 AND c.GsNo=1
	LEFT JOIN (
		SELECT x.EtransNum,x.ClpSegmentIndex,x.ClaimNum,ROW_NUMBER() OVER (PARTITION BY x.EtransNum,x.ClpSegmentIndex ORDER BY x.DateTimeEntry,x.Etrans835AttachNum) AS Place
		FROM `practice`.etrans835attach x
	) a ON a.EtransNum=e.EtransNum AND a.ClpSegmentIndex=c.ClpSegmentIndex AND a.Place=1
	WHERE e.Etype=27
),
eraclaimkey AS (
	SELECT x.*,MAX(x.Clp02='22') OVER (PARTITION BY x.EtransNum,x.Clp01,x.PatName) AS HasReversal
	FROM eraclaim x
	WHERE x.StNo=IFNULL(x.StNoOfSet,1)
),
eraclaimgroup AS (
	-- The payer can split a claim over several CLP: they are entered together. LoopKey is the same for these.
	SELECT x.*,IF(x.Clp01 IN ('','0') OR x.Clp02='22' OR IFNULL(x.ClaimNum,-1)=0,CONCAT('#',x.ClpSegmentIndex),CONCAT(x.Clp01,'|',x.PatName,'|',IF(x.HasReversal,x.Clp07,''))) AS LoopKey
	FROM eraclaimkey x
),
eraclaimsum AS (
	SELECT g.*,SUM(g.ClpPaid) OVER w AS Paid,SUM(g.ProcsPaid) OVER w AS PaidProcs,SUM(g.CountPaid) OVER w AS CountPaidAll,
		MAX(g.PaidCode) OVER w AS Code,MAX(g.PaidProcNum) OVER w AS ProcNumEra,
		EXISTS(SELECT 1 FROM `practice`.claim c WHERE c.ClaimNum=g.ClaimNum AND c.ClaimStatus='R') AS IsReceived,
		EXISTS(SELECT 1 FROM `practice`.etrans835attach a2 INNER JOIN `practice`.etrans e2 ON e2.EtransNum=a2.EtransNum
			WHERE a2.ClaimNum=g.ClaimNum AND g.ClaimNum>0 AND a2.EtransNum<>g.EtransNum
			AND (e2.DateTimeTrans<g.DateTimeTrans OR (e2.DateTimeTrans=g.DateTimeTrans AND e2.EtransNum<g.EtransNum))) AS HasEarlier,
		EXISTS(SELECT 1 FROM `practice`.etrans835attach a2 INNER JOIN `practice`.etrans e2 ON e2.EtransNum=a2.EtransNum
			INNER JOIN `practice`.etrans835 s2 ON s2.EtransNum=a2.EtransNum
			WHERE a2.ClaimNum=g.ClaimNum AND g.ClaimNum>0 AND a2.EtransNum<>g.EtransNum
			AND (e2.DateTimeTrans<g.DateTimeTrans OR (e2.DateTimeTrans=g.DateTimeTrans AND e2.EtransNum<g.EtransNum))
			AND g.CheckNum<>'' AND TRIM(s2.TransRefNum)=g.CheckNum AND TRIM(s2.PayerName)=g.PayerName) AS IsSamePaymentEarlier
	FROM eraclaimgroup g
	WINDOW w AS (PARTITION BY g.EtransNum,g.LoopKey)
),
claimrow AS (
	-- The received and supplemental rows on the claims of the loops that are entered together, also on claims that staff split off. IsList1: not of another
	-- ERA, and not a received row on a claim that has an earlier ERA (that ERA's payment). IsList2: the supplemental rows alone.
	SELECT g.EtransNum,g.LoopKey,g.ClpSegmentIndex,g.DateTimeTrans,g.Status,g.ClaimNum,g.Clp02,g.IsReceived,g.HasEarlier,g.IsSamePaymentEarlier,g.Paid,g.PaidProcs,g.CountPaidAll,g.Code,g.ProcNumEra,
		cp.ProcNum,cp.Status AS RowStatus,cp.ClaimPaymentNum,cp.CodeSent,IFNULL(CAST(cp.InsPayAmt AS DECIMAL(14,4)),0) AS Amt,
		ROW_NUMBER() OVER (PARTITION BY g.EtransNum,g.LoopKey,cp.ClaimProcNum ORDER BY g.ClpSegmentIndex,a.ClaimNum)=1 AS IsFirst,
		IFNULL(k.EtransNum=g.EtransNum AND k.ClpSegmentIndex=g.ClpSegmentIndex,0) AS IsOwn,
		cp.ClaimProcNum IS NOT NULL AND k.Etrans835AttachNum IS NULL AND (cp.Status=4 OR NOT EXISTS(SELECT 1 FROM `practice`.etrans835attach a2
			INNER JOIN `practice`.etrans e2 ON e2.EtransNum=a2.EtransNum WHERE a2.ClaimNum=cp.ClaimNum AND a2.EtransNum<>g.EtransNum
			AND (e2.DateTimeTrans<g.DateTimeTrans OR (e2.DateTimeTrans=g.DateTimeTrans AND e2.EtransNum<g.EtransNum)))) AS IsList1,
		IFNULL(k.Etrans835AttachNum IS NULL AND cp.Status=4,0) AS IsList2,
		IFNULL(k.Etrans835AttachNum IS NULL AND g.CheckNum<>'' AND TRIM(p.CheckNum) IN (g.CheckNum,TRIM(LEFT(g.CheckNum,25))),0) AS IsSameCheck
	FROM eraclaimsum g
	LEFT JOIN (SELECT DISTINCT x.EtransNum,x.ClpSegmentIndex,x.ClaimNum FROM `practice`.etrans835attach x WHERE x.ClaimNum>0) a ON a.EtransNum=g.EtransNum AND a.ClpSegmentIndex=g.ClpSegmentIndex
	LEFT JOIN `practice`.claimproc cp ON cp.ClaimNum=a.ClaimNum AND cp.Status IN (1,4)
	LEFT JOIN `practice`.etrans835attach k ON k.Etrans835AttachNum=cp.Etrans835AttachNum
	LEFT JOIN `practice`.claimpayment p ON p.ClaimPaymentNum=cp.ClaimPaymentNum AND cp.ClaimPaymentNum>0
),
claimrowsum AS (
	SELECT r.*,
		SUM(IF(r.IsFirst AND r.IsList1,r.Amt,0)) OVER w AS SumAll,
		SUM(IF(r.IsFirst AND r.IsList1 AND r.RowStatus=1,r.Amt,0)) OVER w AS SumReceived,
		SUM(IF(r.IsFirst AND r.IsList2,r.Amt,0)) OVER w AS SumSupplemental,
		SUM(IF(r.IsFirst AND r.IsList1,r.Amt,0)) OVER wp AS SumPayment1,
		SUM(IF(r.IsFirst AND r.IsList2,r.Amt,0)) OVER wp AS SumPayment2,
		MAX(r.IsList1 AND r.ProcNum=r.ProcNumEra AND r.ProcNumEra>0) OVER w AS HasProcRow1,
		MAX(r.IsList2 AND r.ProcNum=r.ProcNumEra AND r.ProcNumEra>0) OVER w AS HasProcRow2
	FROM claimrow r
	WINDOW w AS (PARTITION BY r.EtransNum,r.LoopKey),wp AS (PARTITION BY r.EtransNum,r.LoopKey,r.ClaimPaymentNum)
),
claimrowfound AS (
	SELECT r.*,
		MAX(IFNULL(r.IsOwn OR r.IsSameCheck OR (r.IsList1 AND (
			ROUND(r.SumAll,2) IN (r.Paid,NULLIF(r.PaidProcs,0)) OR ROUND(r.SumReceived,2) IN (r.Paid,NULLIF(r.PaidProcs,0)) OR ROUND(r.SumSupplemental,2) IN (r.Paid,NULLIF(r.PaidProcs,0))
			OR (r.ClaimPaymentNum<>0 AND ROUND(r.SumPayment1,2) IN (r.Paid,NULLIF(r.PaidProcs,0)))
			OR (ROUND(r.Amt,2) IN (r.Paid,NULLIF(r.PaidProcs,0)) AND (r.ProcNum=0 OR (r.CountPaidAll=1 AND IF(r.HasProcRow1,r.ProcNum=r.ProcNumEra,r.CodeSent=r.Code)))))),0)) OVER w AS IsFound1,
		MAX(IFNULL(r.IsList2 AND ((r.ClaimPaymentNum<>0 AND ROUND(r.SumPayment2,2) IN (r.Paid,NULLIF(r.PaidProcs,0)))
			OR (ROUND(r.Amt,2) IN (r.Paid,NULLIF(r.PaidProcs,0)) AND r.CountPaidAll=1 AND r.ProcNum<>0 AND IF(r.HasProcRow2,r.ProcNum=r.ProcNumEra,r.CodeSent=r.Code))),0)) OVER w AS IsFound2
	FROM claimrowsum r
	WINDOW w AS (PARTITION BY r.EtransNum,r.LoopKey)
),
eraclaimfound AS (
	SELECT EtransNum,ClpSegmentIndex,MAX(DateTimeTrans) AS DateTimeTrans,MAX(Status) AS Status,MAX(ClaimNum) AS ClaimNum,MAX(IsReceived) AS IsReceived,
		MAX(IsReceived AND Clp02 NOT IN ('22','25') AND Paid<>0 AND NOT IsFound1 AND NOT (HasEarlier AND (IsFound2 OR IsSamePaymentEarlier))) AS IsMissing
	FROM claimrowfound
	GROUP BY EtransNum,ClpSegmentIndex
),
judged AS (
	-- Two CLP on one claim have the answer of the first one, as in the status.
	SELECT EtransNum,DateTimeTrans,Status,ClaimNum,IsReceived,FIRST_VALUE(IsMissing) OVER (PARTITION BY EtransNum,ClaimNum ORDER BY ClpSegmentIndex) AS IsMissing
	FROM eraclaimfound
),
era AS (
	SELECT EtransNum,MAX(DateTimeTrans) AS DateTimeTrans,MAX(Status) AS Status,SUM(IFNULL(ClaimNum,-1)<>0) AS CountClaims,
		SUM(IFNULL(ClaimNum,0)>0 AND IsReceived AND NOT IsMissing) AS CountEntered,SUM(IFNULL(ClaimNum,0)>0 AND IsMissing) AS CountMissing
	FROM judged
	GROUP BY EtransNum
)
SELECT
	(SELECT COUNT(*) FROM `practice`.etrans WHERE Etype=27) AS ErasInAll,
	(SELECT COUNT(DISTINCT e.EtransNum) FROM `practice`.etrans e INNER JOIN `practice`.etrans835 s ON s.EtransNum=e.EtransNum AND s.Status IN (2,3,4,6) WHERE e.Etype=27) AS ErasAsked,
	COUNT(*) AS ErasRead,
	IFNULL(SUM(t.IsTurned),0) AS ErasTurned,
	IFNULL(SUM(t.IsTurned AND t.CountEntered=0),0) AS TurnedToUnprocessed,
	IFNULL(SUM(t.IsTurned AND t.CountEntered>0),0) AS TurnedToPartial,
	IFNULL(SUM(t.IsTurned AND t.DateTimeTrans>=NOW()-INTERVAL 1 YEAR),0) AS TurnedUpTo1Year,
	IFNULL(SUM(t.IsTurned AND t.DateTimeTrans<NOW()-INTERVAL 1 YEAR AND t.DateTimeTrans>=NOW()-INTERVAL 3 YEAR),0) AS Turned1To3Years,
	IFNULL(SUM(t.IsTurned AND t.DateTimeTrans<NOW()-INTERVAL 3 YEAR),0) AS TurnedOlder,
	IFNULL(SUM(IF(t.IsTurned,t.CountMissing,0)),0) AS ClaimsWithoutTheirPayment,
	IFNULL(SUM(t.IsTurned AND t.CountMissing=0),0) AS TurnedForAnotherReason
FROM (
	SELECT era.*,CountClaims>0 AND CountEntered<CountClaims AND (Status<>2 OR CountEntered=0) AS IsTurned
	FROM era
) t;
```

## Questions for the owner

1. What is Open Dental's preference name for "Auto split ERAs with CARC denial codes listed above" in an Open Dental 25.3.48 database (census M1-00)? Until it is known, the office must turn the option on again in this program (it is stored as `ForkEraAutoSplitCarcDenials`). **Answered (2026-11-07, owner question Adoption 1):** `EraAutoProcessSplitByCarcCodes`; the code reads it now (see "Open Dental's name" below).
2. Should a line that carries a listed CARC but still has an insurance payment be split off too (today: never; the claim is held back)?
3. Is Unsent the right status for the new claim, or should it keep the original's status like a manual split (the spec says Unsent)?
4. Are the three extra ERA columns (Subscriber ID, Allowed, Matched Claim) useful, or should the ERA category offer only the 24.3 set?
5. Should the manual Split Claim button also write the `ClaimEdit` audit entry (today only the automatic split does)?

## Tests

New project `tests/BERATests` (MSTest v1, x86, .NET 4.8), in `OpenDental.sln` and `OpenDental.Local.slnf`:

- `EraCarcRulesTests`, `EraAutoSplitPlanTests`, `EraDisplayFieldsTests`, `EraClaimMismatchTests`: no database.
- `WiringTests`: read the sources of the windows that can't be opened in a test run and of the shared-file hooks.
- `EraAutoProcessDbTests`: a scratch database (`forkmig_<run id>_bera`, dropped afterwards) built from the 24.3 dump and the fork migration runner, synthetic patients, Z codes and a hand-built 835 (its CLP04 is the lines' payment less the claim-level adjustments, as a payer balances it): the auto split end to end (split claim, payment finalized, attach order, ERA shows processed, etrans note, audit entry), option off, every line denied, listed claim-level code, unlisted claim-level adjustment that would need a By Total row (nothing split: one attach row, both claimprocs on the original claim, status S, no note or audit entry, the reason in the error), the `EraAutoPostWriteOff` rule, qualified entry of another group, $0.00 code, other checks failing, the fork preference row, and manual versus automatic payment entry for a mismatched claim.
- `EraAutoSplitPlanTests` also covers the By Total arithmetic: a balanced remaining claim, an unlisted claim-level adjustment, a claim-level deductible, and a write-off difference (counts only when write-offs are posted and positive; sub-cent differences round away).

Not tested: the windows themselves (Preferences, Display Fields, the ERA window and its grid, the claim select warnings, the report column) were not opened, because the GUI is not launched in this run; their wiring is checked by `WiringTests` and their logic by the business-layer tests.

Verification (2026-10-25, after the two interrupted-run commits were finished): `OpenDental.Local.slnf` Debug x86 builds with 0 errors and 376 warnings (the baseline). Targeted tests pass: `BERATests` 66/66, `RegistryTests` 33/33, `NoHqTests` 49/49; `tools/Test-NoHqHosts.ps1` passes. A verifier should run `BERATests` and `RegistryTests`.

Fix round r1 (branch `port/b-era-r1`, 2026-10-25): the auto split committed its changes before the By Total refusal of `TryImportEraClaimData` could run, so an ERA claim with an unlisted claim-level adjustment (OA-23 $5) got split and then left unpaid. `SplitDeniedProcsIfNeeded` now refuses the split before the point of no return when the rest of the claim would need a By Total row. The new database test fails without the fix (a split note is written) and passes with it. Build: 0 errors, 376 warnings. Targeted tests: `BERATests` 72/72, `RegistryTests` 33/33, `NoHqTests` 49/49; `tools/Test-NoHqHosts.ps1` passes. `ForkMigrationTests` is not needed, because this package adds no migration step and changes no TableTypes or Crud.

## Combined review (2026-11-01, branch `port/review-2`)

- **Finding interplay-insurance-2, fixed.** After an auto split, `Etranss.TryAutoProcessEraEob` looked up the next insurance's claims from the claimprocs it had received and set them to Waiting to Send without asking anyone. A secondary claim that held both the paid procedure and the denied one (now on the new unsent primary claim) was queued with a line the primary insurance had not adjudicated, the "bogus" secondary claim `X837_5010` describes (sent with date paid 0001-01-01). Without the auto split (24.3) such an ERA claim is held back, so its secondary claim stays on hold. M2-CLAIMRCV's 26.1 lookup extends the same problem to later ordinals.
- Fix: `SplitDeniedProcsIfNeeded` records the moved procedures, each with its new claim, in `EraAutomationResult.DictSplitClaimNumsByProcNum`. The new `EraAutoSplit.KeepNextInsuranceClaimsOnHold`, one hook line in `TryAutoProcessEraEob` right after the next-insurance lookup, takes every claim that holds one of those procedures out of the list, so its status is not changed. For each such claim a line ("Auto split: patient, claim #N of the next insurance left on hold: procedures moved to claim #M.") goes into the automatic processing message and on top of the etrans note, like the split line. The claim's estimates were already recalculated when the rest of the claim was received (`ReceiveEraPayment`), and the usual next-insurance lookup releases it when the split claim is received. A next-insurance claim with none of the split procedures still moves to Waiting to Send.
- **INFERRED**: the whole claim of the next insurance waits for the split claim; it is not split itself, so the paid procedure's secondary part is not sent on its own.
- Tests (`EraAutoProcessDbTests`): `AutoSplit_SecondaryClaimWithTheDeniedProcStaysOnHold` (failed before the fix: the claim was W; now H, with the note, and offered by the lookup once the split claim is received) and `AutoSplit_SecondaryClaimOfThePaidProcOnly_IsWaitingToSend`; `WiringTests.AutoProcessing_SplitsBeforeTheChecks` checks the hook sits between the lookup and the Waiting to Send loop.
- Question for the owner: 6. When an auto split leaves a secondary claim on hold, should the secondary claim be split as well, so the paid procedure's secondary part goes out at once (today the whole secondary claim waits for the split claim)?

## Combined review (2026-11-01, branch `port/review-3`)

- **Finding schema-adoption-2, fixed in the runbook (no behaviour change).** "Auto split ERAs with CARC denial codes listed above" is read from the fork-owned row `ForkEraAutoSplitCarcDenials` (owner question 1). After adoption an office that had changed it in Open Dental 25.3.48 finds the default, and nothing in the runbook, `migration-preview` or `adopt` told the office. `docs/admin/adoption-runbook.md` step 0.11 now has the second person record the value in Open Dental before the day (row 6 of its table), step 7.1 sets it again in this program, and both are checklist rows.
- Test: `RegistryTests.PrefNameTests.UnconfirmedNames_EachBuiltSettingIsRecordedAndSetAgainByTheAdoptionRunbook` (each unconfirmed name is either built, with the row it is read from, or listed as not built; step 0.11 has one table row for each row read; steps 0.11 and 7.1 are on the checklist). It fails on the runbook before this fix.
- The naming rule itself (register Open Dental's real names once they are known, or keep these rows) is left to the owner; it is a question of the combined review.

## Open Dental's name (SWMAP, 2026-11-07, branch `next/swmap-1`)

- the setting names of an Open Dental 25.3.48 database (owner question Adoption 1) give Open Dental's name of "Auto split ERAs
  with CARC denial codes listed above": `EraAutoProcessSplitByCarcCodes` (1/0). `EraAutoSplit.PREF_NAME` is now that name, read and written
  by name outside `PrefName`, so the office's value carries over at adoption as it is; a missing row still reads as off.
- The row release 0.0 wrote (`ForkEraAutoSplitCarcDenials`) moves to this name in the fork migration step 2026110731 (`OdSettingNamesStep`);
  runbook step 0.11 no longer lists the setting.
- Tests: `BERATests.EraAutoProcessDbTests.AutoSplitPreference_OpenDentalsRowWrittenOnFirstChange`, `SWMAPTests`. See [SWMAP.md](SWMAP.md).
