# READS-IMAGES: the Images module, capture, forms, letters and labels, read through the API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

What the Images module, its list, one picture, a mount, the capture windows, Patient Forms, sheets, eForms, questionnaires, letters and labels read today, and what one answer of the service must carry for each of them, for the package of the clinical screens (RD-5) of [reading through the OpenPMS API](../specs/api-reads.md#154-the-measure).
The module and what chooses or shows its images is built ([part 4](#part-4-the-images-module-built)), and what stands below it came after it.

**Compared:** the program at `8bdf08627` (`ControlImages` with its parts, `ControlImageDisplay`, `ImageSelector`, the pickers, `ImagingCapture`, `FormPatientForms`, `FormSheetFillEdit`, `FrmEFormFillEdit`, `FormFormPatEdit`, `FormLetterMerges`, `LabelSingle` and the data methods they call) with the specification of OpenPMS-Dental-API as it stood on 2026-12-27.
By reading only: nothing was run, the service's code was not read, and the sizes are estimates unless a measurement is named. How the saves of this area go through the API is in [api-images-forms.md](../specs/api-images-forms.md); this note is about reading.

**Verdicts:** *BUG* the program is wrong today; *OWNER* somebody has to choose; *CLOSE (API)* the service adds or changes something; *CLOSE (program)* the program does.

**In short.** Every row of this area can be read already, but no operation answers a screen, and no save names one of these screens.
Three answers are needed: **`getImagesModule`** (the list, and with it the chosen picture or mount), **`getDocumentView`** and **`getMountView`** (one click in the list). `getPatientForms` and an operation that fills a sheet or an eForm without saving it follow; letter merge needs its data. Pictures never travel inside an answer: they are files, with a version of their own.

## Published since

The parts below say what was needed when both were compared. This is what the specification says since (2026-12-27, main at `c7860650a` where nothing else is named), compared with them; where the two differ, this section holds.

| Asked for in 12 | In the specification | What the program takes from it, or does |
|---|---|---|
| A1, A7 | `getImagesModule`, with `Parts` `List`, `Mounted`, `Capture`. Left out, it is `List`; asked for another part alone, the answer has no list | a capture window asks without the list |
| A2 | `getDocumentView`, `getMountView`: the same objects as `Chosen`. The findings of an analysis come with service, layer and details | no reading of a vendor's own numbers in the program |
| A3 | the saves of 1.6 name these screens. `createMountFromDef` and `groupImagesIntoMount` offer the module, not `getMountView`: with `MountNum=$Saved` the new mount is `Chosen`. `updateDocument` offers the module too | asks for the module there only when category, date or description change |
| A4 | the patient is in the events of slots, drawings and filters; a move is an event for both patients | |
| A5 | small pictures, files and both views with `ChartModule` alone, for the categories that the Chart shows (letter `X`, not hidden); the patient's own picture with any module | the strip of the Chart leaves out rows that lie in a mount |
| A6 | `HasSmallPicture`, `SmallPictureVersion`, for the documents in mounts too | |
| A8 | `getImagingDeviceSettings` with `Checks`: what the settings and the test capture are compared with, as facts. `MountItemDefs` and `MountItemDefGuides` in `getReferenceData`. `findCaptures`: which kept images are filed already | a device without `Stored=1` has no shared settings and opens with the computer's own file. How the checks are compared is in [api-images-forms.md](../specs/api-images-forms.md) |
| A10 | `fillSheet`, `fillEForm`, and `fillSheets` for up to 200 appointments, carriers or patients in one call. Nothing is masked | the side-by-side comparison of 9 stays the condition |
| 8, the grids | `getSheetWhole` has the rows of its grids of chosen procedures (`Grids`) | |
| 7.1, the import | `importPatientForm` with `IsImported` makes a form count as imported, and sends `sheet.updated` or `eform.updated` | sends it last, when all else is saved |

**The appointment's bubble** shows the patient's picture from its own part: [READS-S2](READS-S2.md).

**A row in a hidden category** needs nothing of the service: the category comes as it is stored, and the program shows it marked as hidden (Q1). `adoptPatientFiles` moves only what is in no image category any more.

**Forms and letters** (main at `73d83cad9`):

| | In the specification | What the program takes from it, or does |
|---|---|---|
| A9 | `getPatientForms`, with `IsImported`, for the permission of any module | the words of "Status" and which rows can be imported |
| A11 | `getLetterMergeData`: facts, each of one record. Nothing is masked | how a value is written in the letter |
| A12 | `getFormPat` and `listFormPats` with `Questions` | |
| A13 | `getSheetWhole` has the number of each picture (`Pictures`), of a document with its version | loads them at the same time |
| Rights | `getSheetWhole` says which permission opens which kind of sheet; any module's opens an eForm. Whoever may open a sheet may open its pictures and the PDF it is kept as, with `SheetNum`; those of a new sheet with `SheetDefNum` and `PatNum` | a sheet made by Copy or Pre-fill can have pictures that are not the newest: they are asked for with the earlier sheet's number |

**To choose an image** for a sheet, an e-mail or a task without the permission of Images: `getImagesToChoose`, and the image itself with the same words (`For`, `PatNum`). It names hidden categories too, and the pickers show them marked as hidden, as the list does (Q1). `Claim` and `Medications` give each document by itself, those in mounts too.

**An image that an older version filed** and whose date was changed since: `findCaptures` does not read the text of the audit trail, as the program does. It answers `Unknown` with `CandidateDocNums`: the images entered in the audit trail from 1 minute before to 5 minutes after it was taken, the nearest first. A person decides. The program shows these candidates in place of its own finding, and never files such an image by itself.

A14 is answered by `getMountView`: each image has its `Analysis`.

# Part 1. The Images module

## 1. The module and its list

### 1.1 The question

`GET /imagesmodules/{PatNum}`, here called `getImagesModule`, permission `ImagingModule`, with an `ETag`, `x-changed-by`, `Covers` and `Openpms-As-Of` as `getChartModule` has them.

| Parameter | What for |
|---|---|
| `Parts` | below. Left out: the list |
| `DocNum` or `MountNum` | the item to show at once: when the Chart, Patient Forms, a task or a save says which. Its view (2, 3) is then in the same answer. An item that is gone, or is another patient's, is no error: `Chosen` is `null` |

| Part | What | Asked for when |
|---|---|---|
| always | the patient and the family, `MemberFacts`, `Covers`, `ETags`: as in `getChartModule`, with the same masks | |
| `List` | the rows of 1.2 | always |
| `Mounted` | also the documents that lie in mounts, each with its `MountNum`, `MountItemNum` and the item's `ItemOrder` | the pickers (5) |
| `Capture` | the provider that a new X-ray starts with (6) | a capture window opens |

The name of the patient's image folder (`ImageFolder`) is in the patient's row. The program needs it as long as it reads the files itself.

### 1.2 The list

**One row for each document that is not in a mount, and one for each mount.** Facts only:

| Member | Why |
|---|---|
| `DocNum` or `MountNum` | the key |
| `DocCategory` | as stored. Also one that is hidden, is no image category any more, or is below 0: the program says where the row stands (1.4) |
| `Description`, `DateCreated`, `ImgType` | the text and the icon |
| `FileName` | what a click will open: picture, DICOM, PDF, video or another file. Also for dragging out |
| `IsSigned` | whether the signature must be checked after a click (2.2) |
| `HasSmallPicture`, `SmallPictureVersion` | 1.5 |

- **Left out:** chart letters (`ChartLetterStatus` not 0), which the Chart lists. The specification's `listDocuments` has them, so it cannot stand in for the list.
- **Order:** by `DateCreated`, then documents before mounts, then the key. The program puts the rows under their categories and turns the dates round when `ImagingOrderDescending` says so: it has the definitions and the preference, so neither belongs into the answer, and neither makes it old.
- **All rows, without pages.** The groups are collapsed and opened without a question.
- **The Chart's part `Images`** should have the same row. It lacks `HasSmallPicture` and `SmallPictureVersion`, and has `IsFlipped` and `DegreesRotated`, which nobody needs for a small picture that is made already. **CLOSE (API)**

### 1.3 Reading that writes

| Today, at each opening | From now on |
|---|---|
| `ImageStore.GetPatientFolder` makes the patient's folder and stores its name | the service, with the first file. No reading writes |
| `ImageStore.AddMissingFilesToDatabase` lists the folder and makes a document of every file that somebody put there by hand | `adoptPatientFiles`, sent by the program behind the open screen. **It names the screen, and is answered with it only when it found something** (1.6). It looks into a folder on a server's disk, so the list must never wait for it |
| `Documents.GetTreeListTableForPatient` moves documents whose category is gone, and documents and mounts below 0, into the first category | `adoptPatientFiles` does it, for mounts too. Until then the program shows them there, as it does since the saves go through the API |
| The line `ImagingModule` of the audit trail, once when the patient changes | the service, before it answers, by the rules of `getChartModule`: not for `Openpms-Background`, nor beside a save for the same family |
| `CreateMountThumbnail`, `Documents.GetThumbnail` write small pictures | the program goes on making them and gives them with `saveDocumentThumbnail` and `saveMountThumbnail` (1.5) |

### 1.4 What the program works out

Categories, their order, which are open (`ImageCategoryExpanded` of the user, in memory), icons, the width of the list, dates in the user's form, and where a row stands whose category is hidden (under its category, marked as hidden, Q1) or gone (in the first one).

### 1.5 The small pictures

**Which, when and in which size today:**

- Only for rows of a category with the letter `M`, and only while that category is open. The others are lines with an icon.
- All of them, in view or not, from the top, up to four at a time, *after* the list is shown. One question brings the documents' whole rows for all of them, then each file is read. They are given up when the rows change.
- Again whenever the list is made anew: after a save, when a category is opened or closed, when the window's width changes. The first list has every category open and is made again a moment later with those that the user keeps closed ([SPEED](SPEED.md)).
- 100 by 100 pixels: `Thumbnails\<file name>` or `Thumbnails\Mount<number>.jpg` in the patient's folder. A document's is taken when it is newer than the document's last change; else it is made from the whole file, up to some megabytes, and stored. A mount's is made only when the mount is opened. PDFs and other files have none.
- The Chart's picture strip takes the same small pictures, for the categories that it shows.

**From now on:**

- `HasSmallPicture` says whether there is one that fits the item as it looks now, so that nobody asks for a 404. Without it the program makes one of the file and sends it, for a document; for a mount when it is opened, as today.
- `SmallPictureVersion` changes when the item looks different. The program keeps small pictures in memory by key and version, so a list made anew asks for none that it has. This matters more than how fast one is.
- **Each stays a request of its own**, four at a time, `Cache-Control: private` with an `ETag`. 40 of them are 10 rounds: some 40 ms of waiting at 4 ms a round, behind the open list. An operation for many at once is worth building only if the measurement says otherwise.
- **Rights: `getDocumentThumbnail` and `getMountThumbnail` need `ImagingModule`; `getDocumentFile` is open to `ChartModule` too.** The Chart shows small pictures to everybody who may open it. And the patient's own picture is shown in Family, in the Chart and in the appointment's bubble to people with neither of the two. So: small pictures for `ChartModule` too, and the file and the small picture of *the patient's picture* (as `getFamilyModule` answers it in `Picture`) for each module's permission. Without it staff lose the photo of the patient. **CLOSE (API)**

### 1.6 What makes it old

| Events | By |
|---|---|
| `document.*`, `mount.*`, `patient.*` | `PatNum`, compared with `Covers` |
| with an item chosen: those of 2.3 or 3.3 | `PatNum` |
| `system.screens_changed` | `PatNum`: somebody with `ImagingModule` alone gets no `patient.*` |

Also `Date` (ages), `Rights`, and the preferences `PatientSSNMasked`, `PatientDOBMasked`. No event tells of a file put into the folder by hand; `adoptPatientFiles` finds it at the next opening, as today.

**A move to another patient** must come as an event for both patients. `Covers` is the family; it does not have the patient whom the image came from.

**Saves.** The module fills its list again after nearly every save, from about 30 places, each time with 5 questions. **No save of this area has an Images screen in `x-screens`.** Wanted:

| Save | Names |
|---|---|
| import, capture, paste, delete, move, group, split, copy, category, date or description, adopt (`importDocument`, `createDocument`, `fileCapture`, `updateDocument`, `deleteDocument`, `deleteMount`, `moveImagesToPatient`, `copyImages`, `groupImagesIntoMount`, `splitMount`, `createMountFromDef`, `adoptPatientFiles`) | `getImagesModule`, with `DocNum` or `MountNum` for the item that shows afterwards |
| brightness, filters, crop, turn, drawings, signature, note (`saveImageAdjustments`, `updateDocument`, `signDocument`, the drawings' saves) | none: they answer the row, and the screen has the rest |
| in a mount: place, retake, take out, drop, layout (`placeMountImage`, `retakeMountImage`, `takeImageOutOfMount`, `dropImageIntoMount`, `saveMount`) | `getMountView`; `getImagesModule` with `MountNum` for those that also change the list |
| `saveImageAnalysis`, `deleteImageAnalysis` | the view of the image or its mount |

**The module never follows another computer today:** nothing tells it. With events the list is brought up to date in place, with the selection kept. The picture that is open is replaced only when nobody is drawing, cropping or capturing in it; else a line says that it was changed. **CLOSE (program)**

### 1.7 How many, and how large

**How many documents a patient has** is not known here: no practice was counted, and nothing of one is used. What there is:

| | Rows of the list | Files |
|---|---|---|
| The measurement's largest patient (`PerfPictures.cs`) | 43: one mount of 18, 40 X-rays and photos, one large photo, one panoramic | 60 |
| A patient of 20 years, **an estimate**: bitewings once a year, a full mouth or panoramic every 3 to 5 years, a few single X-rays and photos, 5 to 10 scans, forms and letters a year | 200 to 350 | 350 to 600 |
| The case to be built for: orthodontic photos at each visit, every letter scanned | 2,000 | 3,000 |

| | Size |
|---|---|
| A row of the list | 200 to 250 bytes, 30 to 40 compressed |
| The list of 350 rows | 80 KB, 12 KB compressed. 2,000 rows: 450 and 65 KB |
| A small picture | 3 to 6 KB; 42 of them 200 KB |
| The family, as in the Chart | 2 to 5 KB |

Budget: 1 call, 30 ms by cable and 60 ms by Wi-Fi for the list, then the small pictures. Today 12 questions and 32 / 66 ms. The service has indexes for both reads (`document.PatNum`, `mount.PatNum`), so the audit line may cost more than the list.

**`HasSmallPicture` must not cost a look at the disk for each row.** When the service cannot know it from what it keeps, it lists the folder `Thumbnails` once, or leaves the member out and the program asks and takes the 404.

## 2. One document

### 2.1 What it reads today

| | Questions |
|---|---|
| The row, its drawings, its filters | 3 |
| Whether the image analysis has findings or is still at work (`ShouldPearlPanelShow`), while that link is on | 1 or 2, and again at each new layout of the window |
| Signature: the file's bytes and the note, hashed here | the file |
| Right click: the row again, the tasks it is attached to. Dragging out: the row again | 1 or 2 |
| Item Info: the partner of a 16-bit pair, twice; the place in its mount | 3 |
| Delete: partner, tasks, statements, sheets, lab and other orders, treatment plans | 6 and more |

### 2.2 `getDocumentView`

`GET /documents/{DocNum}/View`, permission `ImagingModule`; the same object is `Chosen` in `getImagesModule`.

| Member | |
|---|---|
| `Document` | the row, with its `ETag` for `If-Match`. **Without `OcrResponseData`** (what was read off an insurance card; no screen shows it). **`Note` left out, and `IsNoteFile` said, when the note is a file or an address waiting to be fetched** (it can have 16 MB): then the program calls `convertDocumentNote`, as today |
| `Drawings` | by number. The analysis' findings among them, with vendor and layer. The program asks for them by number too since B4 |
| `Adjustments` | the filters, or `null` |
| `Pair` | the other image of a 16-bit pair: its number, which of the two it is, and whether it is gone |
| `Analysis` | the last request's state and time; `null` when there was none. No findings a second time |
| `Place` | for a document in a mount: `MountNum`, the mount's description, `ItemOrder` |

- **The picture** comes from `getDocumentFile`, at the same time and not after the answer: the list has the number and the name. With its `ETag` the program keeps the last ones.
- **The signature is not in the answer.** Whether it holds needs the bytes of the file. The program has them a moment later and checks it itself, as today; a signature pad's can be opened only there. `getDocumentSignature` is for clients that have no file.
- **Not in it:** the tasks (one call when the menu opens, `listTaskAttachments` has `DocNum`), and what stands against a delete. `deleteDocument` checks that itself and says what it is, so the program's six questions go. **CLOSE (program)**
- 404 for a document that is gone: the program says so and fills the list, as today.

### 2.3 What makes it old, and sizes

`document.*`, `imagedraw.*`, `documentadjust.*`, by `PatNum`; `mount.*` and `mountitem.*` for `Place`. **`imagedraw.*`, `documentadjust.*` and `mountitem.*` must carry the patient**, though their tables have none: else every open picture in the practice counts as old at each stroke that somebody draws. The analysis' answers come as `document.updated`.

1 to 3 KB; with findings up to 15. The file: an X-ray 0.3 to 2.4 MB, a 16-bit DICOM file several, a large photo more. Budget: 1 call and the picture, instead of 3 and the picture.

## 3. A mount

### 3.1 What it reads today

`Mounts.GetByNum` twice, the drawings, the items, the documents in them as whole rows, the filters: 6 questions. While the image analysis is on, up to two more **for each picture**, one after the other and again at each new layout of the window: up to 36 for a mount of 18. `pearlrequest` has no index on `DocNum`, so each of them reads the whole table. The guides are read when the camera or a sensor is started.

### 3.2 `getMountView`

`GET /mounts/{MountNum}/View`, permission `ImagingModule`.

| Member | |
|---|---|
| `Mount` | the row, with the `ETag` that `saveMount` takes |
| `Items` | by `ItemOrder`, then by number. The number is needed: all unmounted images have -1 and all texts 0 |
| `Guides` | of the items, by item and number |
| `Documents` | those in the items, by the place of their item, each as in 2.2 with `Adjustments`, `Pair` and `Analysis` |
| `Drawings` | those of the mount, by number: a person's own and the findings. A drawing made on an image alone is not shown in the mount |

`getMountWhole` has the mount and the items and stays for the layout window. One more operation is better than a longer one here: `getMountWhole` is what `saveMount` answers with.

**Two documents in one item:** the program shows the first one that the database happens to give (`GetDocumentsForMountItems`, no order). The answer has all, by number, and the first is shown.

### 3.3 What makes it old, and sizes

`mount.*`, `mountitem.*`, `document.*`, `imagedraw.*`, `documentadjust.*`, by `PatNum`.

18 pictures without findings: 20 KB, 3 KB compressed. With ten findings on each: 80 to 100 KB, 15 KB compressed. The pictures: 4.5 MB in the measurement, four at a time. Budget: 1 call, 30 / 50 ms for frame and texts (measured today: 28 to 39 by cable, 30 to 59 by Wi-Fi).

**The order of the pictures:** the frame and the small picture of the mount first, then the slots from 1 on. A 304 for each picture that the program still has.

## 4. Printing a category, copying, exporting

Print All in Category reads every whole document of the patient, then drawings and filters for each. From now on: the rows are in the list, and each picture's view is asked for as its page is made. No operation of its own. **CLOSE (program)**

## 5. The pickers

| Window | Reads today | From now on |
|---|---|---|
| `FormImageSelect` (a sheet's picture, a claim's) | all documents, whole rows | the list, `Parts=List,Mounted` |
| `FormImagePickerPatient`, `FormImagePickerDXC` | the list with its repairs, then document or mount at each click | the same list, then 2 or 3 |
| `FormImageSelectClaimAttach`, and the window of a procedure's attachments | all documents whole, all mounts, **the items of each mount by a question of its own** | the same list: `Mounted` has mount and place in each row |
| Group into Mount | a question for each document, and one for its drawings | the list, then the view of each chosen one |
| The patient's picture on a dashboard | the newest of the category, then the file | `Picture` of `getFamilyModule` |

A picker opened from the module takes the list that the module has. `Mounted` adds the documents in mounts, 300 to 500 rows for the patient of 20 years.

## 6. Capture

**A series goes on while the API is away** ([api-images-forms.md, section 10](../specs/api-images-forms.md#10-questions-for-the-owner)). So everything that a session needs must be in memory before the first exposure, and nothing may be asked for between two.

| Window | Needs | Where from |
|---|---|---|
| Mount and Acquire | layouts, this computer's devices | `getReferenceData`: `MountDefs`, `ImagingDevices` |
| | the layouts' items and guides, for the picture of the layout | today all items of all layouts in one question. `getMountDefWhole` is one call for each: **the items and guides belong into `getReferenceData`**, beside `MountDefs`. **CLOSE (API)** |
| Edit Mount, and Always rotate this slot | one layout's items and guides | `getMountDefWhole` (`MountDefReads`), one question for both |
| Capture session | the mount | `getMountView`, or the answer of `createMountFromDef` when that names it |
| | the device's settings | `getImagingDeviceSettings`, one call at the start, 304 when known |
| | the provider the X-ray starts with (`RadiographProvider`): today's appointment, else the patient's own | part `Capture` of `getImagesModule`: `ProvNumRadiograph`, by the program's rule. Today all appointments of the patient are read for it |
| | the patient's picture, name, birth date | `getFamilyModule` or the module's answer |
| | **the device's lines of `Setup` in the security log, before every session:** they say which settings were tried and saved, and without them the session does not start or the old way of capturing runs (`CaptureSessionLauncher`, `CaptureSettingsCheck`, `DeviceSettingsView`) | **`listSecurityLogs` needs `AuditTrail`, which who takes X-rays seldom has.** The lines belong into `getImagingDeviceSettings`, as `SetupLines` (time, user, text), and must be under its `ETag`. **CLOSE (API)** |
| Photo session | the same, with guides | the same |
| Images kept on this computer | for each: patient, mount and items, the patient's documents, and the documents' `ImageCreate` lines in the security log, by which an image that was filed already is recognised | `getImagesModule` with `Parts=List,Mounted` once for each patient, `getMountView` for each mount. For the lines: which capture keys are filed already, and as what, asked for many at once. `fileCapture` knows it, but says it only when asked to file. **CLOSE (API)** |

No new screen for the service, but four additions.

# Part 2. Forms, letters and labels

What the windows read was compared once more, with the operations that were published since, in [READS-FORMS](READS-FORMS.md); that note is the current one.

## 7. Patient Forms

### 7.1 `getPatientForms`

`GET /patients/{PatNum}/Forms`. Open to the permission of any module: the window asks for none today, and its button is in the main toolbar.
Today 4 questions and one over the audit trail.

| Kind | Which | Facts |
|---|---|---|
| Sheet | patient forms and medical histories that are not deleted; consent forms too with `PatientFormsShowConsent` | number, type, description, `DateTimeSheet`, `ShowInTerminal`, `IsWebForm`, `DateTSheetEdited`, `DateTimeSubmitted`, whether it was imported |
| eForm | all | number, type, description, `DateTimeShown`, `Status`, `DateTEdited`, `DateTimeSubmitted`, whether it was imported |
| Document | those of the categories with the letter `F` | number, category, description, `DateCreated`, `DateTStamp`, signed or not |

- **Order:** by date and time, then kind, then number. The window's other order (description first) and the filter by kind are the program's. The words of "Status" too.
- **Whether a form was imported** is told by a line of the audit trail (`PatientFormsList.GetStatusTable`). The service answers it as a fact. Importing changes no form, so **`importPatientForm` must send `sheet.updated` or `eform.updated`**, or the column is old. **CLOSE (API)**
- **A document** is listed for everybody, as today, and opened only with `ImagingModule`.

### 7.2 What makes it old

`sheet.*`, `eform.*`, `document.*` by `PatNum`; `definition.*` by `All` (the letter `F`); `system.screens_changed`, since documents need `ImagingModule` and forms Family or Chart. Preference `PatientFormsShowConsent`. The saves of sheets and eForms name `getChartModule` today and should name `getPatientForms` too, as the import and To Kiosk should.
Some dozens of rows, 10 KB. Budget: that of a small screen, 60 / 90 ms.

## 8. Filling a sheet or an eForm

| | Today | From now on |
|---|---|---|
| Open a sheet | the sheet with its fields; the patient; for a lab slip or referral letter the order, laboratory or referral, for the e-mail address; the layout | `getSheetWhole` fits. The patient is in the module's answer, the layout in memory. The address is asked for when E-mail is pressed. **Two things to add: the number and version of each picture on the sheet**, so that they load at the same time, and a permission for sheets reached from the Account and the appointments |
| Open an eForm | the form with its fields; layouts and import rules from memory | `getEFormWhole` fits. The same permission |
| Its signatures | checked here | `Signatures` has them |
| Exam sheets | `GetExamSheetsTable`: whole rows between two dates | `listSheets` with `SheetType`, `DateFrom`, `DateTo` fits |
| Kiosk | the sheets with a place in the row, in that order | the `frontdesk/kiosks` operations and `listSheets` with `ShowInTerminal` |
| After a save | the sheet again | the save's answer is the sheet |

A window with typed text is never filled anew by an event; it says that somebody else changed the form, as the save would. **CLOSE (program)**

## 9. A new sheet, a new eForm, a label: filled and not saved

**This is the largest reader of the area, and the service cannot do it yet.** `SheetFiller` has 5,000 lines: family, coverage, benefits, procedures, recalls, appointments, referrals, allergies, problems, medications, the newest picture of a category, answers of exam sheets. `EFormFiller` has a smaller share of the same. They ask as they go; how often was not counted.

`createSheetFromDef` is in the specification only: no version serves it yet. It is meant to fill too, but to **save** the sheet at once. The program shows a new sheet first; Cancel leaves nothing behind. So, for both kinds:

| `fillSheet`, `fillEForm` | |
|---|---|
| Form | `POST`, `x-reads-only`: it stores nothing, makes no event and needs no `Idempotency-Key` |
| Takes | the layout's number or the name of a built-in one; `PatNum`; the parameters a layout needs (appointment, procedures, referral, lab case, carrier, prescription, the dates); for Pre-Fill the sheet that the answers come from |
| Answers | what `getSheetWhole` or `getEFormWhole` answers, without keys, in the patient's language. Pictures by number |
| Then | the user fills and signs, and `saveSheet` or `saveEForm` stores it |
| Rights | those of the window it is opened from. `SheetEdit` is asked by the save. **Nothing is masked** (Q2) |

- **Labels** (`LabelSingle`: patient, address, chart number, patient number, X-ray, text, carrier, referral, appointment) are the same call with a label's layout, and are never stored. Several carriers are several calls.
- **Statements, claims, treatment plans and deposit slips** stay with their areas, which have the figures.
- **Both fillers run side by side for one release and are compared**, field by field on made-up patients, as [the design](../specs/api-reads.md#13-what-the-specification-and-the-service-add) says for RD-5. Until that is done these windows cannot leave the database, whatever else has moved.
- `createSheetFromDef`, once it is served, is for other clients. Both must give the same sheet.

## 10. Questionnaires

The old questionnaire is read and corrected, and no longer made: the code for a new one is commented out.

Today: the row, its answers, and the list of questions, which nothing uses since. Specification: `getFormPat`, then `listQuestions` with `FormPatNum`. **CLOSE (API):** `getFormPat` with its `Questions`, by `ItemOrder`, then number. `questiondef` is not needed. *CLOSE (program)*: the reading of `QuestionDefs` goes.
Old by `formpat.*` and `question.*`. The window is modal and small: no budget of its own.

## 11. Letters

- **Letters** (`FormLetters`): the texts are in `getReferenceData`. The letter is put together from the patient and the referral: `getFamilyModule` with `Parts=Referrals`. Nothing is missing.
- **Letter merge:** the layouts and their fields are in `getReferenceData`, and are read again at each fill of the window today; that ends. The data is one query over the chosen fields (`LetterMergesQueries.GetLetterMergeInfo`).

**`getLetterMergeData`**, `GET /lettermerges/{LetterMergeNum}/Data` with `PatNum`, answers names and values of that layout's fields, as facts: dates as dates, amounts as numbers. The program makes the file for Word. Fields come from the fixed list of the setup window; a name that is not in it is refused (422) with that name. All fields come from one referral, the first of those the patient came from (`ItemOrder`, then number), and from one treatment plan: the latest date, of those one that names a responsible party, then the highest number (B2). Permission: today none beyond the module's. Nothing is masked (Q2).

- **Chart letters** have `listChartLetters`, `getChartLetter` and the Chart's own answer.

# Part 3. What follows

## 12. What the service has to add

Most important first.

| | What | For |
|---|---|---|
| A1 | **`getImagesModule`**: the list, and with `DocNum` or `MountNum` the chosen item | 1 |
| A2 | **`getDocumentView`**, **`getMountView`**, the same objects as in A1 | 2, 3 |
| A3 | **`x-screens`** on the saves of 1.6. None names an Images screen yet | 1.6 |
| A4 | The patient in `mountitem.*`, `imagedraw.*` and `documentadjust.*`; a move as an event for both patients | 1.6, 2.3 |
| A5 | Small pictures for `ChartModule`; the patient's own picture for each module's permission | 1.5 |
| A6 | `HasSmallPicture` and `SmallPictureVersion`, in the Chart's part `Images` too | 1.5 |
| A7 | `Parts=Mounted` and `Parts=Capture` | 5, 6 |
| A8 | **The device's `Setup` lines in `getImagingDeviceSettings`**: without them only users with `AuditTrail` could take X-rays. The items and guides of the mount layouts in `getReferenceData`. Which captures are filed already | 6 |
| A9 | `getPatientForms`; an event when a form is imported; the saves of forms name it | 7 |
| A10 | **`fillSheet`**, **`fillEForm`**: large, and the last piece that keeps these windows at the database | 9 |
| A11 | `getLetterMergeData` | 11 |
| A12 | `getFormPat` with its questions | 10 |
| A13 | `getSheetWhole`: the pictures' numbers and versions | 8 |
| A14 | The analysis' states of a mount in one read: `pearlrequest` has no index on `DocNum`, and none may be added to a table of Open Dental's | 3 |

A1 to A6 are one piece and enough for the module. A7 and A8 are for capture, A9 and A12 are small, A10 is a project of its own.

## 13. Differences and verdicts

"Read" means found by reading the code; none was tried in the running program.

### 13.1 Questions

| | Question | Recommendation |
|---|---|---|
| Q1 | Images in a category that was hidden since were not shown at all, and nothing said so (B3). Where should they stand? | **Under their category, marked as hidden,** when the patient has something in it (owner, 2026-12-27: "Yes, show them"). That is the rule for other hidden values ([HIDDEN-VALUES](HIDDEN-VALUES.md)). Nothing new can be put there. Built with B3 |
| Q2 | A letter, a label or a sheet can print the Social Security number, and the birth date, for a user who may not see them in the program. Should they be masked for such a user? | **No: on paper they are printed in full, as today** (owner, 2026-12-27). `fillSheet` and `getLetterMergeData` answer them in full |
| Q3 *CLOSE (API)* | One operation for many small pictures? | Not yet: keep them one by one and measure (1.5) |

### 13.2 The program's own bugs

None of them is in the list of [api-images-forms.md, section 9](../specs/api-images-forms.md#9-bugs-found).

| | *BUG*, read | Place |
|---|---|---|
| B1 | **A mount that another computer deleted opens as an empty one, without a word, and with the drawings of others.** `Mounts.GetByNum` answers a new mount with the number 0, and the window then asks for all drawings whose `MountNum` is 0: those of every single image of every patient. The tests showed the empty mount and the drawings read for it; whether any of them can be seen on it was not tried. An e-mail, a picker and the PDF of a sheet stopped with an error window instead. A deleted document says "Document was previously deleted." **Fixed in the program:** "Mount was previously deleted.", and the list is filled again, wherever a mount is opened, dragged, split or picked; a sheet leaves its field blank, and an e-mail says that it is gone. No drawing is read or deleted for the number 0 (`BPROCTests/MountGoneDbTests`) | `Mounts.cs:93`, `ControlImageDisplay.SelectTreeNode2` (1331), `ControlImages.SetDocumentOrMount` |
| B2 | **Letter merge mixes two people.** Each field is the highest value of its own over all rows. A patient who came from two referrals can get the last name of one with the first name or the address of the other. The same with two treatment plans of the same day and different responsible parties. **Fixed in the program:** one referral, one plan (`ChartLetterTests/ChartLetterDbTests.LetterMergeValues_AreOfOneReferral_AndOfOneTreatmentPlan`) | `LetterMergesQueries.GetLetterMergeInfo` |
| B3 | Documents and mounts in a hidden image category are left out of the list, and of the pickers that use it, without a word. **Fixed in the program** as Q1 says (`BPROCTests/HiddenImageCategoryDbTests`): shown under the category with "(hidden)"; a drop there is refused; what is filed while it is selected, or by a setting that names it, goes to the default category for images, else to the first visible one; an image taken into a mount stays with the mount | `Documents.GetTreeListTableForPatient`, the two `GetOrder` below 0 |
| B4 | No fixed order, so things change places from one refresh to the next, or show the wrong one: rows of the list with the same time; drawings, where the later one covers the earlier; unmounted images and texts of a mount; the patient's picture, when two have the same time; the answers of a questionnaire. **Fixed in the program:** by number after what sorted them before, documents before mounts; of two pictures the later added (`BPROCTests/MountGoneDbTests`) | the same; `ImageDraws.RefreshForDoc`, `RefreshForMount`; `MountItems.GetItemsForMount`; `Documents.GetPatPictFromDb`; `FormPats.GetOne` |
| B5 | A mount whose category is gone, and not below 0, is neither shown nor repaired, while a document is. `adoptPatientFiles` puts it right once the saves go through the API | `GetTreeListTableForPatient`, the mounts' question |
| B6 | While the image analysis is on, a mount of 18 asks up to 36 questions at each new layout of the window, each over a whole table | `ControlImages.ShouldPearlPanelShow` (4525) |
| B7 | A mount's small picture shows an old state for good when the last change was made elsewhere, or when the mount was left before its last picture was there: nothing compares the ages | `Mounts.GetThumbnail` (159) |
| B8 | Small pictures and pickers read whole rows, with the picture itself when images are kept in the database, and notes that can hold a file | `Documents.GetByNums`, `GetAllWithPat` |

B1 to B4 are fixed in the program, each with its test. B5 to B8 end with the move and are fixed there, each with its test.

### 13.3 The rest

| | Difference | Verdict |
|---|---|---|
| E1 | `listDocuments` and `listMounts` would give the list in two calls, with whole rows and chart letters | *CLOSE (program)*: not used by the module |
| E2 | The list is read again after a change that touches one row | *CLOSE (program)*: the save's screen, or the row in place |
| E3 | The same document is read again for the menu, for dragging and for Item Info | *CLOSE (program)*: from the view; `If-Match` tells of a change |
| E4 | `Sheets.GetPatientFormsTable` sorts by its own rule, with the kiosk's place as text; the window always sorts again | *CLOSE (program)*: goes |
| E5 | Images in Dropbox or on an SFTP server: the files stay the program's own way | the area's design, section 10 |
| E6 | Files of images still from the shared folder in the release that moves the reads | *CLOSE (program)*: allowed until `getDocumentFile` is measured to be as fast; the list and the views do not depend on it |

## 14. Not read

The service's code. Plug-ins' hooks. The bridges to other imaging programs, the scanner's and camera's vendor code. The windows that make statements, claims and treatment plans as sheets. `SheetFiller` only for what it takes, not field by field. How many questions a new sheet asks was not counted, and no size was measured.
EOB and amendment images (`FormImages`) are read through the API as [part P9 of READS-PAYMENTS](READS-PAYMENTS.md#p9-the-eob-and-amendment-window) describes.

# Part 4. The Images module, built

## 15. Built

Switched off (`ApiRouting.IsReadRouted`): until it is on, everything below reads the database and the image folder as before.

| Part | Where |
|---|---|
| The module's question, and its answer made into the list's rows; the list to choose from | `OpenPmsDentalBusiness/Api/Images/ImagesModuleReads.cs` |
| One image or mount with all that is shown with it, and for whom it is opened (`ImageAccess`) | `ImageViewReads.cs`; one record for an action, `ImageRecords.cs`; the other image of a pair, `ImagePairReads.cs` |
| The files, whole and small | `ImageFiles.cs` |
| The module: patient, list, saves, signature | `ControlImages.Reads.cs`, and branches in `ControlImages.cs` |
| An image or mount on the screen, floating windows too | `ControlImageDisplay.Reads.cs`, and branches in `ControlImageDisplay.cs` |
| Image Info, Edit Mount, the image's filters | `FrmDocInfo`, `FrmMountEdit`, `ControlImageEnhance` |
| Choosing an image | `ImagePickerReads`, `FormImagePickerPatient.Reads.cs`, and who opens it: `EmailAttachL`, `FormSheetFieldEditPatImage`, `FormTaskAttachmentEdit`; Reconcile Medications: `FormImageSelect`, `FormMedicationReconcile` |

How it behaves:

- **A patient is one call** (`getImagesModule`), **an image or mount one more, and then its files.** The module asks the database nothing. The window goes on at once; nothing works on the patient or the image before any more. After 0.15 seconds
  "Loading..." stands in place of the content, over the image alone when the list is there.
- **Shown again without a change** costs no call, and the image stays. Coming back from another module is an opening, with its line in the Audit Trail, which the service writes; reading once more is none.
- **A save brings the screen along** that the service offers with it: most of them the list, those of a mount's slots the mount too. An image or mount that is not in it follows with one call, and its file only when it is another one.
- **What another computer changes** shows by itself, in the list and on the image. While somebody draws, drags, crops, takes X-rays or has the image's window open, the change waits until they are done. An image that was deleted or moved
  elsewhere says so in its own place; no message stands in the way.
- **No answer:** the text says why, and the images come as soon as there is one. The list stays when only an image cannot be had. A file that is missing, one that is damaged and one that cannot be given now are told apart, by the file's
  name, never a path.
- **Files** come through the API only (`getDocumentFile`). One that was read stays in memory until somebody else signs in, 256 MB in all, and each later use asks only whether it is still the same. A PDF, a video, "Open File" and a double click
  on a file work with a copy on this computer. The copy for another program is read-only, so that program says that changes are not kept.
- **Small pictures** come as they did, one by one behind the list; one that is missing is made here and given to the API. One of a mount that was changed elsewhere is made anew (B7).
- **Hidden categories** are shown and marked as before (B3); in the pickers too, as `getImagesToChoose` names them.
- **An image for a sheet, an e-mail, a task or Reconcile Medications** is asked for with these words (`For`), so its reader needs no right to the Images module; what is written about it (note, signature) is not in such an answer.
- **A signature** is checked in the background, since that needs the file. When the file cannot be had it says "The signature cannot be checked now." and is not called invalid.

**Differences on purpose:**

| | Before | Through the API |
|---|---|---|
| Image Info, size | read from the folder | shown when the file is in memory, as it is after the image was looked at; nobody waits for a file to be told its size |
| Image Info, file | the whole path on the server | the file's name |
| Open File, a double click on a file | the file itself, where another program could change it past Open PMS | a copy that cannot be changed |
| A new task's or sheet's image, a delete or a move that is refused | asked for by the program first | the API refuses with the reason |
| Print All in Category | not with images in cloud storage | always; mounts count among those that "are not printed" |
| Reconcile Medications | not with images in the database | always |

**Left with other pieces:** forms, letters and labels (part 2); a claim's attachments (`FormImageSelectClaimAttach`, `FormImagePickerDXC`) with the claims ([READS-RD6](READS-RD6.md), section 19); the images of the EHR's lab orders (`FormEhrLabImageEdit`), for which the service has no
purpose to ask with; the new family after Add Patient, which Edit Patient opens and which belongs to that window's piece.

**The EHR's simple list of patients** (`FormEhrPatientSelectSimple`) searches in the background since, in both modes.

**What the service adds next,** and the program takes up once its client is made anew from the specification:

| | What | Then in the program |
|---|---|---|
| `getImagesToChoose` with `For=LabOrder` | for `ChartModule`: pictures, those in mounts and chart letters too; no PDF, no DICOM, no mounts | the images of the EHR's lab orders (`FormEhrLabImageEdit`) leave the database |
| `getDocumentView`: `FileSize` | left out when it isn't known | Image Info shows the size always, and leaves it empty without one |
| `getDocumentView`: `IsPairOfAnotherPatient` | the other image of a pair is another patient's; `Pair` is null then | Image Info says that the pair is broken, as it does now, without asking for the other image |

An operation that takes a changed file for a document that is there is not needed: the copies are read-only.

Tests: `OpenPmsApiTests/ImagesModuleTests` (the module itself both ways: the list with the hidden category, each kind of image, toolbars and note, to the pixel; every row column by column; no question to the database; calls; what works while
an answer is on the way; no answer; changes and saves; Image Info, the pickers, a sheet's image, Reconcile Medications), `ImageFilesTests` (files, copies, small pictures, access), and three screens of `ReadBudgets.tsv` in `ImagesScreens`.

**By number alone.** Outside the module many places ask for one image or mount by its number: a camera session, a capture and its recovery, statements, chart letters, sheets on paper. Their readers go through the same two
answers (`getDocumentView`, `getMountView`): `Documents.GetByNum` and `GetDocumentsForMountItems`, `Mounts.GetByNum`, `MountItems.GetItemsForMount`, `ImageHelper.GetBitmapOfDocumentFromDb`,
`MountHelper.GetBitmapOfMountFromDb`. The patient's picture (`Documents.GetPatPict`) is the small one of the service, the newest of its category from `getImagesModule` where no answer names it. Which mount layouts
are for photos comes from `listMountItemDefs` and `listMountItemDefGuides`, and all documents of a patient, for the recovery of captures and for a laboratory order, from `listDocuments`.

**The patient's folder.** About 60 places outside the module take the patient's folder and join a document's name to it: statements, letters, e-mail attachments, the Chart, Family, results of a medical laboratory, EHR,
claims. One answer serves them all: with the images read and saved through the API, `ImageStore.GetPatientFolder` is blank (nothing is looked for, made or named), and for a blank folder `StoredFiles.TryGetPath` and `GetPath`
give a copy of the document's file on this computer, or a path at which there is none when the file is gone. So a place that opens, reads, prints or copies a file needs no change. Changed were those that took a blank folder
for "no pictures" (Family, Attach Images, Attachments for the Claim) and the merged letter, which Word opens as a copy that can't be saved over.

**What a capture needs besides, as built.**

| The program read | Through the API |
|---|---|
| The device's `Setup` lines in the security log: which settings were saved on which computer, and the last test capture | `getImagingDeviceSettings` with `Checks`. `CaptureChecksRouted` makes the lines of it that say the same, so the program compares as before. A save and a test capture go to `saveCaptureChecks`, which writes the line too; both switch together |
| The device's shared settings | the same operation; its rows give the signature that the save compares |
| Which images kept on this computer are filed already: the patient's documents and their lines in the security log | `findCaptures`, up to 500 at once. Without an answer nothing is offered |
| An analysis by its image | `getImageAnalysis` (`PearlRequests.GetOneByDocNum`): it has the `RequestId`, which `getDocumentView` leaves out |
| The practice's own presets of the filters | `listImageAdjustPresets` |
| Attachments for the Claim: the patient's pictures, their teeth, small pictures and previews | the list of Attach Images (`getImagesToChoose` for a claim); for the pictures of a procedure `For` is `Procedure`, which the Chart's right is enough for, where the server lists `ProcedureImages` |

Two images copied within the program are told apart by the API's address in place of the database's name. The number of a subscription in a mount's text is asked for once for each mount, not with each drawing.
Search for the tasks of an image asks `listTaskAttachments` for its document.

## 16. The measure

What [api-reads.md, 15.4](../specs/api-reads.md#154-the-measure) asks for, as [for the day of the schedule](READS-S2.md#g-the-measure) and with the same limits: the stand-in answers at once, and drawing is not in the times.

**Times,** taken as for the schedule (`ReadBudgetTests.MeasureScreens`), with two patients who have 80 X-rays and two mounts of 18 each:

| Screen | Budget, cable / Wi-Fi | Through the API, 0.3 / 3 / 10 ms delay | From the database, 0.3 / 3 / 10 ms delay |
|---|---|---|---|
| Images, change of patient | 30 / 60 ms, 1 call | 2 / 5 / 12 ms, 1 call | 6 / 25 / 75 ms |
| One X-ray, until its file is here | no later than today, 1 call and its file | 15 / 19 / 35 ms, 1 call and its file | 5 / 13 / 34 ms, with the file on this computer's disk |
| A mount of 18, its frame and texts | 30 / 50 ms, 1 call | 2 / 5 / 14 ms, 1 call | 4 / 18 / 54 ms |

**The X-ray's two times are not compared by the test:** today's way took the 2.4 MB from the disk of the computer that measured, while a practice's lie on another computer, where the network brings them both ways; on a cable of 1 Gbit/s
that alone is about 20 ms. What the API's way adds to that is seen in the trial with the service.

**Methods and values.** The patient, the list, an image with its filters, drawings, signature and pair, a mount with its items, guides, images and texts, the findings of an analysis, the pickers' list, the files and the small pictures. A walk through the
module with one image of each kind asks the database more than 20 questions today and none through the API (`ThroughTheApi_ThePatientAndTheImages_CostTheWindowNoQuestionToTheDatabase`). `EveryRow_IsTheSame_ColumnByColumn` compares the rows column by column, and
`TheListAndEachImage_LookTheSame_FromTheDatabase_AndFromTheApi` the list, the toolbars, the note and the pictures.

**Differences found so far,** by reading the code and by comparing with the stand-in:

| Kind | How many |
|---|---|
| The API's: what was missing for the module, its images and its pickers (A1 to A7, A14) | 8, all in its specification since; what is open stands at the end of section 15 |
| Decisions (Q1, and the table in section 15) | 7 |
| The program's own faults | 7: B1, B3 and B4 before, B6 to B8 with the reading, and the picture in Reconcile Medications |

**Time spent on the program's side,** by the AI assistant that built it, from the first line of code to the last picture: about 1.5 hours of work and 16 hours of waiting, for 55 runs of builds and tests (those for the long paths of the image folder among them). The comparison (parts 1 and 3), the specification and the service are not in it.

**Not known yet,** because it needs the trial with the service: the differences on the same data in both, and how many rounds it takes until there is none.
