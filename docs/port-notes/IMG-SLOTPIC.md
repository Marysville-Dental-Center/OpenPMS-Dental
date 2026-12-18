# Port note: IMG-SLOTPIC, the X-ray in its slot while capturing, and the extras in view

Design: [capture-slot-pictures.md](../specs/capture-slot-pictures.md), approved by the owner on 2026-12-18 ("Build it"; decision record:
[owner-questions.md](../decisions/owner-questions.md), "The X-ray in its slot while capturing"). Staff request: "I want to see the xray
taken in that space, at the time of capture. Allow to take extra xrays. Even if the mount is full, can keep taking xrays".

## What changed

- **Each taken slot shows its X-ray** in the capture session's slot map, the moment it is saved: fitted in the slot, turned and flipped as
  **Last image** shows it, on black, with the slot number and teeth in a band at its foot. A retake shows the new X-ray. A slot taken
  before the session shows the image's stored thumbnail (the one the image list shows), read in the background. The next slot stays
  yellow with its thick border, a skipped one orange, an empty one grey.
- **The extras in view.** Extras already worked (IMG-EXTRAS, in 0.4); the map did not show them. Once every slot is taken, a strip opens
  along the foot of the map: a tile with each extra's X-ray, **Extra 1**, **Extra 2**, ..., in the order taken, then the yellow **Extra n
  (next)** tile while the sensor waits for another. The slots get smaller to make room; with more extras than fit, the newest show. After
  **End** the extras stay in view without the next tile.
- **The notice** says *Every slot is taken. Keep exposing: each X-ray is added as an extra in the unmounted bar. Press End when done.* (and
  the same with skipped slots left, which can still be tapped).
- Where X-rays are saved, Retake, Skip, tapping a slot, the summary and the audit entries are unchanged.

## Code

- `CaptureSessionController`: when an image is saved, its picture is made once (`CapturePreview.FromImage`, as Last image made it) and kept
  whole as `LastSavedPicture` (the view model's Last image uses it, so the image is not decoded twice) and, at most 160 pixels on its
  longer side, by DocNum for its slot (`GetSlotPicture`). `GetExtraDocuments`, `IsNextAnExtra`, `IsEnabledForExtra`.
- `CapturePreview.Shrink`: each pixel the average of the box it covers (a nearest-pixel shrink aliases an X-ray's fine lines).
- `CaptureSessionViewModel.GetSlotTiles`: each tile has its document, picture, rotation and flip; the extras' strip takes the map's last
  third (40 to 90 units) and its tiles are one and a half times as wide as high (`GetExtraTiles`, `PlaceExtras`).
- `FrmCaptureSession`: a taken tile draws its picture with its band (`CreateSlotPicture`); a slot taken before the session reads
  `Documents.GetThumbnail` off the UI thread (`LoadStoredPicture`), once, and redraws the map; a thumbnail that cannot be read leaves the
  slot green and is logged.
- `CaptureSessionText`: the two full-mount notices.

## Tests

- `CaptureSessionViewModelTests`, region "Slot pictures (IMG-SLOTPIC)": a taken slot has its picture (160 pixels, its shape kept) and the
  target stays empty; Last image uses the same picture; a retake shows the new X-ray; the full mount opens the strip with the next tile
  (the running enable's), the slots above it, the strip inside the map, then each extra with its picture in order, and no next tile after
  End; more extras than fit show the newest; single images have no strip.
- `CapturePreviewTests.Shrink_EachPixelTheAverageOfItsBox_SmallPicturesUnchanged`.
- Gallery G-IMG-SLOTPIC (`CaptureSlotPicturesGallery`, opt-in `OPMS_SLOTPIC_GALLERY`): two of four slots taken, the four taken and the
  sensor waiting for an extra, two extras, an eighteen-slot layout half taken, at 100% and 150%, before (the previous build) and after;
  approved by the owner on 2026-12-18 ("G-IMG-SLOTPIC looks good"), the after pictures in approved.tsv.
- The how-to screenshot `howto-xray-session.png` is redrawn and `howto-xray-extras.png` added ([Take X-rays](../how-to/take-x-rays.md)).
