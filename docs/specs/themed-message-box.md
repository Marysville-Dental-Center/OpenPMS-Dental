# Every message box in the program's theme (THEMED-MSGBOX)

A design added to the UI refresh ([ui-refresh-plan.md](ui-refresh-plan.md)) after the owner's review of a gallery on 2026-12-16. The owner
wrote "Retry window not consistent with the theme" (Claims to Send's Retry question, Windows' own message box). Asked to choose a scope, the
owner chose "Every message box (Recommended)": one themed window behind the program's shared entry points, with the theme's fonts, colours
and icons, Yes/No/OK/Cancel and a default button, so every question and notice matches the program. This supersedes the UI plan's "Message
boxes stay the Windows message box" (section 1, "Decided by default", and section 3.6, "Dialogs"). The decision is recorded in
[owner-questions.md](../decisions/owner-questions.md). Status: built ([port note THEMED-MSGBOX](../port-notes/THEMED-MSGBOX.md)).

## Contents

1. [How message boxes are shown today](#1-how-message-boxes-are-shown-today)
2. [The window](#2-the-window)
3. [Behaviour parity](#3-behaviour-parity)
4. [How each way reaches the window](#4-how-each-way-reaches-the-window)
5. [What stays Windows'](#5-what-stays-windows)
6. [Tests and checks](#6-tests-and-checks)
7. [The gallery](#7-the-gallery)
8. [Risks](#8-risks)
9. [The owner's answers](#9-the-owners-answers)
10. [Slices](#10-slices)

## 1. How message boxes are shown today

Counted on main at `dfaaa7cbe` with a script that resolves each call by its file's namespace and `using` directives (comment lines and
`/* */` blocks left out). The UI plan's 5,201 `MsgBox.Show` and 2,280 `MessageBox.Show` counted every line, comments and tests included.

### 1.1 The shared entry points

| Entry point | What it calls | Live calls |
|---|---|---|
| `MsgBox.Show` (`WpfControlsOD/UI/Dialogs/MsgBox.cs`, namespace `OpenPmsDental`; the translated and untranslated overloads, `MsgBoxButtons` OKCancel and YesNo, returning `bool`) | **WPF's** `System.Windows.MessageBox` (the file imports only `System.Windows`), with no owner: WPF takes the calling thread's active window. No progress window path. | 4,336: OpenPmsDental 3,555, WpfControlsOD 720, CentralManager 33, ImagingCapture 28 |
| `MessageBox.Show` in the program's `OpenPmsDental` namespace | `OpenPmsDental.MessageBox` (`OpenPmsDental/UI/MessageBox.cs`), an empty class that extends `CodeBase.ODMessageBox` (`CodeBase/Controls/MessageBox.cs`) to hide Windows Forms' `MessageBox` in the namespace | 1,404 |
| `ODMessageBox.Show` (8 overloads: text, caption, owner, `MessageBoxButtons`, `MessageBoxIcon`; no default button) | Throws in unit tests (`ODBuild.IsUnitTest`). When a CodeBase progress window is up and no other window of the program has focus (`ODProgress.FormProgressActive`, `Form.ActiveForm`), invokes onto the progress window's thread and calls `FormProgressBase.MsgBoxShow` there; otherwise Windows Forms' `MessageBox.Show` | (the 1,404 above) |
| `FormProgressBase.MsgBoxShow` (`CodeBase/Progress/FormProgressBase.cs`, 3 overloads) | Windows Forms' `MessageBox.Show(this,...)`: the progress window is the owner, so the box is above it | called only by `ODMessageBox` |

### 1.2 Calls that bypass the shared entry points

**Fully qualified `System.Windows.Forms.MessageBox.Show`, outside `ODMessageBox`** (17; none of `System.Windows.MessageBox.Show`):

| File | Calls | Why |
|---|---|---|
| `OpenPmsDental/Forms/FormClaimsHeld.cs` | 1 | Claims to Send's Retry question: Windows' box for its default button (No when the payer may already have the claim) |
| `OpenPmsDental/Forms/FormCreditRecurringCharges.cs` | 1 | a charge in doubt: Yes/No/Cancel, Cancel the default |
| `OpenPmsDental/Forms/FormFamilyBalancer.cs` | 1 | stop the API's run: Yes/No/Cancel, No the default |
| `OpenPmsDental/Forms/FormUpdateSetup.cs` | 2 | replace the release key, sign the release: default buttons |
| `OpenPmsDental/Logic/PrefL.cs` | 2 | replace the published release, publish without a signature: No the default |
| `OpenPmsDental/Forms/FormProvEdit.ReleaseDefaults.cs`, `FormReportsMore.cs`, `ReportingForRdl/.../Report1_GuarantorAllocation.cs` | 3 | plain notices |
| `OpenPmsDentalBusiness/Data Interface/Appointments.cs`, `Db Multi Table/DashboardQueries.cs` | 6 | debug builds only (`ODBuild.IsDebug()`, a debug flag) |
| `OpenPmsDentalBusiness/WebBridges/Microsoft365/Microsoft365Session.cs` | 1 | the Microsoft 365 device code sign-in notice |

Seven of them exist only for a default button, which `ODMessageBox` does not offer.

**Unqualified `MessageBox.Show` outside the program's namespace**, which resolves to Windows Forms' or WPF's class by the file's `using`
directives:

| Project | Windows Forms | WPF | Namespaces | Process |
|---|---|---|---|---|
| WpfControlsOD | 186 | 58 | `OpenPmsDental` 55 (1 + 54), `OpenPmsDental.Bridges` 185, `WpfControls` 1, `WpfControls.UI` 3 | the program |
| OpenPmsDentalBusiness | 43 | 1 | `OpenPmsDentalBusiness.Eclaims` 37 + the WPF one, `OpenPmsDentalBusiness` 2, `OpenPmsDentalBusiness.UI` 4 | the program; also the services, which never reach a UI path |
| OpenPmsDentalBusiness, namespace `OpenPmsDental.UI` | 11 | | 4 files of the business library in the program's UI namespace | the program |
| CodeBase | 10 | | `CodeBase` 8 (ODWebView2, FormProgressStatus, LoggerOld, MiscUtils, MsgBoxCopyPaste), `CodeBase.Controls` 2 | the program and every exe |
| OpenPmsDentalGraph | 21 | | `OpenPmsDentalGraph` | the program |
| ODR | 9 | | `ODR` | the program |
| CentralManager | 24 | | `CentralManager` (its 1 call in `OpenPmsDental` already reaches `OpenPmsDental.MessageBox`) | its own exe (not shipped) |
| ServiceManager | 22 | | `ServiceManager` | its own exe, shipped |
| OpenPmsDentalDbSettings | 17 | | `OpenPmsDentalDbSettings` | its own exe, shipped (run by Setup too) |
| OpenPmsDentalUpdater | 2 | | | its own exe, shipped (the updater service's interactive start) |
| UpdateFileCopier | 1 | | | its own exe, shipped; references nothing |
| RdlDesign / RdlViewer | 95 / 4 | | | the report designer exe / the report viewer library in the program; neither references CodeBase |
| MySQLManager, DatabaseIntegrityCheck, xCrudGenerator, DocumentationBuilder, PluginExample | 17, 13, 8, 5, 1 | | | developer tools and the plug-in example, not shipped |

Tests: `ClaimDeliveryGallery`, `ClaimRetryGallery` (through it) and `ImgDispGallery` show Windows' box on purpose to draw it; a few tests
read source text that contains `MessageBox.Show(` or `MsgBox.Show(` (section 6.2). No call uses `TaskDialog`, a help button or a
`MessageBoxOptions` value in the program (one `MessageBoxOptions` in DatabaseIntegrityCheck).

**Kinds in use.** Buttons: OKCancel 131, YesNo 103, YesNoCancel 29, OK 21, RetryCancel 1 (Windows Forms names; most `MsgBox.Show` calls
are OK, OKCancel or YesNo through `MsgBoxButtons`); WPF `MessageBoxButton` OKCancel 4, YesNo 3. Icons: Warning 17, Exclamation 8, Error
6, Question 5, Information 3. Default buttons: 11 (Button2 6, Button3 2, Button1 3), all in the qualified calls above plus RdlDesign,
DatabaseIntegrityCheck and the updater.

**Not message boxes, already themed:** `MsgBoxCopyPaste` (CodeBase, a plain window with `UiPlainWindow.Attach`) and its program subclass,
`FrmMsgBoxCopyPaste` (WPF), the voice message box (`OpenPmsDental/UI/Voice/VoiceMsgBox.cs`, a FormODBase), input boxes and progress
windows.

### 1.3 Who can reach `UiTheme`

`UiTheme`, `UiPlainWindow` and `UiIcons` are in CodeBase (`CodeBase/UI/`). Every project that shows a message box references CodeBase
except UpdateFileCopier, RdlDesign, RdlViewer (and RdlEngine), OpenPmsDentalHelper32 and OpenPmsDentalReleaseSigner (no message box in the
last two). So the window lives in CodeBase, as a plain window (UI-PLAIN: not a FormODBase, which is in the program and out of the libraries'
reach).

## 2. The window

`CodeBase.UiMessageBox` (the entry, static, no state) and the window it shows, `FormUiMessageBox` (a Windows Forms `Form`, built in code,
no designer), with the layout and every rule below in a logic class, `UiMessageBoxLayout`, that a test runs without a window. New files:
`#nullable enable`, the AGPL header.

**Look.** A plain window (`UiPlainWindow.Attach`): the window background token (`Surface`), the program's title bar and frame
(`UiPlainFrame`, the caption in the title band; an empty caption leaves the band empty, as Windows leaves its title empty), the stock
buttons in the shared look (`UiLooks`: `SurfaceRaised` with a `Stroke` outline, the default button filled `Accent` with `TextOnAccent`,
the focus ring). The text in `UiTheme.FontBody` and `Text`. No sizing grip, no minimize or maximize box; the close box as section 3 says.
Fonts and colours only from tokens (`colour_literals.py`).

**Layout** (96 dpi pixels, `UiGrid`): content `SPACE_12` from the window's edges; the icon 32 px square at the top left, the text
`SPACE_12` after it, its first line centred on the icon when the text is one line; the buttons on one row at the bottom right, `UiGrid.PAD`
from the bottom and right edges, `UiGrid.DIALOG_GAP` apart, each 75 x 24 px (the program's dialog buttons) or wider for its text
(`PADDING_BUTTON_TEXT` each side); a `SECTION_GAP` between the text and the buttons. The window is as wide as the text, the icon and the
padding need, at least as wide as the button row, at most as below.

**Buttons and their order** (Windows' order; Button1 to Button3 count from the left):

| Windows Forms `MessageBoxButtons` | WPF `MessageBoxButton` | Buttons |
|---|---|---|
| OK | OK | OK |
| OKCancel | OKCancel | OK, Cancel |
| AbortRetryIgnore | | &Abort, &Retry, &Ignore |
| YesNoCancel | YesNoCancel | &Yes, &No, Cancel |
| YesNo | YesNo | &Yes, &No |
| RetryCancel | | &Retry, Cancel |
| CancelTryContinue | | Cancel, &Try Again, &Continue |

The texts and access keys are Windows' English ones (the owner's answer 1, section 9). The access key works with or without Alt, as in Windows' box.

**Icons** (Fluent, Filled style, from the approved Fluent download of `icons/README.md`; four new `UiGlyph` manifest rows with their SVGs
and SHA-256 lines, no new download):

| Windows Forms `MessageBoxIcon` | WPF `MessageBoxImage` | Fluent | Token |
|---|---|---|---|
| None | None | no icon; the text starts at the left padding | |
| Information, Asterisk | Information, Asterisk | `info` | `Accent` |
| Question | Question | `question_circle` | `Accent` |
| Warning, Exclamation | Warning, Exclamation | `warning` | `Warning` |
| Error, Hand, Stop | Error, Hand, Stop | `dismiss_circle` (Windows' error icon is a circle with a cross) | `Danger` |

The icon is drawn by `UiIcons` in a 32 px box scaled with the dpi, from the nearest design scaled to the box (Fluent has 32 and 48 px
designs of all four; the manifest rows take the 24, 32 and 48 px Filled designs). The box plays the sound Windows' box plays when it opens
(`MessageBeep` with the icon's type: Asterisk, Question, Exclamation, Hand; without an icon `MB_OK`, the default sound).

**The default button.** Button1 unless the call names another (Windows Forms `MessageBoxDefaultButton`, WPF `defaultResult`); a number
past the last button means Button1, as Windows. The default button has the focus when the window opens and is the window's `AcceptButton`
(so it is filled `Accent`). Tab and the arrow keys move between the buttons; Enter presses the focused button, Space too.

**Escape and the close box**, as Windows: with a Cancel button, Esc and the close box answer Cancel; on an OK-only box they answer OK; on
Yes/No and Abort/Retry/Ignore the close box is off and Esc does nothing (Alt+F4 as well). (The brief said "Cancel or No"; Windows never
answers No for Esc, so parity is the rule here.)

**Ctrl+C** (and Ctrl+Insert) puts the box on the clipboard in Windows' format:

```
---------------------------
<caption>
---------------------------
<text>
---------------------------
Yes   No   
---------------------------
```

**Long text.** Lines break at words (a word longer than the line breaks anywhere) and at the text's own line breaks; tabs as Windows draws
them. The text is at most 560 px wide (96 dpi) or 60% of the monitor's working area if that is less. A text taller than 60% of the
working area shows in a read-only, scrolling, selectable text field of that height (the program's input look, `UiInputFrame`; no caret
shown), so the buttons are always on screen; Windows' box grows past the screen and cuts its buttons instead.

**Position, owner and the taskbar.** Centred on the owner's monitor's working area, as Windows' box and the program's windows
(`CenterScreen`); with no owner, on the monitor of the calling thread's active window, else the primary. The owner is the window the call
names, else the calling thread's active window (`GetActiveWindow`, what Windows Forms and WPF pass when the call names none). With an owner
the box has no taskbar button; without one it has its own, as Windows'. On the progress window path the progress window (top-most) is the
owner, so the box is above it, as today.

**Dpi.** The program is PerMonitorV2: the box lays itself out from its monitor's dpi when it opens and again on a dpi change
(`DpiChanged`), as the plain windows do; the program's own zoom (ComputerPrefs' Zoom) does not apply (the owner's answer 2, section 9).

**Screen readers.** The window's accessible role is Dialog, its name the caption, its description the text; the text's control has the
role StaticText and the text as its name; the icon is a Graphic named Information, Question, Warning or Error; the buttons are push
buttons with their text, so Narrator reads the caption and the text when the box opens, as it does for Windows' box.

**A standalone window** (the Native UI rule): an ordinary modal window with the program's title bar; it can be moved; it never shows
inside another window.

**Return values** exactly as Windows': Windows Forms `DialogResult` OK, Cancel, Abort, Retry, Ignore, Yes, No, TryAgain, Continue; WPF
`MessageBoxResult` OK, Cancel, Yes, No. `MsgBox.Show` keeps returning `true` for OK or Yes.

## 3. Behaviour parity

- **Results** as section 2.
- **Modality.** The box is modal (`ShowDialog`) and the call returns only when it is answered. The windows of the calling thread wait
  while it is up, as for the program's own dialogs (the owner's answer 3); Windows' box disables only its owner.
- **The calling thread.** On a thread with a message loop or without one (before `Application.Run`, in `Main`, in `Program.cs` error
  paths), the box runs its own modal loop, as Windows' box. On a thread that is not STA (a worker thread), the box runs on a new STA thread
  that the caller waits for (the clipboard and the text field need STA); like Windows' box from such a thread it then has no owner unless
  the call names one, and gets a taskbar button. The progress window path is kept as it is: the call is invoked onto the progress window's
  thread.
- **Not interactive** (a Windows service, `Environment.UserInteractive` false): the call goes to Windows' box exactly as today (Windows
  Forms' box throws `InvalidOperationException` there). The services never take a UI path; this keeps whatever they did unchanged.
- **Unit tests:** `ODMessageBox` keeps throwing under `ODBuild.IsUnitTest`.
- **A failure to make the window** (the theme's fonts, a handle, a resource) is logged with the exception and the call goes to Windows' box
  with the same arguments, so a question is never lost.
- **Speed.** The first box of a run loads its window type; a later one is a plain window with a few controls. The build measures the time
  to open against Windows' box and records it in the port note.

## 4. How each way reaches the window

No call site is rewritten where a namespace can route it: Open Dental's own design (the comment in `ODMessageBox`) is a class named
`MessageBox` in each namespace that hides Windows' one.

| Way | Change |
|---|---|
| `UiMessageBox` | new: `Show` overloads with the Windows Forms types (owner, text, caption, buttons, icon, default button) and with the WPF types (owner handle, text, caption, `MessageBoxButton`, `MessageBoxImage`, `MessageBoxResult` default) |
| `ODMessageBox` | its fallback calls `UiMessageBox` instead of Windows Forms' box; new overloads with `MessageBoxDefaultButton`, and the WPF-typed ones (so WPF-typed calls in the namespaces below compile and return `MessageBoxResult`); the progress path unchanged |
| `FormProgressBase.MsgBoxShow` | calls `UiMessageBox` with itself as owner; a default-button overload |
| `MsgBox` (WpfControlsOD) | calls `UiMessageBox` (same owner rule as WPF's box: the active window); its signatures unchanged |
| `OpenPmsDental.MessageBox` | moves from `OpenPmsDental/UI/MessageBox.cs` to `WpfControlsOD/UI/Dialogs/MessageBox.cs`, same name and namespace, so WpfControlsOD's 240 calls in `OpenPmsDental` and `OpenPmsDental.Bridges` reach `ODMessageBox` too (the program references WpfControlsOD, so its 1,404 calls resolve as before) |
| `internal class MessageBox : ODMessageBox` | one each in the namespaces `WpfControls`, `CodeBase`, `OpenPmsDentalBusiness`, `OpenPmsDentalGraph`, `ODR`, `CentralManager`, `ServiceManager`, `OpenPmsDentalDbSettings` and the updater's namespace. Internal, so no other assembly sees it (their `InternalsVisibleTo` name only test assemblies) and no file elsewhere gets an ambiguous `MessageBox` |
| Business's `OpenPmsDental.UI` files (4 files, 11 calls) | `MessageBox.Show(` becomes `ODMessageBox.Show(` (a class in that namespace inside Business would clash with the program's) |
| the 10 qualified calls in the program, Business's Microsoft 365 notice | `System.Windows.Forms.MessageBox.Show(` becomes `MessageBox.Show(`; Claims to Send's Retry uses the default-button overload, its warning icon and No as the default when the payer may already have the claim; the comment "Windows' own box" goes |
| Business's 6 debug-only calls | the same, for one rule without exceptions |
| `UiMessageBox`'s own Windows calls | stay: they are the fallback of section 3 (`ODMessageBox` now calls `UiMessageBox`) |

A guard test (section 6.1) keeps it so: a new direct call to Windows' box in a themed project fails the build's tests.

## 5. What stays Windows'

- **Windows' common dialogs:** open, save, folder, print, page setup, colour and font (ui-refresh-plan.md section 1).
- **Other processes:** Setup's and the uninstaller's messages (Inno Setup), UAC and Windows' credential prompts, vendor programs the
  bridges start, a vendor library's own dialogs.
- **Exes and libraries without CodeBase:** UpdateFileCopier (it runs while the program's files are being replaced and loads nothing from
  that folder), RdlDesign and RdlViewer (the report designer and viewer, which reference no CodeBase).
- **Developer tools, not shipped:** MySQLManager, DatabaseIntegrityCheck, xCrudGenerator, DocumentationBuilder, the plug-in example,
  UnitTests' harness windows.
- **The fallback paths of section 3** (not interactive, a failure to make the window) and the galleries' before pictures.

## 6. Tests and checks

### 6.1 New tests (UiRefreshTests; no database, `StaRunner` and `NoDatabaseGuard`)

- **Logic, no window** (`UiMessageBoxLayout`): the buttons, their order, texts and access keys for every kind; the default button for
  every number, past the last one included; what Esc and the close box answer and when the close box is off; the clipboard text; the
  Windows Forms and WPF result mapping; the line breaks, the maximum width and when the text scrolls, from measured sizes.
- **The window, off screen:** for every kind at 96 and 144 dpi: the default button focused and the `AcceptButton`, `CancelButton` as
  Esc says, the tab order, no text cut (the TextFit checks), the window inside its monitor's working area, the icon's glyph and token, the
  accessible names and roles; Enter, Esc, Alt+N, N and Ctrl+C on the shown window; `WM_COMMAND` with Windows' ids (IDOK to IDCONTINUE)
  answering as Windows' box does, so automation that posts them keeps working.
- **Routing:** `ODMessageBox` (with a default button and with WPF's types), `MsgBox` and `OpenPmsDental.MessageBox` show the themed box
  (found by its caption and marker, answered by Windows' ids or keys); a call from an MTA thread and one from an STA thread without
  `Application.Run` answer. No fake factory (no static mutable state): the tests drive the real window. The progress window path is
  `ODMessageBox`'s unchanged code; the fallback when the window cannot be made is not driven by a test (it needs a failure to make a window).
- **Guard:** no method of the program's assemblies and shipped exes calls `System.Windows.Forms.MessageBox.Show` or
  `System.Windows.MessageBox.Show` (read from the built IL: calls, method groups, delegates) outside `UiMessageBox`'s fallback, and the
  hiding classes of section 4 exist, so every unqualified call resolves to them.

### 6.2 Tests that change

- **Source-text tests** that look for `MessageBox.Show(` or `MsgBox.Show(` in a window's code (BDBM, BIMG, BINA, BINB, BSHELL, BTASK, EHR,
  Imaging, LibraryUpdate, M2EF, M2MISC, ReleaseFlow, VGP and others) keep passing: the call sites keep their text except the qualified
  ones of section 4, and `ODMessageBox.Show(` still contains `MessageBox.Show(`. Each suite whose files change runs in the build.
- **The WindowChecks harness** (`tests/WindowChecksTests`) finds message boxes by Windows' dialog class `#32770` (`Native.IsDialogClass`,
  `WaitForWindow`, `Ui.IsRealWindow`, `ProgramDriver.AnswerStartPrompts`, about 80 places), reads their `Static` texts and presses their
  `Button` children by `BM_CLICK`. The themed box marks its window with a window property (`OpenPmsDental.MessageBox`), its text control
  is a Windows Forms label (a `STATIC` window class) or the read-only text field, its buttons stock Windows Forms buttons (a `BUTTON`
  class, which take `BM_CLICK`). The harness gets `Native.IsMessageBox` (Windows' dialog class or the property) and its readers accept the
  Windows Forms class names; every `#32770` comparison goes through it. The marker is for tests and automation only; nothing relies on it
  for security.
- **The galleries' helpers** (`ClaimDeliveryGallery.Show`, used by `ClaimRetryGallery`, and `ImgDispGallery`) find the box with
  `FindWindow("#32770", caption)` and answer it with `WM_COMMAND` IDNO or IDCANCEL or `WM_CLOSE`. They get a switch: Windows' box for a
  before picture (as today), the themed box (found by its caption and marker) for an after picture. `WM_COMMAND` answers both.
- **`element_inventory.py`:** the `System.Windows.Forms.MessageBox` row and "part: message boxes" go from "keeps" to "yes", by
  `UiMessageBox (THEMED-MSGBOX)`, coverage `CodeBase/UI/UiMessageBox`; `element_inventory.py --check` and `colour_literals.py --check`
  pass.
- **Pinned pictures:** none pins a message box (the questions in earlier galleries were opt-in pictures, approved in `approved.tsv` as
  records). The build checks the pinned pictures and layout snapshots for a message box once more.

The suites: UiRefreshTests, WindowChecksTests (GridRulesTests, FinalSweepTests and the harness), OpenPmsApiTests, NoHqTests,
AttributionTests, and those of every file the change touches. The change is wide (every message box): the lead runs the batch's one
`-Mode Full`.

## 7. The gallery

`G-THEMED-MSGBOX`, drawn and audited before the owner sees it. Before: Windows' box at the desktop's scale (Windows draws its box at the
monitor's dpi only). After: the themed box at 100% and 150%. Fictional texts only. The set:

- OK with no icon; OK with Information; OK with Error;
- OKCancel with Question; YesNo with Question;
- YesNo with Warning and No the default (Claims to Send's Retry question, a fictional claim);
- YesNoCancel with Warning and Cancel the default (a recurring charge in doubt);
- RetryCancel with Warning; AbortRetryIgnore with Error; CancelTryContinue;
- an empty caption; a long text that wraps; a very long text that scrolls;
- the box over a progress window.

The audit looks at every picture: nothing cut or overlapping, the default button filled, the icon's colour, the text's wrap at both
scales, the window inside the screen.

## 8. Risks

- **Automation by window class.** Anything that finds Windows' box by `#32770` and its `Static` and `Button` children (the WindowChecks
  harness, the galleries' helpers, an office's own scripts or remote-support tools) no longer finds it. The harness and helpers change in
  the same slice (section 6.2); the `WM_COMMAND` ids, `BM_CLICK` and `WM_GETTEXT` of the text and buttons keep working for other tools.
  The release notes say so.
- **Modality** (the owner's answer 3): with `ShowDialog` the windows beside the program (FB-2d) and the floating image windows wait for the answer,
  where Windows' box left them usable.
- **Threads.** A box from a worker thread now runs on its own STA thread; the progress path is unchanged. Tests cover MTA, STA without a
  loop and the progress path.
- **Start-up and failure paths.** A box shown before the theme is ready or while the program is failing must still show: the fallback to
  Windows' box (section 3).
- **Windows' language.** On a Windows in another language the buttons were in that language; they are now English like the rest of the
  program (the owner's answer 1).
- **No network.** The box has no help button and no link; nothing in it reaches a server (NoHqTests).
- **Size of the change.** About 6,100 calls change their look at once. The routing is a handful of files; the risk is in the window's
  behaviour, which section 6.1 tests kind by kind.

## 9. The owner's answers

The owner answered on 2026-12-16, each with the recommended choice ([the owner's record](../decisions/owner-questions.md#themed-msgbox-every-message-box-takes-the-programs-theme-2026-12-16)):

1. **Button language: English** ("English (Recommended)"). Windows' box labelled its buttons in Windows' language; the themed box says
   Yes, No, OK, Cancel and the rest in English, like the program's own buttons.
2. **Zoom: the monitor's dpi only** ("Monitor scaling only (Recommended)"), as Windows' box and the program's plain windows; ComputerPrefs'
   Zoom does not apply.
3. **Modality: every window waits** ("Every window waits (Recommended)"), as for the program's own dialogs (`ShowDialog`), where Windows'
   box disabled only its owner.

## 10. Slices

After the lead's go-ahead, each committed and pushed with its tests:

1. **The window:** `UiMessageBox`, `FormUiMessageBox`, `UiMessageBoxLayout`, the four icons, the tests of section 6.1 (logic and window);
   nothing routed yet.
2. **The routing:** section 4, the guard test, Claims to Send's Retry, the WindowChecks harness and the galleries' helpers,
   `element_inventory.py`; the port note `docs/port-notes/THEMED-MSGBOX.md`, a bullet in `docs/release-notes/next.md` (including the
   automation note of section 8). No how-to changes (no how-to picture shows a message box); `ui-organization.md` lists no message boxes,
   so it gets no row.
3. **The gallery** of section 7, drawn and audited, handed to the lead unpublished.
