# The sensor software's display image beside the 16-bit original

Packages **IMG-DISP-1** (receive and check the display image) and **IMG-DISP-2** (store and link the pair). Both are built (port notes
[IMG-DISP-1](../port-notes/IMG-DISP-1.md) and [IMG-DISP-2](../port-notes/IMG-DISP-2.md); the table is created by fork migration step 2026120201,
`db/migrations/2026120201_document_pairs.sql`).

> **Status (2026-12-02): built (IMG-DISP-1 and IMG-DISP-2), after the owner's approval of 2026-12-02 ("build it").** The owner asked for this on 2026-12-02 and answered its questions the same day (section 9:
> the rendering is the working image, a rotated or mirrored rendering is paired anyway, deleting either image deletes both, the settings are
> shared; the questions not asked take the design's recommendations). The example source's answers to the program's requests are folded
> in (section 10).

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
entry with the device, serial, `captureId` and `rendering`; a DICOM's header holds them instead. Every X-ray is offered to the automatic
image analysis upload when the office set the category for it, a DICOM as the picture it is shown as ([IMG-16ALL](xray-16bit-originals.md), section 14).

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

A source that offers a display rendering publishes, in its own contract, the following. This is one example source's contract, with its
answers to the program's questions of 2026-12-02 (section 10); the program relies only on what it checks itself.

- **An extended image information item** with a number from the custom range, listed in `ICAP_SUPPORTEDEXTIMAGEINFO` (in the example,
  0x8001). It needs `ICAP_EXTIMAGEINFO` TRUE, as `TWEI_TWAINDIRECTMETADATA` does. **Support is detected only by that listing,** never by
  the source's version text.
- **When:** after a 16-bit memory transfer (`ICAP_BITDEPTH` 16) completes, in state 7: after `TWRC_XFERDONE`, before `MSG_ENDXFER`. Any
  number of `DAT_EXTIMAGEINFO` calls in that state are answered, each with a new handle, and the item may be asked alone or with others in
  one call. Outside state 7, or without `ICAP_EXTIMAGEINFO` TRUE, the call fails with `TWCC_SEQERROR`. The example source offers only 8 or
  16 bits, and redelivered 16-bit images get a rendering too.
- **What:** the item with `ItemType` `TWTY_HANDLE`: a packed DIB equal to what an 8-bit transfer of the same image delivers. Always a 40-byte BITMAPINFOHEADER,
  8 bits per pixel, `BI_RGB`, `biHeight` positive (bottom-up), `biClrUsed` = `biClrImportant` = 256, then 256 ascending RGBQUADs
  (*i*, *i*, *i*, 0), rows padded to 4 bytes, `biSizeImage` = stride x height. `biXPelsPerMeter` = `biYPelsPerMeter` = pixels per inch /
  0.0254, rounded, never 0.
- **Size and orientation:** never scaled or cropped. It has the original's size and orientation unless the source's own adjust settings
  rotate it (90 or 270 degrees exchange width and height) or flip it; `display.adjustments` then says so. Those settings are neutral by
  default.
- **The handle** comes from `DSM_MemAllocate` when the DSM supplied its entry points (`DAT_ENTRYPOINT`), otherwise from `GlobalAlloc(GHND)`.
  The application frees it once, with `DSM_MemFree` or `GlobalFree` to match: the rule for every other handle of the source.
- **Per-item answers:** `TWRC_SUCCESS` with the handle; `TWRC_DATANOTAVAILABLE` (9) at 8 bits, when there is no rendering, or when the
  source ran out of memory; `TWRC_INFONOTSUPPORTED` (8) from older sources and sources that do not list the item. The only call-level
  failures are `TWCC_SEQERROR` and `TWCC_BADVALUE` (a null pointer).
- **Time:** the rendering is made before the source reports the image ready (about 1 s per image); the `DAT_EXTIMAGEINFO` answer only reads
  it (milliseconds).
- **Metadata:** from the source version that offers the item, the capture-metadata object always has `display`: at 16 bits an object
  `{"item": 32769, "rendering": "vendor8-hd" | "vendor8" | "window8", "width": W, "height": H}`, plus `adjustments` when the source applied
  any, or `null` when there is no rendering; `null` at 8 bits. `window8` means the sensor software supplied neither of its own renderings
  and the source made its own linear window. This is an additive member, so `capture-metadata/1` keeps its name (its section 7).
- **Testing:** the source has a fake mode, turned on and given an image size from the environment, that delivers both images without
  hardware.

The program treats all of it as untrusted device input (CLAUDE.md): another source, or a faulty build, may send anything. It bounds every
size, accepts only the one layout above, and refuses a bad rendering as a whole, with the reason in the log. The rendering is data the source hands over at run time; the program ships no code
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
- **Shared, like `Bits`** (owner, 2026-12-02, Q2): both are rows of `imagingdevicesetting` once the device is stored (in `[Device.N]` of
  capture.ini before that, as `Bits` is), with the "all computers" mark and no Shared tick. They decide how the practice files the
  device's images, which must not depend on the computer. A computer whose installed source does not list the item simply falls back
  (section 4.8).
- **The device hash** (`capture-device-settings/1`) includes the two keys **only when they are set**, so the hash of every device that does
  not use them stays exactly what it is today (a test pins this). Turning the feature on therefore changes the device's hash, so its Test
  capture record goes stale and the device takes 8-bit X-rays until Test capture runs once, on any computer (Q5, the recommendation taken). Test capture
  then also checks the display image (section 6.3). Capture settings says this when the save changes either key.
- **The category picker** lists the image categories that are not hidden, plus the current one if it is hidden (as the other capture
  pickers do, `ImageCategoryRule.GetPickList`). It warns about a category carrying the patient picture letter P (`ImageCategoryRule`), and
  refuses one used as the default category of an X-ray mount template, so originals never land where staff file working images.
- **Creating the category:** a **New...** button beside the picker asks for a name (filled with "X-ray originals") and creates an image
  category with no usage letters, not hidden (Q3, the recommendation taken), at the end of the list, through `Defs.Insert` exactly as Setup > Definitions does (Setup
  and DefEdit permissions, its DefEdit security-log entry), then selects it. This is the practice's own data entered by a user, not a migration: no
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
   An 8-bit image in a 16-bit enable, any native transfer, and any 8-bit enable are never asked about. The rule is the program's own and
   holds for any source; a 14-bit image (from a source that offers 14 bits) is asked about like a 16-bit one, and a source without a
   rendering for it answers "not available".
4. The transfer ended with `TWRC_XFERDONE` and the session is in state 7.

**How:** a **second** `DAT_EXTIMAGEINFO / MSG_GET` with only that item, right after today's call for the metadata and pixel flavour, and
before `MSG_ENDXFER`. The example source answers either way (one call or two, each with a new handle); a separate call is kept because it
means a source that fails the whole triplet over the display item cannot cost the image its metadata. The call costs milliseconds: the
source made the rendering before it reported the image ready.

**The answer:**

| Item `ReturnCode` and type | Meaning |
|---|---|
| `TWRC_SUCCESS`, `TWTY_HANDLE`, `NumItems` 1, a non-null handle | A rendering: read and checked (4.3), the handle freed (4.4). |
| `TWRC_DATANOTAVAILABLE` (9) | No rendering for this image (none made, or the source ran out of memory): today's behaviour, logged as "not available". |
| `TWRC_INFONOTSUPPORTED` (8) | The source does not offer the item after all: today's behaviour, logged as "not supported". |
| `TWRC_SUCCESS` with another item type | Refused ("not a handle"); a handle-sized item is freed by today's rule (`TwExtImageInfo.IsItemHandle`), anything else is not touched. |
| Any other return code, or the triplet failing (`TWCC_SEQERROR`, `TWCC_BADVALUE`, any other condition) | No rendering, logged with the code (and `DAT_STATUS` for a failed triplet); a failed triplet is a contract deviation in the log. |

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
  256; `biXPelsPerMeter` and `biYPelsPerMeter` above 0. (The example source always sends 256, 256 and stride x height; the program also
  accepts the 0 that a BITMAPINFOHEADER allows for these, which means the same layout.)
- **The palette, exactly:** 256 entries, entry *i* = blue *i*, green *i*, red *i*, reserved 0. Anything else (a colour table, an inverted
  ramp, fewer entries) is refused: the program never guesses what a palette means.
- **The orientation the source reports** (owner, 2026-12-02, Q6: a rotated or mirrored rendering is paired anyway). The rendering's
  orientation is read from `display.adjustments`: `rotate` must be one of 0, 90, 180 or 270 and `flip` one of `none`, `h`, `v` or `both`
  (a missing member counts as 0 or `none`; a missing `adjustments` as neutral). Any other or unreadable value of these two refuses the
  rendering, since the program could not tell which way round it is. The other members (brightness, contrast, invert, levels, relief,
  sharpen, gamma, and any the program does not know) do not refuse it: they are the sensor software's look, recorded as they are (4.7).
- **The size, against that orientation:** never scaled or cropped. With `rotate` 0 or 180 the width and height equal the original's; with
  90 or 270 they are the original's exchanged; a flip changes neither. Any other size (scaled, cropped, exchanged without a reported
  rotation, not exchanged with one) is refused, because the pair would no longer show the same anatomy pixel for pixel. A mirror cannot be
  seen in the size: the program trusts `flip` for it, and the source's adjust settings are neutral by default.
- **The resolution:** `biXPelsPerMeter` and `biYPelsPerMeter` each equal the original's (`DAT_IMAGEINFO` resolution in dots per inch /
  0.0254, rounded, the axes exchanged when rotated by 90 or 270) within 1 pixel per metre, the rounding. A rendering with another
  resolution would make measurements on the working image wrong.
- **The metadata:** when `display` is an object, `display.item` equals the number asked for and `display.width` and `display.height` equal
  the DIB's. When the metadata has `display: null` but the item answered with a handle, the two disagree and the rendering is refused. A
  source whose metadata has no `display` member at all (or no metadata), but whose item answers, is accepted with the rendering recorded
  as "not reported" and neutral orientation, so the size must then be the original's.
- **The rendering name:** `vendor8-hd`, `vendor8` and `window8` are all accepted and recorded; `window8` is the source's own linear window,
  still its 8-bit view of the image (Q8). Any other name is recorded as written (bounded to 32 characters, control characters removed)
  and does not refuse the rendering.
- The padding bytes at the end of each row are not looked at.

A refusal is logged with the reason ("Display image of <source> refused: biBitCount 24, not 8"), written to the image's sidecar
(`DisplayRendering=refused`, `DisplayRenderingReason=...`), and the session shows one notice per session, not per image: "The sensor
software's display image could not be used (<reason>). X-rays of this session are stored as 16-bit only; see the capture log."

### 4.4 The handle

Freed exactly once, by the library, in the `finally` of the read, whether the check passed, refused it or threw: with `DSM_MemFree` when the
DSM supplied its entry points (`DAT_ENTRYPOINT`), otherwise `GlobalFree`, the rule every other source handle follows (design 7.1, "Handle
ownership"), and the one the example source allocates for (`DSM_MemAllocate`, else `GlobalAlloc(GHND)`). Each call's handle is new, so a
second call never frees the first call's handle twice. The
copy is made while the handle is locked and the lock is released before the free. Nothing keeps the pointer after the call. The fake DSM
counts allocations and frees, and every test ends with none outstanding (6.1).

### 4.5 What travels with the image

`AcquiredImage` gains `DisplayDib` (the checked packed DIB, or null), `DisplayRenderingStatus` (`None`, `NotListed`, `NotAvailable`,
`NotSupported`, `Refused`, `Received`), `DisplayRenderingReason`, and `DisplayOrientation` (the rotate and flip the check accepted). On the 32-bit path the helper runs the same read and check and sends the DIB as a second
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
| Tooth numbers | the slot's | the slot's, as today |
| Rotation, flip (`DegreesRotated`, `IsFlipped`) | the slot's, as today | the slot's, as today; nothing undoes the source's rotation or flip, so a rendering the source rotated or mirrored shows that way (4.10) |
| Description | "16-bit original: <slot label>" | empty, as today |
| Security log | Import's ImageCreate entry | Import's entry, plus the capture entry of an 8-bit capture, which names the device, serial, `captureId`, the rendering (`vendor8-hd`, ...), its adjustments as the source reported them, and "display image of the 16-bit original DocNum N" |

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
  `Adjustments` varchar(1000) NOT NULL DEFAULT '',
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
  metadata. `Rendering` is `display.rendering`, or empty when not reported. `Adjustments` records `display.adjustments` with the pair
  (owner, Q6): its members as `name=value` pairs, in the order received, separated by `;`, written invariantly, control characters removed,
  at most 1000 characters (a longer text is cut and ends with `...`); empty when the source applied none. It is what Image Info shows to
  explain why the two images differ (4.10). No `PatNum`: both documents carry it, so it cannot drift.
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
| The Imaging tree | The original shows under `RawCategory`, as any document of a category does. A practice that wants originals out of sight hides the category in Setup > Definitions; the link still reaches them (Q3). |
| The capture session | The slot tile, the preview and Last image show the working image (what staff will work with). The status line says "Saved (16-bit original kept)". A fallback shows the 16-bit image through its window, as today. |
| Image Info (the Info button, `FrmDocInfo`) | One new line: on the working image, "16-bit original: <category>, <date>" with an **Open** button, followed by the rendering's name and, when the source applied any, its adjustments (for example "vendor8-hd, rotated 90, mirrored left to right"); on the original, "Display image in <mount>, <slot>" with **Open**. Open shows the other document in the image viewer (`FormImageViewer`, its own window), so it works when the original's category is hidden. |
| Delete | Deleting either image of a pair **always deletes both** (owner, 2026-12-02, Q4). The usual question names both ("Delete this X-ray and its 16-bit original?"). Both go through their checks first (ImageDelete for each one's date, signed images, task and lab attachments); if either may not be deleted, neither is, and the message says which and why. Deleting the original removes the working image from its slot too. Deleting a mount deletes the originals of its working images with them, and its question says how many. As a safety net, `ImageStore.DeleteDocuments` adds a missing partner to the list it deletes, so no path of the program leaves half a pair; `Documents.Delete` removes the link row. |
| Move to Patient | Moves both, always (owner, Q4), with one question naming both; a pair is never split across patients. |
| Move out of or into a mount, Retake | Moves the working image only; the link stays. |
| Export, Copy, Print, e-mail, claim attachment | Act on the document selected, as today: the working image is an 8-bit PNG, so it is exported, printed and attached as 8-bit captures are; the original, when it is the one selected, exports as a picture as on the screen or as its `.dcm`. |
| Automatic image analysis upload | The working image is offered under its category's rule, as an 8-bit capture is today; the original never is (Q7). |
| DICOM network send | The program has none (design section 3: DICOM export and PACS are out of scope). A later design that adds one sends the original and names its pair. |
| Patient merge, Open Dental's own tools | They move or delete ordinary documents; the link follows the DocNums, and a broken link is shown as above. |

### 4.10 Size and rotation

The working image normally has the original's size and orientation: the source's adjust settings are neutral by default. When the
practice has set them to rotate or mirror, the owner's answer is to pair the rendering anyway, in the option's own words "the enhanced
picture shows as the driver made it; the two images just differ in orientation" (Q6):

- The working document is stored and shown exactly as the source delivered it. The program adds nothing to undo the source's rotation or
  flip: its `DegreesRotated` and `IsFlipped` are the slot's, as for any capture in that slot (`MountPlacement`), and the file is the
  source's pixels.
- The original keeps its own orientation: the slot's values, as today, and its DICOM Patient Orientation is unchanged (design 7.10).
- The two images then differ by the source's rotation and flip. The size check of 4.3 holds the DIB to the reported rotation, the pair
  records the adjustments (4.7), and Image Info states them on both images ("The display image was rotated 90 degrees and mirrored left to
  right by the sensor software"), so staff know why they differ. The capture entry logs them too.

The 8-bit captures' warning about non-neutral adjustments (design 7.9) stays for 8-bit captures; a pair shows the adjustments in Image Info
instead.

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

The fake DSM gains a display item: listed or not; answering with a valid DIB (also rotated and mirrored, with matching `display`
metadata), `TWRC_DATANOTAVAILABLE`, `TWRC_INFONOTSUPPORTED`, a failed triplet (`TWCC_SEQERROR`, `TWCC_BADVALUE`), a non-handle type, a
handle in a non-success item; a new handle on each call; handles from `DSM_MemAllocate` and from `GlobalAlloc(GHND)`; a block smaller than
the header says. Tests: asked only when configured, listed, 16-bit and in state 7, in a second call after the metadata; never at 8 bits, for an
8-bit image in a 16-bit enable, or over native transfer; the metadata survives a failing display call; every handle freed exactly once on
every path (the fake's allocation count ends at zero), a non-success item's pointer never freed; the helper's wire round trip with and
without the display payload, and a version mismatch refused; the journal and quarantine write the `.display.bmp` and the sidecar keys.

### 6.2 Units (ImagingCaptureTests, no database)

- `DisplayDibCheck`, one test per rule with a crafted DIB: header 108 or 124, 24 or 16 bits, `BI_RLE8` and `BI_BITFIELDS`, 128 colours, a
  non-grey entry, an inverted ramp, a reserved byte set, top-down, zero or negative sizes, 8193 wide, the original's size plus one;
  exchanged without a rotation, not exchanged with rotate 90 or 270, exchanged with rotate 90 and 270 (accepted), rotate 45 or `"90"` and
  flip `"x"` (refused), unknown adjustment members (accepted and recorded); wrong `biSizeImage`; zero resolution, 2 pixels per metre off,
  the axes exchanged under rotation; a block shorter than the computed length, a length over 64 MiB; metadata disagreeing on item, width
  or height, and `display: null` with a handle; `window8` and an unknown rendering name recorded; and a valid DIB accepted, with and
  without metadata.
- A rotated or mirrored pair (4.10): the working document gets the slot's `DegreesRotated` and `IsFlipped` unchanged, whatever the
  source's adjustments; the adjustments are recorded and Image Info's text names them.
- The settings: `DisplayItem` parsing (hex, the custom range only), `RawCategory` validation, the picker's rules; the device hash unchanged
  for a device without the keys (pinned against today's value), changed when either is set; a stale Test capture record after turning it on.
- The planner: the pair plan's two files and fields (table in 4.6), today's plan in every fallback case of 4.8.
- `RadiographImport` with a fake store: the order of writes; a failure at each step undoes exactly what was written and quarantines; the
  link row's values.
- The pair rules: deleting either deletes both, from the image, from the original and with its mount; a partner that may not be deleted
  stops both; `ImageStore.DeleteDocuments` adds a missing partner; Move to Patient moves both; a broken link.

### 6.3 Database, migration, end to end

- A new `DocumentPairDbTests`: the CRUD with parameters, the unique keys, `Documents.Delete` removing the row, the lookups from either side.
- ForkMigrationTests: the step is idempotent and its statement is the declaration, character for character; `ForkTables.VerifyDatabase`
  and the schema verifier accept the table; `new-database.sql` regenerated; the adoption rule.
- **Test capture** gains a line for the display image: "Display image: received, vendor8-hd, 1500 x 2000, checks passed" (or "none" or
  "refused: <reason>"), and shows it beside the 16-bit image. The verification record gains `displayItem=` and `display=received|none|refused`
  (an unknown pair already parses), for the audit trail; it does not decide the bit depth.
- **The source's fake mode** (manual, on a test computer with the source installed, before the owner's sign-off; the fake mode takes the
  image size from the environment and delivers both images without hardware): Test capture, then a four-slot series: four pairs, the
  working images in the slots, the originals in the category, Info leading both ways, delete and Move to Patient taking both; the same with
  the source's adjust settings set to rotate and to mirror, checking that each working image shows as the source made it and Image Info states the adjustments; a redelivered image paired
  like the others; then an 8-bit series, which pairs nothing. A malformed DIB comes from the fake DSM, not the source. The program's
  automated tests never depend on a source that is not in this repository.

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
  [capture setup runbook](../admin/intraoral-capture-setup.md); the fork migration README; [docs/README.md](../README.md).
- Port notes `IMG-DISP-1.md` and `IMG-DISP-2.md`.

## 8. Risks

| Risk | Mitigation |
|---|---|
| Staff diagnose on the sensor software's enhancement, which can add halos or hide fine detail | It is what the sensor's own viewer shows; the untouched original is one click away; the owner chose it (Q1). |
| A malformed or hostile DIB | Exact layout only, every size bounded before reading, refused as a whole; fuzz-style unit tests. |
| A handle leaked or freed twice | One `finally`, one free per handle; the fake DSM's counts in every test. |
| A pair split by a tool outside the program | Links are checked on use and shown as broken; Move to Patient and delete in the program keep pairs whole. |
| Storage grows | An 8-bit PNG adds roughly a quarter to a half of the DICOM's size per X-ray. |
| A source rotates or mirrors the rendering | Paired anyway, shown as the source made it (Q6): the size is checked against the reported rotation, and Image Info states the adjustments on both images so staff know why they differ in orientation (4.10). A source that mirrors without saying so cannot be detected; the runbook keeps the adjust settings neutral unless the practice wants them. |
| Deleting one image deletes both | The question names both; both must pass their checks or neither is deleted (Q4). |
| A slow call in state 7 | The source makes the rendering before it reports the image ready; the call only reads it (milliseconds). Test capture shows the time the call took. |
| Turning it on makes the device take 8 bits until Test capture runs | Capture settings says so on save (Q5). |

## 9. Questions for the owner

### Answered (owner, 2026-12-02, as cards)

- **Q1. The working image:** "Enhanced picture (Recommended)". The sensor software's display image is the radiograph staff work with, in
  the slot; the 16-bit original is kept beside it.
- **Q2. Where the two settings live:** "Shared in the database (Recommended)". Both are device settings for every computer, like `Bits`
  (4.1).
- **Q4. Deleting and moving:** "Always delete both". Deleting either image of a pair deletes both; moving to another patient moves both
  (4.9). This replaces the first draft's question with Yes, No and Cancel.
- **Q6. A rotated or mirrored rendering:** "Pair it anyway (Recommended)", the option reading "the enhanced picture shows as the driver
  made it; the two images just differ in orientation". A rendering whose size is exchanged or that is mirrored is paired when
  `display.adjustments` says so, checked against it (rotate 90 or 270 exchanges width and height, flip mirrors; anything else is still
  refused). The working image is stored and shown as the source delivered it, the original keeps its own orientation, and the adjustments
  are recorded with the pair and stated in Image Info (4.3, 4.7, 4.10). This replaces the first draft's recommendation to refuse it.

Not asked; the design's recommendations are taken:

- **Q3. The originals' category:** a visible category with no usage letters, created from Capture settings (New...), named "X-ray
  originals" by default; a practice may hide it later in Setup > Definitions.
- **Q5. Turning it on needs one Test capture:** yes, because the keys are in the device's settings hash, so their change is logged and
  checked like `Bits`; Test capture then also checks the display image.
- **Q7. Automatic image analysis upload:** the working image goes under its category's rule, as 8-bit captures do; the original never.
- **Q8. A `window8` rendering:** the source sends `window8` only when the sensor software supplied neither of its own renderings: it is the
  source's own linear window of the 16-bit image, not the sensor software's enhancement. It is stored as the working image like the
  others, and its name is recorded and logged (`Rendering` = `window8`, shown in Image Info), since it is still the source's own 8-bit view
  of the image and the original is kept beside it (4.3).

## 10. The source's answers (closed)

The program's requests S1 to S10 were sent to the example source on 2026-12-02 and answered the same day; its published contract now
offers the item and matches the answers. They are folded into section 3 and the checks of 4.3. None of them is a condition of safety:
the program checks every one of them itself and falls back when one does not hold.

| Request | Answer | Where it is used |
|---|---|---|
| S1. Size | Never scaled or cropped; the original's size and orientation unless the source's adjust settings rotate (90 or 270 exchanges width and height) or flip it, which `display.adjustments` states; neutral by default. | 4.3 size and orientation, 4.10 |
| S2. Resolution | `biXPelsPerMeter` = `biYPelsPerMeter` = pixels per inch / 0.0254, rounded, never 0. | 4.3 resolution |
| S3. Layout | Always a 40-byte BITMAPINFOHEADER, 8 bpp, `BI_RGB`, positive `biHeight`, `biClrUsed` = `biClrImportant` = 256, 256 ascending (*i*, *i*, *i*, 0), rows padded to 4 bytes, `biSizeImage` = stride x height; equal to what an 8-bit transfer of the same image delivers. | 4.3 header and palette |
| S4. Allocation | `DSM_MemAllocate` when the DSM supplied its entry points, else `GlobalAlloc(GHND)`; freed once with `DSM_MemFree` or `GlobalFree` to match. | 4.4 |
| S5. Calls | Any number of calls in the same state 7, each with a new handle; both items may be asked in one call; outside state 7 or without `ICAP_EXTIMAGEINFO` TRUE, `TWCC_SEQERROR`. | 4.2, 4.4 |
| S6. Time | Made before the image is reported ready (about 1 s); the call only reads it (milliseconds). | 4.2, section 8 |
| S7. Redelivery, depth | Redelivered 16-bit images get one; the source's depths are only 8 or 16. | 4.2, 6.3 |
| S8. Metadata | `display` always present from the version that offers the item: an object at 16 bits with a rendering, else null; null at 8 bits; `window8` only when the sensor software supplied neither of its renderings. | 4.3 metadata and rendering name, Q8 |
| S9. Errors | Per item: `TWRC_SUCCESS` with the handle; `TWRC_DATANOTAVAILABLE` (9) at 8 bits, with no rendering, or out of memory; `TWRC_INFONOTSUPPORTED` (8) from older sources and those that do not list the item. Call-level failures only `TWCC_SEQERROR` and `TWCC_BADVALUE` (a null pointer). | 4.2 answer table |
| S10. Support | Detect it by `ICAP_SUPPORTEDEXTIMAGEINFO` listing the configured item, never by the version text. | 4.2 step 2 |

## 11. Packages

1. **IMG-DISP-1, receive and check** (ImagingDeviceManager, the helper): the negotiation's listed check, the second call, `DisplayDibCheck`,
   the handle rule, `AcquiredImage` and the wire, the journal and quarantine copies, the fake DSM, the tests of 6.1 and the check's units.
   Nothing is stored differently yet: the session logs what it received. Port note, a full build, the suites.
2. **IMG-DISP-2, store and link** (ImagingCapture, Business, the program): the migration step and `DocumentPairTables`, `DocumentPairs` and
   its CRUD, `Documents.Delete`, the two settings and the category picker, the bit-depth decision and launcher, the pair plan and its
   writes, recovery, Test capture, Image Info, delete and Move to Patient, the galleries, the how-to with screenshots, the documents of
   section 7, the port note, a full build and `-Mode Full` (schema and UI change).

Each package starts after this design is reviewed.
