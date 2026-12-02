# The sensor software's display image beside the 16-bit original

Packages **IMG-DISP-1** (receive and check the display image) and **IMG-DISP-2** (store and link the pair). A design: nothing here is
built yet.

> **Status (2026-12-02): design, for review.** The owner asked for this on 2026-12-02. Section 9 has the questions for the owner, section 10
> what the program needs from a TWAIN source that offers the display image.

It builds on the capture design ([imaging-capture-design.md](imaging-capture-design.md), sections 7.1 CAP-3, 7.8, 7.9, 7.10, 9.3), the
capture metadata ([capture-metadata-v1.md](capture-metadata-v1.md)) and the shared device settings
([sensor-settings-per-device.md](sensor-settings-per-device.md), DEVSET).

## 1. Why

A 16-bit radiograph is stored today as DICOM, and the program shows it through a plain linear window of its samples (the 0.5 to 99.5
percentile window). A sensor maker's own viewer shows the same image only through its own enhancement (for example unsharp masking, CLAHE
and a median filter), so the program's picture looks soft beside it. The program cannot make that rendering: it is the sensor software's,
and no specification of it is published. A TWAIN source that has access to the sensor software can, so the source supplies it.

The request: when a 16-bit radiograph is captured through TWAIN and the source also supplies its own 8-bit display rendering of that
image, keep the 16-bit original (DICOM, as today) in a separate category for originals, and file the 8-bit rendering as the radiograph staff
work with (in the mount slot and the category the capture would get today). The two documents are linked, so either leads to the other.
When the source does not supply a rendering, everything stays as today.

## 2. How it works today

**The transfer** (`ImagingDeviceManager`, `TwainProtocol/TwainSessionCaptureTransfer.cs`; design 7.1 CAP-3):

- In state 4, before each enable, `NegotiateCapture` sets `ICAP_XFERMECH=TWSX_MEMORY` and `ICAP_BITDEPTH` (16, else 14, else 8), and
  `NegotiateExtImageInfo` sets `ICAP_EXTIMAGEINFO=TRUE` when `MSG_QUERYSUPPORT` allows it. It reads `ICAP_SUPPORTEDEXTIMAGEINFO` and asks for
  `TWEI_TWAINDIRECTMETADATA` (0x124B) only when it is listed; `TWEI_PIXELFLAVOR` (0x123F) is always asked.
- `TransferCaptureImage` reads `DAT_IMAGEINFO` for every image, transfers a 16-bit grey image over memory into raw samples
  (`Gray16Builder`: no shift, no window) and anything else as a packed DIB, then, in state 7 after `TWRC_XFERDONE` and before
  `MSG_ENDXFER`, calls `ReadExtImageInfo`: one `DAT_EXTIMAGEINFO / MSG_GET` for the chosen items. A missing item, `TWRC_INFONOTSUPPORTED`,
  `TWRC_DATANOTAVAILABLE` or a failed triplet means "no metadata". Every handle an item carries is freed once, in a `finally`, with
  `DSM_MemFree` when the DSM gave its entry points, otherwise `GlobalFree` (`ITwainMemory`), whether it was used or not. The metadata text is
  read only as far as the block size, the readable memory (`VirtualQuery`) and 4 MiB allow.
- The result is an `AcquiredImage` (`Capture/AcquiredImage.cs`): `Gray16` or `Dib`, `MetadataJson`, the depth in effect and the transfer
  mechanism. On the 32-bit path the helper process runs the same code and sends the image over its pipe (`Helper32/TwainHelperWire.cs`).
  The library writes a journal copy before it raises the image (a 16-bit `.tif` or a `.bmp`), with a sidecar.

**The bit depth** (design 7.8, 9.3; `Session/CaptureBitDepthDecision.cs`): the session asks for more than 8 bits only when the device's
`Bits` asks for it, `[Twain] Allow16Bit=1`, the capture settings check holds, the latest Test capture record for the device matches and
passed at that depth, and the target is a mount slot (a single image with no slot is taken at 8 bits, because its orientation is unknown).

**Saving** (`ImagingCapture/Save`): `RadiographSavePlanner` decides with no database call: a 16-bit image becomes DICOM Digital Intra-Oral
X-Ray, For Presentation (`DicomIntraOralWriter`), with the window stored in `WindowingMin/Max` on the 0-255 scale; an 8-bit image becomes a
lossless 8-bit grey PNG. `RadiographImport` stores the plan through `ImageStore.Import` into the session's category, one `Documents.Update`
for the fields Import does not set (date from the metadata's `acquiredAt`, provider, print heading, window, image type), and the placement
(`MountPlacement.ApplyToDocument`: the slot's `MountItemNum`, tooth numbers, `RotateOnAcquire`, the mount's flip). On any failure it deletes
what it wrote (MyISAM has no transactions) and the session quarantines the image. An 8-bit capture gets an extra ImageCreate security-log
entry with the device, serial, `captureId` and `rendering`; a DICOM's header holds them instead. An 8-bit PNG is offered to the automatic
image analysis upload when the office set the category for it; a DICOM is not.

**The category** (`ControlImages.Acquire.cs`, `CaptureSessionLauncher`): the mount's `DocCategory`, or the selected category for a single
image. Categories are Open Dental's image categories (`DefCat.ImageCats`); their usage letters decide where else a category shows (Chart
module, patient portal, claim attachments, and so on), and a hidden category's documents do not show in the Imaging tree.

**Display** (design 7.8 CAP-W; `CapturePreview`): the session's preview and Last image show a 16-bit image through the same percentile
window; the Imaging module reads DICOM through the in-house reader and applies the stored window; IMG-P3c-2 filters a DICOM's 16-bit data
before its window. Claim attachment and e-mail send a DICOM as an 8-bit JPEG through its stored window (CLAIM-DCM).

**Device settings** (DEVSET): `Bits`, `ByteOrder16`, `Polarity` and the driver's shared `Source.*` keys live in the fork table
`imagingdevicesetting` once the device is stored, with their own hash (`capture-device-settings/1`) checked against the Setup security log;
a Test capture record names that hash. Custom capability numbers (`ContinuousCap`, `SettingsCap`, ...) stay in each computer's `capture.ini`.

**Capture metadata** (`capture-metadata/1`): `rendering` already names `original`, `vendor8`, `vendor8-hd` and `window8`; a 16-bit image is
always `original`. The program does not yet read the `display` member a source adds (section 3.3).

## 3. The source's side (one example; the program names no source)

A source that offers a display rendering publishes, in its own contract:

- **An extended image information item** with a number from the custom range, listed in `ICAP_SUPPORTEDEXTIMAGEINFO` (in one source's
  contract, 0x8001). It needs `ICAP_EXTIMAGEINFO` TRUE, as `TWEI_TWAINDIRECTMETADATA` does.
- **When:** after a 16-bit memory transfer (`ICAP_BITDEPTH` 16) completes, in state 7: after `TWRC_XFERDONE`, before `MSG_ENDXFER`.
- **What:** `DAT_EXTIMAGEINFO` returns the item with `ItemType` `TWTY_HANDLE`: a packed DIB as an 8-bit native transfer would be
  (BITMAPINFOHEADER, 8 bits, a 256-entry grey palette, bottom-up rows padded to 4 bytes, `biXPelsPerMeter` from the resolution). The handle
  is the application's to free. Its size may differ from the original's (the source may rotate it).
- **When there is none:** with an 8-bit transfer, or when it has no rendering, the item's `ReturnCode` is `TWRC_DATANOTAVAILABLE` (9);
  older builds answer `TWRC_INFONOTSUPPORTED`.
- **Metadata:** at 16 bits the capture-metadata object gains `display`:
  `{"item": 32769, "rendering": "vendor8-hd" | "vendor8" | "window8", "width": W, "height": H}`, plus `adjustments` when the source applied
  any; `null` at 8 bits or when there is none. This is an additive member, so `capture-metadata/1` keeps its name (its section 7).
- **Testing:** the source has a fake mode that delivers both images without hardware.

The program treats all of it as untrusted device input (CLAUDE.md): it bounds every size, accepts only the one layout above, and refuses a
bad rendering as a whole, with the reason in the log. The rendering is data the source hands over at run time; the program ships no code
of the sensor software and calls none of it (CLAUDE.md, "Open all the way down").

## 4. The proposal

### 4.1 Settings, per device

Two new device settings in **Capture settings** (Setup > Imaging > Devices > the device > Capture settings; Setup permission, security
logged like every gated key):

| Key | Meaning | Default |
|---|---|---|
| `DisplayItem` | The extended image information item that carries the source's display image, as a hexadecimal number from its published contract (for example `0x8001`). Only `0x8000` to `0xFFFF` (the custom range) is accepted; a standard `TWEI_` number is refused on save. Empty: off. | empty (off) |
| `RawCategory` | The image category (`DefNum` of `DefCat.ImageCats`) the 16-bit originals go to. | empty |

- The feature is on for a device only when **both** are set and the category exists. Capture settings says so in one line under the rows:
  "16-bit originals are kept in <category>; staff work with the sensor software's display image." or "Off: X-rays are stored as 16-bit
  DICOM in their slot."
- **Shared, like `Bits`** (owner question Q2): both are rows of `imagingdevicesetting` once the device is stored (in `[Device.N]` of
  capture.ini before that, as `Bits` is), with the "all computers" mark and no Shared tick. They decide how the practice files the
  device's images, which must not depend on the computer. A computer whose installed source does not list the item simply falls back
  (section 4.8).
- **The device hash** (`capture-device-settings/1`) includes the two keys **only when they are set**, so the hash of every device that does
  not use them stays exactly what it is today (a test pins this). Turning the feature on therefore changes the device's hash, so its Test
  capture record goes stale and the device takes 8-bit X-rays until Test capture runs once, on any computer (owner question Q5). Test capture
  then also checks the display image (section 6.3). Capture settings says this when the save changes either key.
- **The category picker** lists the image categories that are not hidden, plus the current one if it is hidden (as the other capture
  pickers do, `ImageCategoryRule.GetPickList`). It warns about a category carrying the patient picture letter P (`ImageCategoryRule`), and
  refuses one used as the default category of an X-ray mount template, so originals never land where staff file working images.
- **Creating the category:** a **New...** button beside the picker asks for a name (filled with "X-ray originals") and creates an image
  category with no usage letters, not hidden, at the end of the list, through `Defs.Insert` exactly as Setup > Definitions does (Setup
  permission, its DefEdit security-log entry), then selects it. This is the practice's own data entered by a user, not a migration: no
  migration step writes rows into Open Dental's `definition` table. With no usage letters the originals stay out of the Chart module, the
  patient portal, statements, treatment plans and the claim attachment lists.
- **Turning it off:** clear `DisplayItem` (Setup save, logged). Images already paired stay paired; new captures are stored as today. A
  computer with `[Twain] Allow16Bit=0` takes 8-bit X-rays and never pairs.

### 4.2 When the program asks

All of these, in this order:

1. The device's `DisplayItem` is set and valid, and `RawCategory` is a category that exists (checked by the launcher; otherwise the session
   runs as today and its log says why once).
2. In state 4, after `ICAP_EXTIMAGEINFO=TRUE` was accepted, `ICAP_SUPPORTEDEXTIMAGEINFO` lists the number. If it does not, the session logs
   once per open "<source> does not list the display item 0x8001: X-rays are stored as today", and never asks.
3. The enable runs at more than 8 bits over memory transfer, and this image came as `Gray16` (`DAT_IMAGEINFO` 16 bits per pixel, grey).
   An 8-bit image in a 16-bit enable, any native transfer, and any 8-bit enable are never asked about.
4. The transfer ended with `TWRC_XFERDONE` and the session is in state 7.

**How:** a **second** `DAT_EXTIMAGEINFO / MSG_GET` with only that item, right after today's call for the metadata and pixel flavour, and
before `MSG_ENDXFER`. A separate call means a source that fails the whole triplet over the display item cannot cost the image its metadata
(request S5 confirms that the source answers both).

**The answer:**

| Item `ReturnCode` and type | Meaning |
|---|---|
| `TWRC_SUCCESS`, `TWTY_HANDLE`, `NumItems` 1, a non-null handle | A rendering: read and checked (4.3), the handle freed (4.4). |
| `TWRC_DATANOTAVAILABLE` or `TWRC_INFONOTSUPPORTED` | No rendering for this image: today's behaviour, logged as "none". |
| `TWRC_SUCCESS` with another item type | Refused ("not a handle"); a handle-sized item is freed by today's rule (`TwExtImageInfo.IsItemHandle`), anything else is not touched. |
| Any other return code, or the triplet failing | No rendering, logged with the code (and `DAT_STATUS` for a failed triplet). |

A non-success item's `Item` is never read or freed: TWAIN leaves it undefined, and freeing a pointer the source did not hand over can crash
the program.

### 4.3 Checking the display image (untrusted input)

`DisplayDibCheck` (new, in `ImagingDeviceManager/Imaging`, pure, no TWAIN state) takes the locked pointer, the block size and the
original's width, height and resolution, and either returns a copy of the packed DIB or a reason. Every rule must hold, or the rendering is
refused as a whole:

- **Reading is bounded before anything is copied.** The header is read only when at least 40 bytes are readable (the allocator's block size
  when it knows it, otherwise `VirtualQuery`, as for the metadata). The expected length is computed in 64 bits from the header:
  40 + 1024 + stride x height, stride = (width x 8 + 31) / 32 x 4. It must be at most 64 MiB and no more than the readable bytes; exactly that
  many bytes are copied, nothing past them is read.
- **The header, exactly:** `biSize` 40 (not a V4 or V5 header); `biWidth` and `biHeight` from 1 to 8192, `biHeight` positive (bottom-up);
  `biPlanes` 1; `biBitCount` 8; `biCompression` `BI_RGB`; `biSizeImage` 0 or stride x height; `biClrUsed` 0 or 256; `biClrImportant` 0 or
  256; `biXPelsPerMeter` and `biYPelsPerMeter` above 0.
- **The palette, exactly:** 256 entries, entry *i* = blue *i*, green *i*, red *i*, reserved 0. Anything else (a colour table, an inverted
  ramp, fewer entries) is refused: the program never guesses what a palette means.
- **The size:** width and height equal the original's, or are exchanged only when the metadata's `display.adjustments.rotate` is 90 or 270.
  Any other size (scaled, cropped, or exchanged without a reported rotation) is refused, because the pair would no longer show the same
  anatomy pixel for pixel (request S1).
- **The resolution:** equal to the original's (`DAT_IMAGEINFO` resolution, exchanged with the axes when rotated) within 0.5%. A rendering
  with another resolution would make measurements on the working image wrong.
- **The metadata, when present:** `display.item` equals the number asked for, and `display.width` and `display.height` equal the DIB's. A
  disagreement refuses the rendering. Metadata without `display`, or no metadata, does not refuse it; the pair then records the rendering as
  "not reported" (request S8).
- **Orientation:** a `display.adjustments` that is not orientation-neutral (rotate not 0, or flip not `none`; the rule of capture metadata
  section 3.2) refuses the rendering (owner question Q6): the slot's own rotation would be applied on top of the source's, and a mirrored
  radiograph shows the wrong side. Brightness and contrast adjustments are accepted and recorded.
- The padding bytes at the end of each row are not looked at.

A refusal is logged with the reason ("Display image of <source> refused: biBitCount 24, not 8"), written to the image's sidecar
(`DisplayRendering=refused`, `DisplayRenderingReason=...`), and the session shows one notice per session, not per image: "The sensor
software's display image could not be used (<reason>). X-rays of this session are stored as 16-bit only; see the capture log."

### 4.4 The handle

Freed exactly once, by the library, in the `finally` of the read, whether the check passed, refused it or threw: with `DSM_MemFree` when the
DSM supplied its entry points, otherwise `GlobalFree`, the rule every other source handle follows (design 7.1, "Handle ownership"). The
copy is made while the handle is locked and the lock is released before the free. Nothing keeps the pointer after the call. The fake DSM
counts allocations and frees, and every test ends with none outstanding (6.1).

### 4.5 What travels with the image

`AcquiredImage` gains `DisplayDib` (the checked packed DIB, or null), `DisplayRenderingStatus` (`None`, `NotListed`, `NotAvailable`,
`Refused`, `Received`) and `DisplayRenderingReason`. On the 32-bit path the helper runs the same read and check and sends the DIB as a second
payload; the wire's version goes up and both ends refuse a mismatch, as today. The journal writes the rendering beside the 16-bit copy
(`<name>.display.bmp`) with the two sidecar keys, so a capture that has to be recovered keeps both images; the quarantine does the same.

### 4.6 What is stored

When the image is 16-bit, would be stored as DICOM today (every condition of design 7.8 holds, `Is16BitAllowed`), and has a checked
rendering, the planner makes a **pair plan**; otherwise it makes today's plan.

| | The original | The working image |
|---|---|---|
| What | the 16-bit samples, exactly as today (verified inversion, BitsStored rule, all DICOM attributes of design 7.8) | the source's display rendering |
| File | DICOM Digital Intra-Oral X-Ray, For Presentation, `.dcm`, 16 bits allocated | lossless 8-bit greyscale PNG, `.png` (`PngEncoder`, the DIB's resolution in `pHYs`) |
| Category | `RawCategory` | the session's category, as today (the mount's) |
| Placement | no mount item (`MountItemNum` 0): a document of its own in its category, not in the mount | the target slot, exactly as today (`MountPlacement`), or the unmounted item a retake or recovery uses |
| `ImgType`, print heading | Radiograph, yes | Radiograph, yes |
| Window | the percentile window on the 0-255 scale, as today | 0 / 0 (8-bit, shown as stored) |
| Date, provider | from `acquiredAt` and the banner, as today | the same |
| Tooth numbers, rotation, flip | the slot's (so it opens the same way round when viewed on its own) | the slot's, as today |
| Description | "16-bit original: <slot label>" | empty, as today |
| Security log | Import's ImageCreate entry | Import's entry, plus the capture entry of an 8-bit capture, which names the device, serial, `captureId`, the rendering (`vendor8-hd`, ...), its adjustments if any, and "display image of the 16-bit original DocNum N" |

Neither file is altered by the other: the original is never re-windowed from the rendering, and the rendering is never re-made from the
original. The working image is the one that takes staff's adjust filters (IMG-P3a), drawings, signatures and tooth chart use.

**Order of writes** (MyISAM has no transactions; design 7.12, "Saving"): (1) plan both files with no database call; (2) import the original
into `RawCategory` and update its fields; (3) import the working image into the session's category, update its fields and placement;
(4) insert the link row (4.7); (5) the capture log entry. A failure in 2 to 4 deletes what was written, in reverse order, and the session
quarantines the image with its rendering, exactly as a failed save does today; an undo that fails names the DocNums to delete by hand.
A failure in 5 is a warning, as today.

**Recovery:** the quarantine's Assign and the recovery filer check a rendering file again with the same rules (the folder is writable by
every user, so the file is untrusted again) and file the pair when the device's settings still turn the feature on; otherwise they file as
today.

### 4.7 The link

Open Dental's `document` table has no field for it: `Note` and `Description` belong to staff, and `ExternalGUID` and `ExternalSource`
belong to the imaging bridges that write them. Using any of them would change what an Open Dental column means. So the link is a
**fork-only table** (CLAUDE.md, "Fork schema changes compose with Open Dental's"), declared in a `ForkTableSet` (`DocumentPairTables`) and
created empty by a SQL fork migration step at the next free level when the package is built (2026120201 if still free; the step's nine
following levels kept for this feature):

```sql
CREATE TABLE `documentpair` (
  `DocumentPairNum` bigint(20) NOT NULL AUTO_INCREMENT,
  `DocNumOriginal` bigint(20) NOT NULL,
  `DocNumDisplay` bigint(20) NOT NULL,
  `CaptureId` varchar(255) NOT NULL DEFAULT '',
  `Rendering` varchar(32) NOT NULL DEFAULT '',
  `ImagingDeviceNum` bigint(20) NOT NULL DEFAULT 0,
  `DateTCreated` datetime NOT NULL DEFAULT '0001-01-01 00:00:00',
  PRIMARY KEY (`DocumentPairNum`),
  UNIQUE KEY `DocNumOriginal` (`DocNumOriginal`),
  UNIQUE KEY `DocNumDisplay` (`DocNumDisplay`),
  KEY `CaptureId` (`CaptureId`)
) ENGINE=MyISAM DEFAULT CHARSET=utf8mb3 COLLATE=utf8mb3_general_ci
```

- One row per pair; a document is in at most one pair (the unique keys). `CaptureId` is the metadata's `captureId` (the same for both
  images, by the source's contract), kept so a redelivered or recovered copy can be matched to the pair; empty when the image had no
  metadata. `Rendering` is `display.rendering`, or empty when not reported. No `PatNum`: both documents carry it, so it cannot drift.
- Business class `DocumentPairs` on a generated CRUD class, parameters in every statement, Middle Tier aware. `Documents.Delete` deletes the
  rows that name the document, as it deletes its `documentadjust` row today, so no link outlives a document, whatever window deleted it.
- A link is used only when both documents exist and belong to the same patient; otherwise the program shows "The linked image is missing or
  belongs to another patient" and opens nothing. A row whose documents are gone is ignored and deleted when found.
- Open Dental, reading the same database, sees two ordinary documents and ignores the table; the schema verifier accepts it as fork-only;
  the adoption tools' `allowed-differences.adoption.json` gains its `TableAdded` rule; `db/init/new-database.sql` is regenerated.

### 4.8 The fallback

Today's behaviour, image by image: the 16-bit DICOM goes into the slot in the session's category, with no pair, when

- the feature is off for the device (either key empty, the category deleted), or this computer takes 8 bits;
- the installed source does not list the item, or answers `TWRC_DATANOTAVAILABLE` / `TWRC_INFONOTSUPPORTED`, or the call fails;
- the rendering is refused (4.3);
- the image is not one the program would store as 16-bit DICOM today.

Each case is logged (capture log, sidecar status); a refusal also shows the once-per-session notice. Capture never waits for or depends on
the rendering.

### 4.9 What the rest of the program does with a pair

| Where | What happens |
|---|---|
| The mount | Shows the working image in its slot. The original is not in the mount. |
| The Imaging tree | The original shows under `RawCategory`, as any document of a category does. A practice that wants originals out of sight hides the category in Setup > Definitions; the link still reaches them (owner question Q3). |
| The capture session | The slot tile, the preview and Last image show the working image (what staff will work with). The status line says "Saved (16-bit original kept)". A fallback shows the 16-bit image through its window, as today. |
| Image Info (the Info button, `FrmDocInfo`) | One new line: on the working image, "16-bit original: <category>, <date>" with an **Open** button; on the original, "Display image in <mount>, <slot>" with **Open**. Open shows the other document in the image viewer (`FormImageViewer`, its own window), so it works when the original's category is hidden. |
| Delete | Deleting either asks once: "This X-ray has a linked 16-bit original (or display image). Delete it too?" Yes deletes both, No only this one, Cancel nothing (owner question Q4). Each document goes through its own checks (ImageDelete for its date, signed images, task and lab attachments); one that may not be deleted stays, and the message says why. Deleting a mount asks the same once for all its working images' originals. |
| Move to Patient | Moves both, always, with one question naming both; a pair is never split across patients. |
| Move out of or into a mount, Retake | Moves the working image only; the link stays. |
| Export, Copy, Print, e-mail, claim attachment | Act on the document selected, as today: the working image is an 8-bit PNG, so it is exported, printed and attached as 8-bit captures are; the original exports as its `.dcm` when it is the one selected. |
| Automatic image analysis upload | The working image is offered under its category's rule, as an 8-bit capture is today; the original never is (owner question Q7). |
| DICOM network send | The program has none (design section 3: DICOM export and PACS are out of scope). A later design that adds one sends the original and names its pair. |
| Patient merge, Open Dental's own tools | They move or delete ordinary documents; the link follows the DocNums, and a broken link is shown as above. |

### 4.10 Size and rotation

The working image normally has the original's size. An exchanged width and height is accepted only with a reported 90 or 270 degree
rotation, and Q6 recommends refusing any rotation, so in practice the pair has the same grid. The working image takes the slot's rotation
and flip; the original takes the same values, so both open the same way round.

## 5. The API rule

CLAUDE.md: "New features take the API path." This feature keeps the **direct path**, for the reasons
[fb2-blockouts-and-mounts.md](fb2-blockouts-and-mounts.md) and [fb2-chart-notes-and-claims.md](fb2-chart-notes-and-claims.md) give:

- **It is a change to how capture files Open Dental's own data.** The two images are Open Dental `document` rows and files in the image
  store, written by the capture saver through `ImageStore.Import`, `Documents.Update` and `MountItems`, the business methods the documents
  area uses everywhere. Capture is bound to the workstation (the sensor and its TWAIN source are on this computer), and the files go to the
  practice's image store from here.
- **One writer per table** ([openpms-api-mode.md](openpms-api-mode.md), section 1): documents move to the API only as a whole area. Writing
  the link through the API while the documents it links are written directly would make two writers for one save, with no way to undo
  together.
- **The new table is an annex of the documents area**, like `documentadjust`: `DocumentPairs` is listed with the documents area, and moves
  with it when that area is routed to the API. The device settings are DEVSET's table, which stays with the program's Setup.

## 6. Tests

### 6.1 The library (ImagingDeviceManagerTests, the fake DSM)

The fake DSM gains a display item: listed or not; answering with a valid DIB, `TWRC_DATANOTAVAILABLE`, `TWRC_INFONOTSUPPORTED`, a failed
triplet, a non-handle type, a handle in a non-success item; handles from `DSM_MemAllocate` and from `GlobalAlloc`; a block smaller than the
header says. Tests: asked only when configured, listed, 16-bit and in state 7, in a second call after the metadata; never at 8 bits, for an
8-bit image in a 16-bit enable, or over native transfer; the metadata survives a failing display call; every handle freed exactly once on
every path (the fake's allocation count ends at zero), a non-success item's pointer never freed; the helper's wire round trip with and
without the display payload, and a version mismatch refused; the journal and quarantine write the `.display.bmp` and the sidecar keys.

### 6.2 Units (ImagingCaptureTests, no database)

- `DisplayDibCheck`, one test per rule with a crafted DIB: header 108 or 124, 24 or 16 bits, `BI_RLE8` and `BI_BITFIELDS`, 128 colours, a
  non-grey entry, an inverted ramp, a reserved byte set, top-down, zero or negative sizes, 8193 wide, the original's size plus one, exchanged
  without rotation, exchanged with rotate 90 (refused under Q6, accepted if the owner decides otherwise), wrong `biSizeImage`, zero and
  0.6%-off resolution, a block shorter than the computed length, a length over 64 MiB, metadata disagreeing on item, width or height; and a
  valid DIB accepted, with and without metadata.
- The settings: `DisplayItem` parsing (hex, the custom range only), `RawCategory` validation, the picker's rules; the device hash unchanged
  for a device without the keys (pinned against today's value), changed when either is set; a stale Test capture record after turning it on.
- The planner: the pair plan's two files and fields (table in 4.6), today's plan in every fallback case of 4.8.
- `RadiographImport` with a fake store: the order of writes; a failure at each step undoes exactly what was written and quarantines; the
  link row's values.
- The pair rules: delete asks once, Yes and No; a partner that may not be deleted; Move to Patient moves both; a broken link.

### 6.3 Database, migration, end to end

- A new `DocumentPairDbTests`: the CRUD with parameters, the unique keys, `Documents.Delete` removing the row, the lookups from either side.
- ForkMigrationTests: the step is idempotent and its statement is the declaration, character for character; `ForkTables.VerifyDatabase`
  and the schema verifier accept the table; `new-database.sql` regenerated; the adoption rule.
- **Test capture** gains a line for the display image: "Display image: received, vendor8-hd, 1500 x 2000, checks passed" (or "none" or
  "refused: <reason>"), and shows it beside the 16-bit image. The verification record gains `displayItem=` and `display=received|none|refused`
  (an unknown pair already parses), for the audit trail; it does not decide the bit depth.
- **The source's fake mode** (manual, on a test computer, before the owner's sign-off): Test capture, then a four-slot series, with the
  source producing both images: four pairs, the working images in the slots, the originals in the category, Info leading both ways, delete
  and Move to Patient asking as above; then the source's display item answering "not available" and a malformed DIB from the fake DSM give
  today's result. The program's automated tests never depend on a private source.

### 6.4 Windows and galleries

Touched: Capture settings (`FrmCaptureSettings`: the two rows, the picker, New...), Test capture (`FrmTestCapture`: the display line and
picture), the capture session (`FrmCaptureSession`: the status text), Image Info (`FrmDocInfo`: the link line and Open), and the new-category
name prompt. Each gets its before and after gallery at 100% and 150% with synthetic patients, audited before the owner sees it; approvals go
to `approved.tsv`. The delete and move questions are message boxes and get no gallery.

### 6.5 Where it lives (ui-organization 6.1)

- Daily part: no new entry; the capture session as today, and the link line in Image Info, an action on the image beside Open Dental's own
  fields (U5, one place). Setup part: Capture settings, already under Setup > Imaging > Devices (U2).
- No attention count, no shortcut, no module, no window that opens on its own (U4, U5, U6, U10). Names: "Display image", "16-bit original",
  "Category for 16-bit originals" (U7). Nothing hidden (U8). No Open Dental element moves (U11).

## 7. Documents

- How-to: [take-x-rays.md](../how-to/take-x-rays.md) gains a set-up step ("To keep the 16-bit originals apart ...") and a short section
  "The 16-bit original" with a screenshot of Image Info; [share-sensor-settings.md](../how-to/share-sensor-settings.md) lists the two keys
  among the "all computers" rows. Synthetic patients only.
- [capture-metadata-v1.md](capture-metadata-v1.md): the `display` member in section 3 and its use in section 5.
- [imaging-capture-design.md](imaging-capture-design.md): 7.1 CAP-3 (the second call), 7.8 (the pair), 7.9, 9.3 (the keys); the
  [clinic setup runbook](../admin/intraoral-capture-setup.md); the fork migration README; [docs/README.md](../README.md).
- Port notes `IMG-DISP-1.md` and `IMG-DISP-2.md`.

## 8. Risks

| Risk | Mitigation |
|---|---|
| Staff diagnose on the sensor software's enhancement, which can add halos or hide fine detail | It is what the sensor's own viewer shows; the untouched original is one click away; the owner decides (Q1). |
| A malformed or hostile DIB | Exact layout only, every size bounded before reading, refused as a whole; fuzz-style unit tests. |
| A handle leaked or freed twice | One `finally`, one free per handle; the fake DSM's counts in every test. |
| A pair split by a tool outside the program | Links are checked on use and shown as broken; Move to Patient and delete in the program keep pairs whole. |
| Storage grows | An 8-bit PNG adds roughly a quarter to a half of the DICOM's size per X-ray. |
| A source rotates or mirrors the rendering | Refused unless orientation-neutral (Q6); the runbook keeps the sensor software's adjustments neutral. |
| A slow rendering in state 7 | The call blocks the transfer; Test capture shows the time it took, and the source is asked for a typical time (S6). |
| Turning it on makes the device take 8 bits until Test capture runs | Capture settings says so on save (Q5). |

## 9. Questions for the owner

- **Q1. The working image.** File the sensor software's display image as the radiograph staff work with (in the slot), and keep the 16-bit
  original beside it? *Recommended: yes, as asked.* Alternative: keep the DICOM in the slot and the rendering as the extra document.
- **Q2. Where the two settings live.** *Recommended: shared for the device, in the database, like `Bits`,* so every computer files the
  device's X-rays the same way. Alternative: per computer, in capture.ini, like the capability numbers.
- **Q3. The originals' category.** *Recommended: a visible category with no usage letters, created from Capture settings (New...), named
  "X-ray originals" by default;* a practice may hide it later. Alternative: created hidden, so originals are reached only through Image Info.
- **Q4. Deleting and moving.** *Recommended: deleting one asks once (Yes deletes both); Move to Patient always moves both.*
- **Q5. Turning it on needs one Test capture.** *Recommended: yes,* because the keys are in the device's settings hash, so their change is
  logged and checked like `Bits`; Test capture then also checks the display image.
- **Q6. A rotated or mirrored rendering.** *Recommended: refuse it and keep the 16-bit original in the slot,* with the notice. Alternative:
  store it with a warning, as 8-bit captures do today.
- **Q7. Automatic image analysis upload.** *Recommended: the working image goes under its category's rule, as 8-bit captures do; the
  original never.*

## 10. Requests to the source

To be sent through the session that maintains the source; the program does not depend on any answer to stay safe, but the answers decide
whether a valid rendering is ever refused.

- **S1. Size.** Is the rendering ever scaled, cropped or padded, or only rotated? The program accepts the original's size, or the exchanged
  size only with a reported 90 or 270 degree rotation.
- **S2. Resolution.** Are `biXPelsPerMeter` and `biYPelsPerMeter` always set, and equal to the original's resolution (exchanged when
  rotated)?
- **S3. Palette and sense.** Is the palette always the ascending grey ramp (*i*, *i*, *i*, 0), with 0 as black whatever `ICAP_PIXELFLAVOR`
  says, so the rendering never needs the program's inversion?
- **S4. Allocation.** Is the handle allocated with `DSM_MemAllocate` when the DSM gave its entry points, else `GlobalAlloc`, as the other
  handles are, and does its block hold exactly the packed DIB?
- **S5. Calls.** Is the item answered in a second `DAT_EXTIMAGEINFO` call in the same state 7, after the call for 0x124B and 0x123F? Does
  asking it in the same call change the other items' answers? Does each call that returns it hand over a new handle?
- **S6. Time.** How long does the rendering take, typically and at most (the call blocks the transfer)? Is it made only when asked?
- **S7. Redelivery and 14 bits.** Does a redelivered 16-bit image come with its rendering and the same `captureId`? Is it offered after a
  14-bit transfer, or only at 16?
- **S8. Metadata.** Is `display` always present at 16 bits (null when there is none), with `item` equal to the number answered and `width`
  and `height` equal to the DIB's? When does the source give `window8` rather than its own enhancement?
- **S9. Errors.** Is a rendering that failed in the sensor software reported in the item's `ReturnCode` (which code), never by failing the
  whole triplet?
- **S10. The number.** Which contract version publishes the item, and is it listed in `ICAP_SUPPORTEDEXTIMAGEINFO` only by builds that
  implement it?

## 11. Packages

1. **IMG-DISP-1, receive and check** (ImagingDeviceManager, the helper): the negotiation's listed check, the second call, `DisplayDibCheck`,
   the handle rule, `AcquiredImage` and the wire, the journal and quarantine copies, the fake DSM, the tests of 6.1 and the check's units.
   Nothing is stored differently yet: the session logs what it received. Port note, a full build, the suites.
2. **IMG-DISP-2, store and link** (ImagingCapture, Business, the program): the migration step and `DocumentPairTables`, `DocumentPairs` and
   its CRUD, `Documents.Delete`, the two settings and the category picker, the bit-depth decision and launcher, the pair plan and its
   writes, recovery, Test capture, Image Info, delete and Move to Patient, the galleries, the how-to with screenshots, the documents of
   section 7, the port note, a full build and `-Mode Full` (schema and UI change).

Each package starts after this design is reviewed and the owner has answered section 9.
