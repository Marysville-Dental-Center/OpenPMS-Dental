# A limit that is separate from the yearly maximum (YEARLY-MAX)

Status (2026-12-29): built in the program ([port note YEARLY-MAX](../port-notes/YEARLY-MAX.md), [how-to](../how-to/say-whether-a-limit-uses-up-the-yearly-maximum.md)). The owner's decision of 2026-12-29: a limit gets the mark
"Separate from the yearly maximum" ("Add it").

## Why

A plan can limit one kind of service, implants for example, beside the maximum for the whole year. With some plans what the insurance pays for
that service uses up the yearly maximum too, with others it does not. The program had no place to say which, and went by the way the limit was
entered: by code, code group or category. Two offices that entered the same plan in two ways got two estimates.

## 1. The rule

A **limit of its own** is a limit in money (type Limitations, no quantity, an amount) for a year or for life, on a code, a code group or a category
other than General. The **yearly maximum** is the one without a category or on General, the person's or the family's. The mark is only for a limit
of its own.

| Mark | What was paid under the limit | A new procedure under the limit |
|---|---|---|
| **Separate** (ticked) | does not come off the yearly maximum, the person's nor the family's | has its own limit only |
| **Counts** (not ticked) | comes off the yearly maximum, the person's and the family's | has its own limit and what is left of the yearly maximum; the smaller one holds |
| **Undecided** (no row) | as before, by the way the limit was entered (section 2) | as before |

- The right column goes with the middle one. If implants use up the yearly maximum, a yearly maximum that crowns have used up leaves nothing for an
  implant either.
- The estimate, the insurance boxes, the printed boxes on sheets and Treatment Finder ask one function (`Benefits.IsOfAnnualMax`), so they
  cannot differ.
- **Which limit decides**, when several are for one code: the most specific, as the estimate chooses it: the code, then the code group, then the
  category that is lowest in the list. Of several that are equally specific (the person's and the family's, two code groups with the same code),
  it counts if one says Counts; else it is separate if one says Separate; else it is undecided.
- **A patient's own limit** has a mark of its own. It replaces the plan's limit for the same codes, and so its mark. Entered in the window, it
  starts with the mark that the plan's limit for the same codes has.
- **Lifetime limits** (implants, jaw joint) are marked in the same way. The period is the limit's; the mark says only whether the year's maximum
  goes down by what was paid in that year.
- **Orthodontics**, and whatever else the category General does not have, stays out of the yearly maximum without a mark, when it has a limit of its
  own. *Counts*, chosen by a person, brings it in: it then comes off the yearly maximum, also off one on General. The cases agreed before have no
  mark and keep their amounts.
- A limit without an amount says nothing, marked or not.

## 2. Without a mark: what the program does today

The person's yearly maximum is $1,000, the limit $800, $600 were paid under it. What a crown or filling of $900 still gets:

| The limit is entered by | Maximum without a category: estimate | boxes | Maximum on General: estimate | boxes |
|---|---|---|---|---|
| code | $900, separate | $1,000 left | $900, separate | $1,000 left |
| code group | **$400, counts** | **$1,000 left** | $900, separate | $1,000 left |
| category of a standard kind | $900, separate | $1,000 left | $900, separate | $1,000 left |
| category of the office's own, without a standard kind | $900, separate | **$400 left** | $900, separate | **$400 left** |
| category that was hidden later | $900, separate | **$400 left** | $400, counts | $400 left |
| any way, a limit for the family, codes of General | $400, counts | $400 left | $400, counts | $400 left |
| any way, orthodontics | $900, separate | $1,000 left | $900, separate | $1,000 left |

The family's yearly maximum: what was paid for a code of General counts, whatever limit the code has. What was paid for a code outside General, such as
orthodontics, never counts toward it, with a limit of its own or without one. The boxes show no family amount as used; Treatment Finder does.

**The estimates stay** as in the table until a person decides. **The boxes follow the estimate** also without a mark: the four cases in bold, where
the box contradicts the estimate, change. A code group beside a maximum without a category shows $400 left, no longer $1,000; an own category, and
a hidden one beside a maximum without a category, show $1,000, no longer $400. Treatment Finder reads the same function and changes with
them.

## 3. What staff see

- **Edit Benefit** (one benefit): a tick box **Separate from the yearly maximum**, under Amount. It is enabled only for a limit of its own (section
  1); for the yearly maximum, a deductible, a percentage, an age limit or a frequency it is off and grey.
  - *Undecided:* the box shows what the estimate does today, and a line below says so: "Not decided. Today it counts toward the yearly maximum." or
    "Not decided. Today it is separate from the yearly maximum." When the person's and the family's maximum differ, the box shows its third
    state (filled) and the line names both. A plan without a yearly maximum: "Not decided. The plan has no yearly maximum."
  - A click decides, also a second click that puts the box back as it was. OK without a click leaves it undecided.
  - Once it is decided, the preview sentence of the window ends with "separate from the yearly maximum" or "counts toward the yearly maximum".
- **Edit Benefits, the full list and Other Benefits:** a column **Yearly Max** after Amt: "Separate", "Counts", or the same word in brackets,
  "(Counts)", for a limit that nobody decided, "(Mixed)" when the person's and the family's maximum differ; empty for every other benefit. In the list it is a choice cell like Level and Type; the blank choice takes a
  decision back.
- **The simplified view:** a limit of its own is a row of Other Benefits there, so the column shows its mark. The boxes above have only the yearly
  maximum, the deductibles and Ortho's Lifetime Max. A plan whose Ortho limit was marked Counts opens with the full list, as a plan with two benefits
  of one kind does, because the Ortho box has no place for it.
- **A new limit starts not ticked: Counts** (the owner's choice for the normal case). Two exceptions: a limit on codes outside General
  (orthodontics) starts undecided, so it stays separate as today, and so does Ortho's Lifetime Max in the simplified view; and a
  patient's own limit starts with the mark of the plan's limit for the same codes.
- A benefit that was something else and is changed into a limit of its own is a new limit. A limit whose codes are changed keeps its mark; an
  undecided one stays undecided, and the box follows the new way of entering.
- The Family module's list of benefits, the list in Edit Insurance Plan and the plan's log name a decided mark, and the question before plans are combined names the benefits as different.
- Who may edit benefits may decide the mark (Insurance Plan Edit). No new permission.

## 4. The table

Open Dental's `benefit` gets no column. A fork-only table holds the decided ones only:

```sql
CREATE TABLE `benefityearlymax` (
  `BenefitYearlyMaxNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `BenefitNum` bigint(20) NOT NULL,
  `BenefitDateTEntry` datetime NOT NULL,
  `IsSeparate` tinyint(4) NOT NULL,
  PRIMARY KEY (`BenefitYearlyMaxNum`),
  UNIQUE KEY `BenefitNum` (`BenefitNum`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci
```

- `IsSeparate` 1 = Separate, 0 = Counts; no row = undecided.
- `BenefitDateTEntry` is the benefit's own `SecDateTEntry` when the mark was written. **A row counts only for a benefit with the same number and the
  same entry time.** The entry time of a benefit never changes. A server does not normally give a number twice, but it can after a restore, a change
  of the table's engine, a restart of an old server, or with random primary keys. A row left behind then belongs to nobody, and never attaches
  itself to a new benefit. A save writes over such a row (`INSERT ... ON DUPLICATE KEY UPDATE`).
- The step `db/migrations/2026122901_benefit_yearly_max.sql` creates it empty (`CREATE TABLE IF NOT EXISTS`); `BenefitYearlyMaxTables` (a
  `ForkTableSet`) declares it; `db/init/new-database.sql` is made again. No step writes rows: plans already entered stay undecided.

In the program:

- `Benefit.YearlyMaximum` (`Undecided`, `Counts`, `Separate`) is a field that is no column. Every place that reads benefits from the database fills it
  with one query for the limits it read, and none when there are none.
- `Benefits.Insert`, `Update` and `Delete` write it. The bulk deletes (a plan, a patient's coverage, plans combined, Trojan) delete the rows with the
  benefits.
- It is part of `Benefits.IsChanged`, `Benefit.IsSimilar` and the keys that compare plans before they are combined. Without that a change of the tick
  alone would not be saved.
- Database Maintenance: rows without their benefit are counted and removed; two benefits that differ in the mark only are no exact duplicates, and
  the fix leaves both.

## 5. Which saves give a benefit a new number

| Save | Number | The mark |
|---|---|---|
| Edit Benefits, full list | kept | saved with it |
| Edit Benefits, simplified view | kept for the rows of Other Benefits; a box emptied and filled again gets a new one | the boxes have no mark |
| Edit Insurance Plan, a plan of its own for this subscriber | **new**: copies of the plan's benefits | goes along: the copy is made from the benefit in memory |
| Pick from List, then changed | **new**, as above | goes along |
| Pick from List, not changed; Change Plan for all | none is written, or kept; all subscribers share one row | the one row |
| The payer's maximum on a shared plan | **new** when this subscriber gets a plan of its own | the copy takes it along |
| Plan type changed | kept; percentages are deleted | not touched |
| Plans combined | the kept plan's stay, the others' are deleted | the kept plan's; the warning names a difference |
| Trojan with "update benefits"; a plan's benefits replaced from a file | **new**: all are deleted and written again | carried over by content |
| Code group reset | kept, the group's number changes | not touched |
| Dropping coverage | the patient's own are deleted | deleted with them |
| 834 | writes no benefits | |

**By content** means: the plan's limit that was deleted, and the new one, are for the same codes (code, group or category), the same level, the same
kind of period (year or life), and the plan's or the same patient's own. The amount may differ. When exactly one deleted limit fits, the
new one takes its mark; else it is undecided.

## 6. An eligibility answer

A 271 cannot say it. Its benefit line (EB) names the kind, the level, the service type, the period, the amount, the network and the code; no element
says that a limit is separate from the yearly maximum. Some payers write it in words into a message line (MSG). The program does not guess from
words. An imported limit is therefore **undecided**, also when it is new, and the estimate reads it as today. The import list shows the message as before, and
staff can decide the mark on the benefit before the import. The same for a file.

## 7. What the specification needs

- `YearlyMaximum` on a benefit, wherever one is read or saved: text, `Undecided`, `Counts` or `Separate`. In a save, left out means that it stays as
  it is; for a benefit without a number, left out means undecided. `Counts` or `Separate` on a benefit that is no limit of its own is refused with 422. So
  is a change of a marked limit into something else, unless the mark is taken off in the same save (`Undecided`).
- Saves that copy or replace benefits carry the mark over, by section 5.
- The estimates and the boxes by section 1 and 2, held against the table of cases.
- The feature `BenefitYearlyMaximum`, beside the area's own (`InsuranceSetupArea`, `/insplans`), says that the server keeps the mark. **Without it** the box is grey with the line "The OpenPMS API of
  this practice does not keep this yet", and the program sends no mark. A mark that is decided already is still shown and used in the estimate while
  the program reads the benefits from the database; in an answer without `YearlyMaximum` a limit is undecided, and no table is asked. An older server that saves a benefit in place leaves its row alone. One
  that makes a copy loses the mark for the copy; so the server is updated before the program is.

## 8. Tests

The table of cases (`tests/InsuranceTests/EstimateCases.json`) gets one more word on a benefit, `"YearlyMaximum": "Counts"` or `"Separate"`; left
out = undecided. `"Categories"` gets one of the office's own and a hidden one. New rows, person and family, estimate and boxes, asked on another
procedure and on one under the limit:

{code, code group, standard category, own category, hidden category} x {no mark, Counts, Separate} x {the limit is the person's, the family's} x
{maximum without a category, on General, the family's} x {paid earlier, on the same treatment plan}, and beside them: orthodontics with each mark; a
lifetime limit; two limits with different marks at the same and at different specificity; the patient's own limit beside the plan's.

The amounts, with a yearly maximum of $1,000, a limit of $800, and an estimate of $900:

| | no mark | Counts | Separate |
|---|---|---|---|
| $600 paid under the limit; a filling | section 2 | $400 | $900 |
| the same, left in the box | as the estimate | $400 | $1,000 |
| $600 paid for fillings; a procedure under a limit of the person's | $800; on a hidden category beside General $400 | $400 | $800 |
| the same, the limit is the family's | $400 | $400 | $800 |
| Family maximum $1,000, $600 paid under the limit for another person; a filling | $400 | $400 | $900 |
| Orthodontics, $600 paid; a filling; the maximum is the person's or the family's | $900 | $400 | $900 |

The rows without a mark are run once against the code before the change: the estimates must be the same there, and only the boxes named in section 2 may
differ. Further tests: the window without a click writes no row; a click, a copy of the plan, Trojan, plans combined, a delete; a row left behind with a
number given again; the golden figures of the estimates do not move.

With it: a how-to with a screenshot, a line in the release notes, pictures before and after at 100% and 150%.

## Decided on 2026-12-29

1. *Counts* works both ways: a used-up yearly maximum also leaves nothing for a procedure under the limit. Otherwise the estimate promises $800 for an implant where the insurance has $400 left. Undecided limits keep their amounts.
2. Without a mark, the boxes follow the estimate, and the four cases in bold in section 2 change. No estimate changes.
3. A new limit on orthodontics starts undecided (separate, as today), not as Counts: most booklets keep it apart.
