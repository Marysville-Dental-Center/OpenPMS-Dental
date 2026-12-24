# Golden pictures: what the program makes of an image for a claim or an e-mail

`tests/GoldenPictures/` holds made-up images, the settings stored for each, and the picture the program makes of them, for another program that
must make the same pictures (the OpenPMS API). The program's own tests compare it with them pixel for pixel, so a change of the image code that
changes a picture is seen.

## The files

One `<name>.json` per picture, all in one folder:

| Key | Meaning |
|---|---|
| `Source` | The image, beside the `.json`: `src-*.dcm` (16-bit words, 12, 14 or 16 bits used, as the X-ray session writes them) or `src-*.png` (8-bit, grey or colour) |
| `Use` | Ordinary images only. Left out: the picture of a claim (`ClaimAttachImage.BuildFileBytes`). `Email`: that of an e-mail, a sheet's image field or the image pickers (`ImageHelper.GetBitmapOfDocumentFromDb`, without drawings) |
| `CropX` `CropY` `CropW` `CropH` `DegreesRotated` `IsFlipped` `WindowingMin` `WindowingMax` `IsCropOld` | The `document` columns as stored; left out when 0 or false |
| `Gamma` `Sharpen` `Smooth` `IsAutoContrast` `IsInverted` | The `documentadjust` columns; left out when they change nothing |
| `ShiftX` `ShiftY` | Only where GDI+ did "edge" (below): 1 when the program's pixel `(x, y)` is at `(x + ShiftX, y + ShiftY)` of a picture made with "middle" |
| `GreyTolerance` `IsOutlineFree` | Only at an angle that is no quarter turn: another renderer's red, green and blue may differ by this many steps (2), and the pixels of the slanted outline are not compared: those partly transparent here, and those beside a pixel that is not opaque |
| `ProgramCommit` | The commit of this repository the picture was made from |

`<name>.png` is the picture, with alpha: what a turn or a crop leaves empty is transparent. It is what the program has **before** the JPEG step, in
which that becomes black (`ClaimAttachDicom.EncodeJpeg`). A DICOM image goes through `ClaimAttachDicom.Render`, with its filters, for every use.
A JPEG source is not among them: decoders differ by a grey or two, which would hide what is compared here.

`ShiftX`, `ShiftY`, `GreyTolerance` and `IsOutlineFree` are for the test of another renderer; a picture without them is to be met in every pixel. The program's own test takes no
notice of them: it is exact for every picture.

The turning images (`src-turn-*`) have another grey in every pixel, 60 + y x width + x, so a picture tells which pixel went where.

## Making them again

The images and cases are in `tests/ImagingCaptureTests/Golden/GoldenPictures.cs`; nothing in them depends on the time, and making them again on the
same Windows gives the same bytes. Commit the program first, delete the folder, then run the `GoldenPictures` tests of `ImagingCaptureTests` with
`OPMS_GOLDEN_PICTURES_COMMIT` set to that commit: they write the files. Without it they compare. The ordinary images need the scratch database.

## What GDI+ does when it turns or flips

The program draws the image with GDI+ (`DrawImage`, its default settings) moved by whole pixels and turned about `W/2`, `H/2`, both rounded
down. A turned or flipped picture is therefore often one pixel aside. For an output pixel `(x, y)` of a picture `W` x `H`, an image `w` x `h`
and a crop `(CropX, CropY)`, all divisions rounded down:

1. `X = x - W/2 + CropX`, `Y = y - H/2 - CropY`.
2. Turned back: `(a, b)` = `(X, Y)` at 0 degrees, `(Y, -X)` at 90, `(-X, -Y)` at 180, `(-Y, X)` at 270. Flipped: `a = -a`.
3. `p = a + w/2`, `q = b + h/2`: the image's column and row, for the pixel. Outside the image: transparent.

An axis of the image **runs backwards** when its column or row falls as the output goes right or down: the columns at 180 and 270 degrees, or, when
flipped, at 0 and 90; the rows at 90 and 180. On such an axis one of two things happens, for the whole picture:

- **Middle:** the pixel is `(p, q)` as above, except that column 0 (row 0) of the image is not drawn. For an even size the first output line of that axis
  is empty and the image is one pixel aside; for an odd size it is in place and its last output line is empty. Either way one line of the image is lost.
- **Edge:** the pixel is `p - 1` (`q - 1`) on that axis. For an even size every pixel is in place and none is lost; for an odd size the image is one
  pixel aside, its last line of that axis empty, and its last column (row) is lost.

Which of the two:

| Turn | Not flipped | Flipped |
|---|---|---|
| 0 | nothing runs backwards: exact | columns: **by the size** |
| 90 | rows: middle | both: **by the size** |
| 180 | both: middle | rows: middle |
| 270 | columns: middle | nothing runs backwards: exact |

**By the size** is not a rule that can be written down simply: it comes from the rounding of GDI+'s single-precision numbers. It depends on the image's
width and height only, not on the crop or the grey values; it is the same for width and height exchanged and for either doubled, and the same for a
flip at 0 and at 90 degrees. Of 407 sizes tried it was edge for 284. Edge, for example: 14 x 10, 15 x 11, 160 x 120, 161 x 121, 1200 x 900,
1700 x 1300. Middle: 121 x 90, 200 x 150, 1600 x 1200, 1980 x 1480. Both are among the pictures.

**The OpenPMS API does middle for every size** (decided 2026-12-24): GDI+'s choice cannot be followed, and the difference is at most one pixel, which nobody sees. The
program stays as it is. `ShiftX` and `ShiftY` say for which pictures the two differ, and by what: a test compares the pixel `(x, y)` of the picture here with `(x + ShiftX,
y + ShiftY)` of its own, where that is within it, and skips column 0 and row 0 of the image, which middle leaves out.

This gives every pixel of the 57 pictures here with whole quarter turns and no window or filter (checked with a program of its own on 2026-12-24); a crop does not
change it.

At another angle GDI+ blends neighbouring pixels (bilinear), and the edges are partly transparent. Large images can also be a grey apart at quarter turns,
where the sine and cosine are not quite 0.

## Two more things to know

- **A window above 255 on an ordinary image** (`WindowingMax` 300, from another program) counts as 255 in every use. Until 2026-12-24 a claim's picture used it as it was, on the
  alpha too, and came out darker ([bug 55](../specs/api-images-forms.md#9-bugs-found)).
- For a DICOM image a value above 255 is on the old 12-bit scale and is divided by 16, whole numbers (`DicomHelper.GetWindowingOnDisplayScale`).
