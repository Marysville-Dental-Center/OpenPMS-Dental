# ALERT-OPEN: alerts that open a setup window, an appointment or a patient; the Alerts window's tabs (built)

The design: [alert-open-targets.md](../specs/alert-open-targets.md), with its [mocks](../specs/alert-open-mocks/README.md); the owner's
answers of 2026-12-19 ("Build all 3", "Keep line breaks", tabs "By what to do"). The specification's values came in OpenPMS-Dental-API
`7b3811e` and `b63bd9c`; the pin (`a88010b`) carries them. No schema change; the generated client is unchanged.

## Done

- **`AlertList`** (logic without a window): the actions **OpenSetup** (`ActionKeys.SetupWindow`, each of its 17 values compared exactly),
  **OpenAppointment** (`AptNum`) and **OpenPatient** (`PatNum`), with the window each names under Open. A value this build does not know,
  or the number a window needs missing or 0, keeps today's Open (the alert's `Resource`, `RunNum` or `JobNum`). The tab of each kind and of
  each program alert's window (`GetTab`), the rows a tab counts (`IsCounted`: an unread program alert, an open workflow alert, this
  computer's update notice; an acknowledged one is listed but not counted) and the window's name broken after its comma
  (`GetWindowLines`).
- **Line breaks:** `WorkflowView.CleanLines` keeps an alert's title and detail on their lines in the details and in View Details (CR, LF
  and CRLF become new lines, other control characters removed, 200 and 2000 characters); `CleanOneLine` puts the grid's Description on one
  line, a break a space. `ApiTls.CleanText` is unchanged.
- **The Alerts window:** tabs over the list (**All**, **Claims**, **Patients and appointments**, **Setup**, **Jobs and system**), each with
  its count, All selected on open; the one grid moves onto the selected tab's page and lists its rows; Mine filters every tab; the empty
  title band over the list is gone. The right-hand column is 20 pixels wider and the line under Open 6 pixels taller, so every window's
  name fits on its lines at 100% and 150%; the list is 15 pixels narrower, the details box keeps its size and the window its size. A new
  scale (the window moved to a screen of another dpi) measures the rows again.
- **`FormOpenDentalWorkflow.OpenWorkflowAlert`:** one case per window, each checking what its menu checks (the menu's own handler where
  it is the same window), saying so when the record is gone, and reading the alerts again soon after a window that can settle one.
  Edit Clearinghouse opens through `FormClearinghouses.ShowEditForHq` (the practice's row, with its clinics' rows, as the list's
  double-click). Edit Carrier opens read-only without CarrierEdit (the window's own check), as from the carrier list.
- **Gallery** (`AlertOpenGallery`, FitGallery states `FormAlerts#alertopen-all`, `-setup`, `-claims`): the window before and after at
  100% and 150%, the list's and the tabs' text painted at the screen's dpi as in the mocks. The how-to's `howto-alerts-tabs.png` is the
  Setup tab at 100%; `howto-alerts-window.png` was drawn again with the tabs. Approved by the owner as G-ALERT-OPEN on 2026-12-19
  ([owner-questions.md](../decisions/owner-questions.md#g-alert-open-approved-a-secondarys-eob-not-warned-as-unprintable-2026-12-19));
  its after pictures are rows of approved.tsv.

## Differences from the design

- **Edit Clearinghouse's row:** the design says `HqClearinghouseNum` 0; the program's own practice row is the one with `ClinicNum` 0
  (its `HqClearinghouseNum` is its own number). The program opens the clearinghouse when it is that row and says it was deleted otherwise.
- **Scheduled Processes:** its menu checks no permission; the alert's Open checks Setup, as the design's table says.

## Tests

- `AlertOpenTests` (OpenPmsApiTests): every SetupWindow value and its window, the records' numbers, a missing key, an unknown value and an
  unknown Action keeping today's Open; the tab of every `AlertOpenKind` and every `FormType`; the tabs' counts; the window's lines; the
  line breaks kept in the details and made spaces in the grid; the cases in `OpenWorkflowAlert` with their permissions and their
  "has been deleted" messages, read from the source.
- `AlertsWorkListTests` (UiRefreshTests): the tabs list their rows with their counts, the grid on the selected page, Mine on a tab; every
  window's name fits the line under Open at 100% and 150%.
- The layout snapshot (`layout-snapshot/7.tsv`) records the window's new bounds.
- A targeted run: `OpenPmsApiTests`, `UiRefreshTests`, `WindowChecksTests`, `BrandTests`, `MaintenanceTests`, `ReleaseFlowTests`.
