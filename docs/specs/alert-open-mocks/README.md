# ALERT-OPEN mocks

Pictures of the Alerts window's tabs in the [ALERT-OPEN design](../alert-open-targets.md#tabs-by-what-to-do), made for the owner to review
before the build. Each "after" picture is marked "MOCK: NOT BUILT"; each "before" picture shows the program as it is. Orange outlines with
numbers point at each change, explained in the band under the picture. Every picture is at 100% and at 150% (`-150`).

| Window | Files | What it shows |
|---|---|---|
| Alerts, today | `alertopen-before.png`, `alertopen-before-150.png` | A mixed list of ten: three claims alerts (one acknowledged), an appointment and a patient alert, two setup alerts, a job run, a maintenance reminder and one program alert (radiology orders). |
| Alerts, All tab | `alertopen-all-after.png`, `alertopen-all-after-150.png` | Tabs over the grid: All (9), Claims (2), Patients and appointments (3), Setup (2), Jobs and system (2), counting open alerts (the acknowledged ERA alert is listed but not counted). Mine unchanged; the same rows and selection. |
| Alerts, Setup tab | `alertopen-setup-after.png`, `alertopen-setup-after-150.png` | Only the two setup alerts, the aging one selected: the line under Open reads "Window to open: Preferences, Account - General", and the details show the alert's two-line detail with its line break kept. |

## How they were made

`tests/UiRefreshTests/AlertOpenMocks.cs` (opt-in `OPMS_ALERTOPEN_MOCKS`) draws the real Alerts window at 100% and 150%, never shown and with
no database (the window needs none), with fictional alerts handed to it as the main window hands them over (user Sam Rivera, linked to the
provider DOC1). For the after pictures the test puts the program's own tab control (`OpenPmsDental.UI.TabControl`) in the grid's place
and moves the grid onto its page; for the Setup tab it lists only the setup alerts and sets the line under Open and the details as the build
will. The window keeps its size; FormAlerts itself is not changed. At 150% the grid and the tabs are painted at 144 dpi, as on a 150% screen.
