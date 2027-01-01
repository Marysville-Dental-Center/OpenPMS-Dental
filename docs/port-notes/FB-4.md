# FB-4: group notes the same typed or not, procedures above their note, a larger tooth chart, claim attachments as pictures, fixes (built)

Design: [fb4-revisions.md](../specs/fb4-revisions.md), the staff's third round after 0.4, approved by the owner on 2026-12-16 ("Build it"
for group notes and the tooth chart; for the attachments: "show indiviadual pictures, not as mounts, I don't need to ever attached mounted
images. Make sure they're dated and show tooth numbers under each thumbnail."). Built in four commits, then the gallery and these notes.
How-to: [type notes in Progress Notes](../how-to/type-notes-in-progress-notes.md), [attach images to a claim](../how-to/attach-images-to-a-claim.md).

## Done

- **FB-4a, group notes** (`ControlChart.NoteInRow.cs`, `GridOld`, new `GridNoteLines`, new `ProgNotesGroupOrder`): Progress Notes draws a
  group note with the typing box's own line breaks and places (a second box, never shown, lays the note out; `GridOld.NoteLinesGetter`),
  and the box has no border and the row's colours, so opening a note changes no pixel. A click in the note's text types there and keeps
  the selection; a click on its top line (the bar) selects the note with its procedures. While the list scrolls the box steps aside and
  the list draws the unsaved text; the cursor comes back where it was. Each group note's procedures are listed right above it (one on two
  notes above the newest). A new group note opens the Group Note window again (Auto Note, the procedures; Cancel removes it).
- **FB-4b, the tooth chart** (`ToothChartResize`, `ControlChart.ToothChartSize.cs`): treatment entry and Progress Notes keep their right
  edge and get narrower as the chart grows, down to the width their contents need (`ODButtonPanel` reports its widest row). Treatment
  entry's date box shows the whole year. (FB-4e, below: the room at the module's right edge is used first, and Progress Notes never gets
  narrower than its columns.)
- **FB-4c, claim attachments as pictures:**
  - Edit Claim's **Add** opens **Attach Images** (`FormImageSelectClaimAttach`, rebuilt; one window for the job, `ui-organization.md`
    U12): the patient's pictures as thumbnails (new owner-drawn `UI.ThumbnailPicker`, 120 px at 100%) under their folders, newest first,
    each with its date and its tooth numbers (else its description) under it; a picture in a mount is shown and attached on its own, its
    teeth from its mount position when it has none of its own. Click, Ctrl, Shift, the arrow keys and Ctrl+A select; double-click, Enter or
    **Attach** attaches every selected picture, each through the CH-ATTACH check, and the radiograph count goes up by the number added. The
    large preview on the right is the file the claim gets (`ClaimAttachImage`, DICOM through `ClaimAttachDicom`). Import, Snipping Tool
    and Paste Image stay. Thumbnails and the preview load off the UI thread and stop when the window closes.
  - The rules (new `ClaimAttachPictures`, tested without a window): which documents are pictures (images, DICOM, and PDF, text or Word as
    the claim's file types allow), the groups in the folders' order with an unknown folder last, the order, the captions.
  - Setup > Definitions > Image Categories: an image folder's edit window has **Show when attaching images to a claim**. The checked folders
    are kept in the program's own settings (`forksetting` `ClaimAttachImageCats`, new `ClaimAttachImageCats`; changing it needs the Setup
    permission); none checked shows every folder.
- **FB-4d, fixes** (design section 5), each reproduced first:
  - **Account empty until a restart, the right side blank** (new window checks, group `FB4`): Family docked to fill the whole module area
    over the right side (Open Dental's set-up docked `controlFamily` where it meant `controlFamilyEcw`, `FormOpenDental.cs`); once Chart had
    been shown, every layout of the module area threw, because the tooth chart's grip (FB-3b) was added with `Controls.Add`, which the
    layout manager refuses (now `LayoutManager.Add` and `Move`); and Account's list stayed at its 60 px minimum after any module move,
    because the split container kept the distance it was squeezed to while the module was briefly small. `UI.SplitContainer` now keeps the
    distance asked for and limits only where the splitter is drawn (Open Dental's order: the first panel's minimum, then the second's,
    which wins); a drag keeps where it was drawn.
  - **Enhance** (`FormImageEnhance`): every preview has every setting, so the X-ray never flashes its unfiltered look; a preview slower
    than a slider step is paced (at most once per its own duration, 30 to 400 ms) and the last one runs when the slider rests.
  - **The employer suggestions** (`FormInsPlan`, `UI.ListBox.GetHeightForItems`): the lists were sized at Open Dental's 13 px a row, so
    with the program's taller rows one match showed half a row; they now take the list's own row height.

## After the gallery: the Delete key in a group note

Staff report (2026-12-17): Delete did nothing while typing in a group note (Backspace worked). Every grid of the main window got the window's
keys while the mouse was over where it sits, shown or not, and Tx Plan's Procedures grid, hidden under Progress Notes, took the Delete for
its own Delete and marked it handled, so the note box never had it. A grid without the focus now takes the window's keys only when it is
shown and enabled, and while a text box has the focus only the Up and Down arrows (`GridOD.IsParentFormKeyForGrid`; `GridParentKeyTests`).
The program check `FB4K` presses Delete in a group note (the character after the cursor removed) and in Tx Plan, the key and the button
(the question asked); before the fix it found the hidden grid taking the key. In those checks Tx Plan's Delete works as built in FB-3.

## FB-4e: the staff's follow-up after 0.5

Design section 8 ([fb4-revisions.md](../specs/fb4-revisions.md#8-fb-4e-the-staffs-follow-up)), the staff's report of 2026-12-19. Each
problem was reproduced first in the running program on the synthetic dump (window checks, group `FB5`, on 0.5's code: the chart 410 to
441 px; the open note's menu without Auto Note or the Group Note window; the error window's message 77 px of text in a 49 px box).

- **The tooth chart** (`ToothChartResize`, `ControlChart.ToothChartSize.cs`): the lowest part under the chart (Patient Info) gives up
  height whether or not it is anchored at the module's bottom (`SetLowestBelowGivesHeight`); the room at the module's right edge is used
  before Progress Notes gets narrower (`GetPartBounds` takes the module's width), and Progress Notes never gets narrower than its columns
  (`ToothChart_GetColumnWidthMinimum`). Full screen at 1920 by 1080, the chart now reaches about 940 px, Progress Notes keeps its columns
  and has no sideways bar.
- **The group note's menus** (`ControlChart.NoteInRow.cs`): the open note's text menu ends with **Insert Auto Note...** and **Open Group
  Note...** (appended after ODtextBox's own items, whose handlers go by position); the row menu's first item says Open Group Note... for a
  group note.
- **Treatment Plan** (`ClaimEstimatesRouted.Preview.cs`): `CopyByName` leaves a program key of 0 out of the API's request (the API refused
  0 in a key field: "a key, or null"); this also covers `ClaimsLeftoversRouted` `AddEstimate`, which copies the same way. A preview the
  API refuses or does not answer shows the estimates last saved, logs the failure by IDs (`ApiLog`) and shows one message
  (`ActionShowPreviewFailure`, set in `ProgramEntry`, shown once after the module has loaded).
- **No API failure ends the program** (`ProgramEntry.GetApiFailureText`): an unhandled `ApiException`, or `ClaimsAreaFailedException`
  wrapping one, writes the crash report and shows the API's words, its field errors and that the program keeps running; the program is
  not closed. A request that ended without an answer, or that was stopped (`GetNoAnswerText`: a cancelled task, .NET's own failure of a request), does not
  end it either (2026-12-31). Every other unhandled exception ends it as before. All three paths that reach this handler (Application.ThreadException,
  the WPF dispatcher, `ODThread`) can carry on.
- **The error window** (`FrmFriendlyException`): the message box grows to fit its text, top-aligned, and the details and the window move
  down with it.

Review of the work since 0.4 for paths that end the program: the claims move's calls to the API (now covered by the handler above, and
the Treatment Plan preview handled where it is made); IMG-VIEW2's mount drop (guarded, a failure shown and the list refilled) and the
viewer's Enhance save (the Enhance window's own path); RPT-PERIOD's period row (a date outside a picker's range is skipped); FB-4's
group note menus (each action saves the note first, as a click on another row does). No other path was found.

Tests: `FB2Tests` `ToothChartResizeTests` (the room first; the lowest part giving up height), `ApiFailureKeepsRunningTests`;
`OpenPmsApiTests` `ClaimEstimatesApiTests` (`Preview_EmptyKeys_LeftOut_NeverZero`, `Preview_Refused_TheRowsAsSaved_ANotice_NoException`);
`WindowChecksTests` `FB5Tests`: `FB5T` (the chart dragged to the module's corner grows at least 1.3 times, Progress Notes keeps its
columns), `FB5G` (a group note opened; both items on its menu; Open Group Note... opens the Group Note window and the note is kept),
`FB5C` (the error window's message box at least as high as its text; the picture needs a screen, WPF does not draw here). Gallery
G-FB4E (`FB4eGallery.cs`, `OPMS_FB4E_GALLERY`): the tooth chart at its largest, the row menu and the open note's menu, before (0.5) and
after, at 100% and 150%; approved by the owner on 2026-12-19, its six after pictures are in approved.tsv.

## FB-4f: a print crash and the tooth chart's drag

Design section 9 ([fb4-revisions.md](../specs/fb4-revisions.md#9-fb-4f-a-print-crash-and-the-drag)), the owner's report of 2026-12-19.

- **Print Progress Notes** (`ControlChart.Tool_Print_Click`): the page count's `Print()` catches a printer's failure
  (`ProgramEntry.IsPrinterFailure`), logs it (`Logger.WriteLine`, subfolder `Printing`: the exception's type and message), names the printer
  and what to check, and opens no preview.
- **Every other print or preview** (`ProgramEntry`): the last-resort handler shows `GetPrintFailureText` for a printer's failure and keeps
  the program running, after the crash report, as it does for the OpenPMS API's failures (FB-4e). `IsPrinterFailure`: `ArgumentException`
  itself, `ExternalException` (with `Win32Exception`) or `InvalidPrinterException`, thrown in `System.Drawing` or GDI+'s interop
  (`Windows.Win32`), with a `System.Drawing.Printing` frame on the stack.
- **The drag** (`ControlChart.ToothChartSize.cs`): MouseMove moves a frame (four panels in `UiTheme.Accent`, through the layout manager,
  2 px at 100%) and the grip; `ToothChart_EndDrag` (MouseUp, or the grip losing the mouse) hides it and lays the module out once. A press
  without a move keeps the user's ratio (one saved on a larger screen is not cut to this one's room). The frame is four panels, not one
  panel with a cut-out region: a control's `DrawToBitmap` ignores its region, so the gallery drew a filled block.

Tests: `FB2Tests` `ApiFailureKeepsRunningTests` (a failure of GDI+ while a document prints keeps running; a `NullReferenceException`, an
`ArgumentNullException`, or a drawing failure outside printing does not); `WindowChecksTests` `FB5T` (held at the module's corner: the
chart keeps its size, the frame is at least 1.3 times wider; let go, the chart grows to it). In the real program on the synthetic dump at
1920 by 1080: the frame 942 by 705 while dragged, the chart 942 by 705 after. Gallery G-FB4F (`FB4eGallery.cs`, `fb4f-dragging*`): the
grip held at 1.6 times the usual size, before (laid out at that size) and after (the frame), at 100% and 150%. The gallery draws the
module's toolbar over the top of the tooth chart, so its frame's top edge shows on the toolbar; in the program the frame is at the chart's
top (FB5T's picture).

## FB-4g: the Chart flickers

Design section 10 ([fb4-revisions.md](../specs/fb4-revisions.md#10-fb-4g-the-chart-flickers)), the owner's report of 2026-12-19.

- **Measured first** (`WindowChecksTests` `FB6F`, `InProcChecks.FB6.cs`): every control of the module watched during one action (resized,
  moved, shown or hidden, asked to redraw, painted, and painted while the action still ran). One procedure button with the tooth chart at
  1.6 times: 57 layouts of the module, the tooth chart at 656 by 491, 410 by 491, 410 by 307 and 656 by 491 again, treatment entry resized 18
  times and painted 12 times before the button's work was done.
- **The fix** (`ControlChart.Smooth.cs`): `Drawing_Pause` and `Drawing_Resume` around `ModuleSelected`'s screen refresh and layout,
  `LayoutControls` and `FillProgNotes`: `WM_SETREDRAW` off on the module's window, and on again with one `RedrawWindow` (erase, frame,
  invalidate, all children) when the outermost pause ends. A module that is not shown is not paused; one hidden during the pause is hidden
  again (`WM_SETREDRAW` on shows a window).
- **After:** the same procedure button paints nothing of the module while it works (0, from 12) and takes 167 ms (from 212). The checkbox
  painted nothing while it worked before too (the list holds its drawing while filled). A treatment entry tab and back: 3 paints of the tab
  control itself while it switches its pages, as before.

## FB-4i: the frame and the tabs

Design section 12 ([fb4-revisions.md](../specs/fb4-revisions.md#12-fb-4i-the-frame-and-the-tabs)), the owner's report of 2026-12-20.

- **The frame** (`ToothChartDragFrame.cs`): a `NativeWindow` pop-up (`WS_POPUP`; `WS_EX_TRANSPARENT`, `WS_EX_TOOLWINDOW`,
  `WS_EX_NOACTIVATE`; hit-test transparent, never activated) owned by the Chart's window, its window region the four edges and the 12 px
  grip square (scaled), set before it is shown and again when its size changes. Not a `Form`: it is a drawn mark, not a window staff work
  in, so the window sweeps (theme, grid, pictures) do not list it. `ToothChart_ShowOutline` moves it in screen pixels; `ToothChart_HideOutline` closes it. The
  four panels of FB-4f and the grip's move during the drag are gone (FB-4f chose panels because `DrawToBitmap` ignores a control's region;
  a window of its own is not drawn by `DrawToBitmap` at all, so G-FB4F's `fb4f-dragging` picture can no longer show the frame).
- **The tabs** (`ControlChart.tabControlProc_Selecting`): Open Dental's `RefreshGridVerticalSpace` alone is replaced by
  `LayoutControls(heightTabProcKept)`: the whole layout, with treatment entry kept at its collapsed height when it is collapsed (the grids'
  vertical refresh run again after it, as Open Dental's refresh did), then `LayoutAfterSheet` (the user's tooth chart size).
  `LayoutControls()` is `LayoutControls(0)`.

Tests: `WindowChecksTests` `FB5T` and `FB6F` (in the real program on the synthetic dump, 1920 by 1080): while dragged, 0 moves, resizes,
redraw requests and paints in the module (the frame 942 by 705); Movements, Draw and Enter Treatment clicked with the chart at 1.6 times,
then Enter Treatment collapsed and expanded: every part of the module where it was. `ToothChartImageTests` `TextBelowStripTests` (the
layout's order, read in the overload).

## FB-4j: a printer Windows cannot draw for

Design section 13 ([fb4-revisions.md](../specs/fb4-revisions.md#13-fb-4j-a-printer-windows-cannot-draw-for)), the owner's report of
2026-12-20.

- `PrinterL.DeviceCheck.cs`: `CanDrawPages` (`GetHdevmode` with the page settings; `CreateDCW` and `CreateICW` on it, `LOGPIXELSX` and
  `LOGPIXELSY` above 0, an `EmfPlusOnly` metafile on the information context as `PreviewPrintController` makes each page);
  `TryUsePrinterThatDraws` (the printer's own `PaperSize` within 2 hundredths of an inch of a custom one, then Windows' default printer and
  the installed printers, the note for the title); `GetNoPrinterDrawsText`.
- `RpPreview` calls it before the preview window; `ControlChart.Tool_Print_Click` before its page count. Print Preview asks the same while its window is open (`PrinterL.AskForPreview`,
  [SPEED](SPEED.md#print-preview-shows-first-built)), and takes the hard margins from the same answer, so .NET's `HardMarginX`, which divided by zero, is not read any more.
- `ProgramEntry.IsPrinterFailure`: `DivideByZeroException` among the printer's kinds (still only when thrown in `System.Drawing` under
  `System.Drawing.Printing`).

Tests: `FB2Tests` `ApiFailureKeepsRunningTests.PrinterThatCannotDraw_ThePreviewUsesOneThatCan`,
`DivisionByZero_InTheProgramsOwnPageDrawing_EndsTheProgramAsBefore`.

## FB-4k: a note across the whole row

Design section 14 ([fb4-revisions.md](../specs/fb4-revisions.md#14-fb-4k-a-note-across-the-whole-row)), the owner's report of 2026-12-21.

- `ControlChart.FillProgNotes`: `gridProg.NoteSpanStop` is the last column (Open Dental's `7` removed); `NoteSpanStart` stays 2 (0 under
  three columns). The drawn note (`GridOld`), its row height (`ComputeRows`), the printout and the open box (`GetNoteLayoutWidth`) all
  follow the span, so nothing else changed.
- `FormApptEdit`'s printout of the visit's procedures: the same span.

Tests: `UiRefreshTests` `FB4Gallery.Gallery_FB4_At100And150` (the span and its width at both scales; open and closed still 0 pixels
apart). Gallery G-FB4K: `fb4a-group-note-closed` and `fb4a-group-note-open` from that gallery, before (ec785b006) and after;
approved by the owner on 2026-12-22 ("approve"), its four after pictures are in approved.tsv as `fb4k-group-note-*`.

## FB-4h: what is not valid

Design section 11 ([fb4-revisions.md](../specs/fb4-revisions.md#11-fb-4h-what-is-not-valid)), the owner's report of 2026-12-19.

- `ClaimsAreaRouted.GetUserText` ends with `GetFieldErrorLines`: "What was not valid:", the first five of the refusal's field errors, each
  in words (`GetFieldWords`: `Procedures[0].Procedure.AptNum` reads "Procedure 1 > Procedure > Appointment number") with the API's reason,
  and "and N more". Every claims window that shows a refusal (Edit Claim among them) gets it; the FB-4e handler's own copy is gone.
- `ApiException.ToLogLine` adds `fields=` with the first ten field names, never their reasons.

Tests: `OpenPmsApiTests` `ClaimsCreateApiTests.Refusal_NotValid_SaysWhatIsNotValid_InWords_TheLogNamesTheFieldsOnly`; `FB2Tests`
`ApiFailureKeepsRunningTests` (the handler's message in words).

## Not as designed

- **Enhance:** the design had the filters worked on the picture's shown size while the slider moves. Applying every setting to every
  preview and pacing the slow ones was enough to end the flash on the synthetic films, so no second, smaller picture was added; the
  design now says what was built.
- **Attach Images is the old window rebuilt,** not a new `FormClaimAttachImages`: the window Add opened is the one job's only window, and
  its callers and the CLAIMDCM wiring keep working. Its title is now Attach Images.
- **No fork migration step** for the folder setting: a `forksetting` key without a row reads as "every folder", so there is nothing to add.

## Found while building

- **The gallery at 150%** showed the captions at the 100% size and no scroll bar over pictures taller than the window. The picker now
  draws its text in pixels at the window's scale (as MonthCalendarOD, UI-CAL-2), and sets its scroll bar after every layout instead of
  waiting for a layout that the layout manager's suspended resize never ran. The gallery fails if the bar is missing.
- **The gate** found the two changed windows' button bars 8 px and 0 px under the content above them (the grid wants a section gap,
  12 px): Attach Images' picker and preview are 4 px shorter, and the image folder's Save moved under the new box, the window 12 px
  taller. The new control's coverage row names its look's package, UI-13.
- **Mount items:** Open Dental's `MountItems.GetMountItems` for a patient is commented out; the pictures' mount positions are read per
  mount (`Mounts.GetPatientData`, `MountItems.GetItemsForMount`).
- **Not changed:** in a 600 px window of its own, Account's Communications Log is 20 px high: Open Dental's split is in pixels from the
  top, as before.

## Tests

- `FB2Tests`: `ProgNotesGroupOrderTests`, `ToothChartResizeTests` (FB-4b's widths), `ClaimAttachPicturesTests` (the groups and order,
  pictures from a mount one by one with the mount's teeth, the chosen folders and what may be attached, the setting's format, the picker's
  layout and Click, Ctrl and Shift).
- `UiRefreshTests`: `SplitContainerDistanceTests` (squeezed and back, set while small, a drag past the limit); the layout snapshot of the
  two changed windows; the element inventory and coverage rows of `ThumbnailPicker`.
- `ImagingTests` `EnhanceWiringTests`; `M2INSPLANTests` `FormInsPlanWindowTests` (two letters typed into Employer: the list shown, on top,
  every match whole).
- `WindowChecksTests` `FB4Tests` (opt-in, the program started on the synthetic dump): Account through every way a module moves (switching,
  the right side and back, its own window and back, a resize), each module on the right side beside Family and Chart; what a person sees:
  shown, its size, nothing on top at its middle, its rows, the list's share of the height. `SampleDumpTool` (`UiRefreshTests`,
  `OPMS_SAMPLE_DUMP`) writes that dump from the screenshots' fictional practice ([testing](../develop/testing.md)).

## Gallery

G-FB4 (`tests/UiRefreshTests/FB4Gallery.cs` and `FB4cGallery.cs`, `OPMS_FB4_GALLERY`), at 100% and 150% on the screenshots' fictional
practice with synthetic films and photos: a group note closed, opened by a click (0 pixels differ from closed), selected by its bar, a
new group note's window; the tooth chart at its largest; Attach Images with two pictures selected and with only the X-ray folders chosen;
an image folder's edit window, its box unchecked and checked. Before: the approved FB-3 pictures (FB-4a, FB-4b) and the commit before
FB-4c (d94e06235). FB-4d is checked in the running program instead of pictures. Approved by the owner on 2026-12-18; the 16 after
pictures are in approved.tsv.
