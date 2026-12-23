# Port note: BUGS-INSURANCE-2, three bugs of insurance and fees that lose or falsify data

Found while insurance setup was compared with the OpenPMS API ([MA-ROUTE-INS](MA-ROUTE-INS.md)); the list is section 9 of [insurance setup and fees onto the OpenPMS API](../specs/api-insurance-setup.md#9-bugs-found), numbers 43, 47, 48 and 53.
They are fixed in the program now, not only in the API, because they lose or falsify data ([owner, 2026-12-22](../decisions/owner-questions.md): bugs are fixed as they are found). The first note is [BUGS-INSURANCE](BUGS-INSURANCE.md).

| Bug | What was wrong | What changed | Tests |
|---|---|---|---|
| 43 | Copying a fee schedule deleted the target's fees first. A copy that stopped (Cancel, an error, a lost connection) left the target empty or half full | `FeeScheds.CopyFeeSchedule` writes every copied fee, each as one unit with its log entry, and then deletes what has no counterpart among the copied ones, clinic by clinic. A fee that is there already with the same amount and start date keeps its number and has no entry; a fee that is in the database twice is left once. The same for its callers: Copy in Fee Tools, and the fees of a new, changed or grown fee schedule group. With an effective date, earlier fees stay as before | `FeeCopyDbTests` (5) |
| 47 | Global Update Fees wrote the new fee also into a procedure that had been completed since the tool read it, and so changed the patient's ledger | The status is a condition of the UPDATE, and only the procedures written are counted. Update Write-offs read every procedure and estimate of a clinic before its first patient: it now reads a patient's again when their turn comes, leaves out what is not treatment planned any more, and does not count it. The discount plan amounts, which it also writes, have the condition too | `GlobalUpdateFees_*`, `GlobalUpdateWriteoffs_*`, `DiscountAmounts_*` in `InsuranceFixes2DbTests` |
| 48 | The appointments kept the plans they had, or none, after a patient's coverage changed outside the plan window | `Appointments.UpdateInsPlansForPat`, as after the plan window, after: a sheet import, a converted pending insurance, an 834 import that adds or drops, the sync of a clone, Move Subscribers, and Trojan's dropped plans. The super family's insurance did it already; Add Family makes new patients, who have no appointments | `SheetImport_*`, `PendingInsurance_*`, `CloneSync_*`, `MoveSubscribers_*`, `TrojanDrop_*` in `InsuranceFixes2DbTests`, `Import834_TheAppointmentsGetThePlan_AndLoseItWithADrop` |
| 53 | A plan that Trojan dropped lost its Trojan ID before its coverage was dropped: when that stopped, the next try did not find the plan | The ID is cleared last (`Trojan.DropPlans`) | `TrojanDrop_*` |

**Not a bug: 46.** Edit Fee stores a fee of 0 before its window opens. The window's Closing deletes it when the window ends without Save, and Closing also runs when Load closes the window because the user may not edit the fee: checked with a window that
closes itself in Load, under .NET 10. The number is kept in the list, struck.

## Still open

- Between the read of a patient's procedures and the write of their estimates, Update Write-offs can still meet a procedure completed in that moment: the estimates are written row by row by the common code, which has no condition for it.
- `Fees.DeleteFeesOnOrAfter` has no caller any more. It stays until the list of direct writes (`tests/ProjectFileTests/DirectWriters.tsv`) is next made shorter.
- The API logs a fee that a copy left as it was; the program does not any more. It is number 10 of the differences to close in [MA-ROUTE-INS](MA-ROUTE-INS.md#to-close).

## Proposed release notes

- **Fee Tools, Copy:** a copy that is cancelled or fails no longer leaves the fee schedule without fees. The fees that are the same keep their place and are not in the Audit Trail.
- **Fee Tools, Global Updates:** a procedure completed while the tool runs keeps its fee and its estimate.
- **Appointments** show the right insurance plans at once after insurance comes from a sheet, a pending insurance, an 834 file or a clone's sync, and after Move Subscribers and plans dropped by Trojan.
- **Trojan:** a plan whose drop was interrupted is dropped at the next try.

## Tests

On scratch databases, synthetic data. With the old code put back once, 13 of the 14 failed, each for its bug: 9 in `M2INSPLANTests` and 4 in `FeeTests`; the one that passed, a fee that is in the database twice, guards the new code. The window of the sheet
import was not driven: its last step moved to `SheetImportInsurance.UpdateForNewCoverage`, which the test calls. The clinic by clinic loop of the 834 file and Trojan's file reading are as before.

**The gate** of 2026-12-23, a full build with analyzers and eight suites, none failed: `FeeTests` 58, `M2INSPLANTests` 91, `InsuranceTests` 50, `BPROCTests` 121, `M2APPTTests` 94, `NoHqTests` 147, `ProjectFileTests` 171 and 1 skipped (`DirectWriters.tsv` is
unchanged), `OpenPmsApiTests` 2,079 and 24 skipped. Of `EFormTests`, the 13 tests of pending insurance.
