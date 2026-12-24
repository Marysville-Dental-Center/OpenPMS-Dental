# A chosen surface button looks chosen (SURF-CHOSEN)

Status (2026-12-23): **built** ([port note SURF-CHOSEN](../port-notes/SURF-CHOSEN.md)), from the owner's answer of 2026-12-23
([owner-questions.md](../decisions/owner-questions.md#g-lingual-v-and-g-patselect-sort-approved-a-chosen-surface-button-in-an-accent-tint-2026-12-23)).

## Why

The surface buttons of the Chart's Enter Treatment (B/F, B5, M, O/I, D, L, L5) and of Edit Procedure toggle: a chosen surface's button is
pressed in, and Open Dental draws it white. Since UI-4a the program's button (`OpenPmsDental.UI.Button`) draws only from the theme and ignores
its background colour, so a chosen surface looks like the others; only the surface box tells. Found while drawing gallery G-LINGUAL-V (a bug,
fixed under CLAUDE.md "Fix bugs as you find them"); the look was the owner's choice: "Accent tint".

## The look

A chosen button is filled **AccentSubtle** (the theme's selection colour, which the toggled toolbar button and a selected grid row use) with a
1 px **Accent** border and its text in **TextSelected**, the same corners as every button. Hover and press over a chosen button draw as over any
button; a disabled button draws disabled whether chosen or not; the default button (the form's AcceptButton) is never a surface button.

## How it is built

- `UiControlPaint.DrawButtonChosen` (CodeBase) paints the chosen look, beside `DrawButton`.
- `UI.Button.IsChosen` (not in the designer): true draws the chosen look when the button is enabled and not hovered or pressed.
- The surface code keeps its rules and stores the state in `IsChosen` where it stored it in `BackColor` (white for chosen, the button face
  otherwise): `ControlChart` (the surface buttons, `ClearButtons`, reading the chosen surfaces) and `FormProcEdit` (`SetSurfButtons`, the
  clicks, reading the surfaces).

## Checks

- `UiControlPaint.DrawButtonChosen` paints AccentSubtle inside and Accent on the edge; `UI.Button` with `IsChosen` draws it and without draws as
  before; no surface button's `BackColor` is set or read by the code any more.
- A before/after gallery of the surface buttons, at 100% and 150%.
