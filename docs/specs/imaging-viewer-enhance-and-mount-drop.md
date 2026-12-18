# The image viewer maximised with an enhance bar, and a single image dropped into a mount (IMG-VIEW2)

Status (2026-12-18): approved (owner's answers below), built ([port note IMG-VIEW2](../port-notes/IMG-VIEW2.md)); gallery G-IMG-VIEW2 approved by the
owner on 2026-12-18. Staff request (owner, 2026-12-18, quoted exactly): "in the imaging module,
allow to drag and drop a single image into an existing mount. In the imaging module, when double clicking an image in the mount, make it go
full screww, and add enhance bar on the side, with the zoom, contract etc"

Owner's answers (2026-12-18): the viewer "Open maximised (Recommended)"; the bar's changes "Saved, as Enhance (Recommended)"; a drop on a
filled slot "Old to unmounted area (Recommended)". The first replaces the owner's rule of 2026-11-22 (the viewer never full screen and never
opened maximised); [visuals-in-own-windows.md](visuals-in-own-windows.md) and the viewer's summary change with it.

## 1. The viewer: maximised, with an enhance bar

**Today.** A double-click on an image in Imaging (a mount's slot, a single image, an image in the list) opens the image viewer
(`FormImageViewer`): an ordinary window at normal size, the image as the module shows it, the wheel zooms, a drag pans, Left and Right step
through the mount, Esc or a double-click closes. It changes nothing; **A** opens the separate Enhance window for its image.

**After.**

1. **It opens maximised** on the monitor the program is on: an ordinary maximised window, its title bar and buttons kept, so it can be
   restored, moved to the patient's monitor and closed as any window. Esc or a double-click on the image still closes it.
2. **An enhance bar on its right side**, the width of the Enhance window's rows:
   - **Zoom:** Fit, 100%, a zoom slider with its percentage, and + and -; the wheel and the drag as today. Zoom is the view only.
   - **The Enhance rows**, the same ones and the same rules as the Enhance window: Brightness, Contrast, Gamma, Sharpen, Smooth, Auto
     contrast, Invert, the presets and Reset. Each change shows at once on the image in the viewer, with every setting (FB-4d: no flash of
     the unfiltered image), and is **saved to the image** as the Enhance window saves it: when a slider is let go, a box checked or a preset
     chosen. The module, claims and prints then show the image with it. Saving needs Image Edit (and Signed Image Edit for a signed image);
     without it the rows are read-only and say why. A DICOM image's brightness and contrast stay its windowing, as in the Enhance window.
   - Left and Right still step through the mount's images; the bar follows the image shown.
3. **One set of controls, one rule.** The Enhance rows become one control used by both the Enhance window and the viewer's bar, so the two
   cannot differ; the Enhance window stays for the module (the toolbar's Enhance and **A**). With the viewer open, **A** is not needed:
   the bar is there.

## 2. A single image dropped into a mount

**Today.** A mount takes files dropped from Windows Explorer into its empty slots (imported as new images). An image already in the
patient's image list goes into a mount only through **Group into Mount...**, which makes a new mount (FB-2b).

**After.**

1. **Drag an image from the image list onto a slot of the mount shown.** Show the mount (click it in the list), then drag a single image
   (not a mount, a PDF or a video) from the list and drop it on a slot. While dragging, the slot under the pointer is outlined; a place
   that cannot take it shows the no-drop pointer.
2. **An empty slot** takes the image. **A filled slot** takes it too, and the slot's image moves to the mount's unmounted area under it
   (as a retake does); nothing is deleted. **The unmounted area** takes it as an unmounted image of the mount.
3. **What the image keeps:** its file, its date, its adjustments, its drawings and its signature, as Group into Mount keeps them. It leaves
   the image list (it is now in the mount) and gets the slot's teeth when it has none of its own. The mount is selected afterwards, with the
   image in its slot.
4. **Rules as Group into Mount's:** Image Edit (and Signed Image Edit for a signed image); the same patient only; an image changed on another
   computer meanwhile is refused and the list refreshes. Undo: take the image out again (**Save as Single Image**).

## 3. How

- `FormImageViewer`: opens maximised (shown first, then maximised, so it opens on its own monitor); a right-hand panel made in code (as
  today's controls) with the zoom row and the shared enhance control; renders with the document's settings as they change. New
  `ControlImageEnhance` (the controls of `FormImageEnhance`, moved, not copied), used by both windows; `ImageEnhance` unchanged.
- The drop: while a mount shows, the image list waits on a press of a single image (a click still selects it on release) and reports a
  drag with its screen point (in-process, not an OLE drag); the module asks `ControlImageDisplay` for the slot under it and outlines it,
  or takes the unmounted area's bar; the pure rules (`MountRegroup.GetDropRefusal`, `PlanDrop`) are tested without a window, and the
  database work (`MountRegroup.ApplyDrop`) is Group into Mount's, in one step. The unmounted area takes a drop where its bar shows (a
  mount that has unmounted images).
- Tests: the drop rules (empty, filled, unmounted area, refusals: another patient, a mount, a PDF, a signed image without permission, a
  changed image); on a scratch database the document's mount item and the moved one; the viewer's bar saving as the Enhance window does.
  A gallery at 100% and 150%, before and after: the viewer with its bar, the Enhance window (unchanged), a drag over a slot.
