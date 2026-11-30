# Port note: CRM-1b (the CRM module's flow after the practice's CRM website)

Why: the owner, 2026-11-29: "For CRM UI. Make it close to the CRM website. That's what the staff is familiar with." and "doesn't have
match 100%, but flow navigation should be very samiliar". Design: [crm.md](../specs/crm.md) section 12 (12.1 to 12.14), with the owner's
answers of 2026-11-29 (12.15, "All as recommended"), which override the sections where they differ. After [FORKSET](FORKSET.md) and
[API-PIN2](API-PIN2.md). How-to: [work leads and the follow-up inbox in the CRM](../how-to/use-the-crm.md).

## What it does

- **The pin moved again** (step 1) from `229bce5d` to the specification's `main` at `8488901ba236a6a0e973bb255eb8b8c62c17aab3` (bundle
  SHA-256 `9fb8aabc...`, `tools/api-client/spec-pin.txt`), regenerated with `python -P tools/api-client/generate_api_client.py` and
  `--check`. Both bundles were compared for every operation the program lists and every schema they reach: only `CommSettings` changed
  (`TextPollSeconds`, nullable, 15 to 3600); `listWorkflowJobTypes` changed only in its description. `notifyCommText` is not added (the
  practice's website calls it). `CommClient.UpdateSettings` sends `TextPollSeconds` and may set it back to no value
  ([openpms-api-mode.md](../specs/openpms-api-mode.md) 3.12).
- **The logic out of the windows** (`OpenPmsDentalBusiness/Api/Comm/CrmFlow.cs`, no window, no database, no static state):
  `CrmContactQuery` (a status tab and its filters to `listCommContacts`, the Reached, Booked and source filters only when served),
  `CrmStatusRow` (the Status buttons, which is pushed, the press's classify request, the patient line and its corrections, the chart line,
  Add to Open PMS for New and Lead only), `CrmInboxStrip`, `CrmInboxAge` (the wait's words and colour from a `TimeProvider`, the server's
  clock offset and the API's two thresholds), `CrmClosedWords` (How, and Recently closed per item), `CrmEmptyState`, `CrmLiveCalls` (the
  band and the call bar), `CrmSyncRows`, `CrmPager` (Previous and Next), `CrmContactUpdates` (Assigned to and Follow up saved apart) and
  `CrmInboxBoxWait`; the words of 12.10 in `CommFormat` (statuses, their meanings, the reasons in two groups, Reached and Booked, the
  History's What and its changes).
- **The module** (`CtrlCrm`): Refresh and the banner (with **Sync status** to the Sync tab when a source is behind or down) above the tabs
  **Inbox (n)**, **Lead**, **Patient**, **Not going ahead**, **Spam**, **Business**, **All**, **Calls**, **Voicemail**, **Sync**; it opens on
  Inbox. The Inbox tab: **On a call now** (read every 10 seconds while on screen and the user is active, one read shared by every window
  that shows it), the view row (**Needs attention** / **Recently closed**, the order, CRM-1's Why and Assigned to, "Updated"), Needs
  attention in the website's columns with the wait's amber and red rows and "Overdue", the strip (Lead, Patient, Spam, Business, Open, Mark
  handled or Add note, Not a fit) and the boxes in place, Recently closed per item with How and By and Reopen of the selected item; the
  refresh waits up to two minutes while a box is open and keeps the box's SeenAt. The six contact tabs share one list and its filters (two
  rows that wrap where the module is narrow), the website's columns and sorts, Previous and Next, Add a number, and the empty lists'
  words with Search all contacts and Add (number). Calls and Voicemail as CRM-1; Sync lists each source the API reads.
- **The contact window** (`FrmCrmContact`, 1040 by 660): the header (the name in the title size, the number, Call; Status, Reached,
  Booked and STOP labels in token colours with their meanings; where the name came from, other numbers, the open inbox reasons; the message
  line; the Status toolbar with **Why not going ahead...** as a drop-down of the reasons in their two groups; the patient line and its
  corrections; Assigned to with Save and Follow up with Set and Clear, each saved alone with the window's ETag; the chart link and Unlink,
  or **Add to Open PMS...**), **History** on the left (the call bar, Add a note with Save note and Put in inbox, the entries, the strip with
  Add note, Edit, Earlier versions..., Play, Stop, Got their number?, Previous and Next, and its box in place) and **Details** on the right
  (Save details sends only what changed; refused fields marked; Merge...). The contact for callers with no caller ID: New, Spam and
  Business only, its two lines instead of Assigned/Follow up and Details.
- **Add to Open PMS** (`FrmCrmPatientMatch`, reworked): the new chart and what it will carry, the charts that may be them with Link to this
  chart and Other patient..., Create a new chart; a missing permission hides its button and says so. **Earlier versions**
  (`FrmCrmNoteVersions`) keeps CRM-1's note dialog's list; `FrmCrmNoteEdit` and `FrmCrmInboxAction` are retired (their features are in the
  boxes in place). **Add a number** is CRM-1's Add contact with the website's words.
- **Setup > OpenPMS API > Practice settings** (`FrmApiPracticeSettings`, API-SET's first section, [openpms-api-mode.md](../specs/openpms-api-mode.md)
  3.10): Setup or Security Admin on a computer with an API address; its **Communication** tab built from `ApiSchemaFields.CommSettings` by
  API-1's `ApiSettingsEditor`, which learned a list row (`ApiSettingKind.TextList`, one item per line, each once without regard to case),
  edited in `FrmApiSettingEdit`. `ApiPracticeSettings` reads the capabilities and the settings and saves the changes with their ETag.
  Setup > CRM keeps only the program's two settings (FORKSET).
- `ToolBarButton.SetTogglePushed` sets a toggle button's state from code (the Status buttons and the strips show the contact's state).

## Choices the build made where the design left one open

1. **The Patient tab** sends `Stage=Patient`. The specification names `Patient` among `listCommContacts`' stages but says only for
   `Classify` that it means either kind of patient; the design reads it so for the list, and the fake API does. To confirm with the API.
2. **A note under its call or text** is a row of its own, indented, "author, time, edited: text", wrapping: the WPF grid draws no note
   rows. It stays selectable, so Edit and Earlier versions act on it.
3. **The call waiting for its note** (the call bar, "No note yet", the box that opens by itself): the timeline does not say which call an
   open `CallNote` item is about, so it is the newest inbound call staff answered that has no note.
4. **Nothing moves under the pointer:** the band of each box in place is kept under its strip whether a box is open or not.
5. **Previous and Next** on the contact tabs, the inbox's two lists and the History; Calls and Voicemail keep More (12.4.1: unchanged).
6. **Latest** shows the API's `LatestInboundSummary`; a row waiting only for a call's note without one says "Answered: needs a note". The
   note of a contact staff put in, and who answered a call, would need a read per row and are not shown there.
7. **The email left off** is said before Create when a listed chart matched on the email; the API's `EmailLeftOut` after the create is
   said again.
8. **Refused details**: the field's label turns Danger and the reasons are listed under Save details (one place on the grid), not under
   each field.
9. **No wait colours** when the server does not serve `getCommSettings`: the program keeps no copy of the thresholds (12.15, answer 5).
10. **Reached and Booked** filters and columns appear once the server's contacts carry the facts; the source filter and sort when it
    serves the practice's list.
11. **Recently closed** reads the call that closed an item (one `getCommCall` per such row shown, each once); a text reply says "staff
    texted them at" the item's close time until CRM-2 (12.9).
12. The contact window is 1040 by 660 at 100% (CRM-1: 600), 990 at 150%, inside a 1080-pixel screen.

## Tests

- `tests/OpenPmsApiTests/CommLogicTests`: each class of 12.7 without a window (the queries for each tab, All with Status, the filters only
  when served; the Status row for each status and the no-caller-ID contact, Not going ahead without a reason, the corrections for each
  linked kind; the strip for each reason mix; the wait's words and colour at each threshold with a fixed clock and the server's clock ahead;
  How for each resolution and Recently closed per item; the empty states; the live calls' rows, stale and off, and the call bar; the Sync
  rows; the pager; the changed words).
- `CommClientTests` against the fake API: `TextPollSeconds` set and cleared; the Patient tab listing both kinds and the facts filters sent;
  the band and the call bar from live calls and Add and open; the pushed sort button pressed again sending the classify again, and a
  correction with `IsCorrection`; Assigned to and Follow up each sent alone with the window's ETag; Put in inbox from the note box and a note
  on a text; Recently closed per item and Reopen of the selected item; the refresh waiting at most two minutes for an open box and its
  SeenAt kept. `FakeCommApi` learned `Stage=Patient` and `TextPollSeconds`.
- `CrmWindowGallery`: the layout audit of the 45 states of 12.13 (every control inside its container, no overlap, no text cut), everywhere;
  the retired dialogs' states are gone.
- `element_inventory.py` regenerated (`--check` passes); `colour_literals.py --check` passes.

## The gallery

`CrmWindowGallery`, `OPMS_CRM1_GALLERY`: "before" is CRM-1's 19 states drawn from the code before this package; "after" CRM-1b's 45
states, each at 100% and 150%. The audit of the first drawing found and fixed: Recently closed's How cut and its Note squeezed (fixed
widths and a horizontal scroll bar), the Contact and Heard of us columns wrapping, an empty contact list moving Open away, the "what the
chart will carry" list scrolling, the merge picker's last column cut, the strip of the History not following a row selected by code, the
practice settings' modified time shown as its JSON, and rows not selected in the gallery's inbox states. The review of 2026-11-30 found two
more, fixed and drawn again (58 of the 90 after pictures: every inbox state but the empty ones, the contact tabs with rows, Calls, Voicemail,
sync-down and every contact window state):

- **Needs attention's Waiting and Since were off the right edge** at the module's default size (1100 wide at 100%), behind the horizontal
  scroll bar. Every column of the three CRM lists now shows at that size in the website's order (`CrmGridFit`): the fixed columns are as
  wide as their usual content, one is the fill column (Needs attention: Latest; Recently closed: How; the contact tabs: Heard of us), rows
  are one line, a longer text is cut with an ellipsis and is whole in the cell's tool tip, and the times in narrow columns are compact
  ("9:35 AM" today, "Nov 28 10:00 AM" this year, `CommFormat.CompactDateTimeText`). No horizontal scroll bar on those lists.
- **Stop was enabled with nothing playing** (the contact window's History strip, Calls and Voicemail): it is enabled only during playback;
  `CommSoundPlayer.PlayingChanged` says when a sound starts and ends (the natural end on the output's thread, marshalled to the window's). The owner approved the gallery on
2026-11-30 (12.14, step 9): its 90 pictures are rows `G-CRM-1b` in `tests/WindowChecksTests/UiApproved/approved.tsv`. The how-to pictures are
`docs/screenshots/howto-crm-inbox.png`, `howto-crm-leads.png`, `howto-crm-contact.png`, `howto-crm-add-to-open-pms.png` (replacing
`howto-crm-make-patient.png`) and `howto-crm-practice-settings.png`, at 100%.

```powershell
$env:OPMS_CRM1_GALLERY = "$env:TEMP\crm1b-gallery\after"   # crm-<state>-100.png and -150.png; OPMS_CRM1_STATE draws one state only
$env:OPMS_UI_DOC_SCREENSHOTS = "docs\screenshots"            # the how-to pictures
vstest.console.exe tests\OpenPmsApiTests\bin\Debug\OpenPmsApiTests.dll /Platform:x64 /TestCaseFilter:"FullyQualifiedName~CrmWindowGallery"
```

## Results

- Full build of `OpenDental.Local.slnf` (Debug, x64, analyzers on): 0 errors.
- `toolsun-tests.ps1 -Mode Core -Platform x64 -RequireBuildOutput` (2026-11-30): 129 assemblies, 11,812 tests, 11,671 passed, 139
  skipped, 2 failed: M2MISCTests' `Cancel_RunParallelPool_StartsNoFurtherAction_NoWriteAfterTheCancel_ParentStops` (a timing test this
  package does not touch; 98 of 98 when run again) and UiRefreshTests' `Frms_PreviewKeyDownEnter_DoesNotRunBesideAFocusedButton`, which
  lists the windows whose PreviewKeyDown looks at Enter: the contact window's History box (Enter on its own text box saves) was added to
  its reviewed list. Then `-Mode Targeted -Include UiRefreshTests,OpenPmsApiTests`: UiRefreshTests 441 (413 passed, 28 skipped),
  OpenPmsApiTests 164 (158 passed, 6 skipped: the opt-in galleries and pictures), NoHqTests 143 passed.
- `element_inventory.py --check`, `colour_literals.py --check` and `check_doc_links.py` pass. The `-Mode Full` run that 12.12 asks for
  for a UI change was not run (the migration and adoption suites; nothing of this package touches the database).

## Not done here

- Texts (CRM-2), who is calling and placed calls (CRM-3b), click to call (CRM-3c: Call stays the seam), the event stream, desktop
  notifications (12.15, answer 6).
- API-SET's other sections (forms, online scheduling, patient self-service).
