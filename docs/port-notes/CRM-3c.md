# Port note: CRM-3c, click to call everywhere

Design: [specs/click-to-call.md](../specs/click-to-call.md) (the owner's answers in section 14, 2026-11-30; the dial prefix's one home, the
OpenPMS API, the same day, section 10). How-to: [Call a number from any window](../how-to/call-a-number-from-any-window.md). A feature of
the fork's own (no Open Dental code); it builds on CRM-3a's softphone ([port note](CRM-3a.md)). Slice 6, the CRM windows, came after CRM-1b's fixes and CRM-2 ([port note](CRM-2.md)).

## 1. What it adds

- **The business layer** (`OpenPmsDentalBusiness/Softphone/`, `#nullable enable`, no window, no database, no static mutable state):
  `CallNumber` (section 4's parser: the extension split off, a label ending in ":" and a note after the number ignored, letters inside, two
  numbers, fewer than 7 or more than 15 digits refused as a whole; `ApplyPrefix`; the menu items' words), `CallTarget`, `CallTargets.ForPatient`
  (the preferred method first, then Wireless, Home, Work, the emergency contact; empty, unparsed and repeated numbers left out),
  `ClickToCallState`, `IClickToCallDialer`, `IClickToCallHost`, `ClickToCallTexts`, and `SoftphoneClickToCallDialer` over CRM-3a's
  `SoftphoneService` (Absent, NotRegistered, Ready from the service and the registration; a dial reads the prefix, puts it in front and calls
  the service's new `Dial(digits, patNum, extension, displayText)`).
- **The dial prefix** (owner, 2026-11-30: one home, the OpenPMS API's softphone record of the workstation; the program keeps no copy):
  `ISoftphoneDialPrefixStore` (a CRM-3a style seam, `NoSoftphoneDialPrefixStore` without the API) and `ApiSoftphoneDialPrefixStore`
  (`OpenPmsDentalBusiness/Api/Comm/CommSoftphoneDialPrefix.cs`): `getCommSoftphone` and `updateCommSoftphone`, added to
  `tools/api-client/operations.txt` and generated at the program's current pin (not moved). A dial waits at most 3 seconds for it; no API,
  no record (404), an unreachable API or a value that is not 0 to 8 characters of digits, `*` and `#`: the number is dialled as stored.
  Setup > Softphone's **Dial prefix** row reads it when the window opens and saves only `DialPrefix` with the ETag read; read-only with the
  reason for a user without Setup or Phone Extension; a 412 reads it again and says so. When the API has no record for the workstation (404),
  such a user types the prefix and OK creates the record: `updateCommSoftphone` sent without If-Match (`ApiCall.IsCreatingWithoutIfMatch`,
  only after the 404; with a record, If-Match always). Nothing of it goes into `softphone.xml`. The API writes the change's line in the Audit
  Trail with the save, the program none.
- **The softphone window:** "Extension 45" under the call and **Send ext.** (tones, enabled while connected) in the free place beside Transfer;
  a click while a call is up places nothing and shows the number with "End or hold the current call, then press Call."
  (`ISoftphoneWindowHost.ShowExtension`, `ShowNumberWhileBusy`).
- **The main window** is the `IClickToCallHost` (an instance field beside `_softphoneService`); the helpers find it among
  `Application.OpenForms`.
- **The helpers** (`OpenPmsDentalBusiness/UI/ClickToCall*.cs`, namespace `OpenPmsDental.UI`, beside `GridOD`, whose phone columns use them):
  `ClickToCall.AddToField` (the call button `UiCallButton` as a child of the text box at its right edge, a square of its inside height, the
  right margin by `EM_SETMARGINS`, Ctrl+Enter, the tool tip, the accessible description; removed again when the softphone goes off),
  `AddToGrid`, `AddToDetailsGrid` (the cell button), `AddToMenu`, `AddToDataGridView` (the query window), `CreateMenuItems`, `IsOn`.
  WPF: `WpfControlsOD/UI/ClickToCall/ClickToCallWpf.cs` (`AddToField` on `WpfControls.UI.TextBox`: a button in its grid and the text's right
  padding; `AddToGrid`; `AddToMenu`).
- **The grids:** `GridOD` gains `AddMenuItemProvider` (asked each time any of its menus opens; the items after the window's own, before
  Copy Cell Text), `GridColumn.IsPhoneNumber`, `FuncGetCellAction` with `GridCellAction` and `CellActionClick` (drawn at the cell's right end,
  hit-tested on mouse up; a double click on it is not the row's double click), and the menu key and Shift+F10 opening the focused row's menu
  at that row. The WPF `Grid` gains `AddMenuItemProvider`, `GridColumn.IsPhoneNumber` and the menu key; its menu code moved, unchanged, into
  `FillContextMenu`.
- **The windows** (slices 2 to 5; `tests/SoftphoneTests/ClickToCall/phone-places.tsv` lists every place): fields in Edit Patient (four),
  the text message window, Add Family (WPF, eight), Edit Carrier, Insurance Plan, the Insurance Verification List, Outstanding Insurance
  Claims, pending insurance review (WPF), Edit Referral (WPF, two), Edit Pharmacy, Edit Laboratory (two), Edit Contact, Edit Supplier, Edit
  Employee (wireless and the extension), Edit Clinic; details grids in the Family module (phone rows; referral rows by menu) and the
  appointment window; the appointment's menu on the schedule; patient lists with every number of the patient (Select Patient, the recall and
  reactivation lists, Confirmations, ASAP, the Treatment Finder, and question 1's Unscheduled List, Planned Appointment Tracker, A/R Manager and
  Other Appointments); marked columns in the carriers, Combine Carriers, Insurance Plans, Select Insurance Plan, Merge Plans, Insurance Pay Plans
  Past Due (the "Ph:" line), Outstanding Insurance Claims, pharmacies, laboratories, lab cases, Select Lab Case, medical lab facilities,
  contacts, suppliers, Select Employee and the commlog history; Edit Lab Case's lab list by menu; the query window's phone columns by SQL name.
- **The CRM** (slice 6): the contact window's **Call** button (CRM-1's seam) follows `CrmUi.ClickToCallDialer`, the main window's dialer
  passed by `CrmHost`: as CRM-1 left it while the softphone is off, disabled with the reason while not registered or without a number,
  enabled when ready (the contact's chart with the call); a right click on its number and on its other numbers ("Also: ...") offers Call items
  (`ClickToCallWpf.AddToElement`); marked phone columns in the inbox, the contact tabs, Calls, Voicemail and the contact picker; Add a
  number's field; the patient's Communication window's contact picker by a right click. A right click anywhere on a row of a grid with a
  marked column offers its number. The Send a text band's To line and the chart match window are exempt (`phone-places.tsv`).
- **DentalTek** (section 5): its blue link cells and dialling (Family module, appointment window, carriers, pharmacies, Select Patient) and
  the appointment menu's "Call Home Phone ..." work as before while this workstation's softphone is off; with it on, the softphone's control
  replaces them. No new DentalTek places.

## 2. Measured (section 8)

`ClickToCallGallery.PhoneFields_ShowTheSampleBesideTheButton_AndNothingMoves` measures every WinForms phone field with its button
(`ClickToCallFieldFit.txt`): an ordinary number, "(555)555-0123", shows whole in every field at 100% and 150%, and no control moves or changes
size (asserted). The longest sample, "(555)555-0123 x1234", does not fit beside the button in Edit Patient's Work, Wireless and emergency
contact fields at 150% (4 px short) and in the Insurance Verification List's read-only carrier phone (116 px) at both scales: there it
scrolls as typed text does. No field was widened: those rows have no free space on the grid (the Wireless row has Text OK; the carrier
phone shares its column), and the menu fallback would replace the text box's own Copy menu. For the owner (section 5).

The Call icon is UI-9b-1's `EnumIcons.Call` (Fluent `call` regular), already in the manifest: no new icon row.

## 3. Tests

`tests/SoftphoneTests` (it now references `WpfControlsOD` too): `CallNumberTests` (7: section 4's table, every extension form, refusals,
labels and notes, the prefix, the words, a patient's numbers), `ClickToCallDialerTests` (5: the state, the API's prefix, dialled as stored
without it and when the API is slow, a call already up, the extension, a refused number, no number in the log, the API store without the
API), `CommSoftphoneDialPrefixTests` (4, in `tests/OpenPmsApiTests` against the fake API, whose comm part now answers
`comm/softphones/{ComputerNum}`: read, saved with the ETag, 412, cleared, created without If-Match after a 404, refused without Setup or Phone
Extension, a prefix that is not valid), `CrmWindowGallery.ClickToCall` (2: the contact window's Call button in each state, and the CRM windows'
layout audit with click to call ready), `ClickToCallHelperTests` (6: the WinForms field in each state with Ctrl+Enter and no listener left, the list grid's menu order, the
details cell button, a phone column, the WPF field and grid menu), `ClickToCallAuditTests` (2: every phone place of the source in
`phone-places.tsv`, 330 rows: covered or exempt with the reason; a pending row fails since slice 6), `SoftphoneWindowTests` (the layout
audit and gallery with five new states). `tests/UiRefreshTests/ClickToCallGallery` (the gallery, opt-in; the fields' fit). No window of appendix A
used Ctrl+Enter before.

Results: see section 5.

## 4. Galleries

The gallery folder `crm3c-gallery` in the build PC's temp folder (`before`, `after`, `index.txt`): the before pictures from a build of
`main` at 20e235d27 (after CRM-1b's fixes and CRM-2; nothing attached), the after pictures in the states off, ready and not registered, at
100% and 150%, for each window class of section 12 and the CRM windows (`CrmWindowGallery` with `OPMS_CRM1_CLICKTOCALL`). **off equals
before pixel for pixel** in all 48 pairs (compared). The softphone windows from `SoftphoneWindowTests`
(`OPMS_SOFTPHONE_GALLERY`) with Setup > Softphone's dial prefix and the new softphone lines. The owner approved the galleries on
2026-11-30: rows `G-CRM-3c` in `tests/WindowChecksTests/UiApproved/approved.tsv`.

## 5. Results and open points

Results (2026-11-30, this PC, slices 1 to 6 on `main` at 20e235d27): the full build of `OpenDental.Local.slnf` (x64, analyzers on) passes.
The Core gate: 129 assemblies, 11,894 tests, 11,753 passed, 140 skipped, 1 failed; `-Mode Full`: 133 assemblies, 12,138 tests, 11,992 passed,
145 skipped, 1 failed. The one failure
in both is `M2MISCTests.Cancel_RunParallelPool_StartsNoFurtherAction_NoWriteAfterTheCancel_ParentStops` (the progress window's fixed wait
for a parallel pool under the runs' load; nothing of this package), which passes run alone (3 of 3). SoftphoneTests 66: 51 passed, the 15
skipped are CRM-3a's live tests without `opms_sip.dll` and the opt-in pictures. `element_inventory.py --check`,
`colour_literals.py --check` and `check_doc_links.py` pass; GridRulesTests and FinalSweepTests pass (no window changed size but Setup >
Softphone, laid out by code, which is taller by its dial prefix row).

For the owner:

- The longest sample does not fit in four fields (section 2): accept the scroll, or widen those fields in a layout change of their own.
- The dial prefix is read when a number is dialled (no copy kept): a slow API delays the call by at most 3 seconds, then the number is
  dialled as stored.
- The Send a text band's To line shows the number the text goes to and has no Call item (the design does not list it; the contact window's
  Call button is beside it).
