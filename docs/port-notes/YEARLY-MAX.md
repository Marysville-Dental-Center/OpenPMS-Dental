# Port note: YEARLY-MAX, a limit that is separate from the yearly maximum

2026-12-29. Owner, 2026-12-29: "Add it". Design: [yearly-maximum-mark.md](../specs/yearly-maximum-mark.md). How-to: [Say whether a limit uses up the yearly maximum](../how-to/say-whether-a-limit-uses-up-the-yearly-maximum.md).

## What changed

- **The mark** `Benefit.YearlyMaximum` (Undecided, Counts, Separate), a field that is no column. It is kept in the program's own table `benefityearlymax` (SQL step 2026122901), with the benefit's
  entry time beside its number, so that a row that was left behind never belongs to a new benefit. `BenefitYearlyMaxes` is the one place that reads and writes the table; every read of benefits fills the mark.
- **The estimate** (`Benefits.GetLimitationByCode`): Undecided goes the way it went before, line by line. Separate: only the limit's own amount holds. Counts: the limit and the yearly maximum both hold, and the
  one with less left decides, the note too. The four places that count what was paid ask the mark first.
- **The boxes and Treatment Finder** ask the same function (`IsOfAnnualMax`).
- **Without a mark, the boxes follow the estimate** (a commit of its own). Four cases contradicted it: design, section 2.
- **Windows:** the box and the line below it in Edit Benefit, the column Yearly Max in Edit Benefits, the words in the lists of Edit Insurance Plan and the Family module. The rules are in `BenefitYearlyMaxRules`, without a window. To
  make room for the column, Pat, Time Period, Qty and Teeth are a few pixels narrower; the windows' lists keep their size, and Edit Benefit is 75 pixels taller.
- **Copies and deletes:** a plan of its own for one subscriber takes the mark along; every delete of benefits deletes the rows; Trojan's benefits take it over by content (`CarryOver`).
- **Plans that are combined** and exact duplicates in Database Maintenance: a different mark is a difference. A new check, `BenefitYearlyMaxWithInvalidBenefit`, removes rows without their benefit.
- **The OpenPMS API:** `YearlyMaximum` is sent when the server lists the feature `BenefitYearlyMaximum` on `/insplans`. Without it the box is grey, and a decision that is there is still shown and used as long as
  insurance setup is read from the database.

## Two bugs found on the way

| Bug | What changed | Test |
|---|---|---|
| A yearly maximum or deductible whose level is None counted in the estimate, but the insurance boxes did not show it | It is the person's there too | `BenefitsTest_LevelNone_IsThePersons_InTheBoxesToo` |
| Treatment Finder's "Remaining above" did not take off what is pending on claims; its own column Remaining does | It does | `TreatmentFinder_RemainingAbove_TakesOffWhatIsPending` |

## Tests

- `InsuranceTests`: `EstimateCases.json`, 1,128 cases, 609 of them with a mark or beside one; the OpenPMS API's estimate is held to the same file. `YearlyMaximumDbTests`: kept, copied, carried over, deleted, a row of an earlier benefit with the same number, the words.
- `BPROCTests`, `BenefitsWindowDbTests`: opened and saved without a click nothing is decided; a click; a new limit; the grey box; the column; orthodontics that counts.
- `ForkMigrationTests`, `BenefitYearlyMaxStepTests`. `OpenPmsApiTests`, `PlanSave_SendsYearlyMaximum_WhenTheApiKeepsIt`.
- Pictures: `YearlyMaxGallery` (`OPMS_YEARLYMAX_GALLERY`).
