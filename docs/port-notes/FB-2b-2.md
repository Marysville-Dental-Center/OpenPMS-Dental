# Port note: FB-2b-2, images out of a mount and into one

Step FB-2b-2 of package FB-2b. Design: [fb2-blockouts-and-mounts.md](../specs/fb2-blockouts-and-mounts.md) (sections 4 to 8), approved by
the owner on 2026-12-02 with mocks 4, 5 and 6. Staff request: "In the Imaging module, allow to unmount images/xrays and save that
image/xray as a single image, without the mount. Also, allow multiple images/xrays to be selected and then grouped into a mount."

## What changed

- **Save as Single Image** at the end of the image area's right-click menu (a mount slot with an image), and **Single Image** at the end of
  the unmounted bar's buttons (the selected unmounted image), after a question: the image's `MountItemNum` becomes 0; it takes the mount's
  category; an empty description becomes the mount's and the slot's label (photo guide label, else teeth, else "slot N"); empty teeth take
  the slot's. The slot stays, empty; an unmounted item is deleted. The image is selected in the list.
- **Split into Single Images** on the image list's right-click menu (a mount) and the image area's (a mount with no slot selected): every
  image, unmounted ones included, in slot order; then the emptied mount is deleted (ImageDelete entry "Mount Deleted: ..., emptied by Split
  into Single Images") unless it has a note or drawings of its own (a scale value excepted), which the message names.
- **Several items selected** in the image list: Ctrl+click adds or removes, Shift+click selects the range among the items shown; the last
  clicked is shown and the toolbar acts on it alone. A plain click, another patient or another selection made by the program ends it; a
  right-click inside the selection keeps it.
- **Group into Mount...** on the image list's right-click menu, for single images (Radiograph, Photo or Document with an image or DICOM
  file), opens `FrmMountGroup`: the layout (a mount definition with its slot count, or Simple grid with Columns), the order (by teeth into
  the slots whose teeth hold the image's first tooth, the rest by date; Up, Down, By teeth, By date), a preview, the category (the images'
  shared one, else the layout's default, else the first), the description and the date (the earliest image's). Images beyond the slots go
  to unmounted items; notes say so, and that a person's drawings on an image stay on it.
- **Nothing copied, nothing deleted:** only `MountItemNum`, `DocCategory`, and an empty `Description` or `ToothNumbers` change
  (`Documents.Update` with the old row: only changed columns are written). Rotation, flip, crop, windowing, the adjust row, the signature,
  the file and the DocNum stay. AI drawings (Pearl, Better Diagnostics) move between the image's pixels and the mount's coordinates with
  Pearl's own fit-and-centre arithmetic (`ImageDraws.CalcBitmapScaleToFitMountItem`, `CalcBitmapPaddingToFitMountItem`); a person's drawings
  on a single image stay on the image, and the mount's own drawings stay on the mount.
- **Stale data refuses the whole change:** each image is read again; one gone, in a mount, or with another row stamp refuses with "An image
  was changed on another computer" before anything is written. Group writes the mount and its items first, then each image; if the first
  image's write fails, the mount is deleted.
- **Permissions:** Image Edit for each image (and Signed Image Edit for a signed one, `ImageSignaturePermissions.IsAuthorizedToEdit`);
  Group also Image Create. **Audit:** one ImageEdit entry per image, keyed by DocNum ("Image taken out of mount FMX (MountNum 812), slot 4,
  saved as a single image", "Image placed in mount Images (MountNum 815), slot 2"), and ImageCreate for the new mount.
- Disabled items show the reason as their tooltip. Open Dental's Unmount and Remount are unchanged. No schema change, no new permission.

Two limits, as designed: there is no Ctrl+Z (Group and Split undo each other); dragging several items to another category is not part of
this step.

## Code

- `OpenPmsDentalBusiness/Imaging/MountRegroup.cs` (new, `#nullable enable`): the pure plans (`GetGroupRefusal`, `GetSlotLabel`,
  `PlanSingle`, `IsEmptiedMountDeleted`, `PlanGridItems`, `PlanOrder`, `GetOrderBySlot`, `GetGroupCategory`, `GetGroupDate`,
  `ImageToMount`/`MountToImage`) and the writes (`ApplySingle`, `ApplySplit`, `ApplyGroup`).
- `WpfControlsOD/Frms/FrmMountGroup.xaml(.cs)` (new): the Group into Mount window, on the layout grid's numbers (8 px padding, labels 6 px
  before one field column, 23 px fields, dialog buttons bottom right).
- `WpfControlsOD/UI/Controls/ImagingModule/ImageSelector.xaml.cs`: the multi-selection, `GetSelectedMulti`, the two menu items.
  `UnmountedBar.xaml(.cs)`: Single Image. `OpenPmsDental/User Controls/ControlImageDisplay.cs`: the two menu items and their events.
- `OpenPmsDental/Main Modules/ControlImages.Regroup.cs` (new): permissions, questions, the window, the refresh; wired from
  `ControlImages.cs`.

The design planned to move Remount's translation into `ImageDraws`. Since 2026-12-23 there is one function for it, `MountRegroup.TryGetPlaceChange`,
which Remount, Pearl and every other way an image moves use ([BUGS-IMAGES](BUGS-IMAGES.md#findings-of-a-moved-image)); the `ImageDraws` helpers are gone.

## Tests

ImagingTests: `MountRegroupTests` (eligibility, labels, the grid, teeth, the order by teeth and by date with overflow, the category and
date, the drawings' round trip within the stored precision, Save as Single's plan, the emptied mount rule, rotation kept),
`MountRegroupDbTests` on the scratch database (a grid group then a split of an 8-bit JPEG, a 16-bit TIFF and a DICOM file leaves DocNum,
FileName, stored bytes, signature and adjust row unchanged and deletes the emptied mount; a four-bitewing layout by teeth with the
overflow unmounted and an AI drawing moved in and back out; a stale image refuses with no mount made; a mount with a note is kept) and
`MountRegroupWiringTests` (where each item is, and the module's wiring).

## Gallery (G-FB2B-MOUNTS)

`MountRegroupGallery` in ImagingCaptureTests (`OPMS_FB2B2_GALLERY`; `OPMS_FB2B2_GALLERY_BEFORE=1` for before) draws, at 100% and 150%:
`fb2b-img-group-grid-after` (six X-rays as a 3 x 2 grid), `fb2b-img-group-bitewings-after` (five bitewings into a four-bitewing layout by
teeth, one unmounted, both notes), `fb2b-img-list-selected-<before|after>` (one item selected before; three by Ctrl+click after) and
`fb2b-img-unmounted-bar-<before|after>` (Single Image after Close). Group into Mount is new and has no before. The right-click menus gain
text items at their ends and are not drawn. Audited: the Columns field moved onto the window's one field column; the layout list shows
realistic names. **Approved by the owner on 2026-12-04** (gallery G-FB2B-MOUNTS in
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv)).
