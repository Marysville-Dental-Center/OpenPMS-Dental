# SHARE-IMAGES: images shared with the patient, and before and after

Design: [share-images.md](../specs/share-images.md). Guide: [Share images and a before and after with the patient](../how-to/share-images-and-before-and-after.md). All of it is hidden until the server lists the feature `ImageShares`
on `/imageshares` (`ImageShareCalls.IsServed`), but what [A](#a-the-permission-and-the-box-l) says.

## A. The permission, and the box (L)

- **`EnumPermType.ImageShare` = 10208**, "Share Images With Patients", in the OpenPMS API's range ([FORK-ENUMS.md](FORK-ENUMS.md)); the last of the Imaging module in the Security window. No date limit, no step: nobody gets it by the update.
- **The box "(L) Show in Patient Portal"** is gone from Edit Image Category, "PatientPortal" from the list of image categories, and such a category has the ordinary folder in the list of images. The window writes back a letter that it has no box
  for, in its place (`ImageCategoryLetters`).
- `Documents.GetPatientPortalDocsForPat`, which nothing called, is gone.
- Tests: `ApiPermissionTests` (number, name, place in the tree, no grant), `ImageCategoryLettersTests`, the layout snapshot of the window.

## B. The slider

`OpenPmsDental/ImageShares`: `ComparisonFrame` (the specification's formula and its way back, moving, zoom, turn, flip, the part that stays black), `BeforeAfterLayout` (the parts' places, the keys), `BeforeAfterPainter` (drawing) and
`ControlBeforeAfter` (mouse, keyboard, screen reader). Tests: `ComparisonFrameTests`, `ControlBeforeAfterTests`.

## C. The two windows

`FormBeforeAndAfter` with `BeforeAfterModel`, `FormShareWithPatient` with `SharePatientModel`, and their sentences in `ShareTexts`. What they ask and send stands in `ImageSharing.cs` (`IImageSharing`), in the specification's names; the
tests answer it with made-up data. `ControlReady` with `ReadyPicker` is the panel for the top of Imaging, `ControlViews` the small views of a set in both. Nothing is sent without a press; a press that was not answered keeps its key, so that a second one is the same. Tests: `BeforeAfterModelTests`; pictures: `ShareImagesGallery` (`OPMS_SHAREIMAGES_GALLERY`).

## D. The calls

`ApiImageSharing` is `IImageSharing` on the generated client, `EarlierPhotosOfViews` is `IEarlierPhotos`, `ImageShareCalls` sends `saveImageShares`. The reads take the parts `Shares`, `Comparison` and `Capture.Views` of the images module,
`BeforeAndAfter` of the chart and `ReadyComparisons` of the schedule only where the feature is served. Tests: `ApiAnswersTests`, and `ReleasedServerTests` (nothing new goes to a server that doesn't know it).

## E. The Imaging module

`ControlImages.Shares.cs`, `ControlImageDisplay.Shares.cs`: **Before and After** and **Share with Patient** in the toolbar and in an image's menu, the made ones at the top of the list of images, a mark on a shared image, the panel of what is ready.
An image that is shared is deleted only after a question, as the patient then no longer sees it. Tests: `ApiAnswersTests`, `ImageSelectorRows`.

## F. The Chart and the schedule

`ControlChart.BeforeAfter.cs`: the menu of one completed procedure; without a before and after it says why, and is disabled. `ControlApptPanel.Shares.cs`: one line in the appointment's bubble.

## G. The earlier photo in the camera session

`EarlierPhotoOverlay` paints it over the live picture, never into it; the session asks `IEarlierPhotos` for it when the next view changes. `LiveMatch` is the quick look that takes the photo when the two meet (`CaptureRequestSource.EarlierPhotoMet`).
**Same views as last time** starts a session without a mount (`StartViews`).

A photo taken by itself is filed by **Next**, after its 4 seconds, and when the camera is left. **Again** discards it, without any right, as nothing was filed yet. Until then it lies with the photos that wait on the computer
(`PhotoUnsaved.DateTimeHeldUntil`, which keeps everything else from filing it meanwhile), so that it is filed, once, when the program stops in between. `near-pairs.json` holds `LiveMatch` to the answers of every other client with the same table. A view that is taken again shows the new photo; the one before is kept, and never deleted by itself. Tests: `EarlierPhotoTests`.

## For the release notes of the version that has it

- **New: share images with the patient.** X-rays, photos and a before and after with a slider, in the patient portal. The server finds the two pictures and lines them up; staff look and press Share. It needs the new permission Share Images With
  Patients, which nobody has after the update.
- **New: the same picture again.** The photo from last time lies faintly over the camera's live picture, and the new one is taken by itself when the two meet.
- The box "(L) Show in Patient Portal" of an image category is gone, as nothing read it.
