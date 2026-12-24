# A lingual Class V surface, and V shown as B5 (LINGUAL-V)

Status (2026-12-22): **built** ([port note](../port-notes/LINGUAL-V.md); how-to: [Chart a lingual Class V](../how-to/chart-a-lingual-class-v.md)),
from the owner's request and answers of 2026-12-22
([owner-questions.md](../decisions/owner-questions.md#lingual-v-a-lingual-class-v-surface-and-v-shown-as-b5-2026-12-22)); the mock gallery was
approved for building ("Build it"), and gallery G-LINGUAL-V of the build on 2026-12-23.

## Why

The owner: "In Open Dental, there is no separate surface button or graphical indicator for a lingual Class V restoration. While the V button
marks a Class V location along the buccal or facial gingival margin, Open Dental does not have a corresponding lingual Class V option. I want
you to build that feature in OpenPMS." On the mock gallery the owner chose the label **L5** and added: "also Change V to B5".

Today a lingual cervical restoration can only be charted as L, the whole lingual surface: the tooth chart paints the lingual surface and the
note reads `#19 L`, so nobody can tell a lingual Class V from a lingual filling.

## 1. What staff see

- **Enter Treatment** (Chart): the V button is labelled **B5**; a new **L5** button sits right of L, where the grid had a free place, so the two
  Class V buttons mirror each other (B/F and B5 on the top row, L and L5 on the bottom row). In Canada the facial Class V button keeps its
  label **5**.
- **Edit Procedure**: the same two buttons under Surfaces. B5 is widened to L's width so its label fits (V was 17 pixels wide); L5 is placed
  right of L.
- **L and L5 exclude each other**: pressing L5 releases L, and pressing L releases L5. B5 and B/F stay independent, as V and B/F are today.
- **Surfaces as shown** (Progress Notes, the Chart's and Treatment Plan module's lists, the Account, appointments, printouts and every other
  place that shows surfaces through `Tooth.SurfTidyFromDbToDisplay`): a facial Class V is **B5** on a back tooth and **F5** on a front tooth (as B
  shows as F on front teeth); a lingual Class V is **L5**. Examples: `#30 B5`, `#8 F5`, `#19 L5`, `#3 MOL5`. In Canada a facial Class V stays
  **5**, as today.
- **Typing** in the surface box: B5, F5 and L5 are read as the surfaces they label; V still works. Canada: 5 is a facial Class V, as today, and
  L5 is now the lingual Class V (before, typed L5 meant L plus a facial Class V; that pair is shown, and can be typed, as 5L).
- **The tooth chart** paints a lingual Class V as a band at the lingual gum line, at the height of V's facial band, on the 3D teeth. It shows in
  the view from above (occlusal), on the tongue side; the front (facial) view cannot show a lingual surface. The simple 2D chart, which draws no
  Class V today, draws none for L5 either.

## 2. What is saved

Open Dental's tables are not changed (CLAUDE.md, "Fork schema changes compose with Open Dental's").

- **A facial Class V** is saved as today: V in `procedurelog.Surf`. Only its label changes.
- **A lingual Class V** is saved as L in `procedurelog.Surf`, which Open Dental, the claims and every report read as the lingual surface, plus a
  row in the new fork-only table **`proclingualclassv`**, one row per procedure whose L is a Class V:

  | Column | Type | Meaning |
  |---|---|---|
  | `ProcNum` | bigint, primary key | the procedure |

  Fork step `2026122201` (`db/migrations/2026122201_proc_lingual_class_v.sql`), `CREATE TABLE IF NOT EXISTS`, created empty;
  `ProcLingualClassVTables` declares it for the schema checks. The program writes it (procedures are still saved from the program; CLAUDE.md,
  "additions follow their area"), and the procedures area's API design lists it ([api-procedures.md](api-procedures.md)), so it moves with the
  area.
- The row is written where staff choose surfaces: Enter Treatment (the surface buttons, a typed surface box and quick buttons whose surfaces say
  L5) and Edit Procedure. Saving a procedure with L5 adds the row; saving it with L or without L removes it.
- **The row only qualifies an L.** When a later change elsewhere (Edit All, a procedure copied, an import) leaves the procedure without L, the
  row is ignored; a procedure copied to a new one does not carry it.
- **Claims** send the lingual surface (L), as payers expect; nothing changes there (`Tooth.SurfTidyForClaims` already sends V as B or F).
- **Saved treatment plans** keep their surfaces as shown when saved (`proctp.Surf`): a plan saved after this release says B5, F5 or L5, and its
  printout's tooth chart reads them back (`Tooth.SurfTidyFromDisplayToDb`).

## 3. How it is built

- **Display and parsing** stay in `Tooth` (`OpenPmsDentalBusiness/Logic/Tooth.cs`):
  - `SurfTidyFromDbToDisplay(surf,toothNum)` shows V as B5 or F5 (outside Canada) and an `L5` already in the text as L5. The marked text comes
    from the new `Tooth.SurfMarkLingualClassV(surf,isLingualClassV)`, which turns the L of a marked procedure into L5.
  - `SurfTidyFromDisplayToDb(surf,toothNum)` reads B5, F5 and L5 first (Canada: L5, then 5), then the single letters as before; the L5 is saved as
    L. The new `Tooth.HasLingualClassV(surfDisplay)` says whether the text had L5, for the caller that saves the row.
- **The mark**: `ProcLingualClassVs` (`OpenPmsDentalBusiness/Data Interface/`) reads the marked procedures of a patient or of a list of
  procedures (one query each, joined to `procedurelog`), and sets or clears one procedure's row. Each list that shows a patient's procedures
  reads the patient's marks once and passes them to `SurfMarkLingualClassV`.
- **The tooth chart**: `ToothGroupType.LV` is added at the end of the enumeration. `ToothGraphic` carves it when the tooth is made: the enamel
  faces whose centre lies within the height of the tooth's V band and whose normal points away from it (the lingual side). On the lower first
  premolars (#21, #28) the L surface itself reaches the gum line and those faces are L's: there the band is carved from L, and painting L
  paints the band too, so L still paints the whole lingual surface. `SetSurfaceColors` paints LV for L5, and every place that paints the enamel
  (crowns, pontics, bridges, dentures) paints LV with it, so a crown has no unpainted band. `ToothChartPaintProc` carries the marked surfaces from the progress-notes rows and from procedures.

## 4. Checks

- `Tooth` display and parsing: V as B5, F5 and (Canada) 5; L5 both ways; mixed surfaces (`MOL5`, `VL`, `B5L5`); typed V still read.
- The mark: saved, cleared, read for a patient and a list, ignored without L, not carried by a copy.
- The tooth graphic: every permanent and primary tooth gets an LV group with faces on the lingual side; L5 paints LV and not L; a crown paints LV;
  on #21 and #28 L paints LV too. The recorded import counts of `ModelTests` gain the group (one group more, the same faces).
- The fork step: creates the table, safe to run twice, matches `ProcLingualClassVTables`; `new-database.sql` regenerated; the schema verifier
  allows the table.
- Gallery G-LINGUAL-V: Enter Treatment, Edit Procedure and the tooth chart, before and after, at 100% and 150%.
