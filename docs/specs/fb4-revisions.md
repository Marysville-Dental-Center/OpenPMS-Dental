# FB-4: group notes always open, procedures above their note, a larger tooth chart, claim attachments as pictures, fixes

Package **FB-4**, the staff's third round of requests, after version 0.4. **Date:** 2026-12-15. **Status:** approved (owner, 2026-12-16: "Build
it" for FB-4a and FB-4b; FB-4c as in section 4, with the owner's words there); built ([port note FB-4](../port-notes/FB-4.md)), its gallery
G-FB4 approved by the owner on 2026-12-18. FB-4e ([section 8](#8-fb-4e-the-staffs-follow-up), the staff's report of 2026-12-19 after 0.5):
fixes, built; its gallery G-FB4E approved by the owner on 2026-12-19. FB-4f ([section 9](#9-fb-4f-a-print-crash-and-the-drag)): a crash
when printing Progress Notes and the tooth chart's drag, the owner's choices of 2026-12-19. FB-4g ([section 10](#10-fb-4g-the-chart-flickers)):
the Chart's flicker. FB-4h ([section 11](#11-fb-4h-what-is-not-valid)): what a refused claims request found not valid. FB-4i
([section 12](#12-fb-4i-the-frame-and-the-tabs)): the drag's frame lagging, and the Chart's parts out of place after a tab. FB-4j
([section 13](#13-fb-4j-a-printer-windows-cannot-draw-for)): previews with a printer Windows cannot draw pages for. FB-4k
([section 14](#14-fb-4k-a-note-across-the-whole-row)): a note across the whole row of Progress Notes; its gallery G-FB4K approved by the owner on 2026-12-22.

The requests (owner, 2026-12-15, quoted exactly):

1. "Occasionally when opening the Account module, nothing shows up, no claims,, have to exit openPMS, and open it again , then Account
   modules show up again."
2. "In Imaging module, the "Enhance" feature for the xrays, whenever a change is made, the xray briefly flickers back to its original
   state. I don't want xray to flicker from original to new change."
3. "In Edit Claim, where attachments go,, show only BW, FMX, PANP, Tooth Charts, Photos folders, or make it customizable which folders are
   seen there in the Setup. Also, Make each image show as an icon/thumbnail, because right now can't tell what is what when opening the
   "attachments", it only lets me select category, not individual images."
4. "The tooth chart is still too small, when dragging it by the corner, it only becomes slightly bigger, not how the gallery portrayed it.
   Make it be as wide as the Default View section, or as wide as the screen allows it."
5. "When right clicking a module to add it to the right side, it doesn't work. The screen only flickers but remains blank on the right
   side."
6. "In Family → Insurance. When writing in the Employer, the dropdown of existing employers is not showing up."
7. "When creating a group note (select several procedures, right click, group note), the next page should be where I'm able to add the
   Auto Note and adjust procedures attached to the note."
8. "Right now the group note has two states, one is editable, and the other is un-editable. The group note should always be editable. The
   attached procedures to the group note can be selected if clicked only at "Group note bar" above the note, otherwise the note should
   always be editable, to prevent the note from jumping around when going in and out of the default view. The cursor doesn't land exactly
   where i want it to land, especially when scrolling down the note, and then clicking into it, it still jumps to a different line"
9. "For any group note, the procedures attached to it, should be immediately above the note."
10. "When scrolling though the procedure notes, it's lagging and shows triple text"

With them, two pictures from the office's error reports: Progress Notes scrolled while a group note is open, its lines drawn several times
over each other ("Chart error when scrolling"); and the treatment entry area with empty room right of the procedure buttons and the date
box's year cut ("12/14/202", "Chart unutilized space").

This design changes [FB-3](fb3-revisions.md) section 2 (a click opens the note; a new group note opens in its row) and section 3 (how far
the tooth chart grows); that document says so where it is superseded.

## 1. In short

| Part | What changes |
|---|---|
| FB-4a | Group notes: the note is always ready to type in (no second look to switch to), a click lands the cursor exactly there however the list is scrolled, and scrolling is smooth; the row's top line (the group note bar) selects the note and its procedures; each group note's procedures are listed right above it; a new group note opens the Group Note window (Auto Note, the procedures attached). |
| FB-4b | The tooth chart grows until the columns on its right reach the width their contents need, instead of only into the free strip at the window's edge; the treatment entry date shows its whole year. |
| FB-4c | Adding an image to a claim shows the images as pictures, grouped by folder; Setup chooses which image folders it shows. |
| FB-4d | Fixes: the Account module empty until the program restarts; a module chosen for the right side leaving the right side blank; Enhance flashing the image's unfiltered look; Edit Insurance Plan's employer suggestions not showing. |

## 2. FB-4a: group notes

**What happens today (the causes).** The Progress Notes list draws each note itself. A click in a group note lays a separate text box over
the note's lines; the box wraps the text a little differently from the list (the list's note area is a few pixels narrower), so lines move
when it appears and leaves, and the click's place is looked up in the box's lines, not the ones the user saw: after a scroll the two drift
further apart. While the box is open, every step of a scroll moves the box and cuts it to the visible rows; the box repaints slower than
the list scrolls, so its old lines stay on screen for a moment, drawn over each other (the "triple text"), and the scroll lags.

**2.1 One look, always ready to type.** An unsigned, unlocked group note the user may edit is drawn by the list exactly as the box shows it:
the same font, the same width and margins, so the same line breaks. A click anywhere in its lines puts the cursor at the character under the
mouse at once, with nothing moving: the box appears in exactly the place and shape of the drawn note (the user does not see a second state).
Leaving the note (a click elsewhere, Tab, another patient or module) saves it as today (Ctrl+Enter saves and Esc reverts, as today). A
signed or locked note, or one the user may not edit, keeps the list's ordinary look and a click on it only selects the row, with the reason
in its tooltip, as today.

**2.2 Scrolling.** While the list scrolls, the box is not moved step by step: it is hidden and the list draws the note with its unsaved text,
which looks the same; it is shown again with the cursor where it was when the scrolling stops (a quarter of a second without a scroll step).
No ghost lines, no lag from the box.

**2.3 The group note bar.** The group note's top line (date, "Group Note", provider, the columns) is its bar. A click on the bar selects the
group note and highlights its procedures above it; the right-click menu acts on that selection (Group Note, Sign Note..., Edit Procedure...).
A click in the note's lines never changes the selection: it types.

**2.4 The procedures above their note.** In Progress Notes, each group note's attached procedures are listed directly above it, in their
usual order, instead of where their date and status put them; the group note itself stays where its date puts it. A procedure the view
hides (by status or date) stays hidden. A procedure attached to more than one group note (a signed one and a new one beside it, FB-3g) is
listed above the newest. Other rows keep today's order.

**2.5 A new group note opens the Group Note window.** Group Note on the right-click menu (one procedure or several) makes the group note as
today and opens the Group Note window on it: the note with **Auto Note** and **Edit Auto Note**, the procedures attached with **Add** and
**Remove**, the provider, date and signature. OK keeps it; Cancel removes it, as the window always did. After the window the note is typed in
the list as in 2.1. This brings back Open Dental's step that FB-2a 3.6 replaced (owner, 2026-12-03); FB-2a and FB-3 say so.

## 3. FB-4b: the tooth chart

**Today.** Dragging the grip grows the tooth chart in proportion; the parts on its right (treatment entry and Progress Notes) slide right
and keep their width, so the chart can only grow into the free strip at the window's right edge, often a few percent.

**After.** The parts on the right keep their right edge and become narrower as the chart grows, down to the width their contents need:
treatment entry down to its widest row of buttons and lists (the room right of the procedure buttons is given up first), Progress Notes down
to 480 pixels at 100%. Below the chart, parts shrink to their minimum height as today. So the chart can grow until it is about as wide as
Progress Notes was, or as far as the screen allows. Double-clicking the grip still gives its usual size, and a module beside Chart still
holds it at its layout size (FB-3b).

**The date box.** Treatment entry's date box is widened so the whole date shows at 100% and 150% ("12/14/2026").

## 4. FB-4c: claim attachments as pictures

**Today.** Edit Claim's attachment **Add** opens a list of the patient's documents with their date, folder and description; X-rays rarely
have a description, so they cannot be told apart. Mounts (a full-mouth series, bitewings) are not listed.

**4.1 The window.** Add opens **Attach Images**: the patient's images as thumbnails (about 120 pixels at 100%), grouped under their folder
names, newest first in each folder, each with its date and its tooth numbers under it (the description when there are no tooth numbers).
Every picture is shown on its own, also one that sits in a mount; a mount is never attached whole (owner, 2026-12-16: "show indiviadual
pictures, not as mounts, I don't need to ever attached mounted images. Make sure they're dated and show tooth numbers under each
thumbnail."). Click to select, Ctrl or Shift for several, double-click or **Attach** to attach; a large preview of the selected picture on
the right. Paste, Snip and Import (today's buttons) stay.

**4.2 Which folders.** Setup > Definitions > Image Categories: each folder's edit window gets **Show when attaching images to a claim**.
With none checked, every folder shows (today's behaviour). The choice is kept in the program's own settings (forksetting
`ClaimAttachImageCats`, a list of the folders' numbers), not in Open Dental's definition row, so Open Dental's own uses of the folders
(the claim attachment folder letter "C" among them) do not change.

## 5. FB-4d: fixes

1. **Account empty until restart.** Reproduced in the real program on a scratch database (the program checks in `WindowChecksTests`):
   switching modules, a module shown on the right and put back, a module in its own window put back. The fix follows what that shows; it is
   recorded in the port note.
2. **The right side blank.** The module chosen for the right side is moved into the right side and shown; the same checks find why it stays
   blank (a module moved into the right side while still hidden from an earlier module, or laid out before it has its size).
3. **Enhance.** While a slider moves, the preview applies only brightness and contrast and adds gamma, sharpening and smoothing a moment
   later, so the image flashes its unfiltered look on every change. The preview keeps every setting at every step, so the image never shows
   the unfiltered look; a preview slower than a slider step is paced, and the last one runs when the slider rests. (As built: the first
   design also worked the filters on the shown size while the slider moved; pacing was enough, [port note FB-4](../port-notes/FB-4.md).)
4. **The employer suggestions.** Edit Insurance Plan's employer list is checked in the real window with fictional employers; the fix
   follows what the check shows.

## 6. Where it lives

Group notes: `ControlChart.NoteInRow.cs` and `GridOld` (the note drawn as the box draws it; the order of rows in
`ChartModules`, tested without a window). The tooth chart: `ToothChartResize` (tested without a window) and
`ControlChart.ToothChartSize.cs`. Attachments: the window Add opened, `FormImageSelectClaimAttach`, rebuilt as Attach Images with an
owner-drawn `UI.ThumbnailPicker`, and its rules in OpenPmsDentalBusiness (`ClaimAttachPictures`: which pictures, the folders, the order;
`ClaimAttachImageCats`: the setting); the image category edit window; the setting in `forksetting`, which needs no fork migration step (no
row means every folder). Enhance: `FormImageEnhance` and
`ControlImageDisplay`. Claims and images are database areas, so nothing here goes through the OpenPMS API (owner, 2026-12-10).

## 7. Gallery and tests

A gallery at 100% and 150%, before and after: Progress Notes with a group note's procedures above it and its bar selected; the Group Note
window after Group Note; the tooth chart at its largest; Attach Images and the image category's new box. Tests: the rows' order, the tooth
chart's limits, the folders shown, the setting's step; the four fixes in the program checks.

## 8. FB-4e: the staff's follow-up

The report (owner, 2026-12-19, after 0.5, quoted exactly): "The tooth chart still does not expand, is still the same size as before. Also
"Default view" in the chart got smaller, it now has a horizontal scrolling bar. When right clicking on the "group note" I can't get back to
the window that show me what procedures are attached to this group note, and no way to add another auto note to existing group note. Error
when entering tx plan, crashes." With it, the office's error report of the Treatment Plan crash and a picture of the error window with its
message cut at the top. Each was reproduced in the real program on the synthetic dump (`WindowChecksTests` group `FB5`) before the fix.

1. **The tooth chart does not grow.** Patient Info, under the chart, is anchored only at its top and ends a few pixels above the module's
   bottom, so section 3's rule (a part that reaches the bottom gives up height) never counted it, and the chart stopped at 1.075 times its
   usual size (410 to 441 pixels wide on a full-screen 1920 by 1080 screen). The lowest part under the chart now gives up height down to its
   least height whether or not it is anchored at the bottom (`ToothChartResize.SetLowestBelowGivesHeight`).
2. **Progress Notes narrower, with a sideways bar.** Section 3 took the chart's growth from Progress Notes' width even while the module had
   room at its right edge, so Progress Notes became narrower than its columns. The room at the right edge is used first; Progress Notes then
   gets narrower only down to the width its columns need (never a sideways bar) or treatment entry's least width, whichever is wider. The
   chart stops growing there.
3. **The Group Note window and Auto Note from a group note.** Once a group note is open for typing, a right-click reaches the note's own text
   menu (Insert Date, Insert Quick Paste Note, Cut, Copy, Paste), which has neither. That menu gets **Insert Auto Note...** (the auto note goes
   in at the cursor) and **Open Group Note...** (saves the note, then opens the Group Note window with its procedures and Auto Note). On the
   row's menu, the first item says **Open Group Note...** for a group note (it said Edit Procedure..., which did open that window).
4. **Treatment Plan crashes.** Opening Treatment Plan shows the estimates worked out without saving them; since the claims move, through the
   OpenPMS API (`previewClaimEstimates`). The program copied its "none" keys, 0, into the request's key fields; the API takes a key or
   nothing and refused the whole request, and the refusal reached the program's last-resort handler, which ends the program. Keys of 0 are
   now left out (`ClaimEstimatesRouted.CopyByName`). A preview the API refuses or does not answer shows the estimates last saved, with one
   message saying so in the API's words, and is logged by IDs only.
5. **No API failure closes the program.** Any request to the OpenPMS API that fails and is not handled where it was made (an
   `ApiException`, or the claims area's failure wrapping one) now shows the API's words and its field names, says the program keeps
   running and what was being done was not finished, writes the crash report, and leaves the program running. A failure at the API's
   boundary leaves nothing on this computer half done, and ending the program would lose the user's other open work. Every other unhandled
   exception still ends the program, as before (FB-1).
6. **The error window cut its message.** Its message box had a fixed height, centred, so a four-line message (with the crash report's path)
   lost its top line. The box now grows to fit the message, the window with it.

Pictures at 100% and 150%, before (0.5's code) and after: the tooth chart at its largest, the row menu of a group note, the open note's menu
(G-FB4E, `tests/UiRefreshTests/FB4eGallery.cs`, `OPMS_FB4E_GALLERY`). The error window is WPF and cannot be drawn without a screen here;
its check measures the message box against the text. Tests: `ToothChartResizeTests` (the room at the right edge first, the lowest part
giving up height), `ApiFailureKeepsRunningTests`, `ClaimEstimatesApiTests` (keys left out; a refusal shows the saved rows), and the program
checks `FB5T`, `FB5G`, `FB5C`.

## 9. FB-4f: a print crash and the drag

The report (owner, 2026-12-19, quoted exactly): "I was clicking around the chart, and openpms crashed. Also, when draggin the tooth chart to
be bigger or smaller, it lags, why?" With it, a picture of the error window: `System.ArgumentException: Parameter is not valid` in
`Metafile..ctor`, under `PreviewPrintController.OnStartPage`, from Chart's **Print Progress Notes** (`ControlChart.Tool_Print_Click`).

1. **Print Progress Notes closed the program.** Before its preview, Chart counts the pages by drawing them once through a preview of the
   default printer. Each page of a preview is drawn on a picture Windows makes from the printer's device; a printer that is installed and
   passes the program's printer check can still refuse it (offline, unreachable, removed, or a driver that gives no page), and GDI+ then
   throws. Nothing caught it, so the last-resort handler ended the program. The code is Open Dental's; every print preview of the program
   draws its pages the same way.
   - **Chart's page count** catches the refusal, says which printer refused and what to do (turn it on, check it can be reached, or choose
     another printer), logs it with the exception's type and message only, and opens no preview.
   - **Any other print or preview** whose printer refuses a page, unhandled where it was made, is handled as FB-4e handles the OpenPMS
     API's failures: the crash report is written, a message says the printer could not print or preview it and that the program keeps
     running, and the program is not closed. It counts as a printer's failure when the exception is one the printer or GDI+ gives
     (`ArgumentException`, `ExternalException` and its `Win32Exception`, `InvalidPrinterException`), thrown inside .NET's drawing code
     (`System.Drawing`, or GDI+'s interop) while a document was printing (a frame of `System.Drawing.Printing` on the stack). A fault of the
     program's own page drawing (a `NullReferenceException`, say) still ends the program, as every other exception does.
   - The owner's choice offered counting the pages without the printer. It is not done: the preview draws its pages through the same printer
     device, so a printer that refuses the count refuses the preview too, and a count made on another device could disagree with the pages
     printed.
2. **The drag lags.** Each step of the drag (any change of a fifth of a percent) laid out the whole module: the tooth chart drawn at its new
   size, Progress Notes at a new width (each note wrapped again), treatment entry, Patient Info and the date slider. When one layout takes
   longer than the mouse's steps, the steps queue and the chart trails the pointer. The owner chose (2026-12-19) "Outline, then lay out":
   while the grip is dragged, a frame in the theme's accent colour (2 pixels at 100%, scaled) shows the chart's new size, and the grip moves
   with its corner; the module is laid out once, when the grip is let go (or the drag ends otherwise, for example another window takes the
   mouse). The size's limits are the same; a click without a move changes nothing; a double-click still gives the usual size.

Tests: `ApiFailureKeepsRunningTests` (a printer's failure keeps the program running; a fault of the page drawing still ends it);
`ToothChartResizeTests` unchanged (the limits); the program check `FB5T` (the drag shows the frame and lays out only at the end). Gallery
G-FB4F: the tooth chart while its grip is dragged, before (laid out live) and after (the frame), at 100% and 150%.

## 10. FB-4g: the Chart flickers

The report (owner, 2026-12-19, quoted exactly): "Whenever I add treatmetn via the quick buttons or procedure buttons or single click, the
chart flickers. Find out why, nad make everything smooth, no flickering of the chart when going between pages, or selecting checkmarks or
clicking buttons."

**Measured first** (`WindowChecksTests` `FB6F`, the real program on the synthetic dump, the tooth chart enlarged to 1.6 times as staff keep
it): one procedure button (a periodic exam) took 208 ms, in which the module was laid out 57 times and the tooth chart took four sizes, 656 by
491, 410 by 491, 410 by 307 and 656 by 491 again; treatment entry was resized 18 times and hidden or shown 13 times, Patient Info resized 5
times and moved 4, and parts of the module were painted while they stood at those passing sizes. Why: a procedure button, like most actions
in Chart, ends with a full refresh of the module (`ModuleSelected`: the data, every list, the toolbar, then `LayoutControls`), and
`LayoutControls` first puts every part back where the sheet layout has it, the tooth chart at its usual size, before FB-3b's size grows it
again. Each of those steps is shown as it happens.

**The fix.** While the module is refreshed or laid out, it does not draw: the module's window is told to stop drawing (Windows'
`WM_SETREDRAW`), and when the refresh and the layout are done it draws once, with everything at its final place and size. Nested calls (a
refresh that lays out) draw once at the end of the outermost. A module that is not shown is not paused. Nothing else changes: the same data,
the same layout, the same sizes, only the passing states are not drawn. The same applies to filling Progress Notes (its checkboxes, its
pages, a search).

Check: `FB6F` measures each action the owner named (a procedure button, a Progress Notes checkbox off and on, a treatment entry tab and
back) and expects no part of the module to be painted while the action is running, and the tooth chart at its size after it. Gallery: none,
nothing looks different once drawn; the check's pictures show the Chart after each action.

## 11. FB-4h: what is not valid

The report (owner, 2026-12-19, quoted exactly): "In the Claim Edit window, when it says "The request is not valid", it need to provide more
information about what's not valid."

When the OpenPMS API refuses a request as not valid (`validation_failed`), its answer lists each field it refused and why (API-2's
`Problem.errors`). The program kept that list on the refusal (`ApiException.FieldErrors`) but showed only the title in every claims window
(`ClaimsAreaRouted.GetUserText`); only the last-resort handler (FB-4e) added the fields. The log line had neither, so support could not see
them either.

- **The message** of every claims window (Edit Claim and the others that show `GetUserText`) ends with "What was not valid:" and one line
  per field: the field in words and the API's reason, for example "Procedure 1 > Procedure > Appointment number: a key, or null" for `Procedures[0].Procedure.AptNum`. A field path's row
  index is counted from 1 and its parts are joined with ">"; a part that ends in `Num` reads as "... number", a name in capitals is split
  into words (`DateService`: "Date service"). The first five fields, then how many more. The FB-4e handler uses the same lines.
- **The log line** (`ApiException.ToLogLine`) adds the refused fields' names (never their reasons, which the API writes and could quote a
  value): `fields=Procedures[0].Procedure.AptNum,...`, the first ten, each with the API's code when it gave one
  (`Claim.ClinicNum:invalid_key`, asked for by the OpenPMS API's session).
- This shows what the API found; the request the program sent is fixed where a refusal shows it was the program's mistake, as FB-4e did for
  Treatment Plan.

Tests: `OpenPmsApiTests` `ClaimsCreateApiTests` (a refusal with field errors: the lines in words, the count past five, the log's field
names without reasons); `FB2Tests` `ApiFailureKeepsRunningTests` (the handler's message, as before).

## 12. FB-4i: the frame and the tabs

The report (owner, 2026-12-20, quoted exactly): "in the cahrt module, when increasing the tooth chart, the blue line that shows how big the
tooth chart will be is not smooth, it lags and many lines appear at once. Also when switching between tabs on the top where Movemen, Draw,
Enter treatment is, the chart compoents are all out of whack." With it, a picture of the Chart after the Movements tab: the tooth chart at
the user's size, Patient Info and Progress Notes at their places for its usual size, over the chart.

1. **The frame lags.** FB-4f's frame was four thin panels inside the module, moved at each step of the mouse, with the grip. The tooth
   chart is drawn by DirectX: each move uncovered a strip of the chart, which the chart drew again (the whole chart, to show that strip),
   four or five times a step. The steps outran it, and the edges' old places stayed on the chart until it caught up: many lines at once.
   - **Now** the frame is a window of its own over the module (borderless, owned by the program's window, shaped to its four edges and a
     grip at its lower right corner, so the chart shows through its middle; it takes no focus and no mouse). Windows composes it over the
     program, so moving it makes nothing of the module draw. The module's own grip stays where it was until the grip is let go; the frame's
     corner shows the grip meanwhile. The same colour, width and limits; a click without a move, a double-click and the end of the drag are
     as in section 9.
2. **The tabs put the parts out of place.** A click on a treatment entry tab (Enter Treatment, Missing/Primary, Movements and the others)
   ran Open Dental's partial refresh of the sheet layout, which collapses or expands treatment entry and moves the lists under it. That
   refresh puts those lists (Progress Notes, Patient Info) back where the sheet has them for the tooth chart's usual size, and the user's
   tooth chart size (FB-3b) was not applied after it. The chart stayed large; the lists came back over it.
   - **Now** a tab click lays the module out whole, as every other layout does: the sheet layout, then the user's tooth chart size and its
     neighbours. Treatment entry keeps the state the click gave it: collapsed when its open tab was clicked again, the lists under it
     following it up, as in Open Dental; expanded, the sheet's height.

Check: `FB5T` (while the grip is dragged nothing of the module moves, is resized or is asked to draw, and the tooth chart is not drawn
again; the frame is at the new size); `FB6F` (with the tooth chart at 1.6 times: a click on Movements, Draw and Enter Treatment leaves every
part of the module where it was; Enter Treatment clicked again collapses treatment entry with the chart at its size; once more, every part
is back). Gallery: none; nothing is drawn differently from the approved FB-4f frame and Chart, only without the passing states.

## 13. FB-4j: a printer Windows cannot draw for

The report (owner, 2026-12-20, quoted exactly): "Printer error still exists, fix it". With it, the crash window of an ERA's preview (Edit
Claim, View ERA): `System.DivideByZeroException` in `PageSettings.get_HardMarginX`, under `PrinterL.MakeMarginsFitWithinHardMargins` and
`PrinterL.PreviewClassic`, from `EtransL.PrintPreview835`.

**Why.** The printer passes the program's printer check, which reads its printable area through Windows' information context with the
printer's own settings, before the printout sets its paper size and orientation. Printing, and .NET's `HardMarginX`, make the printer's
device with the printout's settings; when Windows does not make it, .NET divides by its resolution, 0. FB-4f's crash (the preview's page
picture refused) is the same printer state seen one step later. The office's printer is not known here; a driver that refuses a custom
paper size (the printouts that ask for one ask for 8.5 by 11 inches as "default") and a device Windows cannot open give it alike.

**The fix.** Before every preview (`PrinterL`'s two previews, and Chart's page count for Print Progress Notes) the program checks that
Windows can draw pages for the chosen printer with the printout's settings: the device and the information context are made, each has a
resolution, and a page picture is made, as the preview does. When it cannot:

1. the same printer with its own paper of the same size, when the printout asked for a custom size (the printer keeps printing);
2. otherwise Windows' default printer, then each other installed printer, the first that can; the page settings are kept and the preview's
   title adds "previewed with" the printer used and that the chosen one "could not be used". Print in the preview opens Print Options, where
   the printer is chosen, as before;
3. when none can, a message names the printer, what failed and what to check (Microsoft Print to PDF draws on any computer), and no preview.

Each step is logged without the printout's content. The hard margins are read from the device that was checked. Print Preview shows its window first and asks beside it
([SPEED](../port-notes/SPEED.md#print-preview-shows-first-built)).
A `DivideByZeroException` thrown in .NET's printing code also counts as a printer's failure for the last-resort handler (FB-4f), so a
printout outside the previews keeps the program running with FB-4f's message. A division by zero in the program's own page drawing still
ends it.

Tests: `FB2Tests` `ApiFailureKeepsRunningTests`: a printer that is not installed cannot draw pages and says why, and the preview takes an
installed printer that can, keeping the paper size and orientation; a division by zero in the page drawing is not a printer's failure. The
staff's printer division itself needs a printer whose device Windows cannot make, which a computer with working printers does not have.
Gallery: none; nothing is drawn differently.

## 14. FB-4k: a note across the whole row

The report (owner, 2026-12-21, quoted exactly): "Procedure notes, tex wrapping around 70% of the length of the available window. The column
called "Amount" is roughly where the words start to form a new line. fix it". With it, a picture of a long group note in Progress Notes,
open, its lines ending under Amount and the rest of the row empty.

**Why.** Open Dental lays a row's note from Progress Notes' third column (Surf) to its eighth (Amount in the default columns), whatever
columns follow; the group note's box (FB-4a) wraps at the same width, so the drawn note and the open one agree. The columns after Amount
(Proc Code, User, Signed in the default view) stayed empty beside every note.

**Now** the note runs from the third column to the last one, in the Chart's list and on its printout, and on Edit Appointment's printout of
the visit's procedures (the same rule there). The box of an open group note wraps at that width too, so opening a note still changes
nothing on screen. With fewer than three columns the note keeps spanning them all. When the columns are wider than the list, the note runs
to the last column as the cells do, and the open box is cut at the list's edge as before (FB-4a).

Check: G-FB4's `Gallery_FB4_At100And150` checks the span (third column to the last, the note's width their sum) at 100% and 150%, and that
the group note open and closed still match pixel for pixel. Gallery G-FB4K: the group note closed and open, before and after, at 100% and
150%.
