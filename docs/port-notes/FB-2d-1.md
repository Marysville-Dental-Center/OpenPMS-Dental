# Port note: FB-2d-1, windows beside the program (registry, Perio Chart, Lab Case, Edit Claim)

Step FB-2d-1 of package FB-2d. Design: [fb2d-windows-beside-the-program.md](../specs/fb2d-windows-beside-the-program.md) (sections 4, 5, 7,
3.1 for Perio Chart full screen and 3.2 for Edit Claim's lock), approved by the owner on 2026-12-02 and 2026-12-03. It replaces step 6 of
FB-2a (Edit Claim in its own window, [fb2-chart-notes-and-claims.md](../specs/fb2-chart-notes-and-claims.md), 4.3). Built in parts, each
its own commit on `main`:

| Part | What | State |
|---|---|---|
| A | `PatientWindows`, the main window's question before a patient change, log off and close; Perio Chart and Lab Case beside the program; the Ortho Chart under the same rule | Built |
| B | Perio Chart full screen with the larger chart (3.1) | To do |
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
