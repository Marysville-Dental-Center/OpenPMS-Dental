# Port note: SURF-CHOSEN, a chosen surface button looks chosen

Design: [surface-buttons-chosen.md](../specs/surface-buttons-chosen.md). Found while drawing gallery G-LINGUAL-V ([LINGUAL-V](LINGUAL-V.md));
the owner's choice of the look, 2026-12-23:
[owner-questions.md](../decisions/owner-questions.md#g-lingual-v-and-g-patselect-sort-approved-a-chosen-surface-button-in-an-accent-tint-2026-12-23)
("Accent tint").

## What changed

- **The bug:** the surface buttons of the Chart's Enter Treatment and of Edit Procedure kept their chosen state in `BackColor` (white when
  chosen, as Open Dental draws them), and the program's button has ignored `BackColor` since UI-4a, so a chosen surface looked like the others.
- **CodeBase:** `UiControlPaint.DrawButtonChosen` paints the chosen look: AccentSubtle with a 1 px Accent border, the text TextSelected.
- **Button:** `OpenPmsDental.UI.Button.IsChosen` (code only, hidden from the designer) draws it while the button is enabled and not hovered,
  pressed or the default button.
- **Chart and Edit Procedure:** the surface code keeps the same rules with the state in `IsChosen` (`ControlChart`: the button clicks,
  `ClearButtons`, the surfaces read when a procedure is added; `FormProcEdit`: `SetSurfButtons`, the clicks, the surfaces read).
- **Checks:** the colour check's rule for the surface buttons' colours is gone with the colours (`colour-literals.tsv` loses 35 rows).

## Tests

`UiRefreshTests` `SurfaceButtonChosenTests` (4): the chosen look's fill and edge; a button with and without `IsChosen`; `IsChosen` false and
not in the designer; no surface button's `BackColor` in `ControlChart.cs` or `FormProcEdit.cs`. They fail without the fix (no `IsChosen`, and
the code set 75 colours).

## Gallery

G-SURF-CHOSEN, 100% and 150%, drawn by `tests/UiRefreshTests/LingualClassVGallery.cs` (`OPMS_LINGUAL_V_GALLERY`; it sets `IsChosen` where the
build has it, else the old white): Enter Treatment's and Edit Procedure's surface buttons with B5 and with L5 chosen, and Edit Procedure of a
fictional L5 filling. Before: the pictures of G-LINGUAL-V, approved on 2026-12-23. Approved by the owner on 2026-12-23 ("Approve"); its ten
after pictures are in approved.tsv, after G-LINGUAL-V's rows of the same names.
