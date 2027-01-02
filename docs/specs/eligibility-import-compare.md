# Eligibility (271) import: the payer's value takes the place of the old one

Status (2027-01-01): built (`BenefitImportCompare`, `FrmBenefitImportCompare`). How-to: [Import benefits from an eligibility answer](../how-to/import-benefits-from-an-eligibility-answer.md).

## The problem

Import in the window Electronic Benefit Request (`FormEtrans270Edit`) only added. It left out a line that was the same as one of the plan. A line with another value went in beside it: a plan with 80% for fillings
had 80% and 70% after the payer's answer, and a maximum of $1,500 stood beside the old one of $1,000. Estimates then went by one of the two. Staff had to find the old line in Edit Benefits and delete it.

## The window

Import opens one window before anything changes, **Compare with the Plan**. A click on a row takes it or leaves it. The title names the patient that the answer is about.

| Take | Benefit | In the plan | From the payer | Note |
|---|---|---|---|---|
| ☑ | Fillings, percentage | 80% | 70% | |
| ☑ | General, maximum, individual | $1,000 a year | $1,500 a year | |
| ☑ | Crowns (D2740), frequency | | every 5 years | |
| ☐ | X-rays, percentage | 100% and 80% | 80% | The plan has more than one line for it. If you take it, one line stays. Removed: (the whole line) |
| ☐ | Cleanings, frequency | 2 a year, and every 6 months | 1 a year | If you take it, you choose which one gets the value |

- **Changed:** the plan's line keeps its key and gets the payer's value. **New:** it is added. Both start ticked. What the plan has already is only counted below the list.
- **What the payer does not mention stays.** An answer is not complete.
- **OK** puts the result into the window's list, and the insurance plan's own save keeps it. **Cancel** leaves everything as it was.
- "Not read" lines ([eligibility-frequency-import.md](eligibility-frequency-import.md)) can't be chosen.

## What is one thing

Two benefits are about one thing when they have the same owner (the plan, or this patient), type, procedure or code group or category, level and teeth, and, for a limit, when both are an amount, a frequency or an age.

- **No category and General** are one, and so are **no level and Individual:** Edit Benefits stores the yearly maximum without a category, and an answer says General.
- A benefit of a procedure is not told apart by its category.
- **What holds for life is another thing than what holds for a year.** A maximum or deductible whose period one side leaves out is taken for the year's, else for the lifetime's, and the plan keeps its period.
- **Calendar year and service year are one year:** the plan says which one it is (`MonthRenew`), and its lines keep theirs.
- **An area** (tooth, arch) that the answer doesn't name, and it never does, is the plan's.

## What a person decides

None of these starts ticked:

- **Several lines in the plan for something that has one value** (a percentage, maximum, deductible or age limit): Take leaves one line, with the payer's value, and removes the others. The row names each line that goes, in full.
- **Several frequencies:** "2 a year" and "every 6 months" can both be true. Take asks which line gets the value, or adds it beside them. One that the plan has already is not shown.
- **Several values in the answer,** in and out of network for example: each row shows the payer's own words (network, plan description, message), and only one can be taken. Two frequencies can both be taken, but not in the place of one line.
- **A procedure whose code group has a limit** of another value: taken, it stands beside the group's.
- **A maximum of 0:** many payers send it when they state none. A deductible of 0 is an ordinary value.

## Only for this patient

The answer about a dependent makes lines for that patient alone, but for those of the whole family ([api-insurance-setup.md](api-insurance-setup.md), section 9, 60).

- It never changes the plan's own line. The row shows that line and says "Only for this patient".
- When it says the same as the plan, nothing is added.
- When the subscriber's answer changes the plan and this patient has a line of their own, the row says that this one still counts.

## As a person enters it

**A frequency is stored without a level,** also when the payer says Individual, and an old line with Individual loses it when it is taken. What old lines do in estimates: [frequency-limits-individual.md](frequency-limits-individual.md). One for the whole family has no place in the
program and is shown as "Not read".

**A benefit of a procedure has no category.** An answer names both, and the import stored both; Edit Benefit takes only one. New ones are stored with the procedure alone, and so is an old line that is taken.

## The record

The plan's edit log (`InsEditLogs`) has each changed field with both values, and every field of a line that was removed. It holds the plan's lines only, as before: a patient's own line has no entry there.

## Code and tests

The comparison is a class without a window or database. `M2INSPLANTests` (`BenefitImportCompareTests`: every rule above; `BenefitImportCompareDbTests`: the texts and the edit log), `M2HISTTests` (`EligibilityFrequencyTests`: the level of a frequency), `OpenPmsApiTests`
(`BenefitRequestTests`: the whole import with the window, taken and cancelled; the pictures). No API operation and no schema change.

## For the owner to decide

Whether the ticks of changed lines start set (built so, as the payer's answer is why staff press Import) or empty: one constant, `BenefitImportCompare.IS_CHANGED_TAKEN`.
