# Port note: ELIG-HSD (271 frequency limits counted in years or months)

Why: the eligibility (271) import read a procedure's frequency limit from the HSD segment's quantity (HSD02) and time period (HSD05) only.
It never read the number of periods (HSD06), so "1 every 5 years" was imported as one a year; a limit the program cannot store (2 every 3
years) was imported wrong; and an HSD05 missing from the time period list dereferenced null. The owner chose to fix the reader
(2026-12-06, [owner-questions.md](../decisions/owner-questions.md)). Design: [specs/eligibility-frequency-import.md](../specs/eligibility-frequency-import.md).
Re-implemented from the X12 HSD element definitions and Open Dental's public manual (Frequency Limitations); no Open Dental code after 24.3.

## What changes

- `OpenPmsDentalBusiness/X12/X12HsdFrequency.cs` (new, no database):
  - It reads HSD01, HSD02, HSD05 and HSD06 into one of the four frequency forms, the way `Benefit.SetFrequencyOption` stores them:
    - every N years (HSD02 1, HSD05 21, HSD06 N);
    - Q per benefit year (HSD05 22 or 23, HSD06 1);
    - every N months (HSD02 1, HSD05 34, HSD06 N);
    - Q in the last 12 months (HSD05 34, HSD06 12).
  - Anything else is refused with one sentence why.
  - HSD02 and HSD06 must be whole numbers from 1 to 255.
  - HSD01 must be `VS`, `FL` or empty.
- `EB271`: the HSD block of a limitation line with a procedure code uses it.
  - It sets the quantity qualifier too, so "# Per Benefit Year" now comes out as when entered by hand; before, the qualifier was left at
    its default.
  - A refused HSD leaves the line without a benefit: it is shown in the 271 window with its description and is not imported. The reason
    is kept in `EB271.HsdRefusal`.
- Not imported any more, though imported before (wrongly or with no frequency form):
  - 2 every 3 years;
  - 2 in 1 year (a year that is neither a service nor a calendar year);
  - 1 per lifetime;
  - days and hours.
- Unchanged: lines without an HSD, and limitation lines without a procedure code.

## Tests

`EligibilityFrequencyTests` (M2HISTTests, new):
- The reader, without a database:
  - each form, with empty HSD06, `FL` and an empty HSD01, X12 decimals, and a terminator left on the last element;
  - each refusal: 2 in 3 years, 2 in 1 year, 2 in 2 benefit years, 2 in 6 months, lifetime, days, an unknown period, an empty
    period, `DY`, an empty, zero, 256 or fractional HSD02, and an HSD06 of 300 or `x`.
- The `EB271` constructor against the scratch database, with made-up Z codes:
  - the request's five lines (2 per calendar year, every 5 years, every 3 years, 2 per service year, 2 every 3 years not imported but
    described), both without EB09 and EB10 (as the API sends them) and with EB09 `VS` and EB10;
  - an unknown period, with no exception;
  - a whole 271 through `X271.GetListEB`, which pairs each HSD with its line.
- Runs: M2HISTTests 53 passed (the database tests included); NoHqTests 143 passed.
