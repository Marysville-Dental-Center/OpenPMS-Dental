# Port note: BUGS-TIME, the time clock and accounting bugs

The bugs of [api-accounting-time-supplies.md](../specs/api-accounting-time-supplies.md), section 9, that sit in the program: 1 to 11, 13, 14, 17, 18, 22 (its payment) and 23, and four found while fixing them (27 to 30). The others are fixed in the
API, by the rule section 9 gives. No schema change, no change to a window's layout.

**Nothing recalculates stored time cards.** A fix of a calculation takes effect at the next Calc Daily or Calc Weekly of that time card.

## Fixed

| Bug | Before → now, with the test's example | Files | Test |
|---|---|---|---|
| 1 Rate 2 of a day's third span | After 17:00, spans 8:00 to 12:00, 13:00 to 17:30, 18:00 to 19:00: Rate 2 of the third 1:30 → 1:00 (the day 2:00 → 1:30) | `TimeCardRules.cs`, `UnpaidBreakTime.cs` | `Bug1_...` (2) |
| 2 Rate 2 before a time, and a long break | Before 6:00, 4:00 to 12:00 with a break 5:00 to 5:50: 2:00 → 1:40 | same | `Bug2_...` |
| 3 Rate 2 and 3 lowered by long breaks with the option off | Saturday 8:00 worked, a 50 minute break: Rate 3 7:40 → 8:00 of 8:00 paid | same | `Bug3_...` |
| 27 Rate 3 with breaks in two spans of a day | The unpaid break time was not taken off Rate 3, and rate 1 went below 0 → taken off | same | `Bug27_...` |
| 4 Overtime entered by hand counted again by Calc Weekly | 46:00 with an Overtime Adjustment of 5:00: 11:00 overtime and 35:00 regular → 6:00 and 40:00 | `TimeCardRules.cs` | `Bug4_...` |
| 5 A week that starts on the pay period's last day | Its hours were counted in the week before → a week of its own | `ClockEvents.cs` | `Bug5_...` |
| 6 A rule of an employee who is hidden or of another clinic became everyone's | It stays theirs | `FormTimeCardRuleEdit.cs`, `TimeCardRuleEmployees.cs` | `Bug6_...`, `EmployeesOfARule_HaveItsOwn` |
| 7 Database Maintenance made a deleted employee's rule everyone's | It removes the rule | `DatabaseMaintenances.cs` | `Bug7_...` |
| 8 A span that is overtime whole could not be saved, and too much overtime could | All of the time may be overtime, never more | `FormClockEventEdit.cs`, `TypedHours.cs` | `Bug8_...` (3), `MoreThanClocked_...` |
| 9 `8:75` was 9:15; Rate 2 or 3 that cannot be read was dropped without a word | Both refused | `ClockEvents.cs`, `FormClockEventEdit.cs`, `TypedHours.cs` | `Bug9_...` (2), `RateHoursTyped` |
| 10 A pay period inside another was accepted | Any day in common is an overlap | `PayPeriods.cs` | `Bug10_...` |
| 11 A pay period with a clock event on its last day could be deleted | It cannot | `PayPeriods.cs`, `FormTimeCardSetup.cs` | `Bug11_...`, `PayPeriodsThatHoldAnEvent` |
| 13 Two lines for one unfinished break | One | `ClockEvents.cs`, `TimeCardRules.cs` | `Bug13_...` |
| 14 Three small ones | The first pay period's time card opens on it; Calc Weekly shows the rules' error; Delete on a new supplier closes the window | `FormTimeCard.cs`, `FormSupplierEdit.cs` | `Bug14_...` (3) |
| 17 A transaction without entries was saved | Refused | `FormTransactionEdit.cs` | `Bug17_...` |
| 18 A transaction on a locked reconcile could be deleted, or its account changed | Any entry on a locked reconcile refuses both | `Transactions.cs`, `Payments.cs` | `Bug18_...` |
| 22 A linked payment set to 0.00 and back put debit and credit into one entry | Each in its own | `Payments.cs` | `Bug22_...` |
| 23 The receivables graph kept the running month's first figure for good | The running month is computed each time and not stored | `DashboardQueries.cs`, `DashboardARs.cs` | `Bug23_...` |
| 28 (new) Time Card Setup stopped with an error at a rule of a deleted employee | "(deleted employee)" | `FormTimeCardSetup.cs` | `Bug28_...` |
| 29 (new) The printed time card cut the week of January 1 in two | One week, as on the screen | `FormTimeCardManage.cs` | `Bug29_...` |
| 30 (new) Saving a note cut the seconds off the hours entered by hand | Hours nobody changed stay as they are | `FormClockEventEdit.cs`, `FormTimeAdjustEdit.cs`, `TypedHours.cs` | `Bug30_...` |

The tests: `tests/BTIMETests/TimeCardBugsTests.cs` (the calculations on a scratch database, each card written out as text) and `TimeCardPartsTests.cs` (the decisions by themselves),
`tests/AccountingTests/AccountingBugsDbTests.cs`, and `tests/FB2Tests/TimeCardAndAccountingWindowBugsTests.cs` (the windows themselves).

## What must not change, and is pinned

The tests named `..._AsBefore` passed before the fixes and pass after them: one and two spans a day, no break, short breaks, the option on, overtime by day, by week and rates together, a day over midnight refused, and one
employee's whole two weeks (`WholePeriod_WithoutAnyOfTheBugs_AsBefore`), whose expected text is what the old calculation wrote.

**Rates and breaks, one rule.** The unpaid break time of a day is what Calc Daily already takes off the pay: nothing up to 31 minutes, else the last minutes of the break that goes over 30 and all of every break after it. A span's Rate 2 or
Rate 3 is lowered by the part of that time that falls in it, so the rates can no longer add up to more than what is paid.

**Overtime by hand and Calc Weekly.** An Overtime Adjustment moves hours: regular -5:00, overtime +5:00. The week's total on the time card shows 41:00 of 46:00 worked, before and after the fix. Calc Weekly then adds what is still over
40:00: 1:00, not 6:00. Pressed again it deletes its own adjustment and finds the same 1:00. That the hours are moved, not added, is what the adjustment window says, and what overtime entered on a clock event already did.

## Not a bug

None.

## Left

- The program cannot tell a rule for All Employees that bugs 6 or 7 made from one that was meant: the release note says what to look at.
- A transaction whose two entries bug 22 has already merged is not repaired; changing its payment is refused with the message to detach it in accounting.
- A month's receivables stored before its end by an earlier version stay until "refresh your AR reports": nothing says on which day they were computed.

## Tests run

On the code before the fixes, the tests named for a bug failed with the wrong figures above, and those named `..._AsBefore` passed: 16 of the 23 of `TimeCardBugsTests` failed (bugs 1 to 5, 7, 9, 10, 13 and 27; the two week period had no
expected text yet, and got the old calculation's), 5 of the 8 of `AccountingBugsDbTests` (18, 22, 23) and 12 of the 18 of `TimeCardAndAccountingWindowBugsTests` (6, 8, 9, 11, 14, 17, 28 to 30; bug 28's stopped at its time limit, on
the error). `TimeCardPartsTests` test classes that are new.

The gate (full build with analyzers, then the suites), on this branch:

| Suite | Passed | Skipped | Failed |
|---|---|---|---|
| AccountingTests | 34 | 0 | 0 |
| BACCTTests | 50 | 0 | 0 |
| BDBMTests | 30 | 0 | 0 |
| DbGrantsTests | 2 | 1 | 0 |
| BPAYTests | 77 | 0 | 0 |
| BTIMETests | 58 | 0 | 0 |
| InventoryTests | 87 | 0 | 0 |
| M2EMPTests | 35 | 0 | 0 |
| MaintenanceTests | 127 | 0 | 0 |
| FormatParityTests | 21 | 0 | 0 |
| MiddleTierHostTests | 22 | 0 | 0 |
| FB2Tests | 421 | 2 | 0 |
| MiddleTierMockTests | 152 | 0 | 0 |
| ProjectFileTests | 171 | 1 | 0 |
| RegistryTests | 53 | 0 | 0 |
| NoHqTests | 147 | 0 | 0 |
| OpenPmsApiTests | 1893 | 24 | 0 |
| UnitTests | 1722 | 3 | 0 |
| WindowChecksTests | 31 | 48 | 0 |
| UiRefreshTests | 476 | 119 | 0 |

## Release notes

In [the next version's release notes](../release-notes/next.md), "Time cards and accounting".
