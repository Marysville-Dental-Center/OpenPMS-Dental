# Port note: IMG-DISP-1 (receive and check the sensor software's display image)

Why: the owner asked on 2026-12-02 to keep the 16-bit original of an X-ray and work with the sensor software's own 8-bit display image of it,
and approved building on 2026-12-02. Design: [specs/xray-display-rendering.md](../specs/xray-display-rendering.md), sections 3, 4.2 to 4.5
and 6.1; this package is its section 11, item 1. Nothing is stored differently yet: the library receives, checks and logs the display image
and keeps it with the journal and quarantine copies; IMG-DISP-2 stores and links the pair.

## What changes

1. **The setting** (`TwainCaptureOptions.DisplayItem`): `[Device.N] DisplayItem`, hexadecimal, only `0x8000` to `0xFFFF` (the custom
   range); anything else is a warning and off. It crosses to the 32-bit helper with the other options and is recorded in every sidecar
   (`Device.N.DisplayItem`). IMG-DISP-2 adds it to Capture settings, the shared device settings and the launcher's checks.
2. **The negotiation** (`TwainSession.NegotiateExtImageInfo`): after `ICAP_EXTIMAGEINFO=TRUE` was accepted, the item is asked for only when
   `ICAP_SUPPORTEDEXTIMAGEINFO` lists it (`TwainCaptureNegotiationResult.IsDisplayItemListed`); otherwise the log says once per open
   "... does not list the display item 0x8001: X-rays are stored as today". Support is never read from the source's version text.
3. **The second call** (`TwainSession.ReadDisplayItem`): one `DAT_EXTIMAGEINFO / MSG_GET` with only the item, after the call for the metadata
   and pixel flavour, still in state 7 and before `MSG_ENDXFER`, for an image of a memory enable above 8 bits that came as 16-bit grey
   samples. An 8-bit image in a 16-bit enable, any native transfer and any 8-bit enable are never asked about. The answers map as the
   design's table says: `TWRC_DATANOTAVAILABLE` NotAvailable, `TWRC_INFONOTSUPPORTED` NotSupported, another item type Refused ("not a
   handle"), another return code or a failed triplet NotAvailable with the code and "Contract deviation" in the log. A non-success item's
   `Item` is never read or freed.
4. **The handle**: freed exactly once in the `finally` of the read, with `DSM_MemFree` when the DSM supplied its entry points, else
   `GlobalFree` (`ITwainMemory`), whether it was read, refused or the read threw; a handle-sized item of another type is freed by today's rule
   (`TwExtImageInfo.IsItemHandle`). The copy is made while the handle is locked; the lock is released before the free.
5. **The check** (`Imaging/DisplayDibCheck.cs`, pure): `CopyBounded` reads the 40-byte header only when 40 bytes are readable (the block size
   when the allocator knows it, `VirtualQuery`, a bound above 64 MiB), checks it (`CheckHeader`: biSize 40, 1 to 8192 each way, bottom-up,
   one plane, 8 bits, `BI_RGB`, biSizeImage 0 or stride x height, biClrUsed and biClrImportant 0 or 256, both resolutions above 0, at most
   64 MiB in all, computed in 64 bits) and copies exactly the described length. `Check` then holds the copy to the ascending grey palette,
   the orientation in `display.adjustments` (rotate 0, 90, 180, 270; flip none, h, v, both), the original's size under that orientation, the
   original's resolution (axes exchanged under 90 or 270, within 1 pixel per metre) and the metadata (`display.item`, `width`, `height`;
   `display: null` with a handle is refused; no display member accepts with neutral orientation and the rendering "not reported"). The
   rendering name is recorded bounded to 32 characters; the adjustments as `name=value;...`, at most 1000 characters.
6. **Where it runs**: `TwainSession` makes the bounded copy in state 7; `TwainCaptureSession.CheckDisplay` runs `Check` with the metadata
   (the caller's parser, `FuncReadMetadataKeys`, which now also returns the `display` member) before the journal copy and before the image
   is raised, so an image leaves the library with a display image that passed every rule or with none. The 32-bit helper runs the same
   session, so the same check.
7. **`AcquiredImage`** gains `DisplayDib`, `DisplayRenderingStatus` (None, NotListed, NotAvailable, NotSupported, Refused, Received),
   `DisplayRenderingReason`, `DisplayRotate` and `DisplayFlip` (the design's `DisplayOrientation`, as two properties), `DisplayRendering`
   and `DisplayAdjustments`.
8. **The helper's wire** (`TwainHelperWire`, `TwainHelperCommands.VERSION` 2 to 3; both ends refuse another version, as before): the new
   properties, the display image inline when the pixels are, and as a second payload of an image event (`DisplayPayloadId`,
   `DisplayPayloadLength`, bounded to 64 MiB) that the program reads with `ReadData`.
9. **Journal and quarantine**: the display image is written beside the 16-bit copy as `<name>.display.bmp` (`CaptureFiles.DisplaySuffix`)
   before the sidecar; the sidecar gets `DisplayRendering` (none, not-listed, not-available, not-supported, refused, received),
   `DisplayRenderingReason` and, when received, `DisplayRenderingName`, `DisplayRotate`, `DisplayFlip` and `DisplayAdjustments`. The file
   belongs to its copy: never listed or counted on its own (`CaptureFileStore`, `QuarantineWriter.CountImages`), renamed with an only copy,
   moved when a quarantine file is resolved, kept with a kept journal copy, removed by rotation. `CaptureFileStore.ReadImage` reads it back
   for recovery unchecked: the folder is writable by every user, so IMG-DISP-2's recovery checks it again.
10. **The metadata parser** (`CaptureMetadataParser.ReadDisplay`): the display member's presence (absent, null, object, not an object) and
    values as sent, the adjustments in the order received; `CaptureMetadata.Display` and `CaptureMetadataKeys.Display`.

## Deviations from the design

- `DisplayOrientation` is two properties, `DisplayRotate` and `DisplayFlip`; `DisplayRendering` and `DisplayAdjustments` are added so that
  IMG-DISP-2 has what the pair row records.
- A failed triplet or an unexpected item return code is recorded as NotAvailable (no rendering), with the code in the reason; the design's
  status list has no separate value for it and its table says "no rendering".
- An original with no resolution refuses the display image (the resolution rule cannot be checked).

## Tests

- `ImagingDeviceManagerTests/DisplayItemTests.cs` (the fake DSM's display item: `FakeHelperSource.DisplayItem` and its script options):
  the second call after the metadata in state 7 before `MSG_ENDXFER`; handles through `DSM_MemFree` and through `GlobalFree`, a new handle
  on each call, every one freed once (the fake's outstanding count ends at zero, a second free counts as foreign); never asked when not
  configured, not listed (logged once per open), at 8 bits, for an 8-bit image in a 16-bit enable, over native transfer; not available, not
  supported, a failed triplet (`TWCC_SEQERROR`, `TWCC_BADVALUE`) with the metadata kept, a non-handle type (inline and handle-sized), a
  handle in a non-success item never freed, a block shorter than the header says, a top-down header refused before the copy. Through the
  capture session: received and written beside the `.tif` with the sidecar keys, listed once and read back; rotated and mirrored accepted as
  reported; exchanged without a reported rotation refused; `display: null` with a handle refused; the quarantine copy, its count and its
  resolve; rotation removing it; the wire inline and as a second payload, and the version. `TwainHelperWireTests` round-trips the new
  properties by reflection.
- `ImagingCaptureTests/DisplayDibCheckTests.cs`: one test per rule of 4.3 with a crafted DIB (headers 108 and 124, 24 and 16 bits,
  `BI_RLE8`, `BI_BITFIELDS`, 128 colours, a non-grey entry, an inverted ramp, a reserved byte, top-down, zero, negative and 8193 sizes, the
  original's size plus one, exchanged with and without rotation, rotate 45, rotate as a string, flip x, unknown adjustment members, a wrong
  `biSizeImage`, zero resolution, 2 pixels per metre off, the axes exchanged under rotation, a short block, more than 64 MiB, the metadata
  disagreeing on item, width or height, `display: null`, `window8` and an unknown rendering name), the bounded copy, and the parser's
  display member.
- A full build (Debug x64, analyzers on); ImagingDeviceManagerTests, ImagingCaptureTests and Helper32Tests pass.
