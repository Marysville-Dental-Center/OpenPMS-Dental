# What the Camera button opens

Status (2026-12-20): built ([port note IMG-CAMBUTTON](../port-notes/IMG-CAMBUTTON.md)). Owner decision:
[owner-questions.md](../decisions/owner-questions.md#the-camera-button-opens-quick-photos-2026-12-20).

## Goal

The owner, 2026-12-20: "In the image module, when clicking directly at camera, I want the setting to be: open quick photos, can you change
it for me". Asked for the default: "Default to Quick photos".

A plain click on the Imaging module's **Camera** button (not its arrow), and Ctrl+Shift+P, start what a practice-wide setting says. Today
they start the kind of session used last in this run of the program, and after a restart the first photo mount layout.

## The setting

**Setup > Preferences > Imaging - General**, in the Imports group under **Camera photo category** (the other practice-wide camera
setting): **Camera button opens**, a list of three choices, and under it **Photo mount layout**, a list of the photo mount layouts, enabled
only for the third choice.

| Choice | A plain Camera click starts |
|---|---|
| **Quick photos** (the default) | Quick photos. |
| **The last session used** | Today's behaviour, unchanged: the kind of session started last on this computer since the program started (kept in memory only), else the first photo mount layout, else quick photos. |
| **A particular photo mount** | A new photo mount of the layout picked in **Photo mount layout** (the layouts `OdPhotoStore.GetPhotoMountDefs()` lists: mount layouts with a photo slot). |

**The default is Quick photos for every practice**, also after an update: a database without the setting's row reads as Quick photos, so
no migration step writes one.

**The exception stays.** When the module has a photo mount of today selected that has an empty photo slot, a plain Camera click continues
that mount, whatever the setting says (as today).

**A layout that is gone.** When the picked layout was deleted, or is no longer a photo layout (its photo slots removed), the click starts
quick photos and writes a line to the program's log (`Imaging` folder: the layout's MountDefNum; no patient data). It never fails. Setup
shows the setting as **A particular photo mount** with no layout picked; saving it that way is refused with a message ("Pick the photo
mount layout"), so a missing layout is never saved on purpose.

The arrow's list is unchanged: it still starts any photo mount layout, Quick photos or the Video window, and what it starts is what **The
last session used** remembers.

## Storage

The program's own settings table `forksetting` through `ForkSettings` (never a row of Open Dental's `preference` table), one key:

| Key | Values (invariant) |
|---|---|
| `ImagingCameraButtonOpens` | `QuickPhotos`, `LastSession`, or `MountDef:` and the layout's MountDefNum (`MountDef:12`). Missing, blank or anything else: Quick photos. |

One key keeps the choice and its layout together in one row, written at once. It is read from the settings cache (`GetCachedOrDefault`),
so other computers see a change after the preferences' cache refresh (the save signals it), as the other program settings.

## Permission and log

Preferences opens only with the **Setup** permission, and `ForkSettings.Save` checks it again. A change makes one Setup security-log entry
naming the old and new choice: "Camera button opens changed from Quick photos to the photo mount layout "Intraoral 5" (MountDefNum 12):
ImagingCameraButtonOpens (none) to MountDef:12" (the stored values follow, as every program setting's entry has them). Nothing is logged
when the choice did not change.

## Where it lives (ui-organization.md, section 6.1)

- Daily part: unchanged, the Camera button of the Imaging toolbar (#29).
- Setup part: Setup > Preferences > Imaging - General, beside Camera photo category, the practice-wide setting of the same button (U2).
  No new menu item, window, count or shortcut; no Open Dental element moves (U11). Row 72 of section 4.

## Code

- `ImagingCapture/Photo/CameraButtonSetting.cs`: `CameraButtonChoice` (the setting), `CameraButtonSetting` (parse, format, read, save,
  the log text) and `CameraButtonDecision.Decide` (pure: the setting, the last session's MountDefNum, the photo layouts and whether the
  selected mount is an unfinished photo mount of today give what to start, and whether it fell back).
- `ControlImages.ToolBarCamera_Click`: reads the setting and the layouts, calls `Decide`, starts the session; logs a fallback.
- `UserControlImagingGeneral`: the two rows, filled from the setting and the photo layouts, saved with the page.

## Tests

- ImagingCaptureTests `CameraButtonDecisionTests` (no database): each choice, the exception, the gone layout, the last session's rules,
  the stored form (parse and format, unknown values), the log text.
- ImagingCaptureTests `CameraButtonSettingDbTests` (scratch database): a missing row reads Quick photos; a save writes the row and one
  Setup entry naming both choices; an unchanged save writes nothing; a user without Setup is refused and nothing changes.
- UiRefreshTests (the layout grid, the layout snapshot, FinalSweep at 100% and 150%) and WindowChecksTests' Preferences checks cover the
  page; the gallery is G-IMG-CAMBUTTON (port note).
