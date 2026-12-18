# Port note: IMG-VIEW2, the image viewer maximised with an enhance bar, and a single image dropped into a mount

Design: [imaging-viewer-enhance-and-mount-drop.md](../specs/imaging-viewer-enhance-and-mount-drop.md), approved by the owner on 2026-12-18
(decision record: [owner-questions.md](../decisions/owner-questions.md)). Staff request: "in the imaging module, allow to drag and drop a
single image into an existing mount. In the imaging module, when double clicking an image in the mount, make it go full screww, and add
enhance bar on the side, with the zoom, contract etc".

## What changed

- **The image viewer opens maximised**, an ordinary window with its title bar and buttons, on the monitor of the last viewer (or the
  program's). Restored, it is its old size plus the bar.
- **Its side bar:** Zoom (a slider with its percentage, Fit, 100%, - and +), then the Enhance controls: the image's date and teeth, the
  presets, the histogram, Brightness, Contrast, Gamma, Sharpen, Smooth, Auto contrast, Invert, Reset, All in mount and Save as preset. A
  change shows at once on the image in the viewer and is saved to the image as the Enhance window saves it, with the same permissions and
  audit entries. Left and Right step through the mount; the bar follows. **A** puts the focus on the bar; **Ctrl+Z** and **Ctrl+Y** undo
  and redo the bar's changes. With a slider focused, the arrow keys move it.
- **The Enhance window is unchanged** (its pictures before and after are the same, pixel for pixel): its controls moved into a control that
  both windows use.
- **A single image dragged onto a mount.** With a mount shown, drag an image from the image list onto a slot: the slot under the pointer is
  outlined (a faint fill and a two-tone border, readable on black and white mounts); elsewhere the pointer says no. An empty slot takes the
  image; on a filled slot the old image moves to a new unmounted item under the mount (its AI drawings with it); dropped on the unmounted
  bar (shown when the mount has unmounted images), the image becomes an unmounted image of the mount. The image keeps its file, date,
  adjustments and signature; it takes the mount's category, and the slot's teeth when it has none. The mount stays selected, the image in
  its slot. A click on an image in the list still selects it.
- **Refused:** another patient's image, an image already in a mount, a file that is not an image, a signed image or an occupant without
  the permission, and anything changed on another computer meanwhile (nothing written; the list refreshes).

## Code

- `ControlImageEnhance` (new, User Controls): the controls and logic of `FormImageEnhance`, moved; `SetTarget(display,idx)`,
  `FlushPending`, `UndoRedo`, `SyncWindowFromImage`, `EventPreviewed`, `AddCloseButton` (the Enhance window's Close, at the right of the
  bottom row, inside the control so the grid sees one layout). `FormImageEnhance` hosts it; both are on the grid's list (UI-12-14).
- `FormImageViewer`: `BuildBar` (the zoom row and the control), `ShowMaximised`, `FillZoom`, `ZoomToActualSize`, `IsKeyForTheBar`;
  `ShowIdx` selects the image in the module first (previews apply to the selected image), then sets the bar's target; a preview redraws
  the viewer from the module's picture.
- `ImageSelector` (WPF): `FuncCanDragImageIntoDisplay` and `DocumentDragged` (`DocumentDragEventArgs`): while a mount shows, a press on a
  single image waits; past the system's drag distance it reports the drag with its screen point, on release a click selects as before.
- `ControlImages.MountDrop.cs`: the hit test (`ControlImageDisplay.HitTestSlotAtScreen`, slots only) or the unmounted bar, the outline
  (`SetDropHighlight`), then `DropIntoMount`: the image re-read, `GetDropRefusal`, both images' `IsAuthorizedToEdit`, `ApplyDrop`, the
  list refilled and the mount selected.
- `MountRegroup`, region "Drop into a mount": `GetDropRefusal`, `PlanDrop`, `ApplyDrop` (re-reads the mount, the slot and both images,
  refuses when they differ from what the user saw; moves the occupant out first, then places the image; audit entries for both).

## Tests

- `MountRegroupTests`: `DropRefusal_AnotherPatient_AMountedImage_NotAnImage`, `PlanDrop_EmptySlot_FilledSlot_UnmountedArea`.
- `MountRegroupDbTests.Drop_EmptySlot_ThenFilledSlot_OldToUnmounted_ThenUnmountedArea_StaleRefused` (scratch database): the image's row
  and file unchanged but its slot, teeth and category; the occupant and its AI drawing in the new unmounted item; the audit entries; a
  stale, mounted or other patient's image refused with nothing written.
- Wiring: `MountRegroupWiringTests.DropIntoMount_TheListWaits_TheSlotOutlined_PermissionsThenApplyDrop`;
  `ImageViewerWiringTests.Viewer_OneReusedWindow_ClosedOnPatientChange_OpensMaximised_WithTheEnhanceBar` (replacing "never maximised" of
  2026-11-22); `EnhanceWiringTests` and `ViewingAidsWiringTests` read the controls in `ControlImageEnhance`.
- Gallery G-IMG-VIEW2 (`ImgView2Gallery`, opt-in `OPMS_IMGVIEW2_GALLERY`): the viewer with its bar, the Enhance window, a drag over a
  slot, at 100% and 150%, before (the previous build) and after; approved by the owner on 2026-12-18, the after pictures in approved.tsv.
  `ImageViewerGallery` fills the Enhance controls in their new place.
- How-to screenshots: `howto-image-viewer-enhance.png` ([Show images on a second monitor](../how-to/show-images-on-a-second-monitor.md))
  and `howto-mount-drop.png` ([Take images out of a mount and group images into one](../how-to/take-images-out-of-and-into-mounts.md)).
