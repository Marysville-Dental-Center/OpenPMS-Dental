# Port note: LINGUAL-V, a lingual Class V surface, and V shown as B5

Design: [lingual-class-v.md](../specs/lingual-class-v.md). The owner's request and answers, 2026-12-22:
[owner-questions.md](../decisions/owner-questions.md#lingual-v-a-lingual-class-v-surface-and-v-shown-as-b5-2026-12-22) ("L5"; "also Change V
to B5"; "Build it"). How-to: [Chart a lingual Class V](../how-to/chart-a-lingual-class-v.md).

## What changed

- **Schema:** fork step `2026122201` (`db/migrations/2026122201_proc_lingual_class_v.sql`) adds `proclingualclassv` (`ProcNum`, the
  primary key), declared by `ProcLingualClassVTables`; `db/init/new-database.sql` regenerated; the adoption runbook and the adoption
  check's allowed differences name it. Open Dental's tables are unchanged: a lingual Class V is saved as L, a facial one as V.
- **Business:** `Tooth` shows V as B5 or F5 outside Canada and a marked L as L5 (`SurfMarkLingualClassV`, `HasLingualClassV`), and reads B5, F5
  and L5 back (`ReadClassVLabels`; Canada: L5 is the lingual Class V, 5 the facial). `ProcLingualClassVs` reads a patient's or a list's marks
  in one query, sets and clears one procedure's mark, and gives a procedure's surfaces as shown (`SurfToDisplay`). The progress notes
  (`ChartModules.GetProgNotes`, column `LingualClassV`), the Account, treatment plans (current and saved), appointments, the procedure
  picker for sheets and the dashboard's tooth chart show the marked surface. `ProcAddHelper` (procedures added by text) takes L5, B5 and F5.
- **Chart:** Enter Treatment's V is labelled B5 and a new L5 button sits right of L; L and L5 release each other; the surface box, the
  surface buttons and quick buttons whose surfaces say L5 mark the procedure when it is added.
- **Edit Procedure:** the same two buttons; the surface box shows the marked surface; Save sets or clears the mark for a surface procedure.
- **Tooth chart:** `ToothGroupType.LV`, carved by `ToothGraphic` from the enamel at the height of V's band on the side away from it (from L
  on #21 and #28, where L reaches the gum line, and there L paints it too). L5 paints LV; the enamel's colour (crowns, pontics) paints it.
  `ToothChartPaintProc` passes the marked surface from the progress notes' rows and from procedures.

## Found, not fixed here

The program's buttons draw from the theme since UI-4a and ignore `BackColor`, so the surface buttons in Enter Treatment and Edit Procedure no
longer show which surfaces are chosen (Open Dental draws them white). Asked with the gallery, the owner chose an accent tint (2026-12-23); fixed
in [SURF-CHOSEN](SURF-CHOSEN.md).

## Tests

- `FB2Tests` `LingualClassVTests` (10): B5 and F5 by tooth, L5 only when marked, Canada's 5 and L5, reading the labels back, `SurfTidyForDisplay`,
  claims still sending L and B or F; on the scratch database the mark saved, read and cleared, the progress notes' L5 and B5 with the mark for
  the tooth chart, and procedures added by text with L5.
- `ForkMigrationTests` `ProcLingualClassVStepTests` (5): the step's file, level, statement and table; it runs twice without change.
- `ToothChartImageTests` `LingualClassVModelTests` (5): every tooth has one LV group, last, at V's height, facing away from V; faces only move;
  L5 paints LV and not L; L on #21 and #28 paints LV; the enamel colour paints LV. `ModelTests`' recorded import counts gain the group.
  `WpfTransformTests` compares no LV item with the DirectX recording, which was made before the group existed and cannot be made again; the
  group moves with its tooth's transform, which the tooth's other groups compare.

## Gallery

G-LINGUAL-V, 100% and 150%: `tests/UiRefreshTests/LingualClassVGallery.cs` (`OPMS_LINGUAL_V_GALLERY`): Enter Treatment's and Edit
Procedure's surface buttons with B5 and with L5 chosen, and on a scratch database the Chart and Edit Procedure of a fictional patient with
L5, B5 and F5 fillings; `tests/ToothChartImageTests/LingualClassVToothGallery.cs`: the tooth chart with L (before) and L5 (after) on #19 and
#9. The before pictures of the buttons were drawn from the program before this package. Approved by the owner on 2026-12-23; its fourteen
after pictures are in approved.tsv.

**Through the OpenPMS API** ([MA-ROUTE-PROC](MA-ROUTE-PROC.md), row 26; that area is not switched on yet) the mark goes with the procedure (`IsLingualClassV`: Edit Procedure, the Chart's entry, Add Procedures of the Treatment Plan module), sent only when it is set or changes. The API writes the
table then, and `ProcLingualClassVs.Set` stops; the program goes on reading it.
