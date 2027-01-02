# Click to call everywhere (CRM-3c)

Owner decision (2026-11-29, [owner-questions.md](../decisions/owner-questions.md); [roadmap.md](../roadmap.md), "Click to call everywhere"):
"Once softphone is in. Should do UI audit so we get click to call everywhere. This is enabled when softphine is enabled on the
workstation." Package CRM-3c of [crm.md](crm.md) (section 8), after the softphone core, CRM-3a ([crm.md](crm.md), section 4.1;
[port note](../port-notes/CRM-3a.md)).

> **Status (2026-11-30): built, slices 1 to 6** (every window of appendix A, the CRM's after CRM-1b and CRM-2; [port note](../port-notes/CRM-3c.md),
> [how-to](../how-to/call-a-number-from-any-window.md)). The owner answered section 14 the same day (all as recommended) and then gave the dial
> prefix one home, the OpenPMS API (section 10). The owner approved the galleries on 2026-11-30 (`G-CRM-3c`). The audit is appendix A.

## 1. What it is

Every place in the program that shows a phone number someone might call gets **the same call control**, and a click places the call
through this workstation's softphone. On a workstation whose softphone is off, every window looks and behaves exactly as today.

The audit (appendix A) found **44 windows and modules** that show a number staff call, in six areas: the patient and family (7, among them
the Family module, the Edit Patient window, Select Patient, the Appointments module and the appointment window), the call lists (4: recall
and reactivation, confirmations, ASAP, the treatment finder), insurance (11), referrals (1), pharmacies, labs, contacts, suppliers, staff
and clinics (15), the CRM (4) and two grids that show whatever a query returns (2). Four more lists show patients to call without showing a
number (A.2; question 1). About 35 other places show a number that is not for calling here (printouts, the office's own numbers, search
boxes, setup; A.3). Two places the roadmap names show none: **providers** have no phone field, and the **employer**'s phone is stored but no
window shows it; the **Chart** and **Account** modules and the Treatment Plan module's screen show no phone number either.

## 2. What CRM-3a gives, and what CRM-3c adds

CRM-3a built the entry point (crm.md, sections 4.1.3 and 4.1.6): `SoftphoneService.IsEnabledOnThisWorkstation` (on in `softphone.xml`, the
settings valid, `opms_sip.dll` there), `SoftphoneService.Registration`, the `StatusChanged` and `RegistrationChanged` events, and
`Dial(number, patNum)`, which normalises the number with `DialString`, brings the softphone window forward and places the call; the
placed call carries the patient to `IPlacedCallReporter` (CRM-3b reports it to `comm/placedcalls`). `FormOpenDental.S_GetSoftphone()`
passes the service on. CRM-3a has **no dial prefix** and no handling of an extension: `DialString.Normalize` refuses "x123".

CRM-3c adds:

- the parsing of a stored number into what is dialled (section 4), with an optional **dial prefix** of the workstation (kept in the OpenPMS
  API, section 10) and the extension sent as tones after the call connects (section 10);
- **one shared helper** for WinForms and WPF, so a window adds a line, not logic (section 7);
- the control itself in its three forms (section 3), the grid and text box support it needs, and a **Call** icon;
- the audit test that fails when a phone number appears in a window without the control or a recorded reason (section 11.3);
- the windows of appendix A, in slices by area (section 13).

## 3. The control

One look and one behaviour everywhere: the **Call** icon (a handset, the Fluent UI System Icon `call_*_regular`, added to the icon table as
`EnumIcons.Call` through `icons/manifest.json` and the generator, drawn by the WinForms and WPF `IconLibrary` alike) and the words "Call"
and the number. It comes in three forms, chosen by what shows the number:

| Where the number is | The control | Why this form |
|---|---|---|
| A **text box** (editable or read-only): Edit Patient, Edit Carrier, Insurance Plan, Edit Referral, ... | The **call button inside the field**, at its right edge, where a combo box has its drop button: a square as tall as the field's inside, the icon in it. The text's right margin is set so typed text never runs under it. | Nothing moves: the field keeps its place and size on the layout grid, and no new control takes a grid cell (section 8). |
| A **grid of one record's details** (field and value rows: the Family module's patient information, the appointment window's patient grid) | The **call button inside the phone cell**, at the cell's right end, the same icon in a square of the row's height. | These are the most used places; one click, as in a field. |
| A **list grid** (one row per patient, carrier, lab, ...), a list box, the appointment on the schedule | **Call items in the right-click menu** of the row: "Call Home (555) 555-0123", one item per number of the row, each with the icon. | A button in every row would crowd the lists and a click on a row selects it; the menu adds nothing to the layout and works from the keyboard (section 9). |

Labels that show a number get the menu (right-click on the label); the CRM contact window keeps its own **Call** button, which CRM-1 built
as the seam (crm.md, section 12.5.1) and CRM-3c turns on.

**Double-click stays as it is** everywhere (it opens the record), and a single click on a row still only selects it. Only a click on the
call button, or a Call menu item, places a call.

**When it shows.** The control exists only while `IsEnabledOnThisWorkstation` is true. Then:

- **registered** with the phone system: enabled;
- **not registered** (the network or the phone system is down, the password refused): shown **disabled**, with the tool tip "The phone is
  not connected to the phone system. See Phone in the main menu." (question 2: the owner's words say the feature follows "enabled on the
  workstation"; showing it disabled keeps fields from changing as the registration comes and goes and tells staff why it does not work);
- the softphone off, not installed or its settings refused: **absent**. The field has no margin, the cell no button, the menu no Call
  items, and each window is pixel for pixel what it is today (the "off" state of every gallery, section 12).

The control follows changes while a window is open: the helper listens to `StatusChanged` and `RegistrationChanged` (raised on the UI thread
by CRM-3a) and updates its controls; it stops listening when the control is disposed (WinForms `Disposed`, WPF `Unloaded`).

A field with no number, or one that does not parse (section 4), shows the button disabled with "There is no number to call."; a grid row
or label without one gets no Call item.

## 4. What is dialled

The number comes from the **stored value** (the patient's `HmPhone`, the carrier's `Phone`, the referral's `Telephone`, ...), which each
window passes to the helper; display text is parsed only where a window has nothing else (the query grids, section 7.3). One parser in the
business layer, `CallNumber.Parse(text, kind)` (`OpenPmsDentalBusiness/Softphone/CallNumber.cs`, `#nullable enable`), refuses a number as
a whole rather than guess:

1. **An extension** at the end is split off: "x", "ext", "ext.", "extension" (any case) or "#", then 1 to 8 digits ("(555)555-0123 x45",
   "555-0123 ext. 45").
2. **The number** is the first run of phone characters (digits, spaces, `-`, `.`, `(`, `)`, `/`, a leading `+`) holding **7 to 15
   digits** (15 is the longest international number). Text after it that is not an extension is a note and is ignored ("555-0123 (mom)").
   Text before it is ignored only when it is a label ending in ":" ("Hm:(555)555-0123", as the recall and confirmation lists show it);
   anything else (letters inside the number, two numbers) is refused.
3. **The digits** go through CRM-3a's `DialString.Normalize`, unchanged: punctuation dropped, a leading `+` kept.
4. **The dial prefix** (section 10), when the workstation has one, goes in front: "9" and "(555)555-0123" dial "95555550123". A number
   starting with "+" gets no prefix: it is dialled as stored and the phone system's dial plan routes it.
5. **An internal extension** (the employee's extension field, `kind` Extension) is 2 to 6 digits, dialled as is, without the prefix.

What is shown to staff (the tool tip, the menu item, the softphone window) is the number as the program formats it today
(`TelephoneNumbers.ReFormat` where formatting is allowed, else as stored), and "ext. 45" after it.

| Stored | Dialled (no prefix) | Dialled (prefix 9) | Extension |
|---|---|---|---|
| (555)555-0123 | 5555550123 | 95555550123 | |
| 555-0123 x45 | 5550123 | 95550123 | 45 |
| Hm:(555)555-0123 (list cell) | 5555550123 | 95555550123 | |
| +1 555 555 0123 | +15555550123 | +15555550123 | |
| 555-0123 (mom) | 5550123 | 95550123 | |
| call after 5 | refused | refused | |
| 0123 | refused (fewer than 7 digits) | refused | |
| 204 (employee extension field) | 204 | 204 | |

## 5. What a click does

- **No confirmation.** The button and the menu item name the number before the click (tool tip, item text); the softphone window comes
  forward at once with the call ringing and **Hang up** under the mouse's reach, which is the undo. A confirmation on every call would
  double the clicks of the call lists, where staff place dozens of calls.
- The helper calls `SoftphoneService.Dial(digits, patNum)`: `patNum` is the patient whose number it is (0 for a carrier, lab, referral,
  ...), so CRM-3b's report ties the call to the chart. A CRM contact's number is matched to the contact by the API from the number.
- **The extension**, if any, goes to the softphone window with the call: while the call is connected the window shows "Extension 45" and
  **Send extension**, which sends the digits as tones (CRM-3a's DTMF). It is not sent by itself, because how long a phone menu takes before
  it listens differs from place to place (question 3).
- **A call already up:** the click does not start a second call. The softphone window comes forward with the new number in its number box
  and the line "End or hold the current call, then press Call." (CRM-3a's window places one call at a time.)
- **A failure** (refused by the phone system, no answer from it) shows in the softphone window as CRM-3a does today.
- **No commlog** is written: the call log is the phone system's, and the placed call is reported to the API by CRM-3b (crm.md, section 4,
  "The call log is the phone system's"); a user who wants a note writes it as today.
- **DentalTek.** Open Dental's DentalTek bridge already dials from some places when that program link is enabled (the blue underlined phone
  cells of the Family module, the appointment window, the carrier and pharmacy lists, and "Call Home Phone ..." on an appointment's menu).
  That behaviour is kept as it is ("Nothing is cut") and moves into the same helper: where this workstation's softphone is on, the
  softphone dials and the cells show the call button instead of DentalTek's link look; where it is off and DentalTek is enabled, the
  places DentalTek has today behave as today; DentalTek gets no new places.

## 6. What is logged

Nothing on a successful click: the placed call itself is the phone system's record and CRM-3b's report. A refused or failed call is logged
by CRM-3a ("Softphone: a call could not be placed: <reason>"); the helper adds, for a number it refuses, "Click to call: the number of
<window type> <field kind> could not be dialled" with the window's class name and the field's kind (Home, Work, Carrier, ...) only. **No
number, name or note** goes into a log, an exception message or the tool tips' logs; the shim already masks every dialled number in
PJSIP's log (crm.md, section 4.1.2). The tests search the log for the synthetic number after a refused and a placed call.

## 7. The shared helper

### 7.1 The business layer (no window)

`OpenPmsDentalBusiness/Softphone/` gains, `#nullable enable`, no static mutable state:

- **`CallNumber`** (section 4): `Parse`, and the digits, the extension, the display text and the reason a number was refused.
- **`CallTarget`**: what one control or menu item calls: the kind (Home, Work, Wireless, Emergency contact, Other, Carrier, Referral,
  Pharmacy, Lab, Contact, Supplier, Employee, Clinic, Extension), the stored text, the `PatNum` (0 when not a patient's), and the words of
  the menu item ("Call Home (555) 555-0123"). `CallTargets.ForPatient(patient, patientNote)` gives a patient's numbers in one order
  everywhere: the preferred contact method first, then Wireless, Home, Work, the emergency contact; empty and repeated numbers left out.
- **`IClickToCallDialer`**: `State` (Absent, NotRegistered, Ready), the event `StateChanged`, and `Dial(CallTarget, string sourceWindow)`.
  `SoftphoneClickToCallDialer` implements it over `SoftphoneService` (applies the prefix from its settings, calls `Dial`, hands the
  extension to the window host). Tests use a fake.
- **`IClickToCallHost`**: `IClickToCallDialer? ClickToCallDialer { get; }`. The main window implements it, holding the dialer in an
  instance field beside `_softphoneService`.

**How a window finds the dialer without new static state:** the helper looks for the open form that implements `IClickToCallHost`
(`Application.OpenForms`, WinForms' own list; a WPF window is shown in a WinForms `FormFrame`, so the same list serves it). Every helper
method also takes the dialer as an optional argument, which the tests pass. The existing `FormOpenDental.S_GetSoftphone()` stays for
CRM-3a's code.

### 7.2 WinForms (`OpenPmsDental/UI/ClickToCall/`)

| Call | What a window writes | What it does |
|---|---|---|
| `ClickToCall.AddToField(textBox, kind, getPatNum)` | one line per phone text box, in the constructor or Load | Attaches `UiCallButton` (CodeBase, a `NativeWindow` like `UiInputFrame`) to the box: the right margin (`EM_SETMARGINS`), the button drawn after the frame, its hover and press, the click, Ctrl+Enter, the tool tip, the accessible description. Works on `ValidPhone` and the stock `TextBox`. |
| `ClickToCall.AddToGrid(grid, row => targets)` | one line per list grid | Registers a provider: when the row's menu opens (right-click, the menu key, Shift+F10), the Call items for that row's targets go in after the window's own items and before the grid's Copy Cell Text. |
| `ClickToCall.AddToDetailsGrid(grid, row => target)` | one line for a field/value grid | The call button in the phone cells (section 3), and the same menu items. |
| `ClickToCall.AddToMenu(menu, () => targets)` | one line for a window's own context menu (the appointment's, a list box's, a label's) | Adds or removes the Call items each time the menu opens. |

`GridOD` (in `OpenPmsDentalBusiness/UI`) gains what these need, and nothing window-specific: a list of menu item providers asked in its
`ContextMenuStrip_Opening`; `GridColumn.IsPhoneNumber` (section 7.3); a cell action button (`GridCell.ActionIcon` and the event
`CellActionClick`, drawn at the cell's right end and hit-tested on mouse up, the rest of the cell unchanged); and, opened from the
keyboard, the menu for the focused row at that row instead of the last clicked one. These are additions to a shared type, so they land
in the first slice, once, and the window slices change only method bodies (CLAUDE.md, "Keep shared signatures stable").

### 7.3 WPF (`WpfControlsOD/UI/ClickToCall/`)

The same four calls for the WPF controls: `WpfControls.UI.TextBox` gains a call button part in its template (collapsed, so no WPF window
changes until a window adds it) and the right padding it needs; `WpfControls.UI.Grid` gains the menu providers, `GridColumn.IsPhoneNumber`
and the cell action button, as `GridOD` does. The logic is the business layer's; the WPF part only draws and routes clicks.

**Columns marked as phone numbers.** A grid column showing numbers sets `IsPhoneNumber = true` where the column is made (one property).
Then the grid itself offers "Call <number>" for the right-clicked cell's text, parsed by `CallNumber`, with no provider: this covers the
plain lists of carriers, pharmacies, labs, contacts, suppliers and the like with one property each. A window whose rows are patients adds
a provider as well, so the call carries the patient and offers all the patient's numbers. The marker, not the column's title, decides,
because titles are translated. The query window (`FormQuery`, a `DataGridView` showing what a user query or the patient and referral
reports return) marks a column whose untranslated SQL name names a phone (`HmPhone`, `WkPhone`, `WirelessPhone`, `Phone`, `Phone2`,
`Telephone`, `ICEPhone`) and adds the same menu items.

## 8. The layout grid and the theme

- **No field moves and none is cut.** The call button is drawn inside an existing field or cell, and the menu items add nothing to a
  window, so no control changes place and the layout grid's rows, columns and pitch stay as they are (UI-12, [port note](../port-notes/UI-12.md);
  `GridRulesTests`, `FinalSweepTests`). A separate button beside each field was considered and dropped: it needs a free 23 px square
  plus a 6 px gap at the end of every phone row, which most windows on the grid do not have (fields of one column share one right edge),
  and adding one would move or narrow fields in dozens of windows.
- **The field's text still fits.** With the button, a phone field must still show "(555)555-0123 x1234" in full at 100% and 150%. The
  phone fields audited are 116 to 272 px wide at 100%; the button takes the field's inside height (21 px of a 23 px field at 100%, scaled
  with the window's DPI). A field that cannot hold the sample with the button is widened into free space on its row, snapped to the 4 px
  grid, when the layout tool finds that space; where it does not, the window offers the number through the field's right-click menu
  instead, and the audit records why. The first slice measures every phone field and lists the result in the port note.
- **Grid cells hold their values** (`GridColumnFit`): only the details grids get the cell button, and their value columns are wide (the
  Family module's patient information fills its grid); the list grids get no button.
- **Theme tokens only** (`UiTheme`; `element_inventory.py --check`, `colour_literals.py --check`): the icon in `TextSecondary`, `Accent` on
  hover, `TextDisabled` when disabled; the hover and pressed fills of the combo box's drop button (`RowHover`, `AccentSubtle`); the icon's
  size from `UiTheme.GetIconDesignSize` for the slot. DentalTek's literal blue for its link cells is left as it is (legacy code, unchanged).
- **The words** say "Call" and "phone", never a product name (`BrandTests`).

## 9. Keyboard and accessibility

- **In a phone field, Ctrl+Enter** places the call (Enter alone keeps pressing the window's default button, which Windows Forms and WPF
  give Enter without Ctrl; the first slice checks no window of appendix A uses Ctrl+Enter already). The button is not a tab stop, as a combo box's drop button is not: the tab order of every window stays as UI-12 left
  it (`UiTabOrder`).
- **In a grid, the menu key or Shift+F10** opens the focused row's menu with its Call items; arrow keys choose, Enter calls.
- The tool tips say the number and the key: "Call (555) 555-0123 (Ctrl+Enter)". The field's accessible description says "Ctrl+Enter calls
  this number"; the WPF button part has `AutomationProperties.Name` "Call" and the number. The disabled state's reason is in the tool tip
  and the accessible description.
- After a click the softphone window is brought forward and takes the focus (CRM-3a), so the keyboard is on Hang up.

## 10. Settings and the softphone window

- **Dial prefix** (question 4; owner, 2026-11-30, for CRM-3b's design: **one home, the OpenPMS API's softphone record of the workstation**,
  `comm/softphones/{ComputerNum}`, superseding a `softphone.xml` value): the program keeps **no copy**. A dial reads the record's `DialPrefix`
  (`getCommSoftphone`, at most 3 seconds) and puts it in front; the API's value is untrusted, so one that is not 0 to 8 characters of
  digits, `*` and `#` is not used. When the computer does not use the API, the workstation has no record, or the API does not answer in
  time, the number is dialled as stored. **Setup > Manage > Softphone** gets one row, **Dial prefix**, a narrow field read from the API when the
  window opens and saved to it with OK (`updateCommSoftphone`, only `DialPrefix` sent, with the ETag read; a 412 reads it again and says
  so); read-only, with the reason, for a user without the Setup or Phone Extension permission, and when there is no API. When the API has
  no record for the workstation (404), such a user types the prefix and OK creates the record (sent without If-Match; with a record, If-Match
  always). The note says "Digits the phone system needs before an
  outside number, such as 9. Usually empty. Kept for this workstation in the OpenPMS API." The dial pad of the softphone window dials what
  is typed, without the prefix.
- **The softphone window** gets the extension line of section 5 ("Extension 45" under the call, and **Send ext.** in the free place beside
  Transfer: "Send extension" does not fit a call button's width) and the line for a call already up, both in the call's message area.
- Both windows stay on the layout grid; their galleries are redrawn (section 12).

## 11. Tests

In `tests/SoftphoneTests` (CRM-3a's assembly, `[assembly: DoNotParallelize]`), synthetic numbers only (555-01xx):

### 11.1 The logic, without a window

- `CallNumber`: each row of section 4's table, every extension form, a label prefix, a note after the number, letters inside, two numbers,
  6 and 16 digits, a leading `+` with and without a prefix, a prefix refused by the settings, the extension kind.
- `CallTargets.ForPatient`: the order for each preferred contact method, empty and repeated numbers left out, the emergency contact.
- The dial prefix: from the API's store, dialled as stored without the API, without a record, with a value that is not valid, and when
  the API does not answer in time.
- `SoftphoneClickToCallDialer` over CRM-3a's fake library: Absent, NotRegistered and Ready from the service's states; a dial carries the
  digits with the prefix and the patient; a refused number places nothing; the log after a refused and a placed call holds no number.

### 11.2 The helper

With a fake dialer, each WinForms and WPF form of the control: absent when off, disabled when not registered, enabled when ready, the
state followed when it changes while the window is open, Ctrl+Enter and the menu key, the items' text and order, the window's own menu items
kept and the grid's Copy items after the Call items, no listener left after the window closes, DentalTek's places unchanged when the
softphone is off.

### 11.3 The audit test

`ClickToCallAuditTests` scans the source of `OpenPmsDental` and `WpfControlsOD` (`.cs`, `.designer.cs`, `.xaml`) for the places a phone
number can appear (appendix A.4 lists the patterns) and compares them with `tests/SoftphoneTests/ClickToCall/phone-places.tsv`, one row
per place: the file, the control or column, the kind (field, details grid, list grid, menu, label, query grid), and its status:

- **covered**: the same file calls `ClickToCall.` for that control, or sets `IsPhoneNumber` on that column;
- **exempt**: with its reason from appendix A.3 (a printout, the office's own number, a search box, a setup value, a picker, ...);
- **pending**: allowed only until the slice that covers it; the last slice turns pending rows into a failure.

A place found in the source and missing from the file **fails the test with the file and line**, so a phone number added to any window
later must get the control or a written reason. A row whose place has gone from the source fails too, so the list stays true.

### 11.4 The layout audit

Each window class of appendix A opened off screen with a fake dialer in each state, at 100% and 150%: every phone field shows the sample
number in full beside its button; **no control has moved or changed size** between the off and on states (positions and sizes compared);
the details grids' columns hold their values (`GridColumnFit`); no text is cut. `GridRulesTests`, `FinalSweepTests`, `BrandTests`,
`NoHqTests`, `element_inventory.py --check` and `colour_literals.py --check` keep passing.

## 12. The galleries the owner reviews

Before and after, at 100% and 150%, for each **window class** (one representative per class, plus every window whose field had to be
widened or fell back to the menu): `OPMS_CLICKTOCALL_GALLERY`, files `c2c-<window>-<state>-<100|150>.png`. "Before" is the window from the
commit before CRM-3c; "after" in three states: **off** (must equal before), **ready**, **not registered**. Audited and fixed before the
owner sees them; the approvals go to [approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv) after the review, none before.

| Class | Windows drawn |
|---|---|
| Fields | Edit Patient (four numbers), Insurance Plan (carrier phone), Edit Referral (WPF), Insurance Verification List (read-only), the narrowest field found by the measurement |
| Details grids | the Family module (patient information with the buttons; an insurance column with a pending plan's phone), the appointment window |
| List grids and menus | the recall list with a row's menu open, Select Patient (WPF) with a row's menu, the carrier list, an appointment's menu on the schedule, the query window |
| The CRM | the contact window with Call enabled, the module's contact list with a row's menu (after CRM-1b) |
| Softphone | Setup > Manage > Softphone with the dial prefix, the softphone window with an extension to send and with a call already up |

## 13. The package's steps

The owner's review of this design and the answers to section 14 come first; the answers go into
[owner-questions.md](../decisions/owner-questions.md) and are applied here. Then six slices, each with its targeted tests
(`tools\run-tests.ps1 -Mode Targeted -Include SoftphoneTests` and the window suites it touches), its gallery audited, and its rows of
`phone-places.tsv` turned from pending to covered:

1. **CRM-3c-1, the core:** `CallNumber`, `CallTarget`, `CallTargets`, the dialer and host, the dial prefix and Setup > Manage > Softphone's row, the
   softphone window's extension and busy lines; the WinForms and WPF helpers, `UiCallButton`, the WPF text box part, the grid additions
   (menu providers, `IsPhoneNumber`, the cell button, the keyboard menu) in `GridOD` and the WPF grid; the Call icon; the audit test with
   `phone-places.tsv` (every place of appendix A, pending or exempt); the phone fields measured. The shared signatures change here only.
2. **CRM-3c-2, patients and appointments:** the Family module, Edit Patient, Select Patient, Add Family, the text message window, the
   Appointments module's appointment menu, the appointment window; DentalTek's code in these places moved into the helper.
3. **CRM-3c-3, the call lists:** recall and reactivation, confirmations, ASAP, the treatment finder; and the lists of A.2 if the owner
   says so (question 1).
4. **CRM-3c-4, insurance and referrals:** the eleven insurance windows and Edit Referral.
5. **CRM-3c-5, the others:** pharmacies, labs and lab cases, medical lab results, contacts, suppliers, employees, Edit Clinic, the query
   window, the commlog history grid.
6. **CRM-3c-6, the CRM** (after CRM-1b is in, which reworks these windows): `CrmUi.FuncCall` passed by `CrmHost` (the contact window's
   Call button), the module's contact and inbox lists, the contact picker, Add a number.

Then: no pending row left; a full build of `OpenDental.Local.slnf` and `tools\run-tests.ps1 -Mode Full` (a UI change across the program);
the port note `docs/port-notes/CRM-3c.md`; a how-to with pictures, "Call a number from any window" (`docs/how-to/`, linked from its index
and from [turn-on-the-softphone.md](../how-to/turn-on-the-softphone.md)); crm.md section 8, the roadmap and the project site where they
say what is built; commit and push; the owner reviews the galleries and the approvals go to `approved.tsv`.

## 14. Questions for the owner

**Answered (owner, 2026-11-30, as cards, all as recommended):** (1) "Yes, all numbers": the four lists without a number and the recall
and confirmation lists offer Call items for every number the patient has; (2) "Disabled, with reason": with the softphone on but not
registered, the control shows disabled with the reason, and with the softphone off every window is as today; (3) "On a button press":
**Send extension** after the call connects; (4) "Yes, optional setting": a dial prefix per workstation in Setup > Manage > Softphone, empty by
default, with its own gallery. **Later the same day** (owner, for CRM-3b's design, relayed by the coordinator): the dial prefix has one
home, the OpenPMS API's per-workstation softphone record; the program keeps no local copy and dials the number as stored without it
(section 10).

The questions as asked:

1. **Lists of patients to call that show no number** (the Unscheduled List, the Planned Appointment Tracker, the A/R Manager, Other
   Appointments; A.2): give their rows' menus the Call items with the patient's numbers too? And in the recall and confirmation lists, offer
   all the patient's numbers, not only the one the list shows? Recommended: yes to both; staff call from these lists all day.
2. **Not registered:** show the call control disabled with the reason (recommended), or hide it until the softphone is registered?
3. **Extensions:** send the extension when staff press **Send extension** after the call connects (recommended), or send it by itself a
   few seconds after the call connects?
4. **A dial prefix** setting per workstation ("9" before outside numbers, empty by default): add it (recommended; it costs one field and
   phone systems differ), or leave dialling exactly as stored?

## Appendix A. The audit

Done on 2026-11-30 on `main` at 564de01e3 by searching the WinForms (`OpenPmsDental`) and WPF (`WpfControlsOD`) code (A.4) and reading
each hit. **How often** is how often staff are likely to call from that place (high: many times a day; medium: daily or weekly; low:
rarely), a judgement from what the window is for, not a measurement. Edit: whether the number can be changed in that place.

### A.1 Places that show a number to call (44)

**Patients, families and appointments (7)**

| # | Window or module | Field(s) | Shown as | Edit | How often | The control |
|---|---|---|---|---|---|---|
| 1 | Family module (`ControlFamily`) | Patient information: Hm Phone, Wk Phone, Wireless Ph, ICE Phone (display fields); referral rows (name and phone); the insurance grid's pending plan column (carrier phone) | details grid cells (DentalTek link cells today) | no | high | cell button and menu; the referral and pending plan rows by menu |
| 2 | Edit Patient (`FormPatientEdit`) | Home, Work, Wireless (`ValidPhone`), emergency contact phone | text boxes | yes | high | field button |
| 3 | Select Patient (`FrmPatientSelect`, WPF) | Hm Phone, Wk Phone, Wireless Ph columns (display fields) | list grid | no | high | menu (patient provider) |
| 4 | Add Family (`FrmPatientAddAll`, WPF) | Home phone, five wireless phones, two insurance carrier phones | text boxes | yes | low | field button |
| 5 | Text message (`FormTxtMsgEdit`) | the recipient's wireless phone | text box | when typed by hand | low | field button |
| 6 | Appointments module (`ControlAppt`, `ControlApptPanel`) | the appointment's menu: "Call Home/Work/Wireless Phone" (DentalTek only today); the bubble shows home, work and wireless phone and the referral with phone | menu; bubble | no | high | menu (the bubble is a hover window and cannot be clicked; its numbers are in the menu) |
| 7 | Appointment window (`FormApptEdit`) | the patient grid's phone rows (DentalTek link cells today) | details grid cells | no | high | cell button and menu |

The Chart module's patient information (`ChartPatientInformation` display fields), the Account module and the Treatment Plan module's
screen show no phone number.

**The call lists (4)**

| # | Window | Field(s) | Shown as | Edit | How often | The control |
|---|---|---|---|---|---|---|
| 8 | Recall List (`FormRecallList`), recall and reactivation tabs | Contact ("Hm:(555)555-0123", from the preferred recall method); the rows carry the patient's numbers | list grids | no | high | menu (patient provider) |
| 9 | Confirmation List (`FormConfirmList`) | Contact ("Hm:", "Wk:", "Cell:", "Text:") | list grid | no | high | menu (patient provider) |
| 10 | ASAP List (`FormASAP`) | contact method column | list grid | no | medium | menu (patient provider) |
| 11 | Treatment Finder (`FormRpTreatmentFinder`) | Contact | list grid | no | medium | menu (patient provider) |

**Insurance (11)**

| # | Window | Field(s) | Shown as | Edit | How often | The control |
|---|---|---|---|---|---|---|
| 12 | Carriers (`FormCarriers`) | Phone column (DentalTek link cells today) | list grid | no | medium | marked column |
| 13 | Edit Carrier (`FormCarrierEdit`) | Phone (`ValidPhone`) | text box | yes | medium | field button |
| 14 | Combine Carriers (`FormCarrierCombine`) | Phone column | list grid | no | low | marked column |
| 15 | Insurance Plans (`FormInsPlans`) | Phone column | list grid | no | medium | marked column |
| 16 | Select Insurance Plan (`FrmInsPlanSelect`, WPF) | Phone column | list grid | no | medium | marked column |
| 17 | Merge Insurance Plans (`FormInsPlansMerge`) | Phone column | list grid | no | low | marked column |
| 18 | Insurance Plan (`FormInsPlan`) | the carrier's Phone (`ValidPhone`) | text box | yes | high | field button |
| 19 | Insurance Verification List (`FormInsVerificationList`) | the carrier's phone | text box | read-only | high | field button |
| 20 | Outstanding Insurance Claims (`FormRpOutstandingIns`) | Phone column (display field); the selected claim's carrier phone | list grid; text box | read-only | high | marked column; field button |
| 21 | Insurance Pay Plans Past Due (`FormRpInsPayPlansPastDue`) | CarrierName/Phone (two lines in one cell) | list grid | no | low | marked column (the parser takes the "Ph:" line) |
| 22 | Pending insurance review (`FrmInsPendingReview`, WPF) | the pending plan's phone | text box | yes | low | field button (the carrier picker's phones are exempt, A.3) |

**Referrals (1)**

| # | Window | Field(s) | Shown as | Edit | How often | The control |
|---|---|---|---|---|---|---|
| 23 | Edit Referral (`FrmReferralEdit`, WPF) | Phone, Other phone | text boxes | yes | medium | field button |

The referral lists (`FrmReferralSelect`, `FrmReferralsPatient`) show no phone; a referral's phone also shows in the Family module (row 1)
and the appointment bubble (row 6).

**Pharmacies, labs, contacts, suppliers, staff and clinics (15)**

| # | Window | Field(s) | Shown as | Edit | How often | The control |
|---|---|---|---|---|---|---|
| 24 | Pharmacies (`FormPharmacies`) | Phone column (DentalTek link cells today) | list grid | no | low | marked column |
| 25 | Edit Pharmacy (`FormPharmacyEdit`) | Phone (`ValidPhone`) | text box | yes | low | field button |
| 26 | Laboratories (`FormLaboratories`) | Phone column | list grid | no | low | marked column |
| 27 | Edit Laboratory (`FormLaboratoryEdit`) | Phone, Wireless phone (`ValidPhone`) | text boxes | yes | low | field button |
| 28 | Lab Cases (`FormLabCases`) | Lab Phone column | list grid | no | medium | marked column |
| 29 | Select Lab Case (`FormLabCaseSelect`) | Phone column | list grid | no | low | marked column |
| 30 | Edit Lab Case (`FormLabCaseEdit`) | the lab list's items ("lab name phone") | list box | no | medium | menu on the list (the selected lab) |
| 31 | Medical lab result (`FormMedLabEdit`) | the facilities' Phone column | list grid | no | low | marked column |
| 32 | Contacts (`FormContacts`) | Wk Phone column (Fax is not called) | list grid | no | low | marked column |
| 33 | Edit Contact (`FormContactEdit`) | Work phone (`ValidPhone`; Fax is not called) | text box | yes | low | field button |
| 34 | Suppliers (`FormSuppliers`) | Phone column | list grid | no | low | marked column |
| 35 | Edit Supplier (`FormSupplierEdit`) | Phone (`ValidPhone`) | text box | yes | low | field button |
| 36 | Select Employee (`FormEmployeeSelect`) | Wireless phone column | list grid | no | low | marked column |
| 37 | Edit Employee (`FormEmployeeEdit`) | Wireless phone (`ValidPhone`); Phone extension | text boxes | yes | low | field button (the extension as kind Extension) |
| 38 | Edit Clinic (`FormClinicEdit`) | Phone (`ValidPhone`) | text box | yes | low | field button |

**The CRM (4; CRM-1b reworks these windows, slice 6 follows it)**

| # | Window | Field(s) | Shown as | Edit | How often | The control |
|---|---|---|---|---|---|---|
| 39 | CRM module (`CtrlCrm`, WPF) | Phone columns of the contact tabs and the inbox | list grids | no | high | marked column and a contact provider |
| 40 | Contact (`FrmCrmContact`, WPF) | the number; other numbers | labels; the **Call** button (CRM-1's seam, disabled) | in Details | high | its Call button turned on (`CrmUi.FuncCall`); menu on the other numbers |
| 41 | Pick a contact (`FrmCrmContactPick`, WPF) | Phone column | list grid | no | low | marked column |
| 42 | Add a number (`FrmCrmAddContact`, WPF) | the number | text box | yes | low | field button |

**Query grids (2)**

| # | Window | Field(s) | Shown as | Edit | How often | The control |
|---|---|---|---|---|---|---|
| 43 | User query (`FormQuery`; also the Patients and Referrals reports, `FormRpPatients` and `FormRpReferrals`, which show their results here) | any column named `HmPhone`, `WkPhone`, `WirelessPhone`, `Phone`, `Phone2`, `Telephone`, `ICEPhone` | `DataGridView` | no | low | menu on a marked column |
| 44 | Commlog history (`FrmCommItemHistory`, WPF) | "Cust. Phone Raw" column | list grid | no | low | gone: the column was for Open Dental's own office ([parity-web.md](parity-web.md), section 11) |

### A.2 Lists of patients to call that show no number (question 1)

| Window | What it lists | How often |
|---|---|---|
| Unscheduled List (`FormUnsched`) | patients with unscheduled appointments | high |
| Planned Appointment Tracker (`FormTrackNext`) | patients with planned appointments not scheduled | high |
| A/R Manager (`FormArManager`) | guarantors with balances | medium |
| Other Appointments (`FormApptsOther`) | the patient's and family's appointments | medium |

### A.3 Places that show a number not for calling here (exempt, with the reason in `phone-places.tsv`)

| Place | Why not |
|---|---|
| Printouts and exports: claim forms (`FormClaimPrint`), statements (`FormRpStatement`), `FormCCDPrint`, the summary of care (`FormEhrSummaryOfCare`), supply orders' printout (`FormSupplyOrders`), the treatment plan's printout (`ControlTreat`), birthday letters (`FormRpBirthday`), recall postcards and letters (`FormRecallList`'s printing), the referral slip e-mail (`FrmReferralsPatient`) | paper or a file, not a screen to call from |
| The 834 benefit enrollment import (`EtransL`) | an employer's phone matched and saved, never shown |
| The office's own numbers: Practice (`FormPractice`: phone, billing and pay-to phones), the setup wizard (`UserControlSetupWizPractice`, `UserControlSetupWizClinic`), the clearinghouse's sender phone (`FormClearinghouseEdit`), the TSI field descriptions (`FormTsiHistory`) | numbers the office does not call from the program |
| Search boxes: Select Patient's phone search, the carrier list's phone filter | what is typed is a search, not a number to call |
| Setup and templates: the telephone number tool (`FormTelephone`), the enterprise phone digits preference, message replacements (`FrmMessageReplacements`), letter merge fields (`FormLetterMergeEdit`), sheet and eForm field setup (`FormSheetDefEdit`, `FormSheetFieldInput`, `FrmEFormImportRules`, `FrmEFormImportRuleEdit`), the generic input box (`InputBox`) | names of fields, not numbers |
| Import comparison (`FormSheetImport`) | the values being imported, compared with the chart, before they are saved |
| Pickers where the number tells items apart: the carriers in pending insurance review, the contacts in the patient's Communication view (`FrmCrmPatientComm`) | the chosen item's own window has the control |
| Free-text notes (address and phone notes) | text, not a stored number |
| Contact method names only (`FormAdvertisingPatientList`, `FormPatListResultsEHR2014`) | the method, not the number |
| The softphone's own windows (`FormSoftphone`, `FormSoftphoneIncoming`, `FormSoftphoneSettings`) | the phone itself |
| Program links (bridges) that pass a patient's phone to another program | not shown on screen |
| `CentralManager` (a separate program) | it has no softphone |

### A.4 How the audit searched (the audit test uses the same patterns)

- Reads of the phone fields of the tables into the user interface: `HmPhone`, `WkPhone`, `WirelessPhone`, `ICEPhone`, `ApptPhone`,
  `PhonePat`, `PhoneNumberVal`, `MobilePhoneNumber`, `Telephone`, `.Phone` (carrier, clinic, employer, laboratory, medical lab facility,
  pending insurance, pharmacy, supplier), the contact's `WkPhone` and the CRM contact's `Phone` and `OtherPhones`, and DataTable columns
  of those names (`["HmPhone"]`, `["contactMethod"]`, `["phone"]`, ...).
- Controls: `ValidPhone` (the WinForms phone box), text boxes and labels named `*Phone*`, `*Telephone*` or `*Wireless*` in designers and
  XAML, and `PatientL.ValidPhone_TextChanged` (WPF phone boxes).
- Grid columns titled Phone, Ph, Telephone, Wireless, Cell, Contact; display fields Hm Phone, Wk Phone, Wireless Ph, ICE Phone, Home
  Phone, Work Phone, Wireless Phone, Referral From/To With Phone, and the outstanding insurance report's Phone.
- The phone formatting helpers: `TelephoneNumbers.ReFormat`, `AutoFormat`, `FormatNumbersOnly`, `FormatNumbersExactTen`; the CRM's
  `CommFormat.FormatPhone`; DentalTek's `PlaceCall` and its blue underlined cells.
- The `Employer.Phone` field (no window shows it) and the provider table (no phone field) were checked by the same search.
