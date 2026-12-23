# Port note: IMG-DISP-2 (store and link the pair)

Why: the owner's request of 2026-12-02 and the approval to build it the same day ("build it",
[owner-questions.md](../decisions/owner-questions.md)). Design: [specs/xray-display-rendering.md](../specs/xray-display-rendering.md),
sections 4.1, 4.6 to 4.10, 6.2 to 6.5; this package is its section 11, item 2. It builds on [IMG-DISP-1](IMG-DISP-1.md), which receives and
checks the display image.

## What changes

1. **Storage** (`OpenPmsDentalBusiness`):
   - the fork-only table `documentpair` (`DocNumOriginal`, `DocNumDisplay`, `CaptureId`, `Rendering`, `Adjustments`, `ImagingDeviceNum`,
     `DateTCreated`; unique on each DocNum), declared in `DocumentPairTables` (a `ForkTableSet`) and created by the **SQL step**
     `db/migrations/2026120201_document_pairs.sql` (level 2026120201; 2026120202 to 2026120209 kept). Its one statement is
     `CREATE TABLE IF NOT EXISTS` followed by the declaration, character for character, which a test holds it to;
   - table class `DocumentPair`, generated CRUD `DocumentPairCrud` (xCrudGenerator);
   - `DocumentPairs`: `GetForDoc`, `GetForDocs`, `Insert`, `DeleteForDoc`, `Delete`, `GetLink` (used only when both documents exist and belong
     to the same patient; a row whose other document is gone is deleted when found), `GetPartners`, `CopyPairsToPatient`, `GetMountPlace`;
     every statement with parameters on a connection of its own, Middle Tier aware. `DocumentPairText` puts a pair's rendering and adjustments
     in words for Image Info;
   - `Documents.Delete` deletes the document's rows, as it deletes its `documentadjust` row; `ImageStore.DeleteDocuments` adds a missing
     partner of the same patient (`AddPairPartners`), so no path of the program leaves half a pair;
   - `db/init/new-database.sql` regenerated (`tools/initsql.py build`), the adoption rule `TableAdded documentpair`, the migrations README and
     the adoption runbook's list of fork tables.
2. **The two shared device settings** (`ImagingCapture/Settings`): `DisplayItem` (hex, 0x8000-0xFFFF) and `RawCategory` (a DefNum),
   `DeviceSettingsKeys.ListDisplayKeys`, always shared once the device is stored (the "all computers" rows, `IsFixedKey`), checked as untrusted
   text in `DeviceSettingsState`; in the device hash (`capture-device-settings/1`) and the file's gated hash (`capture-gated-settings/1`) only
   when set, so the hash of every device that does not use them is what it was (a test pins the text). Turning them on changes the hash, so the
   device's Test capture record goes stale and it takes 8 bits until Test capture runs once.
3. **Capture settings** (`CaptureSettingsCatalog`, `CaptureSettingsValidator`, `CaptureSettingsModel`, `FrmCaptureSettings`): the two gated
   rows; the category picker (the categories not hidden, plus the current one if hidden; a category that does not exist or is a mount
   template's default refused; the patient picture warning); **New...** (an `InputBox` named "X-ray originals" by default) creating an image
   category with no usage letters, not hidden, at the end, with the DefEdit security-log entry, as Setup > Definitions does; the line under
   the rows ("16-bit originals are kept in ..." or "Off: X-rays are stored as 16-bit DICOM in their slot."); the save's note that one Test
   capture is needed. The window grows from 776 to 800 px: the line sits under the grid and the controls below it move down 24 px.
4. **The session** (`CaptureSessionLauncher`, `CaptureSessionController`, `CapturePreview`): the launcher turns `DisplayItem` off on the
   session's copy when `RawCategory` is not set or does not exist, and logs why once (design 4.2 step 1); a save request carries the category;
   the status says "Saved to slot N (16-bit original kept)"; a refused display image gives one notice per session; the preview and Last image
   show the working image.
5. **The pair plan and its writes** (`RadiographSavePlanner.PlanPair`, `RadiographImport.SavePair`): today's DICOM plan stays the original's,
   into `RawCategory` with no mount item, its description "16-bit original: <slot>", the slot's teeth and orientation; the working image is the
   display image as a lossless 8-bit grey PNG with its own resolution, window 0/0, in the session's category and the target exactly as today.
   Order of writes: original, working image, link, capture entry (naming the rendering, the adjustments and the original's DocNum); a failure
   in the first three undoes in reverse order. The working image is offered to the automatic image analysis under its category's rule; the
   original never. Nothing undoes the source's rotation or flip.
6. **Recovery** (`CaptureRecoveryFiler`): a 16-bit copy filed into its own slot as DICOM is filed as a pair when the device's settings still
   turn the feature on and the display image beside it passes `DisplayDibCheck` again (the folder is writable by every user); otherwise as
   today.
7. **Test capture** (`TestCaptureModel`, `FrmTestCapture`): the results line "Display image: received, vendor8-hd, W x H, checks passed" (or
   "none (...)", "refused: ..."), the display image shown beside the 16-bit image (the histogram note is 72 px instead of 190), and the
   verification record's `displayItem=` and `display=` (only with a display item; the audit trail only).
8. **Image Info** (`FrmDocInfo`): the line "16-bit original: <category>, <date>. <rendering>, <adjustments>." on the working image, "Display
   image in <mount>, slot N" on the original, the orientation sentence when the source rotated or mirrored, and **Open**, which shows the
   other document in the image viewer (`FormImageViewer.SetImage`, its own window, also for a hidden category; `ClaimAttachDicomL` renders a
   DICOM through its stored window). A broken link says "The linked image is missing or belongs to another patient." and opens nothing.
9. **Delete and Move to Patient** (`ControlImageDisplay`, `ControlImages`): deleting either image of a pair, or a mount with paired X-rays,
   deletes both after both pass their checks (ImageDelete for each one's date, signed images, task and lab attachments); the question names
   both or counts the originals. Move to Patient copies the other image too (`DocumentPairs.CopyPairsToPatient`, keyed by the paste's
   `DictDocNumsPasted`), links the copies, then deletes the old documents with their link.
10. Entry points: `Capture settings > ... > New...` and `Image Info > Open` in `entry-points.tsv`.

## Deviations from the design

- **Mount templates:** the picker refuses a category that is the default category of *any* mount template, not only of X-ray templates; a
  mount template does not say whether it is for X-rays.
- **Since BUGS-IMAGES** (2026-12-22, [port note](BUGS-IMAGES.md)) Move to Patient keeps the rows, with their pair, and moves the files; what this note says of its copy and link was the way before.
- **Move to Patient** copies the pair to the new patient and links the copies (the program's move has always copied and deleted, so the
  DocNums change); the design's "moves both" holds, the link is new.
- **Test capture's picture** is beside the histogram (230 x 98 px), not beside the test image, for want of room; the results line carries
  the details.
- **Image Info** names the slot by its number ("slot 3"), from the mount item; the design's "<slot>" label.

## Tests

- `ForkMigrationTests/DocumentPairStepTests.cs`: the step's level, file and name, its statement equal to the declaration, the fork table and
  table class, the adoption rule, the README, the spec and `new-database.sql`; on a scratch database (`imgdisp_<run>_empty`) the table as
  declared, a second run changing nothing, the unique key.
- `ImagingCaptureTests/Db/DocumentPairDbTests.cs` (scratch database): a pair stored through `OdRadiographStore`, the link from either side,
  the unique keys and parameters, `ImageStore.DeleteDocuments` taking the partner and `Documents.Delete` the row, a broken link (gone: deleted;
  another patient: kept), Move to Patient's copy and link.
- `ImagingCaptureTests/RadiographImportTests.cs` (fake store): the pair's order of writes and fields, a rotated and mirrored pair keeping the
  slot's orientation, a failure at each step undone in reverse order, the capture entry's failure a warning, every fallback case of 4.8.
- `ImagingCaptureTests/DisplaySettingsTests.cs`: `DisplayItem` and `RawCategory` parsing, the rows as untrusted text, the device hash pinned
  without the keys and changed with either, the file hash, Capture settings' line, picker rules, New..., Image Info's words, the record's keys.
- Existing tests updated for the two new gated keys (`CaptureSettingsCheckTests`, `CaptureSettingsModelTests`); the Capture settings layout
  audit (`CaptureSettingsGallery`) covers a new state with the display image on and the category row selected.

## Galleries and screenshots

`tools\Draw-ImgDispGallery.ps1 -BeforeCommit <commit before IMG-DISP>` draws every changed window at 100% and 150%, before (a clean copy of
the earlier commit, its own windows) and after, and the how-to screenshots, and stops if WPF draws nothing. Its harnesses are
`ImgDispGallery` (Test capture with the display picture and its line, the session's status paired and after a refused display image, Image
Info of a working image and of its original, the new-category prompt, the delete questions) and `CaptureSettingsGallery`. The delete
questions are the system's message box, printed at the screen's own scale. The audit of the drawn pictures led to: Image Info's line in plain
words ("Enhanced image from the sensor software (High Definition)"; the code name and every adjustment in its tool tip), the full stop after
the original's place, Test capture's display picture made taller (the histogram 90 px, its note 54 px) and its line first in the results, and
Capture settings showing the category's name as its last saved value. Found and not changed: Image Info's note for a mount item ("This
information is only for one individual mount item. The mount has a separate information window.") is cut after "information" at 100% and
150%, in Open Dental's own layout of that window, before this package too. The owner approved the gallery on 2026-12-02 ("approve IMG"):
rows `G-IMG-DISP` in `tests/WindowChecksTests/UiApproved/approved.tsv`.
