# Port note: CHART-PATNUM, the patient number in place of the chart number; the claim number in Account

Design: [patient-number-shown.md](../specs/patient-number-shown.md). The owner, 2026-12-19: "I want to use PatNum everywhere, instead of
Chart number. Whenever it's showing chart number, switch it to patient number. For claims, each unique claim has a claim number, i want that
claim number to be show in the acount module under the claim. Just like how Payment has payment number." On cards: everything staff see; the
claim number with the payment numbers' setting; "Build it" (decision record: [owner-questions.md](../decisions/owner-questions.md)).

## What changed

- **Title bar** (`PatientL`): Show ID in title bar's ChartNumber (2) shows the patient number, as PatNum (1) does. Setup > Preferences >
  Main Window lists None, Patient number, Birthdate (`UserControlMainWindow.GetShowIdIndex`, `GetShowIdValue`); a stored 2 reads as Patient
  number and is saved as 1 the next time the page is saved. The plug-in hook after the chart number is gone with it.
- **Print Progress Notes** (`ControlChart`): the heading is the name and the patient number.
- **Appointments** (`Appointments.GetPeriodApptsTable`): the view elements ChartNumber and ChartNumAndName show the patient number; Setup >
  Appointment Views names them "Patient number" and "Patient number and name" (`EnumApptViewElement`'s descriptions).
- **Label menu** (`FormOpenDental.menuLabel_Popup`, without custom label sheets): "Name, ChartNumber" is not offered; "Name, PatNum" prints
  the patient number. `LabelSingle.PrintPatientLFChartNumber` and its internal sheet stay for a practice's own use.
- **Family, Patient Info** (`ControlFamily`): "Patient Num", the patient number, is always the first row, in bold (the owner on the gallery,
  2026-12-20: "patinet number needs to be more obvious, should be the first one, then patient last name and so on"); the Chart Num display
  field no longer adds a row.
- **Printed statements** (`FormRpStatement`, `SheetFiller`'s accountNumber): the patient number always. Account Numbers use stays for the
  electronic statement services (ClaimX, EDS, POS), labelled "E-statement account numbers".
- **Imaging**: capture recovery's patient line "(patient 7, Archived)" (`CaptureRecoveryText.GetPatientLine`); the camera bar "Patient 7".
- **Account** (`AccountModules`): a claim's row (a preauthorization's too) gets "Claim Number: 456" on a line of its own when
  `AccountShowPaymentNums` is on; the setting reads "Show payment and claim numbers".

Nothing in the database changes; no fork step.

## Tests

- `BACCTTests` `PatientNumberShownDbTests`: Account's claim row with the setting on and off; the appointment elements' text (never the
  chart number); the windows' texts in their source.
- `ImagingCaptureTests` `CaptureRecoveryFilerTests`: the recovery line's patient number.
- Gallery G-PATNUM (`UiRefreshTests` `PatNumShownGallery`, opt-in): Family's Patient Info, Account's claim row and the two Setup pages,
  before and after, at 100% and 150%.
