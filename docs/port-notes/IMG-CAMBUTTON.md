# Port note: IMG-CAMBUTTON, what the Camera button opens

Design: [imaging-camera-button.md](../specs/imaging-camera-button.md); owner decision of 2026-12-20 ("Default to Quick photos",
[owner-questions.md](../decisions/owner-questions.md#the-camera-button-opens-quick-photos-2026-12-20)).

## What changed

- A plain click on the Imaging module's **Camera** button (and Ctrl+Shift+P) starts what **Camera button opens** says: **Quick photos**
  (the default, for every practice and after an update), **The last session used** (the button's behaviour until now, kept in memory
  only) or **A particular photo mount** layout. A selected photo mount of today with an empty photo slot is still continued first.
  A picked layout that is gone or no longer a photo layout starts quick photos, with a line in the program's log (`Imaging`).
- **Setup > Preferences > Imaging - General**, the Imports group: **Camera button opens** and **Photo mount layout** under **Camera photo
  category**, on the 27 px row pitch, the lists ending at the browse buttons' edge (as Preferences' other lists). The group grows by two
  rows; Functionality and Default Measurement Scale move down 54 px. The page keeps its size.
- Stored in `forksetting` (`ImagingCameraButtonOpens`: `QuickPhotos`, `LastSession` or `MountDef:<MountDefNum>`); no row means Quick
  photos, so there is no migration step and no schema change. Saved with the page through `ForkSettings.Save` (the Setup permission, one
  Setup security-log entry "Camera button opens changed from ... to ...", the cache, the signal to the other computers).

## Code

| File | What |
|---|---|
| `ImagingCapture/Photo/CameraButtonSetting.cs` (new) | `CameraButtonChoice`, `CameraButtonSetting` (parse, format, read, save, log text), `CameraButtonDecision.Decide` (pure) |
| `OpenPmsDental/Main Modules/ControlImages.cs` | `ToolBarCamera_Click` calls `Decide`; the comments on the toolbar and `_mountDefNumCameraLast` |
| `OpenPmsDental/User Controls/Preferences/UserControlImagingGeneral.cs` and `.Designer.cs` | the two rows, their fill and save |
| `OpenPmsDental/Resources/PrefInfos.xml` | the hover help of **Camera button opens** |
| `docs/port-notes/UI-13-inventory.tsv` | the designer counts (two labels, two combo boxes) |
| `tests/UiRefreshTests/Data/layout-snapshot/pilot.tsv` | the page's new positions |

## Tests

- ImagingCaptureTests `CameraButtonDecisionTests`: each choice, the last session's rules (none yet, a gone layout, no photo layout), a gone
  picked layout, the selected unfinished mount first, the stored form and the log text.
- ImagingCaptureTests `CameraButtonSettingDbTests` (scratch database): a missing row reads Quick photos; a save writes the row and one
  Setup entry naming both choices; an unchanged save writes nothing; without Setup it is refused and nothing changes. Each test removes
  the row when it ends.
- ImagingTests `CameraSessionWiringTests.CameraButton_StartsWhatTheSettingSays_SavedInPreferences` (the sources).
- UiRefreshTests: the layout grid's rules and the layout snapshot for the page.

## Gallery (G-IMG-CAMBUTTON)

FitGallery draws Setup > Preferences > Imaging - General at 100% and 150%: before, and after in the two states of `CameraButtonGallery`
(`cambutton-quick`: the default, the layout list greyed; `cambutton-mount`: a layout picked; made-up layout names). Audited: the two new
labels fit on one line at both scales, the lists show their choices in full, the rows keep the group's 4 px row gap, nothing is cut.
Approved by the owner (2026-12-20): its four after pictures are rows of approved.tsv.
