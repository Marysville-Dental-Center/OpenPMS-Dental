# Camera photos go to one category

Status (2026-12-03): built ([port note IMG-CAMCAT](../port-notes/IMG-CAMCAT.md)). Staff request and owner decision:
[owner-questions.md](../decisions/owner-questions.md), "Camera photos' category and extra X-rays in a layout (2026-12-03)".

## The problem

Imaging's **Camera** button saves photos to a category picked in three steps today:

| Photos | Category today |
|---|---|
| Quick photos | **Video image category** in Setup > Imaging (`VideoImageCategoryDefault`) when set, else the category selected in the image list |
| A new photo mount | The mount definition's **Default category**, else the category selected in the image list |
| The Video window | The Video image category when set, else the selected category |

With nothing selected, "the selected category" is the first in the list, so photos land in whatever category sorts first.

## The change

1. **One category for every camera photo.** Quick photos, new photo mounts started from Camera, and the Video window all use one setting,
   renamed **Camera photo category** in Setup > Imaging (the same preference, `VideoImageCategoryDefault`; no schema change). A photo
   mount definition's own default category no longer applies to mounts started from Camera; it still applies to every other mount.
   The category selected in the image list is never used for camera photos.
2. **Asked once.** When the setting is empty, the first **Camera** click opens the category picker titled *Choose the category for camera
   photos* before the camera opens. The choice is saved as the setting, logged under Setup like any preference change, and every
   workstation uses it from then on. Cancel opens no camera.
3. **Permission.** Saving the setting needs **Setup**, as it does in Setup > Imaging and the camera's Settings window (`VideoCategoryPref`).
   A user without it picks a category that is used until the program closes, is told *An administrator can keep it in Setup > Preferences > Imaging - General*,
   and is asked again after the next start until someone with Setup keeps one. A patient picture category (usage P) is refused with the
   warning the Learn window shows.
4. **Camera Settings window:** its category list drops the "(selected category)" entry; the empty choice reads *(not set: ask at the next
   Camera click)*.
5. **A deleted or hidden category** counts as not set (asked again).

Unchanged: X-ray capture, imports, scanning, and mounts made from Mount or Acquire keep their categories.

What a plain Camera click starts (quick photos by default, the last session used, or a particular photo mount) is the setting beside this
one: [imaging-camera-button.md](imaging-camera-button.md).

## Code and tests

- `ImagingCapture/Photo/PhotoStore.cs`: `GetQuickPhotoCategory` and `GetMountCategory` replaced by one pure
  `GetCameraCategory(long prefCategory, ImageCategoryRule rule)` that returns the setting or 0 (ask).
- `ControlImages.StartCameraSession` and `formVideo_BitmapCaptured`: ask when 0 (`VideoCategoryPref.Save` keeps it), then use it.
- `FormCameraSettings`, `UserControlImagingGeneral`: the label and the empty choice.
- Tests: the pure choice (set, empty, hidden, deleted) and a source check that ControlImages no longer reads `GetCurrentCategory` for
  camera photos. Gallery: Camera Settings and Setup > Imaging at 100% and 150%, before and after (the picker is the usual definition
  picker with its own title).
