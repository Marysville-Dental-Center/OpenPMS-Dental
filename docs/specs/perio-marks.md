# The marks for plaque, calculus, bleeding and suppuration (PERIO-MARKS)

The owner, 2026-12-31: "Can you also make remarks more visible in perio chart", and then: "I meant marks for bleeding, suppuration, plaque and calculus". The exam notes stay as they are.

Before, a mark in the Perio Chart's grid was a bar of 2.5 x 3.5 pixels (at 100%) in a corner of its cell, and only its color said which of the four it was. The graphical chart drew bleeding and suppuration as the same droplet, 0.7 mm wide, in
two colors. A color-blind reader, or anybody with a print in gray, could not tell them apart.

## 1. The rule

| Mark | Shape |
|---|---|
| Plaque | A solid block |
| Calculus | Two blocks, one above the other |
| Bleeding | A drop |
| Suppuration | A ring; a dot where the mark is too small for a hole |

- **Shape and color both say it.** The shapes have one home (`SparksToothChart/PerioMarkShapes.cs`) and are the same in the grid, on its print and in the graphical chart.
- **The colors are the practice's own** (Setup > Definitions > Misc Colors, and the graphical chart's setup), as before. From 6.5 pixels on a mark gets a thin edge in a darker shade of its color, which keeps yellow apart from white paper.
- **A mark never covers a number.** It stands in the room above it.
- **The marks of one site stand side by side,** always in the order plaque, calculus, bleeding, suppuration. They share the cell's width: one alone is the largest, and four are still apart.

## 2. The grid (`ContrPerio`, `PerioMarks`)

- Of a probing row's 15 pixels (at 100%) the upper 6 are the marks'; the number stands below them.
- Full screen, the probing rows first get up to 3 more pixels for their marks, as far as the window has the room; then everything grows as before ([windows beside the program](fb2d-windows-beside-the-program.md), 3.1). So the probing rows are higher than
  before and the others a little lower, and a number is one pixel lower than before (11 instead of 12 at 100%, 16 instead of 17 at 150%). What stands beside the chart, the letters F and L, asks the chart where its rows are (`GetYNow`).
- The print, Save to Images and the claim's attachment keep their size and their rows.

## 3. The key

Each color button beside Plaque, Calculus, Bleeding and Suppuration shows the mark in its color, on white. On the print, the lines with the four indexes begin with the marks. The graphical chart's legend shows its two.

## 4. The graphical chart (`ToothSceneBuilder`)

- It shows bleeding and suppuration, as Open Dental's does; plaque and calculus are not in it.
- One mark alone is up to 1.3 mm wide and stands in the middle of its site; two stand beside each other, as wide as the tooth's sites allow. The drop is 2 mm high and points to the root.
- With hyperplasia the probing bar begins on the crown, at the marks' height. There a mark stands beside the bar, bleeding on its left and suppuration on its right, so that a short bar is not hidden.
- This is a deliberate difference from Open Dental's chart, at the owner's wish.

## 5. Tests

- `PerioMarkTests` (ToothChartImageTests): the shapes stay in their box and differ without their color; two marks of a site do not overlap.
- `PerioMarksTests` and `ContrPerioTests.Marks_StandAboveTheNumbers_AndCoverNone` (BPERIOTests): every combination of marks in its room, the practice's colors, the key; the grid drawn with and without its marks, at 100% and 150%, in print size and full
  screen, and no pixel of a number changes.
- `PerioParityTests`: the larger marks still lie over the places of the recorded droplets.
- The recorded pictures of the perio scenes are recorded anew with this change (`OPMS_RECORD_WPF_CHART`, `OPMS_RECORD_HOST_BASELINES`).
