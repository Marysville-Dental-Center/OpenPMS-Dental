# Port note: FB-2d-1, windows beside the program (registry, Perio Chart, Lab Case, Edit Claim)

Step FB-2d-1 of package FB-2d. Design: [fb2d-windows-beside-the-program.md](../specs/fb2d-windows-beside-the-program.md) (sections 4, 5, 7,
3.1 for Perio Chart full screen and 3.2 for Edit Claim's lock), approved by the owner on 2026-12-02 and 2026-12-03. It replaces step 6 of
FB-2a (Edit Claim in its own window, [fb2-chart-notes-and-claims.md](../specs/fb2-chart-notes-and-claims.md), 4.3). Built in parts, each
its own commit on `main`:

| Part | What | State |
|---|---|---|
| A | `PatientWindows`, the main window's question before a patient change, log off and close; Perio Chart and Lab Case beside the program; the Ortho Chart under the same rule | Built |
| B | Perio Chart full screen with the larger chart (3.1) | Built |
| C | Edit Claim beside the program, with the one-person lock (3.2) | To do |

## Part A

- `OpenPmsDental/Logic/PatientWindows.cs` (new): `IPatientWindow` (patient, kind, record, unsaved edits, save and close, close, bring
  forward) and the registry: one window per record (`TryBringForward`, `Add`), `TryLeavePatient` (rule 5) and `TryCloseAll` (rule 6). With
  Cancel offered, a Cancel or a refused save stops the switch and nothing is closed by it; the windows without unsaved edits close only
  after the last answer. Without Cancel (the patient already changed elsewhere) a refused save keeps that window open, and nothing unsaved
  is ever closed without the user's Yes or No.
- `OpenPmsDental/Logic/PatientWindowOfForm.cs` (new): an existing window as an `IPatientWindow` through delegates, and `Show`: in the
  taskbar, not owned by the main window, centred on it, titled "<title> - <patient>". The patient's name is added after the window's own
  Load, so it never passes through translation (which could store it in the translation table).
- `OpenPmsDental/Logic/BesideProgramWindows.cs` (new): `ShowPerio` (one per patient; it always saves on close, so it never asks) and
  `ShowLabCase` (one per lab case; a new one is still deleted when closed without saving). The module refreshes after the window closes
  when it still shows that patient.
- `FormOpenDentalPatientWindows.cs` (new partial of the main window): the registry, given to the Chart and Treatment Plan modules;
  `PatientWindows_TryLeave` before the main window's own patient changes (Select Patient, the family menu), with Yes / No / Cancel; an
  `ODEvent` handler for every other change (modules, lists, automation), where the patient already changed, with Yes / No; and
  `PatientWindows_TryCloseAll` in `CloseOpenForms` before a log off or close the user started. A forced close is unchanged.
- **The Ortho Chart** (Open Dental 25.3) keeps its own list of windows and its log off prompt; `FormOrthoChart.GetOpenAsPatientWindows`
  adds its windows to the registry before each question, so a patient change now closes it too (owner, 2026-12-02: "Yes, same rule"),
  Yes saving and No releasing its lock as its log off prompt does.
- `FormLabCaseEdit`: closes itself when shown beside the program (`DialogResult` alone closes only a blocking window); `HasUnsavedChanges`
  compares the fields Save writes with those loaded; `SaveAndClose` is Save with every check.
- Callers changed: the Chart's Perio button, its Lab Case button and a lab case row of Progress Notes; the Treatment Plan's new lab case.
  Unchanged, still blocking: the Lab Cases list and Lab Case Select (themselves blocking windows; Select uses the result).
- **Anesthetic Record is not part of this step:** the program has no such window. Open Dental's Chart handler for it is a commented-out
  stub and no toolbar button calls it, so there is nothing to open beside the program.
- **Tests** in FB2Tests (which now references the program; the design named a new assembly FB2dTests, but the existing FB-2 assembly
  already covers "windows beside the program" and avoids a new project): `PatientWindowsTests` (stand-in windows: one per record; Yes, No,
  Cancel; a refused save; a change made elsewhere; log off; the question's text) and `PatientWindowsWiringTests` (the callers, from the
  source).

## Part B

- `OpenPmsDental/Logic/PerioChartFit.cs` (new): the two fit factors (3.1), never below 1 and 1 under `FactorMin` (1.05, a few spare
  pixels give no larger type): the height factor from the room's height over the chart's drawn height, the width factor from the width
  left after the label column (grown with the height) over the 16 teeth; `GrowLength` for rows and the label column, `GrowToothWidth`
  (a multiple of 3, so the three sites share the width), `NumberPixels` (three quarters of a probing row).
- `ContrPerio`: `FitToSize` (off by default, so the claim attachment's chart, printing and Save to Images keep today's sizes);
  `ComputeSizes` sets today's sizes, then with `FitToSize` grows them and fills the position arrays that drawing and the hit test share.
  The labels and tooth numbers grow with the height factor; a typed number is drawn in the numbers' font, centred below the dots and made
  smaller only when it would not fit its square; the bleeding, plaque, calculus and suppuration dots grow with the square.
- `FormPerio`: sizable, opens maximised (`PatientWindowOfForm.Show` centres it on the main window first, so it maximises on that
  monitor); the right panel anchored right, the chart anchored on four sides, the exam list and notes where they were; the smallest
  size is today's; the F and L letters follow their sections. Printing turns `FitToSize` off before `SetUpForPrint` and back on after;
  Save to Images draws the chart at factor 1.
- **Tests:** `PerioChartFitTests` (FB2Tests, no window): today's room gives factors 1; a smaller room never shrinks the chart; a maximised
  window on 1920 x 1080 grows rows about 1.4 to 1.5 and squares about twice; 150% gives about the same factors; the grown chart fits its
  room on five screens; tooth widths stay multiples of 3; the numbers are about 12 to 13 point. `ContrPerioTests` (BPERIOTests, the
  scratch database): `Layout_FitToSize_GrowsAndHitsTheSameSite` (the grown chart fills a 1920 x 1080 room, a click in the middle of
  24 sites lands on each, the grown chart draws, `FitToSize` off gives back today's size) and `Gallery_FitToSize_TodayAndFullScreen`
  (the gallery, written only when `OPMS_PERIO_GALLERY` names a folder). BPERIOTests, PrintGuardTests (the printed page at today's size)
  and FB2Tests pass.
- **Gallery** (`OPMS_PERIO_GALLERY`): the chart today and full screen, at 100% and 150%: `fb2d-perio-chart-today-100.png`,
  `fb2d-perio-chart-full-screen-100.png` and the two at 150%. The whole window is not pictured: it needs the database and a screen
  (FitGallery draws windows without data); the in-process window checks (`InProcChecks.I`, I6) open it in the running program.
