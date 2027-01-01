# Port note: MA-ROUTE-IMAGES, documents, mounts and captures through the OpenPMS API

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Design: [api-images-forms.md](../specs/api-images-forms.md) (7.2 says how it was built), part of the [migration plan](../specs/api-migration.md). A feature of the fork's own. The other half of the same area, sheets,
eForms, letters and EOBs, is [MA-ROUTE-FORMS](MA-ROUTE-FORMS.md). Specification: OpenPMS-Dental-API `24fecf4`. The API does not serve these operations yet: the specification alone says what they do.
**When this was built, for 1.0, the program stayed as it was:** `ApiArea.Images` was not in `ApiRouting.AreasInThisBuild`, so every save below still ran the program's own code. The two halves are one area and were switched on together. Changed with the
area off too: bugs 70 to 74 and 76 ([section 9](../specs/api-images-forms.md#9-bugs-found)), and a slot that is larger than its mount stays at the mount's edge when it is dragged, in both layout windows.

Routed, a gesture is one save: the file, the rows, the findings of an image analysis that move with the image, and the line in the security log, all or nothing. The program writes none of these tables and no file of an
image; the small pictures (thumbnails) are still files of its own. A refusal is shown, and the image goes back to how it is stored.

## Tables and saves

DI/ is `OpenPmsDentalBusiness/Data Interface/`, B/ `OpenPmsDentalBusiness/`, MM/ `OpenPmsDental/Main Modules/`, CID `OpenPmsDental/User Controls/ControlImageDisplay.cs`, IC/ `ImagingCapture/`, Frm/
`WpfControlsOD/Frms/`. The code is in `B/Api/Images`. Tests in `tests/OpenPmsApiTests`: **D** `DocumentsRouteTests`, **W** `DrawingsRouteTests`, **M** `MountsRouteTests`, **A** `AnalysisRouteTests`, **C**
`CapturesRouteTests`; in `tests/ImagingCaptureTests`: **P** `WaitingCapturesTests`.

| Table or save | Method or window routed | Operation | Test |
|---|---|---|---|
| `document`: scanned, imported, pasted, dropped, printed to the chart, letters and statements kept | B/`ImageStore.Import*` (`DocumentSaves.Create`) | `uploadDocumentFile`, `createDocument` | D |
| Item Info, category, teeth (with the slot's), crop, turn, flip, size, window | CID, Frm/FrmDocInfo, `DocumentSaves.Change` | `getDocument`, `updateDocument` with the gesture as `Reason` | D |
| signed; note; a file kept in a note | Frm/FrmDocSign; CID | `signDocument`, `convertDocumentNote` | D |
| deleted, or cancelled after an import | B/`ImageStore.DeleteDocuments` | `deleteDocument` | D |
| files found in the patient's folder | B/`ImageStore.AddMissingFiles` | `adoptPatientFiles` | D |
| `imagedraw`: each stroke, text, scale, erased | DI/`ImageDraws` (`DrawingSaves`, behind the screen, in order) | `createImageDraw`, `updateImageDraw`, `deleteImageDraw` | W |
| `documentadjust`: filters, trim of a video | B/`ImageEnhance`, `ControlVideoPlayer` | `saveImageAdjustments` | W |
| `mount`, `mountitem`, `mountitemguide`: made from a layout | DI/`Mounts.CreateMountFromDef` | `createMountFromDef` | M |
| Mount Info; dragged to a category | DI/`Mounts.SaveInfo`; MM/ControlImages | `updateMount` | M |
| Layout; a text of the mount | Frm/FrmMountLayoutEdit, FrmMountItemEdit (`MountLayoutDraft`) | `saveMount` | M |
| an image to another slot, two that change places, Adjust, Unmount, Remount | CID, B/`MountRegroup` | `placeMountImage` | M |
| Save as Single Image, Split, Group into Mount, dropped into a mount | B/`MountRegroup` | `takeImageOutOfMount`, `splitMount`, `groupImagesIntoMount`, `dropImageIntoMount` | M |
| deleted with its images; an empty one after a session | CID; MM/ControlImages | `deleteMount`, `discardMount` | M |
| Move to Patient; pasted images and mounts | B/`ImageTransfer` | `moveImagesToPatient`, `copyImages` | M |
| `pearlrequest` and the findings in `imagedraw` | DI/`PearlRequests`, B/`Bridges/Pearl` (`AnalysisSaves`) | `saveImageAnalysis`, `deleteImageAnalysis` | A |
| `documentpair` and an X-ray: the capture session, Unassigned captures, Recover recent captures, the plain Mount/Acquire loop | IC/`RadiographImport`, `CaptureRecoveryFiler`, `UnsavedImageKeeper` (`CaptureSaves`) | `fileCapture` | C, P |
| camera photos and videos, the Video window, Unsaved photos | IC/`PhotoSaver`, `VideoFiles` | `fileCapture` | C, P |
| Retake in the X-ray and the camera session; "Always rotate this slot" | IC/`CaptureSessionController`, `OdPhotoStore` | `retakeMountImage`, `setSlotRotation` | P |
| what happened in a session without an image; a capture discarded | IC/`OdCaptureSessionStore`, `CaptureRecoveryFiler` | `logCaptureEvent`, `logCaptureDiscarded` | C, P |

8 tables are the API's then: `document`, `documentadjust`, `documentpair`, `mount`, `mountitem`, `mountitemguide`, `imagedraw`, `pearlrequest`. Every method that writes one of them is routed or starts with
`ImagesCalls.CheckDirect` and stops when the area is on (D, `EveryWriterOfTheImagesTables_AsksWhetherTheAreaIsRouted`).

- **What the user saw is what is changed.** A gesture on an image in a mount names each image with the version the user saw; one that somebody changed since is left alone, with the program's own sentence.
- **An image or a mount that was deleted on another computer** is said to be: "This image was deleted on another computer." (`ApiDeletedElsewhereException`). Its window closes, and the list is filled again. Save as Single
  Image, Split, Group into Mount, a drop into a mount and Move to Patient keep their one sentence for changed and deleted. Deleting what is gone is no error.
- **An image or a mount that a sheet shows** is not deleted or moved, and the program names the sheets by their dates. The API's refusal does not say which sheets, so the program reads them after it (`IsOnASheet`).
- **The findings of an image analysis** are sent in the image's own pixels, and the API puts them where the image is then. The program does not move them any more.
- **The largest file** is what the server's store takes (`MaxFileBytes`), and files are read while they are sent: a video is never whole in memory. A user without the Imaging module, who may keep the letter or the sheet of
  another window, may not ask for it: the file is sent, and the server says whether it is too large, in the same words (row 48).
  Known (bug 103): a file above the most that the server takes in one request (1,024 MB, unless its setting says otherwise) can be refused while it is still being sent; the program may then say that no answer came,
  and not that the file is too large. The smaller limit of images that are kept in the database is not concerned.
- **A store that cannot be reached** (503 `store_unavailable`) is "try again later" in plain words, never "not there".

## An image that was taken is never lost

- **One key for good.** `CaptureKeys.Of` makes the key of what every copy of the image says of it (session, enable, place in it), so the image as it arrives, its unassigned capture and its journal copy are one
  capture. Sent again, after a lost answer, a stop of the program or by another person, it is found and not filed twice. A photo, a video and an X-ray of the plain loop get a key of their own, kept beside the file.
- **One that was deleted from the chart** does not come back by itself: the API refuses its key (409 `capture_deleted`). When a person files it, from Recover recent captures, Unassigned captures, Reassign or Unsaved
  photos, it gets the next key made from its own (`CaptureSaves.File`), so the same filing sent twice is one image again.
- **The server is away** (no answer, 502 to 504, a store that cannot be reached): the image is an unassigned capture of the computer, or an unsaved photo, with one mark more. The session goes on, the slot shows the image,
  and the user is told, and asked to stay signed in (owner, 2026-12-22). `WaitingCaptures` files what waits every 30 seconds, the oldest first, also after the program was started again, while who took it is signed in there.
  A session that has timed out counts as a server that is away: the image waits until somebody uses the program and a new session is open. Whether images can be saved is asked behind the screen, and only when one waits.
- **An X-ray of the plain Mount/Acquire loop** belongs to the patient of the loop's start (`AcquireStart`), whoever is shown when it comes: the sensor's software can wait for minutes, and an automatic log-off or a Windows lock
  leaves the module without a patient. While who took it is signed in it is filed there; else it waits with its patient until that person signs in here again.
- **Whatever goes wrong with a save keeps the image,** not only what the API refuses. Another fault than the API's is for staff to look at, so it doesn't wait.
- **After a sign-off** it is an unassigned capture like every other: no image is filed in the name of a person who is not signed in. Who files it is in the log with who took it (`Recovery`).
- **A refusal with a reason** ends the waiting: the image stays where it is, the reason beside it, and staff are told.
- **Nobody is left waiting without a word** (`ImagesNotInChart`, `ImagesWaitingL`). Whoever signs out or closes the program while images of theirs wait is told how many, and asked. Whoever signs in on that computer next is
  told how many images taken there are not in the charts, and where to file them. An unassigned capture for another reason isn't counted.
- **The computer's heartbeat tells the server** (`recordComputerHeartbeat`, `ImagesNotTaken` with the number, the patients and the oldest), which keeps one workflow alert for whoever may create images, until the number is 0.
  What was refused counts at once; what waits counts when it waited at the last answered heartbeat too, so that all programs on a remote desktop, which share the folders and know only their own user, say the same.
  Said only to a server that lists the feature `ImagesNotTaken` at `/computers`; 0 is said once. While nobody is signed in the practice's time zone is not known, and the oldest has the offset of this computer: the heartbeat goes out all the same.
- **A 16-bit X-ray** that could only be filed as its 8-bit copy by then waits for a person, who sees that first, as always.
- **A new mount** whose save got no answer has the same key when it is asked for again within two minutes, so there is one. When that mount was deleted since, or the key is another mount's, it gets a new key.
- **A slot that was filled meanwhile** keeps its image; the new one is beside it, unmounted.
- There is no direct write while the area is on. The library's journal (the newest 200 X-rays of the computer) is as it was, and is written before anything else sees the image.

## Where the 16-bit slices meet this

Slices 2 to 5 of [xray-16bit-originals.md](../specs/xray-16bit-originals.md) are on a branch of their own and are not built here. What the API takes, by its specification:

| An X-ray of more than 8 bits | Operation | Its original is kept |
|---|---|---|
| Taken into a slot, as an extra or as a single image; one of a batch | `fileCapture`, as a pair or as a DICOM alone (`Single`) with its window | yes, at every place |
| Filed again: it waited, Assign, Recover, Reassign | the same, with `Recovery` | yes |
| Its original is found after its 8-bit copy was filed | `addCaptureOriginal` | yes |
| Imported, dropped or pasted as a file | `uploadDocumentFile`, `createDocument` | the file as it is |
| Copied, alone or with its mount | `copyImages` | yes, linked to the copy |
| Moved into, out of or between mounts | `dropImageIntoMount`, `placeMountImage`, `takeImageOutOfMount`, `splitMount`, `groupImagesIntoMount` | the file and its pair stay as they are |

Camera photos, scans and pictures from the clipboard have no more than 8 bits per colour.

**Missing in the API: the earlier Test captures of a device.** A capture that is filed later is judged by the Test capture of its time (`Decide16Bit`). `getImagingDeviceSettings` with `Checks` has only the last one, so after a newer
Test capture an X-ray taken before it would be filed as its 8-bit copy. Needed: all of them, as a part of the same answer (`Checks.Tests`, only when it is asked for), each with `SecurityLogNum` and `LogDateTime`, those made before the API
kept them too.

**To do in the program when the slices join:**

1. **`RadiographImport.SaveOriginal`** writes a document and its pair directly. Routed it is `addCaptureOriginal`, beside `BuildRecovery`, and the operation belongs into `ImagesOperations`. What it asks before (the copy, its pair, its
   file) comes from `ImageRecords`, `ImagePairReads` and `ImageFiles`.
2. **The original's key** needs a name of its own in the sidecar. The slices call it `CaptureKey`, which is the X-ray's here (`CaptureKeys.Of`); the API refuses the X-ray's key for its original. It is a random one, written before the
   first try, so that it is the same after a lost answer.
3. **Export of a DICOM** leaves out the teeth it was taken for when the X-ray has others now (`DicomExportCopy`). That is done only where the file comes from the folder; `ControlImageDisplay.ExportFile` needs it for a file of the API too.
4. **Image Info** reads why there is no 16-bit original from the security log and the file from the folder (`CaptureOriginalText.GetForDocument`). Routed: `getRecordAuditTrail` (`Document`) and `ImageFiles`, beside the window's other questions.
5. **`Decide16Bit` and the category for originals** are written anew there: an answer that did not come must leave a waiting image waiting (`NoteIfAway`), as here.

With them, `FileWaiting` files a 16-bit X-ray beside a taken slot by itself, because the original goes along.

## Not routed

| Part | Tables | What is missing |
|---|---|---|
| Documents that come with a laboratory's message (`MessageParserMedLab`, the HL7 service), and with a lab that is deleted or given to another patient | `document` | the clinical area's operations for labs. A service has nobody signed in; with this area on alone, those writers stop with an error |
| `ehramendment` with its scan | that table | nothing here: it is routed with the EHR's records ([MA-ROUTE-CHART](MA-ROUTE-CHART.md)) |
| Checks of Database Maintenance that repair documents (dates, categories, files kept as text) | `document` | nothing: `runImagesMaintenanceCheck`, also for the tool that makes files of texts ([MA-ROUTE-FORMS](MA-ROUTE-FORMS.md)) |
| Merging image categories | columns of `document`, `mount` | the setup lists' area does it with that save |
| Thumbnails | files | nothing: each computer makes them |
| Reads | none written | they move with [the reads](../specs/api-migration.md#7-reads). The list shows a document without a valid category in the first one, and writes nothing |

**What is left, not this round: the files of e-mail attachments** (`uploadEmailAttach`, `getEmailAttachFile`; not in this client). The program writes them into the folder of e-mail attachments:

- outgoing with e-mail routed: `B/Api/Email/ApiEmail.cs` (the API names the file, the program writes it); `EmailAttaches.CreateAttach`, also for files of incoming mail (`EmailMessages`);
- windows that put a PDF there first: FormBilling, FormClaimEdit (narrative), FormDepositEdit, FormEhrClinicalSummary, FormPayment, FormSheetFillEdit, FormStatementOptions, ControlTreat, `EmailAttachL`, `Statements`;
- the same folder holds the attachments of claims (FormImageSelectClaimAttach, `ClaimAttaches`, `ClaimsMedicalEob`, `ProcedureAttachmentsClaim`), which are not e-mail's: moving e-mail alone does not empty it.

## Windows that keep a document without Image Create

In the program each is allowed to whoever can open the window; "none" is said of the window itself, not of each way to it. Routed, the file and the record say where the document comes from (`Origin`, in the program
`DocumentOrigin`), and the API asks the permission of that work.

| Window | What is kept | Permission asked in the program | `Origin` | Asked by the API, one of |
|---|---|---|---|---|
| Chart, Save tooth chart to Images | picture | none (Chart module) | `ToothChart` | ChartModule |
| Treatment Plan module | archive, when it is printed, sent or signed | none (Treatment Plan module; Email Send for its e-mail button) | `TreatPlan` | TPModule |
| Sheet window | the sheet, a lab slip, a referral letter | Sheet Edit for a sheet that exists, none for a new one | `Sheet` | SheetEdit, a permission for the patient |
| Sheet window, a signed payment plan | archive | the payment plan's windows ask Pay Plan Edit | `PayPlan` | PayPlanEdit |
| eForm, Save to Images | the form | EForm Edit for a form that exists, none for a new one | `EForm` | EFormEdit, a permission for the patient |
| Service date report | PDF | none (Account module) | `ServiceDateView` | AccountModule |
| Claim attachments: snip, paste, image picker; Claim Attachment window; Attach Images of a claim | picture, file | none of their own | `ClaimAttachment` | ClaimView, ClaimSend, AccountModule, TPModule |
| Canadian claim response, when it is printed by itself | PDF | none; Claims Send asks Claim Send, the insurance verification list Insurance Verification | `ClaimResponse` | ClaimSend, ClaimView, FamilyModule, InsuranceVerification |
| Letter merge | the letter | none | `LetterMerge` | a permission for the patient |
| Perio chart, graphical perio chart | picture | none (Perio Edit is for the exams) | `PerioChart` | ChartModule |
| Laboratory result | PDF | none | `MedLab` | ChartModule |
| Task attachment | file | Task Edit for an attachment that exists, none for a new one | `TaskAttachment`, with `TaskNum` when the stored task has this patient | none |
| Images module, the **Forms** menu | a blank form | none (Images module) | `ImagesForm` | ImagingModule |
| Images module, a file **dropped into a mount** | picture | none (Images module) | `MountDrop` | ImagingModule |
| Images module, the file that a document's note names, fetched when the document is shown | file | none (Images module) | `NoteFile`, with the upload; it is a change of that document | ImagingModule |
| The folder that the TigerView bridge watches | picture | none (no window) | `TigerView` | none, while the program link is on |

Statements and receipts (Statement Options, Account, billing) are `createStatementDocument`'s already. Also without a window: a laboratory's message (HL7 service; [not routed](#not-routed)) and the maintenance tool that makes files of
texts (`runImagesMaintenanceCheck`). Everything else asks Image Create in the program and sends no `Origin`. A window that is added must do one or the other (D,
`EveryWindowThatKeepsADocument_SaysWhereItComesFrom_OrAsksImageCreate`).

## Mixed saves

| Save | Written directly | If the other part fails |
|---|---|---|
| Import, then Item Info; Cancel | nothing: two requests | cancelled: `deleteDocument` with `Reason: Cancelled` |
| A file of the folder that is watched, when the mount is full | nothing: `createDocument`, then `dropImageIntoMount` | it is a single image, which shows |
| Delete of an image that a statement shows | after it: the statement lets go of it (statements' own area; the API refuses it for a document that is still there) | as today |

## Parity

Each difference is a **BUG** the move fixes (section 9 of the [design](../specs/api-images-forms.md#9-bugs-found)), **OWNER**, a decision of the owner, **CLOSED (API)** (its number below), or **CLOSE (program)**.

| # | What | The program | Routed | Verdict |
|---|---|---|---|---|
| 1 | The API does not answer: images | (the database is there) | refused, with the image as it is stored | OWNER ("Unavailable until back", [2026-11-29](../decisions/owner-questions.md#the-programs-api-mode-2026-11-29)) |
| 2 | The same: X-rays, photos, videos | each failed save pauses the X-ray session | the session goes on, the images are filed by themselves | OWNER (2026-12-22, question 2) |
| 3 | An image or a mount that somebody changed or deleted meanwhile | the last save wins, except in Split, Group, Drop, Save as Single, Move; of a deleted one it says that it is saved, and logs it | refused, with a message | OWNER ("Refuse with a message", 2026-11-29) |
| 4 | Lines of the Audit Trail | words in the computer's language | English | OWNER (2026-12-23) |
| 5 | The layout of a mount | each key and each drag is stored at once; Cancel keeps it; no line in the Audit Trail | stored with Save, Cancel leaves the mount as it was, one line | BUG 46 |
| 6 | A drag of a slot whose two images change places, stopped half-way | two images in one slot | all or nothing | BUG (closed by one save) |
| 7 | An analysis whose program was closed while it waited | "still being processed" for good | may be sent again after 10 minutes | BUG 28 |
| 8 | Findings and their status | the status first, then each finding; a stop leaves some | one save | BUG (closed by one save) |
| 9 | An answer of the analysis for a request that was replaced | drawn all the same | dropped | BUG (closed by `RequestId`) |
| 10 | A brightness window saved unchanged | a line in the Audit Trail | none | no effect |
| 11 | A document whose description holds its own number (payment plan and treatment plan archives, patient forms, letters, a report kept in Images) | the file is named after it too | the file has a name of the API's | OWNER, as 13 |
| 12 | The description of a task's attachment, changed | no line | the line of an edit | no effect |
| 13 | File names | patient's name and number | `<Label>_<time>_<random>` by the API | OWNER (2026-11-29: the API gives the name) |
| 14 | A file with an ending of more than 20 characters | stored | refused before it is sent, with a text; the file stays where it is | no effect in practice |
| 15 | A photo in a slot with teeth the user chose for it, or a slot that turns its photos | no permission besides that of the session | the same: they go with the photo, in one save | none |
| 16 | A new mount while the API is away | (the database is there) | refused before anything is captured: Mount/Acquire says so before the sensor is used | OWNER ("Unavailable until back", as 1); [for the owner](#for-the-owner-at-the-switch-on) |
| 17 | Retake of an image that waits | (not possible) | refused until it is stored | none |
| 18 | The same exposure filed twice (journal copy after a lost answer) | found by its time or the device's number | found by its key as well | none |
| 19 | An unmounted image whose delete is refused | the program's error window | the reason, and it stays | BUG 71 |
| 20 | Item Info of an image in a hidden category | Save moved it to the first visible one | it stays | BUG 72 |
| 21 | A file with the ending .dcm or .dicom that has no "DICM" at its byte 128 | stored as it is, as a radiograph; many of them open, because the reader takes files that start with the data | the same for an import; `fileCapture` refuses it (422 `not_dicom`), but gives only files that the program or a device made | no effect |
| 22 | The log line of a trimmed video that plays to its end | names both times | "plays 0:05 to the end" | Decision of the move's lead (2026-12-27), on the list of intended differences that the owner sees before the release |
| 23 | An image that the TigerView bridge files | no line in the Audit Trail | the line of a new image | words only |
| 24 | An answer of the analysis with a finding that has no points | one without its list stopped the whole answer, an empty one kept the X-ray from being drawn | left out, by the program and by the API | BUG 74 |
| 25 | An X-ray that was deleted from the chart, filed again from the copies on the computer | filed | was refused, because its key was used | closed by the program: a person's filing gets the next key made from the old one |
| 26 | Hidden files in a patient's folder: the `~$` file of an open Word document, `desktop.ini` | left out | recorded as documents | CLOSED (API), 1 |
| 27 | Flip of an image at 90 or 270 degrees whose crop is off its centre | flipped | refused: the crop has to be removed first | CLOSED (API), 2 |
| 28 | An X-ray whose save was repeated after a lost answer, in a category for automatic analysis | sent | was not sent | closed by the program: it is sent then, once. Not yet a 16-bit one that `FileWaiting` finds in its slot: Send to Pearl sends it |
| 29 | A slot added to a layout, of a mount or of Setup, and left above it, where Add puts it | stored there, where nobody sees it whole | not stored: the message names the slot and asks to drag it into the mount | BUG 80 |
| 30 | The answer of the analysis for an image whose size the API cannot read from the file | drawn | was not stored | closed by the program: the size is given then, as with a turn |
| 31 | A redelivered image that nobody confirmed, reassigned to the patient that its old notes name | filed | was refused as a move to the same patient | closed by the program: it comes from no patient |
| 32 | An X-ray taken without a provider into a mount that has one | the mount loses it | the mount keeps it | no effect |
| 33 | The line of a flip, a turn, a crop, the size, Adjust and the teeth | names no document, so the Audit Trail of the image lacks it | names the document | BUG 77 |
| 34 | A mount that is deleted | its own drawings and scale stay in the database | they go with it | BUG 4 |
| 35 | The line of a new image that is pasted, copied with its mount or from a chart letter, a video, a 16-bit original or an unassigned capture | written before its description and its type are stored: "Photo Created", without a description, for a radiograph | says what is stored | BUG 78 |
| 36 | The line of a signed image whose Item Info was changed | has the description from before, beside a line with the new one | both have the new one | BUG 79 |
| 37 | `ExternalSource` of a new document | "None" | empty | CLOSED (API), 4 |
| 38 | Item Info of a pasted image, closed without Save, by a user without Image Delete | the copy is taken back | refused, the copy stays | CLOSED (API), 5 |
| 39 | `DateTPrevious` in the lines of an image dragged to a category, deleted, or changed or deleted while it is signed | when it was changed last | empty | CLOSED (API), 6 |
| 40 | The lines of the Audit Trail about an image that is deleted, of its changes and of the delete | their key becomes 0 | they keep the number of the document that is gone | CLOSED (API), 7 |
| 41 | An X-ray, a photo or an unassigned capture for a slot that another computer filled meanwhile | two images in one slot, of which the mount shows one | beside the mount, unmounted, with the description "Recovered: Slot ..." | BUG 99 |
| 42 | A file that an interface left in a document's note, when it is opened and in Database Maintenance | a new document, and the old one deleted | the same document gets its file | BUG 3 |
| 43 | An image whose file is gone, or that never had one, deleted | no line in the Audit Trail | the line of the delete | BUG 5 |
| 44 | `pearlrequest.DateTChecked`, when the analysis was asked last | never written, though its column is made for it | written with each answer | BUG 92 |
| 45 | A slot whose number is 0, which is the mark of a text, when the mount is saved | keeps it, so the program takes it for a text | gets its number in the order | BUG 93 |
| 46 | A mount that is pasted or moved to another patient: the order of the Audit Trail's lines about its images | in the order of the images, all lines of one after another | the same lines, in another order | Decision of the move's lead (2026-12-26), on the list of intended differences that the owner sees before the release |
| 47 | A text of a mount, changed after a double click by somebody without Image Edit for the mount's date | stored: only the way over Layout asked | refused, with the reason | OWNER (2026-12-27: "Yes, require it"): the program asks too, what Layout asks, before the window opens (bug 102) |
| 48 | A document kept by somebody without the Imaging module: the letter, the sheet or the chart of a window that lets them keep it | kept | was refused: `getDocumentStore`, which the program asks for the largest file, needs the Imaging module | closed by the program: refused that, the file is sent, and the server says whether it is too large (bug 103) |
| 49 | An X-ray, a photo or an unassigned capture of a patient who was merged into another meanwhile | an unassigned capture is refused, and staff reassign it; one that is just taken goes into the archived chart | filed in the chart that was kept, and staff read the name of that patient. In its place in the mount when the capture window or the photo window sends it; known: a kept one that is filed later goes in as a single image with its teeth, as the mount is another patient's by then, and nobody is asked why. Merges that lead in a circle, or a refusal without a patient: it waits for a person; one that a person reassigns is refused, and they choose again | decision of the move's lead, 2026-12-30 |

49 rows: 18 bugs of the program, 8 of the owner, 3 decisions of the move's lead, 9 without effect or none, 5 closed by the program, 6 closed by the API. Rows 33 to 48 were found by
the trial against the real service.

## To close by the API

**All of these are closed** (2026-12-29, the service's code read once more). The list stays for what each one asked and for the numbers in the table.

1. **`adoptPatientFiles`: leave out names that begin with `~$`, and `desktop.ini`.** The program leaves out files with the attribute Hidden, which is not seen from another system.
2. **`updateDocument` with `Flip`**: an image at 90 or 270 degrees is flipped as it is, also with a crop that is off its centre; only the three rotations ask for the crop to be removed.
3. ~~`saveImageAdjustments`, the trim of a video: the line names both times, also when the video plays to its end.~~ It stays as it is (2026-12-27): row 22.
4. **`createDocument`**: `ExternalSource` of a new row is "None", with which the program's class begins.
5. **`copyImages`**: who made the copy is recorded, so that its maker may take it back within the hour (`deleteDocument` with `Reason: Cancelled`) and fill in its details, as with an import.
6. **`updateDocument` with `Category`, `deleteDocument`, `deleteMount`, and each line of a signed image**: `DateTPrevious` is the document's `DateTStamp` from before.
7. **`deleteDocument`, `deleteMount`**: the lines of `ImageEdit` and `ImageDelete` that name the document get the key 0 (`Documents.ClearFkey`).

What each side did last:

- **The API, at `24fecf4`:** `fileCapture` takes a photo's own teeth and rotation, with a slot or beside it, so its second save is gone (`PhotoSaver` still makes one when the stored photo is not as planned, which needs Image Edit; when that
  is refused the photo stays and the user is told). `RotateRight` of an unsigned image that was recorded today needs Image Create alone, as in a capture session. A drop asks for each image by its own date. An empty mount needs
  Images Module alone. `updateMount` takes the `ETag` of `getMountWhole` or of the mount. A finding without points is not kept, the others are.
- **The program:** the file of a reassigned image says so (`Reassign`), so Image Edit is enough; the reason of a session that did not start is cut to 1,000 characters; a finding without points is not sent, and one that is stored draws
  nothing (bug 74).

Closed at `a773682`: a DICOM file without the mark "DICM" is kept as it is; the windows that keep a document without Image Create have an `Origin`; Item Info right after an import needs what the import needed, for a document that the
same user made within the hour.

Closed at `c5d167a`: a document's own number in its description (`FillDocNum`); any ending that a file's name can have on Windows; an image that is imported into a slot keeps its own rotation, and only one that a device takes gets
the slot's. Nothing of the program finds a file by a number in its name.

To confirm when they are served, no difference expected: how `logCaptureEvent` begins the text of each kind (the program sends the text without "Capture event: ", "Capture session summary: " and "Capture session summary
updated: "); `fileCapture` of a video (`ImgType` Document) and of an X-ray as `.tif`; `saveMount` with the texts of a mount numbered 0.

## For the owner at the switch-on

**While the API is away no new mount can be made.** "Unavailable until back" covers it, but it is the one that staff at the chair notice: Mount/Acquire with a layout says that the server cannot be reached, before the sensor is
used, so nobody is exposed for nothing. What they can do meanwhile:

- take the X-rays as **single images** (no layout, no mount selected): each waits on the computer and is filed by itself when the server is back; Group into Mount makes a mount of them then;
- go on in a **mount that is there already**: its empty slots take images, which wait in the same way.

They should stay signed in on that computer until the images are filed. Otherwise the images are unassigned captures, which somebody files by hand.

## Before the area is switched on

- **A practice that keeps its images in the database.** The API lists the area only for a practice whose files are in a store that it serves. Without that, a release that has the area switched on refuses every save of an
  image, a sheet's PDF, a letter or an EOB there, as while the API is away. So the switch waits until the API serves images in the database, which is being built. A file that is too large for its column is then refused,
  not cut: the bytes are stored as text, so an EOB can have 48 KB and another document 12 MB. A practice that scans EOBs of several pages keeps its images in a folder.
- The receipt by e-mail of a card payment (`XWebs.GenerateOutput`, `Statements.EmailStatementPatientPortal`) still draws and files its own PDF. No caller in the program gives it an e-mail address, so it does not run. Whoever gives
  it one uses `createStatementDocument`.
- `adoptPatientFiles` served: it reads the category before a file's name (`_<category number>_`) and treats hidden categories as `Documents.InsertMissing` does. Until then files that were put into a patient's folder do not show.
- With the forms' half, and with or after **setup lists** and **clinical** (labs). Every operation of `ImagesOperations` served, the list above closed; `DirectWriters.tsv`: the 8 tables become `routed`.
- **To try against the real service**; the tests' stand-in is not the service:
  1. A sensor, 18 X-rays, the API stopped after the third and started after the tenth; the program killed in between; a sign-off with some of them waiting.
  2. The same with the images' folder unplugged instead of the API.
  3. A camera session with photos and a video over 100 MB.
  4. Two computers on one mount: a slot filled by both, a swap against a delete, a layout against a capture.
  5. An image moved, turned and unmounted while its analysis runs.
  6. Each gesture by the program and by the API, the rows, the files and the security log compared.

## Tests

It came in two parts. **Part 1** (files and documents, drawings and adjustments: the first seven rows of the table above; parity rows 1, 3, 4 and 10 to 14; bug 70), with the area off and the client at `152b9bd`: the full
build with analyzers and 22 suites on 2026-12-24, 7,655 tests: 7,515 passed, 137 skipped (galleries, and tests of a device or a recorded build), 3 failed, none of them from this change: amounts of another window without the
format helpers, a test that compared the text of a window that had been changed, and a trial test that is not part of it. The first two were corrected afterwards.

| Suite | Total | Passed | Skipped | Suite | Total | Passed | Skipped |
|---|---|---|---|---|---|---|---|
| OpenPmsApiTests | 2,617 | 2,593 | 24 | VEDSTests | 83 | 83 | 0 |
| UnitTests | 1,725 | 1,722 | 3 | BPRINTTests | 71 | 71 | 0 |
| ImagingCaptureTests | 1,041 | 1,032 | 9 | S3aM1Tests | 68 | 68 | 0 |
| UiRefreshTests | 599 | 506 | 93 | LibWebTests | 65 | 65 | 0 |
| ImagingTests | 271 | 270, 1 failed | 0 | VDXC2Tests | 63 | 63 | 0 |
| BPROCTests | 245 | 244, 1 failed | 0 | M2SHEETSTests | 53 | 53 | 0 |
| ProjectFileTests | 172 | 171 | 1 | CLAIMDCMTests | 42 | 42 | 0 |
| MiddleTierMockTests | 152 | 152 | 0 | S0FTests | 36 | 36 | 0 |
| NoHqTests | 147 | 147 | 0 | BIMGTests | 28 | 28 | 0 |
| BINBTests | 107 | 100 | 7 | M2IMGTests | 25 | 25 | 0 |
| VPEARL1Tests | 24 | 24 | 0 | FormatParityTests | 21 | 20, 1 failed | 0 |

**Part 2** (mounts, moves, copies, findings, captures; bugs 71 and 72), with the area off and the client at `c5d167a`: the full build with analyzers and 29 suites on 2026-12-24, 8,889 tests: 8,744 passed, 141 skipped (as above),
4 failed, all four in tests and not in the program: one sent an empty file, three looked for source text that this part changes. They were corrected, and pass since.

| Suite | Total | Passed | Skipped | Suite | Total | Passed | Skipped |
|---|---|---|---|---|---|---|---|
| OpenPmsApiTests | 2,666 | 2,641, 1 failed | 24 | S3aM1Tests | 68 | 68 | 0 |
| UnitTests | 1,725 | 1,722 | 3 | LibWebTests | 65 | 65 | 0 |
| ImagingCaptureTests | 1,060 | 1,051 | 9 | VDXC2Tests | 63 | 63 | 0 |
| ImagingDeviceManagerTests | 637 | 636 | 1 | VPEARL2Tests | 55 | 55 | 0 |
| UiRefreshTests | 599 | 506 | 93 | M2SHEETSTests | 53 | 53 | 0 |
| EhrTests | 330 | 328 | 2 | ChartLetterTests | 45 | 45 | 0 |
| ImagingTests | 280 | 277, 3 failed | 0 | CLAIMDCMTests | 42 | 42 | 0 |
| BPROCTests | 247 | 247 | 0 | BDBMTests | 41 | 41 | 0 |
| ProjectFileTests | 172 | 171 | 1 | S0FTests | 36 | 36 | 0 |
| MiddleTierMockTests | 152 | 152 | 0 | SheetTests | 31 | 31 | 0 |
| NoHqTests | 147 | 147 | 0 | BIMGTests | 28 | 28 | 0 |
| BINBTests | 107 | 100 | 7 | M2IMGTests | 25 | 25 | 0 |
| VEDSTests | 83 | 83 | 0 | VPEARL1Tests | 24 | 24 | 0 |
| BPRINTTests | 71 | 71 | 0 | FormatParityTests | 21 | 21 | 0 |
| StatementTests | 16 | 15 | 1 | | | | |

The tests of bugs 71 and 72 fail on the windows as they were, each for its own reason: the refusal that nothing caught, and the image in the first visible category.

**Part 3** (bugs 73 and 74, `Origin` and `TaskNum`, the texts of refusals, the key of a new mount, a reassigned image with Image Edit alone, a photo in one save), with the area off, each time the full build with analyzers and the suites that
the change affects, on 2026-12-25:

| What | Client | Suites | Tests | Passed | Skipped | Failed |
|---|---|---|---|---|---|---|
| `Origin`, refusals, the mount's key | `a773682` | 10 | 4,110 | 4,070 | 40 | 0 |
| Reassigned images, bug 74, a photo in one save | `24fecf4` | 10 | 6,506 | 6,469 | 37 | 0 |

The second one: OpenPmsApiTests 2,757 (24 skipped), UnitTests 1,725 (3), ImagingCaptureTests 1,062 (9), ImagingTests 281, BPROCTests 262, ProjectFileTests 172 (1), NoHqTests 147, VPEARL2Tests 55, VPEARL1Tests 24, FormatParityTests 21. The
tests of bugs 73 and 74, of the reassigned image, of the long reason and of the photo that says what it lacks fail on the code as it was. Nothing was run against the real service.

**Part 4** (parity rows 25 and 28 to 31, bug 76: what reading the API's side found for the program to close), with the area off and the client at `07fadf5`, 2026-12-25 and 26: the full build with analyzers and 35 suites, 10,390 tests:
10,187 passed, 203 skipped (galleries, and tests of a device or a recorded build), none failed. It took two builds: the second one, on a newer `main`, ran 15 of the suites, among them the four that have the new tests; the other 20 are
from the first. The largest: OpenPmsApiTests 2,968 (24 skipped), UnitTests 1,725 (3), ImagingCaptureTests 1,064 (9), ImagingDeviceManagerTests 637 (1), UiRefreshTests 606 (100), ODOPTSTests 364 (6), EhrTests 330 (2), BCLAIMTests
323 (1), BPROCTests 320, ImagingTests 291, ProjectFileTests 174 (1), NoHqTests 147. Nothing was run against the real service.

Each new test was also run with the old behaviour put back, and failed there:

| Row | Test | With the old behaviour |
|---|---|---|
| 25 | `CapturesRouteTests.AnImageThatWasDeleted_IsFiledAgainByAPerson_Once` | refused: the image of this capture was deleted |
| 25 | `CapturesRouteTests.AnImageThatWasDeleted_DoesNotComeBackByItself` | the file of the refused filing stayed with the API |
| 25 | `WaitingCapturesTests.AnUnsavedPhotoThatAPersonFiles_SaysSo` | a photo and a video did not say that a person files them |
| 28 | `WaitingCapturesTests.AfterALostAnswer_ItIsFoundAndNotFiledAgain` | not sent for analysis |
| 29 | `MountsRouteTests.ASlotAboveTheMount_IsNamed_AndTheLayoutIsNotSent`, `SetupLists2Tests.MountDef_ASlotAboveTheLayout_IsNamed_AndNothingIsSent` | the layout was sent |
| 29 | `MountsRouteTests.ASlotThatIsDragged_StaysInTheMount` | a slot larger than the mount went outside |
| 30 | `AnalysisRouteTests.AnImageWhoseSizeTheApiCannotRead_GetsItsFindings` | refused: the size of the image is needed |
| 31 | `WaitingCapturesTests.AnUnconfirmedImage_GoesToThePatientItsNotesName` | it was sent as a move from that same patient |
| bug 76 | `StoredFileNameDbTests.AFileWhoseNameDiffersOnlyInCapitals_IsNotANewImage` | the file was recorded a second time |

**Part 5** (what the first run of the pictures against the real service found for the program to close: a file kept in a note, an image or mount that is gone, the dates of the sheets), with the area off, 2026-12-26. `DocumentsRouteTests` and
`MountsRouteTests`, 61 tests, pass; with the old behaviour put back the 11 new ones fail and the other 50 pass:

| What | Tests | With the old behaviour |
|---|---|---|
| a file kept in a note | D `AFileInTheNote_IsMadeByTheApi_AndOneWithAnAddressIsSent` | nothing was sent: the request had no body |
| deleted on another computer | D `AnImageThatIsGone_IsSaidInTheProgramsWords`, `AWindowOfAnImageThatIsGone_SaysSo_AndCloses`, `AGestureOnAnImageThatIsGone_FillsTheListAgain`; M `AGesture_SaysWhetherTheImageOrTheMountIsGone`, `AMountThatIsGone_IsSaidByItsWindows_AndDeletedWithoutAnError`, `GroupSplitAndSoOn_KeepTheirSentence`, `ACopyOfWhatIsGone_SaysWhatItWas` | "Not found", the window stayed open, the list was not filled |
| on a sheet | D `AnImageOnASheet_IsRefusedWithTheDatesOfTheSheets`; M `AMountOnASheet_IsRefusedWithTheDates_OfItsImagesFirst`, `AMoveThatIsRefused_NamesWhatTheImageIsAttachedTo` | "A sheet shows this document", without a date |

**Part 6** (what the API's trial found wrong in the program's way through the API, 2026-12-26; bugs 86 to 91 and 100 of [the design](../specs/api-images-forms.md)): each new test failed with the old behaviour put back.

| Bug | Test | With the old behaviour |
|---|---|---|
| 86 | `MountsRouteTests.ASlotAddedToALayout_IsTheLastSlot`, `SetupLists2Tests.MountDef_NewPhotoMount_SlotsInTheirOrder_EveryPictureSlotAPhoto` | the new slot had no text at all, which the windows take for a text item |
| 86 | `MountsRouteTests.ASlotAddedToALayout_IsOneSlot_AlsoAfterItsOwnWindow` | the slot was there twice after its own window |
| 87 | `WaitingCapturesTests.Reassign_And_Discard_AreLoggedByTheApi` | the line did not name the patient of the capture |
| 88 | `SheetsRouteTests.AnOldSheetWithoutFields_IsSaved` | refused: Fields takes a list of 1 to 5000 |
| 89 | `SheetsRouteTests.AnOldSheetWithAClinicBelowZero_IsSaved` | not sent: a key is never negative |
| 90 | `EFormsRouteTests.DeletedElsewhere_IsSaidInTheProgramsWords_AndNothingIsSent`, `SheetsRouteTests.OneThatIsGone_IsSaidInTheProgramsWords_AndNothingIsSent`, `LayoutsRouteTests.ALayoutDeletedElsewhere_IsSaidInTheProgramsWords_AndNothingIsSent`, `LettersAndEobsRouteTests.AGroupOrAScreeningDeletedElsewhere_IsSaidInTheProgramsWords_AndNothingIsSent` | "Not found" |
| 91 | `BPROCTests/ClinicalBugsDbTests.ScreeningGroup_ItsPatients_AreInTheOrderTheyWereAdded` | the new patient stood first |
| 100 | `LettersAndEobsRouteTests.AGroupsFields_ThatAnotherComputerChanged_Stay`, `BPROCTests/ClinicalBugsDbTests.ScreeningGroup_WhatAnotherComputerChanged_Stays`, `_ACountyAndASchoolThatAreGone_Stay`, `_DeletedOnAnotherComputer_IsSaid_AndNothingIsSaved` | the other computer's description was written over, the county and the school emptied, and the window closed as if it was saved |

**Part 7** (bugs 102 and 103, rows 47 and 48), with the area off, 2026-12-27: `BPROCTests/MountFindingsMoveDbTests` and `DocumentsRouteTests`. With the old behaviour put back the new tests fail:

| Test | With the old behaviour |
|---|---|
| `ATextOfAMount_IsOpenedOnlyByWhoeverMayEditTheMount` | the text's window opened without a question |
| `WithoutTheImagingModule_TheFileIsSentAllTheSame` (a referral letter or a sheet, a treatment plan's archive, a perio chart, a task's attachment) | refused, nothing was sent |
| `AFileThatTheServerFindsTooLarge_IsRefusedInTheSameWords` | the question was refused; asked by somebody who may, the server's refusal was "The file is too large", without the most |

`ALargestFileThatCannotBeRead_ForAnotherReason_StopsTheSave` passes on both: any other failure of the question stops the save, as before.
