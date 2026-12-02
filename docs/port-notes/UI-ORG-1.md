# Port note: UI-ORG-1 (the program's additions brought into line with where UI elements go)

Why: the owner, 2026-12-02, asked for an organization strategy for the UI and answered the design's questions the same day
([owner-questions.md](../decisions/owner-questions.md)). Design: [where UI elements go](../specs/ui-organization.md), section 4.9 (rows
#3, #4, #6 to #10, #13, #20, #21, #23 and #31; not #12, question 5: "Keep both"). Phone stays in the menu bar (question 6). No transition
is kept for 0.2's places ("no backwards compatibities needed"). Open Dental's own elements are not moved, renamed, hidden or reordered (U11).

## What moved where

| # | Element | Before (0.2 and main) | Now |
|---|---|---|---|
| 6 | Workflow's daily part (Alerts, Runs, History) | Setup > Manage > Workflow, one window of six tabs | **Workflow** button in the Manage module's Daily group (after Maintenance, the free place in the right column); the window shows only Alerts, Runs and History |
| 6 | Workflow's setup part (Jobs, Templates, Settings) | the same window | **Setup > Manage > Workflow**, the window titled Workflow Setup with only Jobs, Templates and Settings |
| 7 | Workflow alerts (n) | end of the main toolbar; shown after the first poll answered | after the program links' buttons, beside Inbox; shown from sign-in with an API address and the alert check on; "(?)" with the reason as its tool tip until a count is known; opens the daily window on Alerts |
| 8 | Workflow history (Family right-click) | shown while workflow was served and the user could see history | shown with an API address; opens the daily window on History |
| 10 | Inbox (n) | after Popups, before the program links' buttons | after the program links' buttons, with Workflow alerts |
| 3, 13 | The CRM's Communication settings | Setup > OpenPMS API > Practice settings | **Setup > CRM**, under the refresh settings; one Save sends each value to its owner (the refresh settings to `forksetting`, the Communication settings to the API with their `ETag`, the API first so a refusal keeps the window open) |
| 3 | Setup > OpenPMS API > Practice settings | the Communication section | kept for the API's other parts (API-SET); hidden, with Setup > OpenPMS API (its only item), until API-SET adds its first section (owner, 2026-12-02: "Hide until API-SET (Recommended)"; `ApiPracticeSettings.CountSections`, `IsMenuShown`) |
| 20, 21 | Inventory tracking's setup, default materials | Supply Inventory's Inventory menu only | also **Setup > Manage > Inventory** (Inventory Setup, with a new **Default Materials...** button); Supply Inventory's entries stay as the shortcut |
| 23 | Supply usage report | Supply Inventory's Inventory > Usage Report only | also **Reports > Standard**, Lists, **Supply Usage**, in its alphabetical place |
| 31 | Camera settings | the camera session's Camera settings... only | also **Setup > Imaging > Camera**: an ordinary window (Camera Setup) with a camera session for the settings alone (no patient, nothing saved; a press or R says so), which opens Camera settings once the camera is open; the Imaging module's session ends first (one program at a time uses the camera) |

## What is now shown instead of hidden (U8; answer 4)

Decided at sign-in from the API address alone, never after a background check: the **CRM** module, **Inbox**, **Communication** (Family
and Chart), **Setup > CRM**, Workflow's entries and **Setup > Front Desk Devices**. Setup > OpenPMS API is the one exception, by the owner's
answer: hidden while it has nothing to edit. When they cannot work:

- The CRM module shows an empty state in its body (`CrmEntry.GetUnavailableText`: asking, not answering, not served), as the Workflow
  window's does; its **Refresh** asks again (`CrmHost.Recheck`); the host's timer still rechecks an unanswered API and now also shows "not
  served" when the answer changes. **Communication** says the same in a message.
- A missing permission does not hide anything: the module click and Inbox say "Not authorized for Communication Contacts", Front Desk
  Devices for Security Admin (`Security.IsAuthorized`'s message). No API session is opened for a user without
  Communication Contacts, as before.
- A Workflow window whose part has no tab for the user says so (`WorkflowUnavailable.TextNoTabDaily`, `TextNoTabSetup`).

## The code

- `OpenPmsDentalBusiness/Api/Workflow/WorkflowEntry.cs`: `WorkflowPart`, `WorkflowTab` (moved from the window), `GetTabs`, `GetPart`,
  `GetTitle`, `IsTabShown`, `IsToolBarButtonShown(hasAddress, alertCheckSeconds)`, `GetUnavailable(..., part)`. `WorkflowView`: the count's
  tool tip before the first answer and when not served.
- `OpenPmsDentalBusiness/Api/Comm/CrmEntry.cs`: when the CRM's entries are shown and what the module says.
- `OpenPmsDentalBusiness/Misc/ForkStandardReports.cs`: where a fork report goes in a standard reports list.
- `FormOpenDentalWorkflow.cs` (one window per part), `FormOpenDentalCrm.cs` (`CrmShowEntries` at sign-in, `CrmShowState`),
  `FormOpenDentalSetupEntries.cs` (Setup > Manage > Inventory, Setup > Imaging > Camera), `FormOpenDentalMenus.cs`, `FormOpenDental.cs`
  (`LayoutToolBar`, `RefreshMenuFrontDesk`, the CRM module case), `ControlManage` (`butWorkflow`, `ActionOpenWorkflow`,
  `SetWorkflowShown`), `CrmHost` (`IsChecking`, `GetUnavailableText`, `Recheck`), `CtrlCrm` (`ShowUnavailable`), `FrmWorkflow` (the part's
  tabs and title), `FrmCrmSettings` (the Communication settings), `FrmApiPracticeSettings` (kept for API-SET, its note removed), `ApiPracticeSettings.IsMenuShown`, `FormInventorySetup`,
  `FormReportsMore`, `ControlCameraSession` (`StartSetup`), `ControlImages` (`EndCameraSession`).

## Tests

- `WorkflowEntryTests` (the parts, their tabs and titles, a part without tabs, the toolbar's rule), `CrmEntryTests` (shown by the address;
  each reason), `UiEntryPointTests.SupplyUsage_TakesItsAlphabeticalPlace`.
- **Section 6.2's test, built:** `UiEntryPointTests` with `tests/UiRefreshTests/UiEntryPoints/entry-points.tsv` (23 program entry points)
  and `od-elements.tsv` (Open Dental's elements of the main menu, the main toolbar, the module bar and the Manage module's Daily group, in
  their order), read from the source: an unlisted program element, an Open Dental element moved, renamed, reordered or gone, two homes or two
  shortcuts of a feature (but the owner's exception), more than three counts or counts not together after the program links, a visibility
  that is not a local fact, and a right-click or window entry whose text is not in its file fail. Calling each visibility condition with
  the API unreachable is left to the entry tests above.
- `WorkflowWindowGallery` and `CrmWindowGallery`: the parts' windows, Setup > CRM (with the API down), Practice settings and the module's
  empty states in the layout audit (which passes) and the gallery.

## The gallery

Before (main 22c24d349) and after, at 100% and 150%, in `%TEMP%\uiorg1-gallery\before` and `\after` with `index.txt`:

- WinForms, drawn here by `UiOrgGallery` (`OPMS_UIORG1_GALLERY`, `OPMS_UIORG1_SIDE`, `OPMS_UIORG1_SOURCE` for main's source): the Setup
  menu and its Manage, Imaging and OpenPMS API submenus drawn open (for a user with Setup, without Security Admin, before the CRM check), the
  main toolbar, the Manage module's Daily group, Inventory Setup and Reports > Standard.
- WPF, drawn once the build machine's session was connected again over Remote Desktop (the first runs found it disconnected, where WPF
  draws nothing): both Workflow parts (the daily window's Alerts, Runs and History; Workflow Setup's Jobs, Templates and Settings) against
  main's one window of six tabs (OPMS_API2_GALLERY, Gallery_Workflow_At100And150, main's build for before), Setup > CRM with the
  Communication settings and with the API down against main's Setup > CRM and Practice settings, and the CRM module's empty state (asking,
  not answering, not offered; OPMS_CRM1_GALLERY with OPMS_CRM1_STATE). The audit of these pictures moved the daily window's Alerts tab
  first (where the window opens) and made Setup > CRM shorter (520 to 390), so its grid leaves no dead space.
- The Camera Setup window needs a camera; not drawn. Its contents are the camera session (unchanged but for its banner and hint) and the
  unchanged Camera settings window.
- How-to pictures: howto-inventory-setup.png (Default Materials), howto-workflow-jobs.png (now Workflow Setup's three tabs) and the new
  howto-crm-setup.png in the CRM how-to; the Practice settings picture was removed.

**The owner approved the WinForms half of the gallery** (2026-12-02, "approve gallery"): the Setup menus, the main toolbar, the Manage
module's Daily group, Inventory Setup and Reports > Standard. The owner approved the WPF half the same day ("approve WPF"): rows `G-UI-ORG-1` in `approved.tsv` for both halves.

No rows are added to `approved.tsv` in this package.
