# Port note: BUGS-INSURANCE-5, insurance on old rows

Numbers 62 to 64 of section 9 of [insurance setup and fees onto the OpenPMS API](../specs/api-insurance-setup.md#9-bugs-found). The note before is [BUGS-INSURANCE-4](BUGS-INSURANCE-4.md). They were found by the trial that does the
same work directly and through the API on made-up rows such as old databases have: rows that name a record that is gone, and numbers that no window stores today.

| Row | What staff saw | Now |
|---|---|---|
| Coverage (`patplan`) of a patient who is gone | Edit Insurance Plan, for anybody on the plan: a database error on Save, Verify or Drop, with part of it stored. Move Subscribers stopped halfway | The estimates of the others are worked out, and the work comes to its end |
| Coverage whose `Ordinal` is there twice, is 0 or leaves a gap | Drop: an error after the plan was dropped, without new estimates; or no plan that is primary | The plans that stay are numbered 1, 2, 3 in their order (by `PatPlanNum` where two are the same); each that moved is in the insurance log |
| A patient's discount plan that is gone, or a discount plan whose adjustment type is gone | The Family module did not open for the patient | It says "Discount plan not found" or "Adjustment type not found" and shows the rest. Edit Discount Plan of the patient opens too, and Drop works |

Code: `InsSubs.RefreshForFam` has no insurance for a family without members, instead of asking the database for it; `InsPlans.ComputeEstimatesForPatNums`, `InsSubs.MoveSubscribers` and Database Maintenance's `RecalcEstimates` pass over a patient
who is gone; `PatPlans.Delete`; `DiscountPlans.GetAdjTypeName`. Nothing is repaired by itself: Database Maintenance has its checks for such rows (`PatPlanDeleteWithInvalidPatNum`, `PatPlanOrdinalDuplicates`, `PatPlanOrdinalZeroToOne`,
`PatPlanOrdinalTwoToOne`).

## Tests

`OldRowsDbTests` in `M2INSPLANTests`, on its scratch database, synthetic data. Without the fixes 13 of its 15 cases fail; the other two are the ordinary ones, positions 1, 2, 3 with the second or the last
dropped, which passed before too. With them all 15 pass.
