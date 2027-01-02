# Eligibility (271) import: frequency limits counted in years or months

Status (2026-12-06): design and fix (package ELIG-HSD). Owner decision: [owner-questions.md](../decisions/owner-questions.md), "271
frequency limits: fix the reader (2026-12-06)".

## The problem

An eligibility response (X12 271) states a frequency limit on a procedure as an `EB*F` (limitation) line naming the procedure in EB13,
followed by an `HSD` segment (health care services delivery). The HSD elements that matter:

| Element | Meaning | Examples |
|---|---|---|
| HSD01 | Quantity qualifier | `VS` visits, `FL` units; `DY` days and `HS` hours are not counts of services |
| HSD02 | Quantity | `1`, `2` |
| HSD05 | Time period qualifier | `21` years, `22` service year, `23` calendar year, `34` months, `7` days |
| HSD06 | Number of periods | `5` (in "1 every 5 years"); empty means 1 |

The import (`EB271`, inherited from Open Dental 24.3) read HSD02 and HSD05 only. It never read HSD06, so:

- `HSD*VS*2***23*1` (2 per calendar year) imported correctly as quantity 2 per calendar year, but without the quantity qualifier the
  program's own "# Per Benefit Year" sets;
- `HSD*VS*1***21*5` (1 every 5 years) imported as quantity 1 with time period Years: read as one a year;
- `HSD*VS*2***21*3` (2 every 3 years), which the program cannot store, imported as 2 a year;
- an HSD05 that is not in the program's list of time period codes dereferenced null.

Payers that state per-procedure limits often count many of them in years, so an office importing them would get wrong frequencies without
notice.

## The program's frequency model

From Open Dental's public manual, [Frequency Limitations](https://opendental.com/Manual/insfrequencylimitations.html): a frequency is a
number and one of four forms. The program stores each (`Benefit.SetFrequencyOption`) as:

| Form | QuantityQualifier | TimePeriod | Quantity |
|---|---|---|---|
| Every # Years | Years | None | the number of years |
| # Per Benefit Year | NumberOfServices | ServiceYear or CalendarYear | the number of services |
| Every # Months | Months | None | the number of months |
| # in Last 12 Months | NumberOfServices | NumberInLast12Months | the number of services |

## The change

A limitation line with a procedure code and an HSD segment is imported only when its HSD states one of the four forms exactly; it is then
stored as a person would enter that form by hand. Anything else is not imported: the line stays in the 271 window's grid with its
description and no benefit, and the column Import As Benefit says "Not read:" with the payer's segment and the reason, so that staff can
enter the limit by hand. Nothing wrong is saved.

| HSD02 (quantity Q) | HSD05 | HSD06 (N, empty = 1) | Imported as |
|---|---|---|---|
| 1 | 21 years | N | Every N Years |
| Q | 22 service year | 1 | Q Per Benefit Year (service year) |
| Q | 23 calendar year | 1 | Q Per Benefit Year (calendar year) |
| 1 | 34 months | N | Every N Months |
| Q above 1 | 34 months | 12 | Q in Last 12 Months |
| anything else | | | not imported |

"Anything else" includes, for example: 2 every 3 years (Q above 1 with years); 2 in 1 year (a year that is neither a service nor a
calendar year); a benefit year with N above 1; a lifetime count; days, hours and every time period code outside the table; an HSD01 other
than `VS`, `FL` or empty; an empty HSD02 or HSD05; and an HSD03, HSD04, HSD07 or HSD08 that is not empty, which say how the services are
spread within the period (3 a week, on certain days).

Bounds: HSD02 and HSD06 must be whole numbers from 1 to 255 (the benefit's quantity is a byte), else the line is not imported. The
existing check that refuses an HSD02 above 255 for every line stays.

**A second HSD after the same line** (2 a year, and 1 in 6 months) has no place in a benefit: the line is not imported, and says so.

**A limitation line without a procedure code** (a category of services) keeps only the quantity and the time period of its `EB` segment: the
program has frequencies for procedures alone. When its HSD says anything beyond that, the line is not imported either, and says so. It was
imported without the HSD before.

**The level.** A frequency is stored without a level, as a person enters it, also when the payer says Individual
([frequency-limits-individual.md](frequency-limits-individual.md)), and a benefit of a procedure without a category. One for the whole family is not imported, and says so.

Unchanged: lines without an HSD, and every other part of the line (category,
network). The request (270) and what the window shows for each line are unchanged.

## Code and tests

- `OpenPmsDentalBusiness/X12/X12HsdFrequency.cs` (new): reads an HSD segment into a frequency (QuantityQualifier, TimePeriod, Quantity),
  or refuses it with the reason. No database.
- `EB271`: the HSD block uses it; a refused HSD leaves the line without a benefit.
- Tests (M2HISTTests, beside the other 271 tests):
  - every row of the table and each refusal, without a database;
  - the five vectors below through the `EB271` constructor, against the scratch database with the procedure codes created:

| Line | Result |
|---|---|
| `EB*F**41*****VS*2****AD:D1110~HSD*VS*2***23*1~` | 2 per calendar year |
| `EB*F**36*****VS*1****AD:D2740~HSD*VS*1***21*5~` | every 5 years |
| `EB*F**23*****VS*1****AD:D0210~HSD*VS*1***21*3~` | every 3 years |
| `EB*F**41*****VS*2****AD:D1110~HSD*VS*2***22*1~` | 2 per service year |
| `EB*F**36*****VS*2****AD:D2740~HSD*VS*2***21*3~` | not imported, shown |

Port note: [ELIG-HSD](../port-notes/ELIG-HSD.md).
