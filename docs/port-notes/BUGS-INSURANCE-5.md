# Port note: BUGS-INSURANCE-5, insurance on old rows

Numbers 62 to 65 of section 9 of [insurance setup and fees onto the OpenPMS API](../specs/api-insurance-setup.md#9-bugs-found). The note before is [BUGS-INSURANCE-4](BUGS-INSURANCE-4.md). They were found by the trial that does the
same work directly and through the API on made-up rows such as old databases have: rows that name a record that is gone, and numbers that no window stores today.

| Row | What staff saw | Now |
|---|---|---|
| Coverage (`patplan`) of a patient who is gone | Edit Insurance Plan, for anybody on the plan: a database error on Save, Verify or Drop, with part of it stored. Move Subscribers stopped halfway | The estimates of the others are worked out, and the work comes to its end |
| Coverage whose `Ordinal` is there twice, is 0 or leaves a gap | Drop: an error after the plan was dropped, without new estimates; or no plan that is primary | The plans that stay are numbered 1, 2, 3 in their order (by `PatPlanNum` where two are the same); each that moved is in the insurance log |
| A patient's discount plan that is gone, or a discount plan whose adjustment type is gone | The Family module did not open for the patient | It says "Discount plan not found" or "Adjustment type not found" and shows the rest. Edit Discount Plan of the patient opens too, and Drop works |

Code: `InsSubs.RefreshForFam` has no insurance for a family without members, instead of asking the database for it; `InsPlans.ComputeEstimatesForPatNums`, `InsSubs.MoveSubscribers` and Database Maintenance's `RecalcEstimates` pass over a patient
who is gone; `PatPlans.Delete`; `DiscountPlans.GetAdjTypeName`. Nothing is repaired by itself: Database Maintenance has its checks for such rows (`PatPlanDeleteWithInvalidPatNum`, `PatPlanOrdinalDuplicates`, `PatPlanOrdinalZeroToOne`,
`PatPlanOrdinalTwoToOne`).

**The Canadian carrier list** (65), found while its action for the trial was written. A carrier in the ITRANS list without an address, versions or a French name stopped the import with an error, by hand and in the hourly check, whose
next runs then said that the list had not changed. Now a carrier keeps what the program has for a field that the list lacks (a new one has it empty) and the others follow. Also: a carrier without an electronic ID is passed over (it
was taken for every Canadian carrier that has none), one without a name is not added, a version is a number from 0 to 99, a transaction type may be `null`, and long texts are cut as the column stores them. Code: `ItransNCpl`.
Through the API such a carrier is left out until the API takes it, because it refuses the whole list for it.

## Deleted by somebody else during the save

Edit Insurance Plan reads the patient's coverage, its subscription and its plan again while it saves. When another user had removed one of them in that moment, staff saw "Error Code 1" and a stack trace. Now
the window says that the plan was removed, and nothing is saved (`FormInsPlan.GetPlanOfPatPlan`). A plan opened from the list of insurance plans had a message for this that was never reached; it shows now.
Tests: `InsPlanSaveWindowTests`.

## Tests

`OldRowsDbTests` in `M2INSPLANTests`, on its scratch database, synthetic data. Without the fixes 13 of its 15 cases fail; the other two are the ordinary ones, positions 1, 2, 3 with the second or the last
dropped, which passed before too. With them all 15 pass.

`CanadianCarrierListDbTests`, the same. Without the fix 9 of its 11 cases fail; the other two are a carrier that lacks nothing and texts that are too long, which the database
cut by itself in the test. With it all 11 pass, and so does `InsuranceImportsTests.CanadianCarriers_AreSentAsTheListHasThem` in `OpenPmsApiTests`, whose list has such carriers now (it fails without).
