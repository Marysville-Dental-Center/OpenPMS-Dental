# Port note: IMG-CAMCAT, camera photos go to one category

Design: [imaging-camera-photo-category.md](../specs/imaging-camera-photo-category.md), approved by the owner on 2026-12-03 (decision record:
[owner-questions.md](../decisions/owner-questions.md), "Camera photos' category and extra X-rays in a layout"). Staff request: "When
clicking on Camera (in Imaging), the photos should automatically be taken in the photo folder (not the first available folder
alphabetically)".

## What changed

- Quick photos, photo mounts started from **Camera** and the Video window's photos all go to the **Camera photo category**
  (`VideoImageCategoryDefault`, renamed in Setup > Imaging, Camera Settings, the Learn window and the preference's help). The category
  selected in the image list and a photo mount definition's default category are no longer used for them. A photo mount of today that
  Camera fills on keeps the category it was made with.
- Not set, or naming a deleted or hidden category: the Camera click (and the Video button) opens the definition picker, *Choose the
  category for camera photos*. With the Setup permission the choice is saved (`VideoCategoryPref.Save`, a Setup audit entry "... at the
  first Camera click", a signal to the other workstations); without it the choice is used until the program closes, with a message that an
  administrator can keep it. A patient picture category is refused with `ImageCategoryRule`'s warning. Cancel opens no camera.
- No schema change, no new preference, no new permission.

## Code

- `ImagingCapture/Photo/PhotoStore.cs`: `PhotoSaver.GetCameraCategory` (pure) replaces `GetQuickPhotoCategory` and `GetMountCategory`.
- `ImagingCapture/UI/VideoCategoryPref.cs`: public, with the place of the change in the log; texts say "camera photo category".
- `OpenPmsDental/Main Modules/ControlImages.CameraCategory.cs` (new): `GetCameraCategory` and `GetCameraCategoryOrAsk`; `ControlImages.cs`
  calls them from `StartCameraSession`, `ToolBarVideo_Click` and `formVideo_BitmapCaptured`.
- Texts: `FormCameraSettings`, `ControlCameraSession`, `FrmCaptureLearn`, `UserControlImagingGeneral.Designer.cs`, `PrefInfos.xml`.

## Tests

ImagingCaptureTests `PhotoSessionModelTests`: `CameraCategory_TheSettingOnly_NeverTheSelectedOne` (set, not set, hidden, deleted) and
`CameraCategory_ControlImagesNeverUsesTheSelectedCategoryForCameraPhotos` (a source check of the three methods).

## Gallery (G-IMG-CAMCAT)

FitGallery draws Camera Settings and Setup > Imaging at 100% and 150% (`OPMS_UI_FIT_GALLERY_WINDOWS`, `OPMS_UI_FIT_GALLERY_SCALE`); with
`OPMS_CAMCAT_GALLERY_BEFORE=1`, `CameraCategoryGallery` puts the old texts back for the before pictures. Audited: the renamed label fits on
one line, the combo's empty choice and the note read fully at both scales. **Approved by the owner on 2026-12-03** (the four after pictures, gallery G-IMG-CAMCAT in
[approved.tsv](../../tests/WindowChecksTests/UiApproved/approved.tsv)).
