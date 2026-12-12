# Every shown control inside its layout container (UI-EDGE)

A layout rule added to the UI-12 grid rules after a report of 2026-12-11: in Edit Claim, Attachments, the NEA / Manual page was cut off.
In the 0.3 release's layout the Attached Images group box ran to x 784 on a tab control 671 px wide, so its right part was never seen (fixed
by b998ed67c, which widened the tab control to 912). No test caught it: `GridRulesTests` checked a label's or check box's text inside its
container and a control hidden in the designer inside its container, but not a shown group box, list, grid or button.

## The rule

`GridRulesTests.GridWindows_FollowTheRules` (`CheckWindow`), on every window of `Data\grid-windows`, finding `edge`:

- **What is checked:** every shown control of a **layout container** (the window's client area, a Panel, a GroupBox, a tab page, a
  UserControl when it is the window being checked), named, not docked, with a size, must lie inside the container's client area (left and
  top at 0 or more, right and bottom at most the client width and height). The key is `<container> <control>`.
- **A composite control is its own window.** A UserControl inside the window (the date range picker, the code range filter, the time bar,
  a screening tooth, the graph's legend) lays out its own parts: its own bounds are checked in the window that holds it, its parts only when
  it is the window being checked (they are grid windows of their own). The program's tab control and split container are UserControls too,
  but their pages and panels hold the window's controls, so they stay layout containers.
- **Not checked:** a container that scrolls (`AutoScroll`), which holds what runs past its edge; a label's or check box's text, which the
  `frame` rule already checks by its text's extent (a label with a border shows its bounds and is checked here); a control hidden in the
  designer (the `hidden-frame` rule); flow and table layout panels, which place their children themselves.

A finding that is no cut a person sees goes into `Data\grid-known` with why, as for every other rule; the list only shrinks.

## Why the window is checked as built, and when a picture decides

The test builds each window off screen (`WindowBuilder`, no database, no Load), so a control the window's code moves or sizes at load, a
module laid out by its layout sheet, or a table moved by its own scroll bar is checked at its designer place. Each finding was therefore
sorted with the designer, the window's code and, where unsure, a picture drawn with the gallery kit at 100% and 150%, settled as a shown
window is (`UiEdgeGallery`):

- **Real:** the control is cut when the window is shown. Fixed with the smallest change in the designer (and in the code where the code
  sizes it), keeping Open Dental's arrangement.
- **Not a cut:** the control is placed by code at run time, never seen, scrolled, or the part past the edge is empty. A known row says why.

## Outcome (2026-12-11)

The draft rule gave 118 findings on main; checking composite controls as their own windows and leaving the text to the `frame` rule left
18. Of these, 5 in 3 windows were real and are fixed, 13 are known rows. The list, the fixes and the gallery are in the port note,
[UI-EDGE](../port-notes/UI-EDGE.md).
