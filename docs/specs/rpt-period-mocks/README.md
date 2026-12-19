# RPT-PERIOD mocks

Pictures of the [RPT-PERIOD design](../report-periods.md), made for the owner to review before the build. Each "after" picture is marked
"MOCK: NOT BUILT"; each "before" picture shows the program as it is. Orange outlines with numbers point at each change, explained in the
band under the picture.

| Window | Files | What it shows |
|---|---|---|
| Reports > Standard | `rptperiod-reports-before.png`, `rptperiod-reports-after.png` | A box under the menu, "Every report opens with this period": [<] [Today] [>], From and To. |
| Payments (a day sheet with two calendars) | `rptperiod-payments-before.png`, `rptperiod-payments-after.png` | The period row above the calendars, This week chosen: the calendars show Sunday to Saturday. |
| Production and Income (More Options) | `rptperiod-prodinc-before.png`, `rptperiod-prodinc-after.png` | The This button becomes the Period box between the same arrows; From and To stay. |

## How they were made

`tests/UiRefreshTests/RptPeriodMocks.cs` (opt-in `OPMS_RPTPERIOD_MOCKS`) draws each window at 100% on DocScreenshots' fictional practice in
a scratch database, as it is and again with the period row (`ControlReportPeriod`, the control the build will use) put in by the test; the
windows themselves are not changed. The 150% pictures come with the build's gallery.
