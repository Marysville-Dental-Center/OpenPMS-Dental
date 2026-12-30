# SCALED-SCREEN: the program on a screen at 125% and more

Looked at on 2026-12-29 with the program itself, started on a made-up practice, on a screen at 125%: 83 windows and modules photographed (`WindowChecksTests`, groups UM and UW, without `__COMPAT_LAYER`), beside the same at 100%.

## What was wrong

**The frame of every text box, and every scroll bar, was painted at 80% of its size.** The right and the lower edge of a box were missing, or showed what had been on the screen before; a scroll bar ended early, with Windows' own arrow under it.
With it, by the same cause: the text of radio buttons 80% as large as all other text.
The same way of drawing stood in more places, found by reading and not seen in a picture ("Every place"). Which of them were wrong depends on whether the control is painted through a buffer; now none can be.
At 100% nothing was wrong, and the tests run as on such a screen ([testing.md](../develop/testing.md)), so nobody saw it there.

**Why.** GDI+ keeps the screen's dpi from the moment it starts. Every `Main` makes its first font (`SetDefaultFont`) before `SetHighDpiMode`: the process is not dpi aware yet, and Windows says 96. From then on a `Graphics` made of a window
(`CreateGraphics`, `Graphics.FromHdc`) is of 96 dpi, while `new Bitmap` takes 120 from the screen, and so does a control that is painted through a buffer. `DrawImageUnscaled` and `DrawImage(image,x,y)` draw a picture by the resolution written in it:
120 pixels become 96. So it has been since the move to .NET 10 (S3b-4).

**The menu of a window beside the main one** (Security, for example): its items were 80% as wide as their texts, so "Global Security Settings" was cut at both ends. The same cause: the width was measured with a window's `Graphics`.

## What was done

- `CodeBase/UI/UiPixels.cs`: `Draw` puts a finished picture, or a part of it, on a window pixel for pixel, and `GetFontFactor` says by how much a text drawn or measured on a window has to be larger (radio buttons, `MenuOD`).
- **The order in `Main` stays.** Turned round, frames and scroll bars were right too, but the rows of the lists became too high and dates too large: what measures with a window's `Graphics` has been fitted to 96 since.
  `DefaultFontTests` holds the order. Whoever turns it round one day has to look at everything that measures text.

**Number boxes with arrows and stock date boxes** make their font with GDI+ too, so their text was 80% as large (the amounts and dates that filter Edit Payment). `LayoutManagerForms` gives it by the same factor.

**Texts of several lines lost the last one (LABEL-LINES).** A line is a whole number of pixels: 20 at 125%, where a window planned 18.75, and at 150% some fonts round up too. Clearinghouses, Setup Recall, Fee Schedules, Provider Setup, Preferences, Edit Practice Info
and Computers showed it. A label without AutoSize that needs more height for its lines than it has now gets what it lacks from the free room under it; nothing else moves, and at 100% nothing changes. 50 labels have no room under them, 13 of them at 125%:
[label-lines.tsv](../../tests/UiRefreshTests/Data/label-lines.tsv), a list that may only get shorter. They are corrected by hand, window by window.

**Two perio pictures depended on the screen.** The exam that Save to Images keeps had its chart at 80% of the size when it was saved at 125%, and the picture attached to a claim had an empty edge at the right and below. Both are now made at 100% whatever the screen or the
program's zoom: the same pixels as from a screen at 100% before.

**A scroll bar with Windows' own arrows (SCROLL-REDRAW),** at every scale, until the mouse came over it. A stock scroll bar that is given its position or its range paints itself inside that message, without `WM_PAINT`, and the program's look painted over it only when something it draws had changed.
It now does so after each of those messages.

Tests: `UiPixelsTests` in `UiRefreshTests` sets both resolutions itself, so it says the same on a computer at 100%; one of them holds the list below. The width of the menu's items and the text of the number boxes have no test of their own: only a scaled screen shows them.
`LabelLinesTests`, `ScrollBarRedrawTests` (`UiRefreshTests`) and `PerioChart_SavedPicture_IsTheSameFromAScaledScreen` (`PrintGuardTests`) hold the rest.

**The Chart's Progress Notes lost the last line of a description or a note** (`GridOld`), found on 2026-12-29 by a test, not in the photographs. The list measured its texts in the letters of 100% in columns of the screen's scale, so a text that just fitted into its lines there
had one line too few on the screen, and what belonged on it was not shown. Short texts and clearly longer ones were right, and so were group notes, whose lines come from their typing box. It measures in the letters it paints with now, as `GridOD` always has; at 100%, and on paper, nothing
changes. `ProgressNotesRowTests` (`UiRefreshTests`) paints the list at 100, 125, 150 and 175% and compares each text with the same text painted alone. The Chart's Progress Notes are the only list of the program that is a `GridOld`. With another zoom the list measured its rows before it made the letters of that zoom (`SetScaleAndFont`); that is corrected too, and every page of its printout is measured as at 100%.

## Every place

All calls of `DrawImageUnscaled`, and of `DrawImage` without a size, in the program's own projects; `TextureBrush` is used nowhere.

| Where | Draws on | |
|---|---|---|
| `UiInputFrame`, `UiScrollLook` | the window's frame | corrected |
| `ToothChart2D.OnPaint`, `OdProgressBar`, `ODcodeBox`, `TextBoxWiki`, `PinBoard`, `PrintPanel.panelSurface_Paint`, `ControlApptPanel` (the four strips, the providers' header, an appointment that is dragged) | a control | goes through `UiPixels`, whether or not the control is painted through a buffer |
| `ControlApptPanel.DrawElement`, `BubbleDraw`; `PrintPanel_SizeChanged`; `ToothChartWrapper.GetSimple2DBitmap` | a bitmap of the same resolution | unchanged |
| `FormClaimEdit.GetPerioAttachmentBitmap`, `ImageHelper.CopyWithCropRotate` | a saved picture, both of one resolution | unchanged |
| `FormPerio.GetPictureToSave`, the exam saved as a picture | a saved picture, both of 96 dpi | the chart is painted on its own picture at 100% |
| `FormPrntScrn`, `GridOD` and `GridOld` (`SheetDrawRow`, `SheetDrawRowX`), `CtrlEFormFill.Pd_PrintPage` | paper, PDF | unchanged: there the resolution counts |

So nothing that is printed or made as a PDF has changed, and of the saved pictures only the two of the perio chart, and only from a scaled screen.

## At 100% nothing has changed

The same 83 pictures at 100%, before and after, compared pixel by pixel: 64 are the same, and 19 differ by what changes from run to run (a clock, the line of the present time, a text cursor, a run's number, a frame that was still being painted, a scroll bar with Windows' arrows).

## Not looked at

**The notice in place of a window or list** ("Loading...", "... cannot be shown now.") and a window's menu ("Setup") have their text about as large as at 100% in the pictures of the appointment windows at 150% (`ReadsApptGallery`, 2026-12-29; drawn by the gallery at that scale, not seen on such a screen). That is the gallery's: these texts are drawn in points (`TextRenderer` in `ScreenNoticePanel`, `UiPixels.GetFontFactor` in `MenuOD`), which grow with the screen's own dpi, and the gallery's screen has 96 whatever scale it draws; it enlarges the fonts of labels and buttons by hand, and not these. The menu was seen right at 125%.

The rows of Schedule's calendar and of Edit Day, higher than their text in the same pictures, were a matter of the pictures only: a test or gallery on a scaled screen can measure at that screen's dpi, which the program never does. `GridOD` leaves the process's dpi out of its measuring now, and the pictures drawn anew are right.

**Two screens of different scaling: the text's size in what is painted through a buffer** (worked out from "Why" above, seen by nobody). The rows of a list (`GridOD`) follow the window's scale, and that is right in every case. The text is painted at the
resolution the process took from the main screen, so on a second screen with another scale the two may not fit. One row with one line of the list's font, in pixels; the row by the list's own formula, measured, and the text by the resolution it would be painted at:

| Main screen | The window's screen | Row | Text | |
|---|---|---|---|---|
| 100% | 100% | 22 | 17.5 | fits |
| 125% | 125% | 28 | 21.8 | fits, as in the photographs |
| 150% | 150% | 33 | 26.2 | fits |
| 100% | 150% | 33 | 17.5 | the text would be as small as at 100% |
| 150% | 100% | 22 | 26.2 | the text would be too large, and cut |

It would concern every text that is painted this way, not only the lists. To be looked at on two real screens of different scaling before anything is changed.

125% on one screen only: not 150% and more, not a second screen with another scale, nor a change of the scale while the program runs. The windows that need records which the made-up practice doesn't have: Edit Claim, Edit Payment Plan, a prescription,
a lab case, a task, a recall, a referral, an allergy, a statement.
