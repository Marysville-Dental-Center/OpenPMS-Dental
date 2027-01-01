# Port note: CODES-SEVERAL, several procedure codes chosen at once

Design: [choose-several-codes.md](../specs/choose-several-codes.md). Asked for by staff. No setting, no schema change.

- `OpenPmsDental/Logic/ProcCodesChosen.cs` (new): the chosen codes in their order. `Take` is told what the list shows and what is selected
  of it, and says nothing of the codes that are not shown.
- `FormProcCodes` with `CanAllowMultipleSelections`: the line and Clear under the list (added at Load, only then), and
  `ListProcedureCodesSelected` in the order of choosing instead of the list's. A fee can still be typed there by a user who may
  (`EditableInMultiSelect`).
- `ControlChart.EnterCodes`: what `ProcButtonClicked` did, also for codes that were chosen without a button. The quadrants by turns stay the
  button's.
- `OpenPmsDental/Logic/CodesLeftOut.cs` (new): the chosen codes that were not entered, said now or at the same user's next sign-in. A
  procedure button goes on after a step without an answer, as before.
- `FormApptEdit.AddSeveral`, with `AddWithoutWindow` (the quick list's way) and `AddWithWindow` (Add's way). A quick add that the OpenPMS API
  refuses shows the reason in a message; it came as an unexpected error before.
- `AutoNoteProcCodes.AddCodes`: matched by Code Groups' `ProcCodeRanges`, as the arrival is.
- `FormApptProcs`, which nothing opens, is as it was.

Tests: `ODOPTSTests/SeveralCodesTests`, `SeveralCodesSetupTests`; `OpenPmsApiTests/ChartSeveralCodesTests`, `AppointmentSeveralCodesTests`.
Gallery **G-CODES-SEVERAL** (`UiRefreshTests/SeveralCodesGallery`): Auto Note Edit and the list, before and after, at 100% and 150%.
