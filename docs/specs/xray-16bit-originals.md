# Every X-ray keeps a 16-bit original (IMG-16ALL)

> **Status (2026-12-23): design, not built.** Owner, 2026-12-23: "I want to have single images saved in 16-bit too, that's a change for Open PMS. All originals should have 16bit
> originals" ([owner-questions.md](../decisions/owner-questions.md)). Two questions are open (section 14).

It changes the [capture design](imaging-capture-design.md) (7.8, 7.10, 7.12) and extends the pair of [xray-display-rendering.md](xray-display-rendering.md) to every target. No
database change: `document` and `documentpair` hold all of it. "IO file" below is the DICOM file written today; "SC file" is the new one of section 2.

**In short.** A sensor that passed Test capture gives 16 bits for every X-ray, not only for one in a slot whose teeth have one view. Where side or teeth are not known, the file
is a DICOM class that does not ask for them. Recovered and reassigned X-rays go into the chart at 16 bits. The places that cannot take a DICOM image outside a mount yet are fixed
first.

## 1. Every way an X-ray gets in

"16" means the gates of section 6 hold and the source gives more than 8 bits; otherwise 8 bits, as today.

| Way in | Stored today | Will be stored |
|---|---|---|
| Session, slot whose teeth have one view | 16: IO file, or the pair | the same, byte for byte |
| Session: a slot without teeth or with teeth of mixed views; a single image, teeth picked or not; an extra in the unmounted bar | 8-bit PNG | 16: SC file, or the pair with an SC original |
| Retake (the old image moves to the unmounted bar unchanged); a redelivered image staff confirmed | the target's rule | the target's new rule |
| Assign (also Recover recent captures) into its own empty slot | IO file or pair when 16 bits are allowed **today**, else an 8-bit copy | the slot's rule, judged **as of when it was taken** (section 8) |
| Assign elsewhere (slot taken, mount gone, single image, slot unknown); Reassign to another patient | 8-bit copy; the original stays on that computer | SC file or the pair; reassigned without teeth |
| Older loop, Twain Radiograph | 8-bit picture in a TIFF | unchanged; section 7 says why |
| Twain Multi (batch) | the same | through the session, the target's rule (slice 5); without saved settings unchanged |
| File import, Import Automatically, a file dropped or pasted, files another program puts into the patient's folder | the file as it is, any depth (`ImageStore.Import(path)`, `Documents.InsertMissing`) | unchanged |
| A picture pasted from the clipboard; scans | re-encoded at 8 bits per colour | unchanged: they have no more |
| Copy and paste inside the program | the file's bytes, of the named image only | question 2 of section 14 |

**No import loses depth in the file.** A 16-bit PNG or TIFF is stored byte for byte, but **shown** at 8 bits: the program opens both with GDI+, which gives 8 bits per colour
(checked on 2026-12-23 with a grey 16-bit file of each). An imported 16-bit DICOM is shown through its window. How imported PNG and TIFF are shown does not change here.

## 2. The file when side and teeth are unknown

**The intra-oral class cannot say "unknown".** Digital Intra-Oral X-Ray (PS3.3 A.28.3) makes these modules mandatory:

- **Image Laterality** (0020,0062) is Type 1 with R, L or B (C.8.11.9). Type 1 may not be empty (PS3.5 7.4.1). B means "both, i.e. midline", and the U of the general DX module
  (C.8.11.2) means *unpaired*: both are statements, not "unknown".
- **Anatomy:** the teeth (Primary Anatomic Structure) or an Anatomic Region Modifier is required (C.8.11.9). The region alone could stay general (CID 4016 has "Teeth, gums and
  supporting structures").
- **Patient Orientation** (0020,0020) is Type 1C and applies whenever there is no View Code (C.8.11.3). A single X-ray's is not known.

**Multi-frame Grayscale Word Secondary Capture Image Storage** (1.2.840.10008.5.1.4.1.1.7.3, PS3.3 A.8.4) is a valid home:

- It is for grey images "converted from a non-DICOM format to a modality independent DICOM format" with "pixel values greater than 8 bits" (A.8.4.1). An image received over TWAIN
  is that.
- Bits Allocated 16, Bits Stored 9 to 16, High Bit one less, MONOCHROME2, unsigned (A.8.4.4): our samples, with today's Bits Stored rule.
- No anatomy module (Table A.8-4). In General Image, Image Laterality is Type 3 (left out) and Patient Orientation Type 2C (C.7.6.1): sent empty, which is how such a value says
  "unknown" (PS3.5 7.4.3).
- One frame is allowed: Number of Frames only has to be above 0 (C.7.6.6.1.1), and Frame Increment Pointer is needed only above 1 (C.8.6.3).

| | SC file (multi-frame grayscale word) | Single-frame Secondary Capture (A.8.1) | 16-bit TIFF or PNG |
|---|---|---|---|
| Valid with nothing known | yes | yes, but it fixes nothing about how grey values are meant | yes |
| Our readers | both read it as they are (Number of Frames 1) | yes | shown at 8 bits; needs a new decoder and a second path everywhere |
| Window, filters, thumbnails, mounts, claims, e-mail | today's DICOM path (section 11) | the same | none: they count as ordinary pictures, so a claim could be sent the 16-bit file itself |
| Device, serial, time, spacing, inversion | in the header, as in the IO file | the same | no standard place |
| Other programs | DICOM viewers and imaging programs | the widest of the DICOM classes | any picture program, usually at 8 bits |

**Recommendation: the SC file.** It is the class made for grey images above 8 bits, it states how the values are to be shown, and it goes through every path that already works
for 16-bit X-rays in slots.

**What it holds** (`DicomSecondaryCaptureWriter`, sharing its parts with `DicomIntraOralWriter`; uncompressed Explicit VR Little Endian, `.dcm`):

- as in the IO file: empty patient fields, equipment, instance number, content and acquisition times, Image Type `ORIGINAL\PRIMARY`, Image Comments (rendering, inversion,
  effective bits, configured exposure), the percentile window, Rescale 0/1/US, Presentation LUT Shape IDENTITY, Burned In Annotation NO, the samples unchanged;
- Conversion Type `DI`, Digital Interface (C.8.6.1, Type 1); Modality `IO`, the kind of equipment that made the data (C.7.3.1); Number of Frames 1;
- Imager Pixel Spacing, and Pixel Spacing with the same values, which says "not corrected for magnification" (section 10.7); both left out when the resolution is unknown. The
  first, the detector's serial and the Pixel Intensity Relationship are additions to the class, as DICOM allows;
- **never** Image Laterality, a region or a tooth; Patient Orientation and series Laterality (Type 2C) empty.

**Study and series.** An image of a mount, extras and recovered ones included, has the mount's study (`GetStudyInstanceUid`, from `MountNum`), as today. A **single image's study
is its capture session:** one study and one series, both from the session's GUID, so images taken together stay together and no series spans two studies (today each single image
would get a study of its own but the session's series). A reassigned image gets a new study and series, because a study belongs to one patient.

**Teeth staff pick for a single image** go into the document row only: staff correct them later, and how the sensor lay in the mouth stays unknown even when the tooth is known.
The same reason keeps the patient's name out of the file.

**The IO file stays for slots with one view.** When the source reports no resolution, which that class requires, such an X-ray is refused today; it becomes an SC file. An image
refused for its values (0 is white and no verified inversion, metadata naming another rendering, adjustments applied) is still refused and goes to Unassigned captures: a file
must not misstate its grey values.

## 3. When staff later give it teeth, a slot or another mount

The file is **never rewritten**. Teeth, slot, rotation, flip, crop, window and drawings are rows, and the program reads no tooth or side from a header.

- **Teeth typed in Image Info** show everywhere. **Drag into a slot, take out, group, split** change `MountItemNum`, teeth, rotation and flip as they do for any image today; they
  work on rows and already take `.dcm`. Moving one image of a pair moves the working image; the link stays.
- **Rotate, flip, crop, adjust, draw** change the row or its tables; the samples stay.
- **Export** asks what is wanted (section 11): a picture carries what is on screen; DICOM is the stored file. A slot's IO file names the teeth it was taken for. When the row's
  teeth are no longer those, Export writes the copy as an SC file, same samples, so that no exported file states a wrong tooth. A later DICOM send that wants the anatomy builds
  it from the rows.

## 4. The pair, for every target

- **The device has a display item and a category for originals, and the display image passed its checks:** the pair, whatever the target. The display image is the working image
  where staff use it (single, unmounted bar, slot); the original is in the originals' category, linked, described "16-bit original: Single image (teeth 3)", "... Extra 2" or "...
  Slot 4". `RadiographImport.SavePair` handles such targets already; the planner's DICOM step refuses them.
- **No display item, no category, no display image for this X-ray, or it was refused:** one document, the 16-bit DICOM itself, where the X-ray belongs, shown through its window
  as in a slot today. Original and working image are then the same document.
- Deleting or moving to another patient takes both (owner, 2026-12-02). Taking an X-ray never depends on the display image.

## 5. Which way round a single image is

Today's reason for 8 bits is the file, not the screen: the IO class must state Patient Orientation. The SC file states none.

- It is shown as the sensor delivered it, as an 8-bit single image is today. Staff turn it with **Rotate** in the session, or Rotate and Flip in Images; both change
  `DegreesRotated` and `IsFlipped` only.
- **Open** in Image Info shows a pair's original turned as its working image is now, unless the source reported that it rotated or mirrored the display image; then as today, with
  the note. Opening saves nothing.

## 6. The gates that stay, and saying so plainly

Unchanged: the capture settings check, `Allow16Bit`, the device's `Bits`, a passed Test capture that matches driver and image settings, a layout the program can read, and what
the source lists (14 gives 14 bits in a 16-bit file). Only the fifth gate, "the target can be written as DICOM", goes. No setting changes, so a passed Test capture stays valid:
**no new one is needed.**

Still 8 bits, therefore: no matching passed Test capture; settings not verified; a computer or device set to 8; a source that lists only 8, or delivers this one image at 8
because it has no original; the rest of a session after an unreadable layout.

**How staff see it, with no new dialog:**

- **In the session window** one amber line stays under the target, from the moment the source is open: "8-bit X-rays: no 16-bit original is kept. This sensor has no passed Test
  capture for its driver version. Setup > Imaging > Devices > Test capture." (The fact, the gate's reason, what to do.) Today the reason is only in the log and in the summary at
  the end.
- **After each X-ray:** "Saved to slot 3 (8-bit, no 16-bit original)" or "(16-bit)", beside today's "(16-bit original kept)".
- **Image Info,** one line for a captured X-ray: "16-bit original: this image"; "16-bit original: <category>, <date>" with **Open**, as today; or "16-bit original: none. Taken at
  8 bits: <reason>". The reason is added to the image's `Capture:` line in the audit trail, where Image Info reads it; an older X-ray says "none" without one. An imported image
  gets no line.
- **The notice before the older loop** gains: "X-rays are then taken at 8 bits, without a 16-bit original."

## 7. The older loop and Twain Multi

**The older loop for a Twain Radiograph device stays at 8 bits.** It runs only when `[Session] Enabled=0`, the administrator's rollback, whose use is to be exactly the older way,
or when this computer's capture settings were never saved or were changed outside the program. Then nothing vouches for byte order and polarity, so 16 bits would be wrong in any
code. In every other case the session runs, single images included. The loop only gains the `Capture:` audit line.

**Twain Multi** (one enable that delivers a batch, for example a plate scanner) can go through the session:

- `TwainCaptureSession` asks for all images (`CAP_XFERCOUNT` -1) instead of 1, with the same memory transfer, depth steps, journal and display image per image. The images after
  the first are then expected, not "extra images".
- The session places each in the next empty slot in the order received, then as extras. The existing rule for sources that deliver the last image first is kept by collecting the
  batch and placing it in reverse. A mount must exist, and `ShowTwainUI` applies, as today.
- The same gates. A device whose settings were saved on this computer goes through the session; without them it keeps `AcquireMulti`, unchanged.

**What cannot be raised:** a source that offers more than 8 bits only over native transfer, or not at all. A 16-bit native picture is a colour format by definition (capture
design, 7.1).

## 8. Recovery, Reassign, and originals already set aside

**From now on the 16-bit original goes into the chart** (section 1), as "Recovered: <slot>" or "Reassigned capture", with teeth as today.

**Judged as of when it was taken.** The session took it at 16 bits only because every gate held then; a Test capture or a setting changed since says nothing about it. So Assign
and Reassign look for the device's latest Test capture record **up to the time received**, in the database, and check it against the driver, `Bits`, `ByteOrder16` and `Polarity`
in the sidecar. This replaces "fall back to 8" (2026-11-01) for captures whose settings no longer match. One case is left: no such record is found (an old sidecar without a
driver version). Then today's 8-bit copy is filed and the confirmation says why. A Test capture image is still never filed.

**Originals in `quarantine-resolved` from earlier copies** can be added safely, because it can be **proved** which chart image each belongs to: the 8-bit copy was made from it by
a fixed calculation, and its sidecar holds the copy's document number and window.

- **Unassigned captures** shows one line when there are any: "4 X-rays filed as 8-bit copies have their 16-bit original on this computer." with **Add the originals to the
  charts**: one click for all of them, permission `ImageCreate`.
- For each, the copy's document must exist and be in no pair. The copy is made again from the 16-bit file and must equal the stored PNG **pixel for pixel**. The folder is
  writable by every Windows user, so the sidecar alone is never believed. The original goes to the patient whose chart holds the copy **now**.
- The SC file is stored in the device's category for originals (without one, the window asks once, with the picker and **New...** of Capture settings) and linked as the pair's
  original with `Rendering` `program8`; Image Info says "8-bit copy made by the program". The copy keeps its place, drawings, signature and claims. One audit entry per image.
- The Test capture check above applies. What was not added is listed with its reason ("its X-ray was deleted", "the pictures differ").
- The file stays on the computer, its sidecar notes the new document, and it is not offered again. This runs per computer, as the folder is per computer.

## 9. What cannot be helped

An X-ray that reached the program at 8 bits has no more detail anywhere in it: the single images and extras taken so far, the older loop's, imports, and their journal copies.
Making them 16-bit files would only pretend. Originals that the sensor's own software kept can be imported as files.

## 10. Size and speed

- **A 16-bit file** is 3.0 MB (1000 x 1500 pixels), 4.0 MB (1200 x 1650) or 4.7 MB (1300 x 1800), as in a slot today; the working PNG of a pair adds a quarter to a half.
- A full-mouth series of 18 is 54 to 84 MB, and 14 to 42 MB more with pairs, **as today.** New is the single image or extra, at 3 to 7 MB instead of 1 to 2: a thousand of them a
  year is about 5 GB.
- **Opening** reads one such file and windows it in memory, as in a slot. Not measured yet; slice 2 does (target: under 0.3 s over a local network for the largest size) and
  records it. **Thumbnails** are small files made once, for DICOM too, so lists do not open the 16-bit file.
- **No compression.** Our reader opens RLE Lossless and deflated files, but sensor noise gains little from the first and many programs do not open the second; JPEG-LS and JPEG
  2000 it does not open. The IO files are uncompressed too; if space ever matters, both kinds are handled at once.

## 11. Every place that takes an image

Checked in the code on 2026-12-23 for a DICOM document outside a mount.

| Place | Today | Change |
|---|---|---|
| Images: view, window slider, filters, crop, rotate, draw, measure, second monitor, windows side by side | works; only the right-button brightness drag is for ordinary pictures | none |
| Claims (every attachment window, automatic attachments), e-mail | an 8-bit JPEG through the stored window, never the DICOM | none |
| **Letters, referral forms, any sheet with a patient image field** | the window shows it, but print, PDF and e-mail leave it **blank** (`SheetDrawingJob` opens the file as a picture) | **fix:** load it as the window does (`ImageHelper.GetBitmapOfDocumentFromDb`) |
| **Print a category** (one image prints) | DICOM left out, "One or more documents failed to print" | **fix:** print it through its window |
| **Chart, image thumbnails** | the double-click hands the `.dcm` to Windows | **fix:** open it in Images, as any picture |
| **Copy**, for other programs | the file on the clipboard is a picture **named `.dcm`** | **fix:** name it by what it is |
| **Export** | always the DICOM file, even under a `.jpeg` name | **fix:** a JPEG as on screen (offered first), PNG, TIFF, BMP, or DICOM. Also in slots |
| **Pearl, automatic** | 8-bit single images are sent, DICOM and extras never | question 1 of section 14 |
| Pearl, by button | the picture through its window | none |
| Patient portal category | the program only lists the documents | whoever serves the picture renders it (section 12) |
| Other programs reading the image folder | `.png` for single images | they find `.dcm`: release note |

The five fixes are bugs with any DICOM image today. They are built first, so a 16-bit single image never meets them.

## 12. The OpenPMS API

Images move to the API as a whole ([api-images-forms.md](api-images-forms.md), 4.2); until then this stays on the area's present path. The published specification already takes
one `fileCapture` per X-ray (`CaptureKey`, place, `Images`) for a slot, `Extra`, `Extra` with the slot it was meant for, or a single image with its own teeth, and checks a DICOM
file's type and size, never its class. That fits this design. Still needed, or to be worded:

- **One 16-bit DICOM alone, role `Single`, with its window,** at every place: a sensor without a display image. The operation's text speaks of two images "wherever it goes" and
  one alone only for 8-bit devices, photos, videos and scans.
- **`addCaptureOriginal`** (new, section 8), since `fileCapture` always makes a new display document: `{CaptureKey, DocNumDisplay, FileKey, DocCategory, window, Description,
  Rendering, CaptureId, LogText}`; `ImageCreate`; the patient is the display document's; 409 `already_paired`.
- **`copyImages`** by the answer to question 2: today "of a pair only the image named" is copied.
- An answer that serves a **picture** renders a DICOM through the row's window; it never hands out the `.dcm` as a picture.

**In the program's waiting folder:**

- The mount's study comes from `MountNum`. An X-ray for a mount that is not stored yet waits as raw samples with its sidecar (the journal's form); its DICOM file is finished, and
  its `FileKey` made, once `createMountFromDef` has answered. Single images and mounts that have a number are finished at once.
- An X-ray is sent under the person who took it only while they are signed in on that computer. Afterwards it is an unassigned capture, which somebody with Image Create files
  under their own name, at 16 bits (section 8). This replaces the rule in 4.2 of the images design that sends it in the absent person's name.

## 13. Tests, documents, build plan

**Tests** (each fails without its change):

- *The SC writer:* every attribute and its type; no laterality, region or tooth in the bytes, also with teeth picked; 12-, 14- and 16-bit samples unchanged; no resolution; the
  studies of section 2; both readers agree. The IO files stay byte for byte.
- *Decision, planner, import:* each target of section 1 with all gates, and with each gate failing and its words; undo at each step; rotating and regrouping leave the file's hash
  unchanged. *Batch, fake source:* 1, 4 and 20 images into 4 slots; last-first order; an 8-bit image inside; cancel in the middle.
- *Recovery:* a newer Test capture does not lower a capture; a sidecar changed by hand (polarity, document number, window) is caught; originals added twice; the copy moved to
  another patient, deleted or already paired. *Section 11:* one per fix with a synthetic single DICOM, the printed page included; claims, e-mail and Pearl.
- Suites: ImagingCaptureTests, ImagingDeviceManagerTests, DicomReaderTests, ImagingTests, SheetTests, M2SHEETSTests, CLAIMDCMTests, VPEARL1Tests. The new class is checked once
  with an outside DICOM validator (port note). Galleries at 100% and 150%: session, Image Info, Unassigned captures.

**Documents to correct with the build:** capture design 7.8, 7.10, 7.12, 9.3; [xray-display-rendering.md](xray-display-rendering.md) 2, 4.6, 4.9; [extra
X-rays](imaging-extra-xrays-in-layout.md); [the reader](dicom-reader.md) (two writers); [api-images-forms.md](api-images-forms.md) 4.2; the 8-bit copy, mixed view and "fall back
to 8" entries of [the capture questions](../decisions/imaging-capture-owner-questions.md); [the runbook](../admin/intraoral-capture-setup.md), 14; release notes.

**How-to** ([take-x-rays.md](../how-to/take-x-rays.md)), for step 3 of the set-up and "The 16-bit original":

> Run the device's **Test capture** once. From then on every X-ray keeps a 16-bit original: in a layout, an extra, or a single image. While that is not so, the capture window
> says "8-bit X-rays: no 16-bit original is kept", and what to do. **Info** on an X-ray says where its original is. To send an X-ray to someone, **Export** it as a JPEG; choose
> DICOM to pass on the 16-bit file.

| Slice | Content | Rough size (code + tests) |
|---|---|---|
| 1 | The five fixes of section 11; Pearl by question 1 | 350 + 450 lines, 7 files |
| 2 | The SC writer; decision and planner for every target; the pair; session texts; Image Info; copies by question 2 | 700 + 900, 13 files |
| 3 | Assign, Reassign and journal recovery at 16 bits | 250 + 500, 4 files |
| 4 | Adding the originals set aside | 350 + 400, 5 files |
| 5 | Twain Multi through the session; only a fake source tests it until such a device is tried | 450 + 600, 7 files |

Slices 1 to 3 go into the same release. Each slice corrects its documents.

**Overlap with the running mount work** (`wt/mount-bugs`): `MountRegroup`, `ControlImages.Regroup.cs`, `MoveImageToSlot`, `PhotoStore` and `CaptureSessionController.Retake.cs`
are not edited here. The same files, other methods: `ControlImageDisplay.cs` (`CopyToClipboard`, `CreatePDF`, `ToolBarExport_Click`; slice 1) and `CaptureSessionController.cs`
(slices 2 and 5). Slice 1 starts after that branch has landed.

| Risk | Answer |
|---|---|
| A program elsewhere does not know the SC class | Export offers JPEG first; the pixels are plain uncompressed grey |
| Without a display image, single images look softer than the sensor's own 8-bit picture did | as in slots today; a source with a display image gives that look, original kept |
| Counsel's review of 2026-11-07 covered the IO file's label and window | the SC file has the same window and claims less; counsel should be told. Patient use has its own sign-off (runbook, section 1) |
| An added original in a wrong chart | it needs an identical picture there, compared before anything is written |

## 14. Questions for the owner

1. **Should 16-bit X-rays go to Pearl automatically?** In a category set for automatic sending, single X-rays go today, because they are 8-bit; 16-bit ones in a layout do not,
   unless the sensor supplies its own display picture. Without a change, single X-rays would stop going. **Recommended: yes,** all of them, as the ordinary picture the button
   sends; the 16-bit file never leaves the office. The other choice: only by the button. Until answered, single X-rays keep going and layouts stay as they are.
2. **When staff copy an X-ray, also into another patient's chart, should the copy bring its 16-bit original?** Today, where the original is kept apart, only the picture staff
   clicked is copied, and a copied layout holds only the pictures in its slots, without a link to any original; where the X-ray is itself the 16-bit file, the copy is 16-bit too.
   **Recommended: yes.** By "all originals should have 16bit originals" no X-ray in a chart should be without one, and a copy in another chart cannot reach the first patient's.
   It costs 3 to 5 MB for each copied X-ray. Copying the original itself still copies only that.
