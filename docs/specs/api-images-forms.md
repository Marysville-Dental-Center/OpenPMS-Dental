# Images, sheets and forms onto the OpenPMS API (API-MIGRATE, track M-H)

**On since version 1.0.** Where this note says "switched off", "off in this build" or "in this build", it describes the program before that version.

Status: in version 1.0. As of 2026-12-24: sheets, eForms, their layouts, chart letters, EOBs, screenings and the maintenance checks are routed ([7.1](#71-as-built-the-forms-half-switched-off-ma-route-forms-2026-12-24);
[port note](../port-notes/MA-ROUTE-FORMS.md)); documents, mounts and captures too ([7.2](#72-as-built-documents-mounts-and-captures-switched-off-ma-route-images-2026-12-24);
[port note](../port-notes/MA-ROUTE-IMAGES.md)). Section 9 lists the bugs found, section 10 the owner's questions and answers.

Read against the program at `617fed054`, the specification at `8e375d1` and the service at `653ad02`. Paths: `B/` is `OpenPmsDentalBusiness/`, `DI/` is `B/Data Interface/`, `IS`
is `B/Imaging/ImageStore.cs`, `F/` is `OpenPmsDental/Forms/`, `MM/` is `OpenPmsDental/Main Modules/`, `CID` is `OpenPmsDental/User Controls/ControlImageDisplay.cs`, `CI` is
`MM/ControlImages.cs`, `Frm/` is `WpfControlsOD/Frms/`, `IC/` is `ImagingCapture/`. A bare number in brackets is a line of the file just named.

## 1. Summary

1. 19 tables: 17 to move, 1 dead (`eformimportrule`), 1 of another area (`documentmisc`, the program's own releases). `documentadjust` was left to this track by the setup lists.
2. The rule for a file and its row exists (owner, 2026-11-29) and is served: the API gives the name, **the client writes the file, then the API checks it and writes the row**.
   This design keeps it for every document, and adds what is missing: a retry that is safe, the program's log line, and what happens to a file whose row never came (4.1).
3. Hard: (a) a capture is one to three rows, one or two files and a mount position, and must survive the API being away (4.2); (b) images, mounts and drawings are written from
   about 250 call sites, many of them "import, then update" (3.2); (c) the signed sheet and eForm: their protection is only in the window (3.9, 3.11).
4. The served `updateDocument` and `createDocument` write no `ImageEdit` and no `ImageCreate` line: with them as they are, the Audit Trail of an image would stop (5.2).
5. The specification's plain writes for `sheetfields` and `eformfields` would let any caller change a signed form's answer. They must not be served: a sheet and an eForm are each
   saved whole.
6. Moving images to another patient moves the row and the file, in the program since bug 1 (it copied them, deleted the originals, and lost teeth, type, provider, note, signature, drawings).
7. Nothing in this area sends a refresh signal except the kiosk (`Kiosk`) and the layouts (`Sheets`). Events are a gain, not a replacement.
8. Order: (a) documents with their log lines, drawings, adjustments; (b) mounts; (c) capture and its waiting folder; (d) sheets, then eForms; (e) layouts; (f) chart letters,
   EOBs, tools.

## 2. Tables

| Table | Verdict | Notes |
|---|---|---|
| `document` | kept | a row and a file; chart letters are rows of it (`ChartLetterStatus`>0, `DocCategory` 0) |
| `documentpair` | kept | a 16-bit original and its display image; both columns unique; written with its own connection (`DI/DocumentPairs.cs`) |
| `documentadjust` | kept | from [api-setup-lists-2.md](api-setup-lists-2.md): display filters of an image, trim of a video; `DocNum` unique |
| `imagedraw` | kept | on a `DocNum` **or** a `MountNum`; an AI vendor's drawing in a mount has both |
| `mount`, `mountitem`, `mountitemguide` | kept | made from the layout; `mountitemguide` has one row per slot at most |
| `pearlrequest` | kept | polling state of one imaging-analysis program link. Excluded from the specification as internal: it needs one operation, or it has two writers (5.4) |
| `eobattach` | kept here | the file follows this area's rule; the claims area already deletes rows of it with a pre-authorization (`crates/core/src/claims/edit.rs:671`) |
| `sheet`, `sheetfield` | kept | parameters are rows of `sheetfield` (`FieldType` Parameter) |
| `eform`, `eformfield` | kept | the service writes both for the website and the tablet (`crates/core/src/eforms.rs:258`) |
| `sheetdef`, `sheetfielddef` | kept | cached; `InvalidType.Sheets` |
| `eformdef`, `eformfielddef` | kept | cached; same signal; translations are `languagepat` rows (M-A) by `EFormFieldDefNum` |
| `eformimportrule` | **dead** | its window `Frm/FrmEFormImportRules.xaml.cs` is opened only from a comment (`F/FormPatientForms.cs:335-343`), and no import reads the rules: the only other users are the cache (`B/Cache/Cache.cs:349, 697, 1153`) and the two windows. No API. The specification has five operations for it: remove them |
| `documentmisc` | **other area** | only the program's release files (`DocMiscType` 100 to 103, `DI/DocumentMiscs.cs:82, 131`) and adoption (156): [fork-rows.md](fork-rows.md) moves them to their own table and stops writing this one. Excluded from the specification. Stays direct until then |

`mountdef`, `mountitemdef`, `mountitemdefguide`, `imagingdevice`, `imagingdevicesetting`, `imageadjustpreset` are in the setup lists. `ehramendment` (its file is stored by `IS`
942-1011) and `medlab*` are M-G's; `terminalactive` M-K's; `patient.ImageFolder` has two writers, both named in 7.5.

### 2.1 Dead writers of kept tables (no caller: remove, do not move)

`Documents.CreateAndSavePaymentPlanPDF` (`DI/Documents.cs:1090`), `CreateAndSaveTreatmentPlanPDF` (1170), `CreateAndSaveTreatmentPlanPdfForApi` (1323), `ResetTimeStamps` (934),
`ClearFkey` (1048, 1058), `GetMultDocuments` (895); `IS.ImportImageToMount` (790), `ImportImage` (1015); `Sheets.GetTransferSheets` (87), `GetUnmatchedWebFormSheets` (735),
`CreateExamSheet` (958), `CreatePdfForXamarin` (944); `SheetFields.SetDrawings` (117); `SheetDefs.Update` (177); `SheetFieldDefs.Insert`, `Update` (240, 249: tests only);
`EForms.SaveNewEForms` (76); `EFormFieldDefs.Sync` (141: tests only); `DocumentMiscs.Insert`, `GetByType`, `DeleteMany`; `PearlApiClientMock` and the `Simulate` methods of
`Pearl.cs` (debug builds). `F/FormPerio.cs:1361-1384` is in a comment.

**Central Manager's patient transfer** (`CentralManager/FormCentralPatientTransfer.cs:187-199`) opens the database of **another practice's or site's** installation and inserts
sheets with `PatNum` 0 there (`Sheets.SaveNewSheetList`). No window reads them any more (bug 27, question 4). It can never go through one practice's API as it is. It has left the source with the Central Manager (2027-01-01, [central-manager-removal.md](central-manager-removal.md)).

## 3. Writers

### 3.1 `document`: how a file and its row are written today

Where the file is, by preference `AtoZfolderUsed`:

| Store | File | Row |
|---|---|---|
| `LocalAtoZ` (1) | `<DocPath>\<first letter of ImageFolder, upper case>\<ImageFolder>\<FileName>`; thumbnails in `Thumbnails\` below it; EOBs in `<DocPath>\EOBs` | `RawBase64` empty |
| `InDatabase` (0) | none | the bytes in `RawBase64` |
| `DropboxAtoZ` (2), `SftpAtoZ` (3) | the same path in the cloud store, with `/` | as with folders |

`patient.ImageFolder`, when empty, is made on first use: letters of last and first name + `PatNum` (`IS` 26-82).

| Path | Order of writes | What a failure, or a stop, between them leaves |
|---|---|---|
| `IS.Import` of a file (552), a bitmap (642), bytes (701); `ImportForm` (753) | row with only the extension, name put into the row (`<letters of LName+FName><DocNum><ext>`, `x` before it while another of the patient's documents has it), **then the file**, then (database store) the row again with the bytes, then the log line | a failed file: the row is deleted, the message shown. A stopped program or computer: a row without a file, shown as "Thumbnail not available" |
| The archive PDFs (3.2, group C; `IS.ImportArchive`) | as `Import`, the name after the description | as `Import` |
| Chart letter (`DI/ChartLetters.cs:296`) | row, file, row | a current letter without a file (bug 7) |
| `WpfControlsOD/Bridges/TigerView.cs:299-300` | file moved in, then the row, no log line | the file; Imaging adopts it later |
| Files put into the folder by anything else (`Documents.InsertMissing`, `DI/Documents.cs:545`, from `IS.AddMissingFilesToDatabase`, 180) | the file is there; each time Imaging opens for the patient (`CI` 3873-3879), a row for each file no row names | nothing |
| EOB (`IS` 827, 880; `DI/EobAttaches.cs:167`) | as `Import`: name `yyyyMMdd_HHmmss_<EobAttachNum><ext>` | as `Import` |
| Unassigned lab result PDF (`B/HL7/MessageParserMedLab.cs:905-986`) | file in `MedLabEmbeddedFiles`, then a row with `PatNum` 0 | see bug 26 |

**`InsertMissing`** skips hidden files, names ending in `thumbs.db`, and names beginning with a dot. A name `_<number>_rest` goes into image category `<number>` when it exists,
and the file is renamed without the prefix; else the first category. `.dcm`: Radiograph, heading printed, window computed from the image. `DateCreated` now, `Description` = file
name. Log `ImageEdit`: `Document Created: A file, <name>, placed into the patient's AtoZ images folder from outside of the program was detected and a record automatically
inserted into the first image category, <category>`. The statement's CSV reaches the chart this way (`DI/Statements.cs:1005`).

**A race that matters for the API:** a workstation that opens the patient's Images after a file is written and before its row exists **adopts the file**, and the same image is
there twice. Today's order (row first) avoids it. With the file first, the API must do the adopting itself (4.1).

What `Import` decides from the file, all on the client: a file without an extension that opens as a picture is `.jpg`, else `.txt`; `DateCreated` = the file's **last write time**
(bitmaps and bytes: now); JPEG Exif orientation 6, 3, 8 gives `DegreesRotated` 90, 180, 270; picture extensions are Photo, `.dcm` Radiograph with the window computed, all else
Document. JPEG quality 100 for radiographs, photos and attachments, else this computer's scan quality.

Log line of a new document (`IS.LogDocument`, 1604), `FKey` the document: `<ImgType> Created: <FileName> with description <first 50 characters> with category <category>` under
`ImageCreate` (the description part only when there is one; at this moment there is none).

### 3.2 `document`: who imports

Group A sets nothing more. Group B imports, then updates fields: **two saves that must become one**. Group C writes the empty row itself.

| Group | Caller | Category; what is set after | Permission checked |
|---|---|---|---|
| A | Import, one file; folder drop (`CI` 1241); forms menu (1749); scan (2810); multi-page scan (2915); video photo (1729); auto import folder (1629) | the one selected; then Item Info opens for all but drop, video photo and auto import, and Cancel there deletes it | `ImageCreate`; folder drop too since bug 11 |
| A | Chart, tooth chart picture (`MM/ControlChart.cs:954`); perio chart (`F/FormPerio.cs:1353`, `F/FormPerioGraphical.cs:331`) | usage `T` | in their modules |
| A | texted picture (`MM/Crm/CrmTextPictureSave.cs:35`); dictated letter (`OpenPmsDental/Dictation/DocumentWindows.cs:293`, sets `Description`) | picked | `ImageCreate` |
| A | eForm Save Image (`Frm/FrmEFormFillEdit.xaml.cs:221`) | the form's `SaveImageCategory` | none |
| A | referral letter with a chart or grid (`F/FormSheetFillEdit.cs:2295`) | category named "Letters", else the first | the sheet's |
| B | into a mount: capture without a session (`CI` 4299), auto import (1629), paste, import (`CID` 2759, 2798, 3448, 6101) | `MountItemNum`, `ToothNumbers`; captures also `IsFlipped` (set, never cleared), `DegreesRotated` | `ImageCreate` |
| B | capture session (`IC/Save/RadiographImport.cs`), camera session (`IC/Photo/PhotoStore.cs:150`), video frame (`OpenPmsDental/User Controls/ControlVideoPlayer.cs:411`) | 4.2; frame: `Description`, teeth | `ImageCreate` |
| B | claim attachments kept (`F/FormClaimAttachment.cs:827-843`, `F/FormClaimAttachPasteDXC.cs:336`, `FormClaimAttachSnipDXC.cs:395`, `FormImagePickerDXC.cs:371`, `FormImageSelectClaimAttach.cs:443, 464`) | usage `C`, else the first; `Description` | the claim's window |
| B | Canadian claim response (`F/FormCCDPrint.cs:634`), lab result PDF (`F/FormMedLabEdit.cs:349`: `Description` "MedLab Result", date now), payment plan (`F/FormSheetFillEdit.cs:2598`: usage `A`, `PPArchive<DocNum>_<date>`), task attachment (`F/FormTaskAttachmentEdit.cs:120, 218`: preference `TaskAttachmentCategory`) | as said | their windows |
| B | copy and paste (`B/Imaging/ImageTransfer.cs`), note with a file (`CID` 4945), database maintenance (`DI/DatabaseMaintenances.Base64Documents.cs:119`) | 3.4 | |
| C | `F/FormSheetFillEdit.cs:2641` `SaveAsDocument` (`U` `PatientForm<DocNum>`, `B` `LabSlipArchive<DocNum>`), `MM/ControlTreat.cs:2461` (`R` `TPArchive<DocNum>`), `F/FormLetterMerges.cs:482` (the letter's folder), `OpenPmsDental/Forms Reports/FormRpServiceDateView.cs:124` (`S`) | once **per** category marked with the letter; a layout with its own `AutoCheckSaveImageDocCategory` uses only that. Name = description, `x` added at the end while the file exists | none |
| routed | statements and receipts (`MM/ControlAccount.cs:4542`, `DI/Statements.cs:600, 982`, `DI/Documents.cs:1272`, `F/FormStatementOptions.cs:696`) | the API's `createStatementDocument` since the statements area moved; the direct code stays for its tests | |

### 3.3 `document`: changes of a row

`Documents.Update(new, old)` writes changed columns; `Documents.Update(document)` (197) the **whole row** as the window read it, from `CI` 2140, 2143, 2225, 2231, 3007, `CID`
2956, 3022, `Frm/FrmDocSign.xaml.cs:111`, `B/Imaging/ImageHelper.cs:236-332` and others: it puts back what another computer changed. The API's per-field update ends that.

"Signed" is `Signature` not empty on a row that is no chart letter (`B/Imaging/ImageSignaturePermissions.cs:32`). `Edit` below = `ImageEdit` for the document's `DateCreated`, and
`SignedImageEdit` too when it is signed. `P` is `Document Edited: <FileName> with category <category>`, in a mount `Document Edited: <FileName> within mount <mount> with category
<category>`. A signed one also gets, under `SignedImageEdit`: `Signed image edited (<what>): <FileName> with description <50> with category <category>` ("S" with its words).

| Change (file:line) | How often it saves | Permission | Log `ImageEdit` |
|---|---|---|---|
| Item Info, Save (`Frm/FrmDocInfo.xaml.cs:276-335`) | Save | Edit | `Document Edited: <FileName> with description ... with category ...`, only when a column changed; S "Item Info" |
| Flip (`CID` 2586), Rotate left, right, 180 (3030, 3091, 3147) | each click | Edit | P + ` flipped horizontally`, ` rotated left 90 degrees`, ` rotated right 90 degrees`, ` rotated 180 degrees`; S the same words |
| Crop (`CID` 4587-4641) | after "Crop to Rectangle?" | Edit | P + ` was changed using the Crop button` |
| Size (`CID` 3204; `Frm/FrmDocumentSize.xaml.cs`, `FrmDocumentSizeMount.xaml.cs`) | each button of the window | Edit | P + ` was adjusted using the Size button` |
| Adjust: drag within a slot (`CID` 4439-4579) | mouse up | `ImageEdit` for the **mount's** date; `SignedImageEdit` | P + ` was moved using the Adjust button`. Moving to another slot without a crop, and a swap: **none** |
| Drag between slots (`CID` 5479) | mouse up | the same | **none** |
| Teeth (`CID` 2047-2085) | picker's OK | Edit | `Document Edited: <FileName> teeth changed from '<a>' to '<b>'`; the slot too: `Mount Edited: <mount>, slot <n> teeth changed from '<a>' to '<b>'` |
| Brightness and contrast slider (`B/Imaging/ImageEnhance.cs` `SaveWindow`) | when let go | Edit; without: the message, and the saved window again | Enhance's line, and S "enhanced" (bug 9) |
| Enhance (`B/Imaging/ImageEnhance.cs:53`) | about 300 ms after the last change (`_timerFilter`), and before the image changes; "All in mount": each image | Edit, again before the write; without: silently nothing | `Document Edited: <FileName> enhanced: window <a>-<b> to <c>-<d>, filters '<old>' to '<new>'`; S "enhanced" |
| Video trim (`ControlVideoPlayer.cs:341`) | each button | Edit | `Video trimmed: <FileName> plays <trim>` or `... trim cleared`, `FKey` the document |
| Dragged to a category (`CI` 1252) | drop | Edit | `Document moved: <FileName> with description ... from category <a> to category <b>`; S "moved to category <b>" |
| Sign (`Frm/FrmDocSign.xaml.cs:95`) | Save | `ImageSignatureCreate`; signed: `SignedImageEdit` | under that permission: `Signature added: `, `Signature changed: `, `Signature removed: `, `Note changed: ` + the document line; none when nothing changed |
| Old crop converted (`ImageHelper.ConvertCropIfNeeded`) | the first time an image from before version 21.4 is **drawn** | none | none |
| No valid category (`DI/Documents.cs:646-671`; mounts 696-712) | each time the image list is **read** | none | none |

Item Info's checks, in order: "Please fix data entry errors first."; "Please enter a date."; "Please enter a time."; "Please enter a valid time."; a date **later** than the
present one needs `ImageDelete` for the present date, or "Not allowed to future date this image from: ..." (else a locked image could be dated out of its lock and deleted); the
teeth's own message. Rotation with an off-centre crop: "Remove crop before attempting to change rotation." After each display change the file `Thumbnails\<FileName>` is deleted,
and made again when shown.

**The signature of an image:** key text = MD5 of (file bytes + the note's UTF-8 bytes), read as ASCII; without the file's bytes for signatures of old versions
(`IS.GetHashString`, 211; both are tried). The note box clears the signature when it is typed in. Changing the picture's display does not touch it.

### 3.4 Copies, moves, deletes

**Paste of an image or a mount of this program** (`ImageTransfer.CopyDocument`, `CopyMount`): imports the file again and copies every field but the signature, the filters, the
drawings (not after Copy without drawings) and the scale; a mount also its row, items and guides (bug 1). `ImageCreate`.

**Move to another patient** (`CI` `ToolBarMoveToPatient`, `ImageTransfer.Move`): `ImageDelete` for the date (mount: the mount's), `SignedImageEdit`; each pair partner the same; then
the refusals of bug 2; "Move selected item to this patient?", with the name of the one who gets it; the rows and files moved, in the same category, pairs together, as bug 1 says.

**Delete** (`CID` 393-475; `IS.DeleteDocuments`, 1311). Checks: Delete permission (`ImageDelete` for the date, `SignedImageEdit`); attached to a task: "This document is attached
to <task>. Detach document from this task before deleting the document."; to a lab order: "This image is attached to a lab order for this patient on <date>. Detach image from
this lab order before deleting the image."; the other image of a pair goes too, after the same checks ("The other image of this X-ray (<category>, <date>) may not be deleted by
you (Image Delete for its date), so neither image was deleted.", "... is attached to <task>. Detach it first; neither image was deleted.", "... is attached to a lab order. ...").
Then the question. Statements let go of it once it is deleted (`detachStatementDocument`, already the API's, which refuses it before). Per document: shown on a sheet (a patient image field with this `DocNum`, or a referral
letter's `DocNum`; not deleted sheets): "Cannot delete image, it is referenced by sheets with the following dates:" and each date; the file, "Could not delete file.  It may be in
use by another program, flagged as read-only, or you might not have sufficient permissions."; log `ImageDelete` `Document Deleted: ...` **only when a file was there in a folder
store**; the thumbnail; rows `document`, `documentadjust`, `documentpair`, `imagedraw`, `pearlrequest` by `DocNum`; `SignedImageEdit` `Signed image deleted: ...`. A stop leaves a
row without a file.

Other callers of `DeleteDocuments`: statements (routed or its own area), the unmounted bars (`OpenPmsDental/UI/ImagesModule/UnmountedBar.cs:210` and the WPF one, 170, then the
item), chart sheets (`MM/ControlChart.cs:8678`: the PDF of a referral letter deleted in the Chart, after the sheet), labs replaced (`DI/MedLabs.cs:238`), capture undo.

**Reattached labs** (`F/FormMedLabEdit.cs:431-527`): the only place that **moves** a file: copied to the new patient's folder, the old one deleted, row's `PatNum` and `FileName`
updated.

### 3.5 Mounts

| Writer | Rule, permission | Log |
|---|---|---|
| `Mounts.CreateMountFromDef` (`DI/Mounts.cs:66`) from Mount/Acquire (`CI` 4127), camera (`PhotoStore.cs:132`), Group into Mount | mount, items, guides, and an `imagedraw` of type ScaleValue when the layout has a scale. Category: the layout's `DefaultCat`, else the selected. `ImageCreate` | `ImageCreate` `Mount Created: <name> with category <category>` |
| Mount Info, Save (`Frm/FrmMountEdit.xaml.cs:102`) | category ("Please select a category."), date, provider, description, note, colours, flip and adjust flags; then **each document's** category (`UpdateDocCategoryForMountItems`). `ImageEdit` for the mount's date, `SignedImageEdit` with a signed image; a later date `ImageDelete` (bug 12) | `ImageEdit` `Mount Edited: <name> with category <category>`; S per signed image when the category changed |
| Layout (`Frm/FrmMountLayoutEdit.xaml.cs`) | writes **at once**: add, up, down, reorder (every item to 0, then one per click), each arrow key, each drag, delete of an item; opening it renumbers the items (476). Save writes only the mount's size. The AI drawings of the image in a slot that moves go along (bug 39) | none (bug 46) |
| Item (`Frm/FrmMountItemEdit.xaml.cs:80`) | "Rotate value invalid." (0, 90, 180, 270), "Please enter a font size."; delete: "Not allowed to delete a MountItem that has an attached image." (`DI/MountItems.cs:36`). The AI drawings follow a new place or size | none (bug 46) |
| Dragged to a category (`CI` 1286) | `ImageEdit` for the mount's date, `SignedImageEdit` when it holds a signed image | `ImageEdit` `Mount moved from <a> to <b>`; S per signed image |
| Unmount (`CI` 2987), Remount (2060, with the AI drawings moved to the slot's coordinates) | a copy of the item with `ItemOrder` -1 inserted, the document pointed to it. `ImageEdit` for the mount's date, `SignedImageEdit` when an image that moves is signed (owner, 2026-12-22; `B/Imaging/MountRegroup.cs` `Unmount`, `Remount`) | none |
| Retake in a capture session, camera retake (`PhotoStore.cs:166`) | the same, the unmounted item at the slot's place and size; `Description` `Retake: <slot>`. The same permissions, asked before the capture starts (owner, 2026-12-22); besides them `ImageCreate` for the X-ray session, `ImageDelete` in the camera session, as before | `ImageEdit`: the session's texts; `Camera session retake: ...` |
| Save as Single Image, Split, Group into Mount, Drop into a mount (`B/Imaging/MountRegroup.cs:330, 375, 449, 629`) | each image's Edit (Group: `ImageCreate` too). **Re-reads first** and refuses as a whole when `DateTStamp` or `MountItemNum` differ: "An image was changed on another computer. The list has been refreshed; nothing was changed." | texts in `MountRegroup.cs:360, 413, 494, 539, 667, 686` |
| Delete (`CID` 2356-2412) | "This mount is currently open on another workstation.  Please refresh the Imaging Module and try again." when it holds a document not on screen; not empty: Delete permission for the mount's date, partners, question; the documents, then the mount, guides, items, thumbnail | `ImageDelete` `Mount Deleted: <name> with category <category>` |
| Empty mount after a session (`MM/ControlImages.Acquire.cs:75`, `CI` 3300) | drawings, mount | `ImageCreate` `Mount Deleted: ..., the capture session saved no image` / `Mount removed again: <name>, the camera session ended without a photo` |

Every mount delete but the first of the last row and Split leaves the mount's `imagedraw` rows (bug 4).

### 3.6 `imagedraw`

Saved **as you work, one statement per stroke**: a pen stroke or polygon on mouse up (`CID` 4356); a line on its second click or at the end of a drag (3705, 4378), extended
(3702, 4375); a point dragged or removed (4394, 3781, 3774); text on OK of its window (`Frm/FrmImageDrawEdit.xaml.cs:117`: "Text is required.") and after a drag (4337); erase,
one per hit (5388-5420, never an AI drawing); colour, one per hit (4739-4776); scale (3893, 6034, 5975). On average a few per minute while drawing, never on mouse move.
**Permission** (owner, 2026-12-22; `CID` `IsAuthorizedToDraw`): `ImageEdit` for the image's date, `SignedImageEdit` on a signed image; on a mount the mount's date, and `SignedImageEdit` when one of its images is
signed. Checked when a tool is picked, at every mouse down with one, and before "Delete annotations"; without it the message, and the drawing toolbar opens with no tool (it also filters the AI
layers; Measure still shows lengths). The program's own writes, AI results and what a move of the image does to its drawings, need none. No log line, no signal. AI results are inserted one by one when they come (`B/Bridges/Pearl/Pearl.cs:394-508`) and deleted by vendor with
the request (`CI` 2009-2015, "Delete annotations for the currently selected document?").

### 3.7 `pearlrequest`

One row per image sent; the program's own thread sends, then polls every 2 s for a minute, then every 30 s up to 10 minutes (`Pearl.cs:164-232`). Insert `Uploading`
(`PearlApiClient.cs:74`), `Polling` with `DateTSent`, then `Received`, `NoResults`, `Error`, `ErrorProcessing`, `ErrorUploading`, `TimedOut`. When the program ends while polling,
the row stays `Polling` for good (bug 28).

### 3.8 `eobattach`

Scan, import, paste in the EOB window (`F/FormImages.cs:387, 477, 623, 734`): one owner exactly ("An EOB must belong to exactly one insurance payment or one preauthorization.").
Pre-authorization EOBs log `ImageCreate` / `ImageDelete` `Preauth EOB attached: <file>` / `Preauth EOB deleted: <file>`; a payment's log nothing when they are attached. **Deleting the EOB of a
payment that stays** needs `InsPayEdit` for the payment's `CheckDate` and logs `InsPayEdit` `Insurance payment #<n> EOB deleted: <file>` (owner, 2026-12-24); cancelling a new payment takes its EOBs along without
either. Else the window checks no permission;
its openers are Insurance Payment, Edit Claim and Enter Estimates. Delete: "Delete EOB?", file (a locked file is passed over silently), row. Deleting a pre-authorization deletes
its EOBs with `ImageDelete` for the oldest one's date (`DI/EobAttaches.cs:157`).

### 3.9 `sheet`, `sheetfield`: who writes, in groups

| Group | Writers | Rows |
|---|---|---|
| **Fill Sheet** (`F/FormSheetFillEdit.cs:2132` `TryToSaveData`) | OK, Save (exam sheet), Print, PDF, E-mail, Print/E-mail, To Kiosk, Restore; the kiosk (`F/FormTerminal.cs:222, 242`); automation, lab slips, prescriptions, routing and referral slips, consent, screening, dictated letters all open this window | the sheet and all its fields |
| **Sent to the kiosk** without opening (`F/FormPatientForms.cs:371-376`) | one `SaveNewSheet` + `SaveParameters` per chosen layout | whole new sheets |
| **Batch letters** (`Forms Reports/FormRpTreatmentFinder.cs:212`) after "Would you like to save the sheets for the selected patients?" | `SaveNewSheetList` | whole new sheets |
| **Kiosk queue** | Done and closing the kiosk (`FormTerminal.cs:251, 321`): `ShowInTerminal` 0 for all of the patient's sheets | column |
| **Delete** | Fill Sheet (2698), Chart's Delete (`MM/ControlChart.cs:8671`), a screening group (`DI/ScreenGroups.cs:60`): `IsDeleted` 1, `ShowInTerminal` 0; with patient and queue number, the later ones of the queue move up | column |
| **Lists kept by other areas** | image category merge: `sheetfield.FieldName` of patient images (`DI/Defs.cs:735`) | many |
| **Maintenance** | deposit slip sheets and blank web forms deleted for good; empty field colours to black (`DI/DatabaseMaintenances.cs:10212-10302`) | many |

Not writers: printing, statements, payment plans and treatment plans (their sheets are made in memory; only the PDF is kept), autofill (`SheetFiller`, before the save), and **web
forms**: the retrieval window is gone, so sheets with `IsWebForm` are only old rows. The website's and the tablet's forms are eForms, written by the service.

**The save, in order** (2132-2325): nothing when OK is disabled; "Please fix data entry errors first."; Topaz pads reachable; submitted date; the signatures read with the key the
sheet will have; new: `sheet`, then its **parameters as fields**, else the sheet's row; every field but signature boxes by comparison with the database (`SheetFields.Sync`, 240);
then the signature boxes. New referral letter with a chart or a grid: the fields but the signatures are not kept; its PDF is imported and `DocNum` set. Signal `Kiosk` when it is
queued. A copy to Images when the layout has it on and something changed (`B/SheetFramework/SheetAutoSaveImages.cs`). Log, by OK and To Kiosk only: `SheetEdit` `<Description>
from <date>`; PDF: `... pdf was created`; a box signed by another user: `Sheet #<n> (<Description>): signature box <field> signed by <user> after a change of user`; moved: `Sheet
#<n> moved to patient #<m>` and `... moved from ...` (by the save, bug 13).

**Checks:** `SheetEdit` for `DateTimeSheet` (a layout with `BypassGlobalLock` always passes the lock date); delete `SheetDelete`; required fields ("Signature required", "You must
enter a value for <field> before continuing.", "You must check the required checkbox.", "You must select a value for radio button group '<g>'. "); the state's two letters;
changed meanwhile (`DateTSheetEdited`): "There have been changes to this sheet since it was loaded.  If you continue those changes will be overwritten.  Continue anyway?". Print,
PDF, E-mail and To Kiosk ask that too (bug 20), but do not check the required fields. After a yes the sheet's own columns (note, name, date, patient, place in the kiosk's queue)
are sent only when this window changed them (bug 100).

**The key of a sheet's signature** (`B/UI/SigBox.cs:28`): the `FieldValue` of every field that is not empty and not a signature box, joined without separator, **in the order of
`SheetFieldNum`**, parameters included (first, as they are inserted first). AES key = MD5 of its UTF-8 bytes (all 16 bytes, not the ASCII form of treatment plans,
`B/UI/SignatureBox.cs:106`); cipher and the text of an electronic signature as [api-treatment-plans.md](api-treatment-plans.md) 3.6. Stored as `0` or `1` (Topaz) + the signature.
Checked with three line-end forms. So a field may never be deleted and inserted again: its number is part of the signature.

### 3.10 A signed sheet: what protects it, and every way around it

What protects it, all in the window: a signature box with more than one character disables the form's panel and shows Unlock (753-785); without `SheetEdit` the panel and OK are
off (746-752); after Unlock any changed answer clears the signatures (`ClearSigs`, 1566); the kiosk has no Unlock (bug 19); a changed value makes the signature show as invalid. An image shown on a sheet cannot be
deleted (3.4).

| Way around | Today | In the API |
|---|---|---|
| Unlock | no permission beyond `SheetEdit`, no log line; not in the kiosk (bug 19) | `SheetEdit`; the save says `ClearSignatures: true`, else 409 `signed` |
| A patient image's own window | saved with the sheet, signatures cleared (bug 17) | only in the save |
| Add Field | refused on a locked sheet (bug 18) | 409 `signed` |
| Description, date, note, submitted date, kiosk number, Reduce Font, Change Patient, Restore | allowed while locked: they are not in the key | allowed as today, each a field of the save; the signature stays |
| Print, PDF, E-mail | save again; `DateTSheetEdited` moves although nothing changed | a save without a change writes nothing |
| `Defs.MergeImageCatDefNums`, maintenance colours | change no `FieldValue` | the same |
| The shown image itself (crop, drawings, window, move to another patient) | the sheet then shows it changed; the key has only its number | as today; a move is refused while a sheet shows it |
| Delete by a screening group; Chart's Delete | no permission of its own / the Chart's rule | as today, with the log line |
| `createSheetField`, `updateSheetField`, `deleteSheetField` in the specification | "changing a field invalidates signatures" | **not served**: removed |

### 3.11 `eform`, `eformfield`

| Writer | Rule |
|---|---|
| Save, Save Image (`Frm/FrmEFormFillEdit.xaml.cs:292`) | `EFormEdit` for `DateTimeShown` unless new; hidden minor fields emptied; required fields ("<label> is a required field", "Medication List is a required field"); `EForms.Validate` (159-252: allergies and problems "None" contradictions, "The State field must be exactly two characters in length.", "Please fix the format on the entered phone number", "Patient's Social Security Number is invalid.", patient field and vital sign rules); dates. Nothing when unchanged. New: form, fields. **Always then: all fields deleted and inserted again** (400-405). Log `EFormEdit` `EForm: <Description> from <date>`. New forms then import their Auto Import fields (M-C, M-G; [api-patients.md](api-patients.md) 3.12) |
| Delete (102) | `EFormDelete` for the date (not for a form without patient); "Delete entire form?"; fields, form, **for good, signed or not**; log `EFormDelete` `eForm <Description> dated <date time> (eForm #<n>) deleted, submitted <...>` |
| Change Patient (148) | saved with the form, a change by itself, and logged then in both charts (bug 13) |
| The service | `startForm`, `saveForm`, `signForm`: a filled copy with its fields (`crates/core/src/eforms.rs`), its signatures and its PDF |
| `EFormPatFields.UpdateDbLinksForRename` (`B/EForms/EFormPatFields.cs:402`) | a patient field renamed: `DbLink` of layouts and of filled forms; signal `Sheets` |
| Category merge (`DI/Defs.cs:715, 719`) | `SaveImageCategory` |

**Key of an eForm's signature** (`DI/EForms.cs:374`): every `ValueString` but signature boxes, empty ones too (they add nothing), in `ItemOrder`; the rest as a sheet's. Row
numbers do not matter, so replacing rows is safe for the key.

**What protects a signed eForm:** opened read only behind a blocker (76-87); Unlock, no further permission, no log line; a changed field clears signatures **made before this
opening** (`CtrlEFormFill.xaml.cs:2879`): one signed in this session is sealed again over the changed answers at the save. **Around it:** description, date, submitted date, image
category, Change Patient and Delete work while locked; `updateEFormField` in the specification (**not served**: removed).

### 3.12 Layouts

**Sheet layouts** (`SheetDefs.InsertOrUpdate`, `DI/SheetDefs.cs:189`): the row, then every field by comparison with the database. From the designer (`F/FormSheetDefEdit.cs:406`),
Copy, Duplicate (`F/FormSheetDefs.cs:146, 160`), Import (`F/FormSheetTools.cs:115`), dashboards (`F/FormDashboardWidgetSetup.cs:288, 306`). `Setup`. `DateTCreated` = the
database's time, except a copy of one without (it keeps the empty date, which shifts text by 5 pixels in PDFs). `RevID` + 1 when fields were added or removed or a static text
changed. `ValidateInOK` (2803-2940) has nine refusals; they are the designer's and stay in the window. No log line but for delete.

**Delete** (211; log `Setup` `SheetDef <Description> was deleted.`), refused, first that applies: `referral.Slip` "SheetDef is already in use by referrals. Not allowed to delete.
<first last, ...>"; `automation.SheetDefNum` "SheetDef is in use by automation. Not allowed to delete."; `laboratory.Slip` "SheetDef is in use by laboratories. Not allowed to
delete." + names; the seven default preferences "SheetDef is in use as a default sheet. Not allowed to delete."; `clinicpref` of three of them "SheetDef is in use by clinics.
..." + abbreviations; `eclipboardsheetdef` "SheetDef is in use by eClipboard. ...". The designer first refuses the Chart's default: "This is the current Chart module default
layout.\r\nPlease select a new default in Sheet Def Defaults first." Then `grouppermission` rows (`DashboardWidget`, `FKey`), fields, `payplan` and `payplantemplate.SheetDefNum`
to 0, the row. Also `F/FormAutoNoteEdit.cs:144`: deleting an auto note deletes the layout fields that name it. And at sign-in: an old per-user dashboard layout is deleted and the
user's preference pointed at its first widget (`MM/FormOpenDental.cs:6513-6534`).

**eForm layouts** (`Frm/FrmEFormDefs.xaml.cs`, `FrmEFormDefEdit.xaml.cs`): `Setup` where the window opens. The designer **writes while you work**: Add form inserts the form and
its fields before the designer opens (312-316); each Add button, each paste and each child field inserts an empty `eformfielddef` to have a number for its translations; deletes
of a field added in this session at once, of older ones at Save (`ListEFormFieldDefNumsToDelete`). Save, in the parent window: the form, each field, then the marked ones with
their `languagepat` rows. "Description is required"; "Cannot have two page breaks back to back." Cancel of a new form deletes it. Import: one form per file
(`B/EForms/EFormDefImport.cs`), log `EFormEdit` `eForm <Description> imported from file <file>`. **On opening the window with no eForm in the database, all built-in forms are
inserted** (`EForms.InsertInternalToDb`, 448). Signal `Sheets` when the window closes. `RevID` of eForms never changes.

### 3.13 Chart letters (`DI/ChartLetters.cs`)

Rows of `document` that are never changed in place: every saved edit is a new row and file, the old one stays as `Superseded`.

| Writer | Permission (`B/.../ChartLetterL.cs`) | Checks | Log (`FKey` the document; all begin `Chart Letter: `, end `, <description, 50> (<FileName>)`) |
|---|---|---|---|
| `CreateLetter` (172) | `ProcComplCreate`, today | "The chart letter has no content."; "A chart letter cannot be dated in the future." | `ImageCreate` `Chart letter created` |
| `SaveNewVersion` (204), each save in the word processor | `ProcCompleteNote`, the letter's date | same bytes (MD5): nothing; "This chart letter was changed or deleted by another user. Your edits were not saved as a new version." | `ImageEdit` `Chart letter edited, new version image #<n> replaces image #<m>` |
| `UpdateProperties` (261): date, description, provider, note, signature | the same, for the old and the new date | nothing changed: nothing. The file must match its hash to be signed | `ImageEdit` `Chart letter properties changed`; `Chart letter signed` or `Chart letter signature removed` |
| `Delete` (242): flag only | the same | | `ImageDelete` `Chart letter deleted` |
| `RecoverOrphanedEdit` (332), `LogHashMismatch` (289) | both permissions | the edit goes in as a new version, or as a separate letter `... (recovered edit)` | their texts, 348, 377, 291 |

Signature key: the hash itself (32 characters); an older form is tried too (87).

### 3.14 Maintenance

`DocumentWithInvalidDate` (0001-01-01 to 0001-01-02), `DocumentWithNoCategory` (the first; not chart letters), `SheetDepositSlips`, `SheetFieldsWithEmptyItemColor`,
`SheetsWithNoSheetFields` (`DI/DatabaseMaintenances.cs:4236, 4267, 10212, 10250, 10283`), and Create Documents From Base64 Notes (`DatabaseMaintenances.Base64Documents.cs:92`).
They become `runImagesMaintenanceCheck`, as the claims' check.

## 4. Saves

### 4.1 A file and its row: the one rule

**Who writes the file:** the client, into the practice's store, as the owner decided (2026-11-29) and as the program does today. The API writes the
files it makes itself (statements, forms, archives, patients' uploads). It moves, renames and deletes files, because only it can do that together with the row. Why not send the
bytes through the API: a mount of full-size sensor images would pass twice over the network for nothing, and the image must reach the store also when the API cannot take it.

1. `allocateDocument` `{PatNum, Extension, Label, Count}`: the folder, and the name nobody has. Nothing recorded for anyone else to see.
2. The client writes `.<FileName>.part` in the folder (a name beginning with a dot is ignored by `InsertMissing`), then renames it to `<FileName>`.
3. `createDocument` with `Sha256`: the API reads the file, compares, writes the row **with every field at once** (no update after), then the log line and the event.

**The row is the only commit point.** What a stop leaves, and who mends it:

| Stop after | Left | Mended by |
|---|---|---|
| 1 | nothing | the name expires unused |
| 2 | a file without a row | the client's retry: the same name, the same `Sha256`. If it never comes: a job of the API's workflow, 24 hours after the allocation, records the file as `InsertMissing` does (first category, its log line), so **no image is thrown away** |
| 3, answer lost | file and row | the same request again: 200 with the document (today 409 `name_taken`: must change, 5.2) |

**Deleting** keeps the program's order, file before row, but all checks for all documents come first; a file that cannot be deleted is 409 `file_in_use` and nothing of that
document is written; a stop leaves a row whose file is gone, and the same call again finishes it. **Moving** to another patient (as the service's patient merge does,
`crates/api/src/patient_merge.rs:1191-1250`): copy under a free name, row (`PatNum`, `FileName`), delete the old file; a stop leaves an extra copy, never a missing image.

**Adopting files** moves into the API: `adoptPatientFiles`, called when Images opens for a patient, does `InsertMissing`'s work beside the store and **leaves out names it
allocated in the last 24 hours**. It answers the new documents; for a `.dcm` the program computes the window and sends it with `updateDocument` (`Reason: ImportWindow`, no log
line), because the API reads no pixels.

**Stores without folders.** In the database: the bytes go in `createDocument` (`FileBase64`, no allocation), so row and file cannot come apart. Cloud stores: question 1.

**Thumbnails** are files made from the image, no data: the program goes on writing them; the API deletes the stale one with each change, as it does.

**One rule per table, with what the service writes already:**

| Writer in the service | Table | File and row | Change needed |
|---|---|---|---|
| `createDocument` (`routes/core/documents.rs:266`) | `document` | client's file, then row | 5.2 |
| `deleteDocument`, `renameDocument`, `updateDocument` | the same, `documentadjust`, `imagedraw`, `pearlrequest`, `documentpair` | API | 5.2 |
| statements (`statements/documents.rs:96`) | `document` | row, file, name; row taken back | its log words are the program's already (`Document Created: ...`) |
| signed treatment plan (`routes/core/tp_archive.rs:32`) | `document` | row without a name, file, name | none; the program's `SaveTPAsDocument` becomes this one (M-E) |
| forms from the website and the tablet (`routes/forms/mod.rs:1791`), patients' photos and cards (`routes/patient/mod.rs:440`) | `document`, `eform`, `eformfield` | file, then row; file taken back | **no log line**: decide, they should write `ImageCreate` as the program does for a new document (their own audit record stays) |
| claim attachments (`routes/core/claims_create.rs:436`), e-mail attachments | none of ours | **read** the patient's file and keep a copy of their own | none: claims never write `document`; what the clearinghouse windows keep in Images goes through `createDocument` |
| patient merge | all | copy, row, delete | none |

After the switch the API is the only writer of `document` rows; there is one insert function, with the log line in it, and every row above calls it.

### 4.2 A captured X-ray

**Today.** (1) The TWAIN library writes a copy of every transferred image to `%ProgramData%\OpenPMS-Dental\Imaging\Capture\journal` **before** anyone else sees it (newest 200
kept, `ImagingDeviceManager/Journal/CaptureJournal.cs`), with a sidecar. (2) The session saves it at once (`IC/Save/RadiographImport.cs:85`): category valid ("Image category
missing; choose a category."); 8-bit: PNG; 16-bit: DICOM; with a display image, a **pair**. Writes for a single image: `Import` (row, name, file, log); a new unmounted item when
it is an extra; the document's date, provider, heading, window, type, description, `MountItemNum`, `IsFlipped`, `DegreesRotated`, `ToothNumbers`; the capture line in the log; the
mount's provider. A pair (233-371): the original in its own category with no mount item, the display image as above, the link, the line. Any failure undoes what was written. (3)
A failed save goes to `Capture\quarantine\<session>\` with the slot, teeth, category, provider and device in the sidecar; the session **pauses** with a red strip, and staff file
it later (Unassigned captures, Assign). The camera session does the same in `Imaging\Photos\unsaved` (`IC/Photo/PhotoQuarantine.cs`); photos of the plain Video window go
there too since bug 25, and X-rays of the plain TWAIN loop to `Capture\quarantine`.

**With the API as the writer.** One call per image, `fileCapture`, after the file or files are in the store:

| Field | Meaning |
|---|---|
| `CaptureKey` | a GUID made when the image arrives; kept as the idempotency key **for good** (`document.ExternalGUID` stays free; the API keeps it with the allocation) |
| `PatNum`, `MountNum`, `MountItemNum` | the target: a slot, or 0 with `Extra: true` (the API makes the unmounted item), or neither for a single image |
| `Images` | one, or two for a pair (`Role` Original or Display, `Rendering`, `Adjustments`): name, `Sha256`, category, window, and the shared `DateCreated`, `ProvNum`, `ImgType`, `PrintHeading`, `ToothNumbers`, `DegreesRotated`, `IsFlipped`, `Description` |
| `ImagingDeviceNum`, `CaptureId`, `LogText` | the capture's line, as the program words it today |

Checks before the first write: `ImageCreate`; the patient; the mount is this patient's ("The target mount belongs to another patient ..."), the item is this mount's; the
categories; each file there and matching; **the slot still empty**, else 409 `slot_taken` and the program files it as an extra. Order: original, display, pair, mount item, log,
mount's provider. A stop part-way: the same call finishes what is missing (it finds its rows by `CaptureKey`), so nothing is ever undone and nothing doubled.

(Built otherwise in three points, [7.2](#72-as-built-documents-mounts-and-captures-switched-off-ma-route-images-2026-12-24): an image that waits is an unassigned capture with a mark, not in a folder of its own; it is filed
by itself only while who took it is signed in, never with that user as `Actor`; and a mount is not made while the API is away.)

**When the API is away it waits on the computer that took it.** The quarantine's folder and sidecar are already the right home; what is added is one more state, **Waiting**, in
`Capture\waiting\<session>\`:

- every image is written there **first**, finished form (PNG or DICOM, with its `fileCapture` request as JSON), and removed only after the API's answer names the document. So a
  crash of the program, the computer or the network loses nothing, also in the seconds of a normal save;
- when the API does not answer (no connection, 502 to 504, time-out), or the store cannot be written, the slot shows the picture with "Waiting to be saved", the session **goes
  on** (question 2), and no staff task is made;
- a sender in the program tries again every 30 seconds while anything waits, and at start-up; it sends with the user who took the image as `Actor` when that user is no longer
  signed in (the client's certificate vouches, as for every call). It files into the slot, or as an extra described "Recovered: <slot>" when the slot was taken, as Assign does
  today;
- a mount made while the API is away gets its number later: the request carries `MountKey` (a GUID) and `MountDefNum`, and `createMountFromDef` with the same `MountKey` answers
  the same mount;
- a refusal with a reason (wrong category, patient deleted) moves it to the quarantine, where staff decide, as today. The quarantine keeps its meaning: a person must act;
- images waiting more than 15 minutes are named to staff: in Images for that patient ("2 X-rays are on computer <name>, waiting to be saved"), and in the line about unassigned
  captures that the capture windows show already. The computer's name is shown to staff only, not logged with the patient's name.

The same folder takes camera photos and videos (instead of `Photos\unsaved`), photos of the Video window, scans, and the plain TWAIN loop (`CI` 4293), whose failed saves
go to the quarantine today. Rights on the folder are those of the quarantine (Users modify, no Everyone). Files are patient images on a workstation: they are there only while
waiting; the journal's rotation stays as it is.

#### The settings of a device, and what a capture checks them with

A capture starts only with settings that somebody with Setup has checked, and takes more than 8 bits only after a test capture. Today the program finds that in the audit trail (`IC/Settings`: `CaptureSettingsLogEntry`,
`DeviceSettingsLogEntry`, `CaptureVerificationRecord`). Through the API it comes with the device's settings, as facts: `getImagingDeviceSettings` with `Checks` and this computer's name. The program compares, as today.

**One save in Capture settings is three steps, in this order:**

1. The settings that all computers share for the device: `saveImagingDeviceSettings`, only when they changed, are not in the database yet, or are not the ones last saved. When it fails, nothing is saved.
2. This computer's file, `capture.ini`, and read back. When it fails, the window says that the shared settings were saved and the file was not.
3. `saveCaptureChecks`, one call: the file's settings for this device, and for every other device of this computer whose settings were checked before the save and whose hash it changes (the keys of `[Session]` and `[Twain]`
   belong to all of them). When it fails, the settings count as not checked, and the window says to save them again.

The shared settings go first because a stop after step 1 leaves values in the file that are ignored; the other way round values could be lost. The checks go last, so that they never name a file that was not written: a stop
at any place can keep a capture from starting, and never lets one start with settings nobody checked.

- `ImagingCaptureTests/CaptureLogTextsTests` keeps the texts of a device's settings, of a computer's and of a test capture side by side with what the program reads from them; `BEFTests/PatientFormsListTests` does so
  for imported forms. A change of a text changes these examples.
- **A device that never moved to the database** has no `Stored` = `1` among its settings. It works with the computer's file alone, and needs no `DeviceSettingsSaved`. Any other device is opened only when the hash matches.
- **A test capture** is one `saveCaptureChecks` with `Test`, also when it did not come out well: the latest counts, on every computer with the same source, driver version, image settings and shared settings.
- **A kept image that is filed later** at more than 8 bits is checked in the same way at that time (`IC/Recovery/CaptureRecoveryFiler.cs`).

### 4.3 The other saves

| Save today | Its writes, in order | One operation |
|---|---|---|
| Import into a slot, paste, import several | `Import`, then an update for slot and teeth, per file | `createDocument` with `MountItemNum`, one call per file; 409 `slot_taken` |
| Scan or import, then Item Info | `Import`; Item Info's update; Cancel deletes the file and row again | `createDocument`, then `updateDocument`; Cancel `deleteDocument` with `Reason: Cancelled` (no permission `ImageDelete` needed for a document its own user made in the last hour, as today; its log line as today) |
| Item Info | the row | `updateDocument` `Reason: ItemInfo` |
| Display changes | the row, thumbnail, log | `updateDocument` `Reason` one of Flip, RotateLeft, RotateRight, Rotate180, Crop, Size, Adjust, Teeth, Category |
| Slider, Enhance, All in mount | `document` window, `documentadjust`, log, per image | `saveImageAdjustments` `{Items: [{DocNum, WindowingMin, WindowingMax, Adjust}]}` |
| Slot moved, swapped, unmounted, remounted | one or two documents, an item, the images' AI drawings | `placeMountImages` `{Items: [{DocNum, MountItemNum or Unmounted, ResetCrop, ToothNumbers}]}`: the whole outcome of the gesture, the moved AI drawings with it (section 9, bug 39) |
| Save as Single, Split, Group, Drop | `MountRegroup`'s, with drawings | `takeImageOutOfMount`, `splitMount`, `groupImagesIntoMount`, `dropImageIntoMount`. The program sends the moved AI drawings (it knows the pixel sizes), by the rule at the end of section 9; the API checks and writes |
| Mount Info with Layout | mount, items at once, each document's category | `saveMount` `{Mount, Items: [...] whole list}`; Cancel then really cancels |
| Delete a mount | each document, mount, guides, items | `deleteMount` `{WithImages: true}`: all checks for all images first |
| Move to another patient | copies, pair links, deletes | `moveImagesToPatient` `{DocNums or MountNum, PatNum}`: rows keep their numbers and everything on them; category and date stay |
| Paste a copy | `Import`, update; mount: row, items, guides, each document | `copyImages` `{DocNum or MountNum, PatNum, DocCategory, MountItemNum}`; the API copies the file; the signature is **not** copied, all else is |
| Sign | row, log | `signDocument` `{Note, Signature or Clear}`: the API reads the file and seals it |
| AI results | each drawing, the request | `saveImageAnalysis` `{DocNum, RequestId, Status, Drawings: whole list of this vendor}` |
| Fill Sheet | 3.9 | `saveSheet` (4.4) |
| Kiosk: several layouts sent | per sheet: row, blank fields, each field, parameters | `createSheets` `{Sheets: [...]}`, also for batch letters. The same layouts chosen again after no answer came: Patient Forms asks whether they are the same ones (`KioskSends`) |
| Fill eForm | form, fields twice, log, imports | `saveEForm` (4.5) |
| Sheet designer; eForm designer | 3.12 | `saveSheetDef`, `saveEFormDef` (4.6) |
| Chart letter saved | new row, file, row, old row, log | `createChartLetter`, `saveChartLetterVersion` (file written by the client as in 4.1) |
| EOB | row, file, row, log | `allocateEobFile`, `createEobAttach`; `deleteEobAttach` deletes the file too |

### 4.4 `saveSheet`

Request: `Sheet` (its own fields), `Fields` (**the whole list** in order, each with `SheetFieldNum` or none when new; parameters only for a new sheet, before the others),
`Signatures` (one per box: `Keep`, `Clear`, or a new one as in [api-treatment-plans.md](api-treatment-plans.md) 5: points, electronic, or a Topaz text), `SignedBy` for a box
signed after a change of user, `ClearSignatures`, `RequiredSkipped`, `Reason` (Save, Print, Pdf, Email, Kiosk, Restore, MovePatient). `Fields` missing or empty for a sheet that
has some: 422, nothing deleted.

Checks, all before the first write: `SheetEdit` for the **stored** date with the layout's bypass, for a new date too; If-Match; not deleted (`Restore` excepted); the patient;
required fields, in the program's words, unless `RequiredSkipped` (Print, PDF, E-mail may skip them, and the log says so); a stored signature exists and a `FieldValue` differs, a
field was added or removed, and `ClearSignatures` is not true: 409 `signed`, "This form is signed. Unlock it first; its signatures are then cleared."; a patient image field names
an image of this patient; a restricted box's signer has a provider.

Order: `sheet`; new fields inserted in the order sent, changed fields updated, left-out ones deleted (never the parameters); then the key from the stored rows, and the signature
boxes; signal `Kiosk` when it is or was queued; the log line; the event `sheet.updated`. **A stop leaves** a sheet whose signature does not match, so the boxes are emptied
**first** when any value changes; a stop then leaves an unsigned form, never a false signature. Nothing changed: nothing written. Answer: the sheet and its fields with their
numbers. A referral letter with a chart or grid: the PDF is filed first (4.1) and its `DocNum` sent; the fields are not. The copy to Images is made by the program and filed by
`createDocument`, from the kiosk too.

`deleteSheet` `{Reason}`: `SheetDelete` for the date; the queue closes up; a screening's `screen` row with it (M-G); log as today. `clearKioskSheets` `{PatNum}`.

### 4.5 `saveEForm`

`{EForm, Fields: whole list with ItemOrder, Signatures, ClearSignatures, PatNum, ImportAuto}`. Checks: `EFormEdit` for the stored date unless new; the program's validation
messages of 3.11 (the API has the form's definition and the forms part's rules already); the phone and SSN in their final form **before** the key is made; signed as for a sheet.
The fields are **updated in place by `ItemOrder`**, never deleted and inserted: a stop leaves a form with old and new answers and no signature, not one without answers. A changed
patient is a change (`MovedFrom`: its two log lines then). `DateTimeSig` the server's time for a new signature. Auto import stays a call of its own after it, by
`importPatientForm` (M-C), idempotent by the form. The two writers, this and the forms part's `saveForm`, share one function: a form started on the tablet and finished at the
desk is the same row. `deleteEForm` as 3.11.

### 4.6 Layouts, saved whole

`saveSheetDef` (`PUT /sheetdefs/{n}`, `POST` for new) `{SheetDef, Fields: [...] whole, all languages}`; `saveEFormDef` `{EFormDef, Fields: [...] whole, each with its
Translations}`. If-Match on the layout with its fields. `Setup`. A missing or empty `Fields` for a layout that has some is refused. New rows, changed rows, then deleted rows with
their translations. The API sets `RevID` (3.12's rule), `DateTCreated` and `ItemOrder`. **Deviation:** the eForm designer keeps new fields in memory with a temporary number; the
empty rows, and what a cancelled or stopped designer leaves, end. Signal `Sheets` with each save, not when the window closes. Copy, duplicate, import and "the built-in eForms on
first opening" are `saveSheetDef` / `createEFormDefs` with rows from the program's resources. Delete: `deleteSheetDef` with all of 3.12's checks and words; `deleteEFormDef`: no
in-use check today; the forms' due rules (`/forms/rules`) name a layout: 409 `in_use` with them, new.

### 4.7 Drawings and image settings: how to save as you work

A stroke is lost work when it is not saved, and a wait is felt when it is. So: the program draws at once, puts the save in a queue in memory for that image, and sends it in the
background, **one call at a time per image, in order**. `imagedraws` stay plain rows (create, update, delete), because each is one gesture; a line moved three times while a call
runs is sent once, with its last state. A temporary number stands for a drawing whose create has not been answered. Before the image, the patient or the window is left, the queue
is emptied, with a message if it cannot be ("The drawing could not be saved: ..."; Try Again, Discard). The slider sends when let go, Enhance 300 ms after the last change: both
as today, through `saveImageAdjustments`, last one wins for the same image. The ETag of a **document** covers its own columns; a slider save checks only that the image was not
signed, replaced or deleted meanwhile, not that nobody else moved the same slider (as today).

## 5. Operations needed

S served, N specified but not served, X missing. The program is right where the specification differs, unless a bug is named.

### 5.1 Permissions that do not fit

- `imagedraws` create, update, delete: `ImageEdit` in the specification; so does the program since the owner's answer to question 3 (3.6), with
  `SignedImageEdit` on a signed image and the mount's date on a mount; an AI vendor's by `saveImageAnalysis`, with `ImagingModule`.
- `mountitems` writes and `updateMount`: `ImageEdit` with the mount's date; the program does the same in Mount Info since bug 12.
- `eobattaches` (since 2026-12-24 decided for deleting a payment's: `InsPayEdit` with the date limit against the payment's date, and a log line; 3.8): `InsPayEdit`; the program's window checks nothing, and is also opened with `ClaimView` for a pre-authorization. Use `InsPayEdit` **or** `ClaimView` for a
  pre-authorization's, `InsPayEdit` or `InsPayCreate` for a payment's (`InsPayCreate`: not verified which each opener asks).
- `eformdefs`, `eformfielddefs`: `EFormEdit` or `Setup` in the specification; the program: `Setup` alone. Use `Setup`.
- `deleteDocument`: `saved_treatment_plan` (409) goes (parity, 2026-12-23): the program lets a user with `ImageDelete` delete the PDF of a saved plan, and is made for it: the plan
  keeps `treatplan.DocNum`, and Sign offers to make the document again (`ControlTreat.cs:2407`). A move to another patient stays refused, as in the program (bug 2).
- chart letters: `ProcComplCreate`, `ProcCompleteNote` with the letter's date; `updateDocument` must refuse them (409 `chart_letter`), as it changes them today with `ImageEdit`.

### 5.2 The served document operations

| # | The service | The program | Change |
|---|---|---|---|
| 1 | `createDocument` writes no security log | `<ImgType> Created: ...` under `ImageCreate` (group C too since bug 6) | write it, also in every other insert (4.1) |
| 2 | the same allocated name twice: 409 `name_taken` | - | same `Sha256` and patient: 200 with the document |
| 3 | `updateDocument` logs `ImageEdit` nothing, a signed image `Signed image edited (<columns> changed)` | 3.3's words | `Reason`, from which the API words both lines; without one (other callers): `Document Edited: <FileName> ...` |
| 4 | no rule for a later date | Item Info's `ImageDelete` rule | 403 `not_granted` with it |
| 5 | an image in a mount: category refused; `MountItemNum` "left to the program" | - | `placeMountImages`, `saveMount` |
| 6 | the stale thumbnail stays on an update | deleted | delete it |
| 7 | signature "kept as sent" | sealed with the file's bytes | not writable here: `signDocument`; while installed programs send it, still taken |
| 8 | windowing with `ImageEdit` | the slider too since bug 9 | none |
| 9 | `createDocument` takes `MountItemNum` unchecked: a slot already filled, or of another patient's mount | an empty slot only | 409 `slot_taken`; the mount is this patient's |
| 10 | delete: checks each, then writes each | sheet check inside the loop (bug 5) | the service is right |
| 11 | delete: the log line only when a file existed | the same (bug 5) | always |
| 12 | a new name is `<Label>_<time>_<random>` | `<LName><FName><DocNum>` | keep the API's: the log lines store the file name, and records like the Audit Trail never store a patient's name (owner, 2026-12-20). Existing files keep their names |
| 13 | store must be a folder: 409 `store_not_folder` | three more kinds | database: `FileBase64`; cloud: question 1 |
| 14 | `ExternalSource`, `OcrResponseData`, `ImageCaptureType` not written | nothing in the program writes them either | none |

### 5.3 Specified

| Operation | State | Notes |
|---|---|---|
| `listDocuments`, `getDocument`, `getDocumentStore`, `getDocumentLocation`, `renameDocument`, `listEFormDefs`, `getEFormDef` | S | |
| `allocateDocument` | S, short | `Count`; the 24-hour job |
| `createDocument`, `updateDocument`, `deleteDocument` | S, wrong | 5.2 |
| `importDocument`, `getDocumentImport`, `listDocumentImports`, `completeDocumentImport`, `releaseDocumentImport`, `discardDocumentImport` | N | for imaging programs outside; no writer in the program |
| `list`/`getMount`, `list`/`getMountItem`, `list`/`getMountItemGuide`, `list`/`getImageDraw`, `list`/`getDocumentAdjust` | N | reads |
| `createMountFromDef` | N, short | guides, the scale drawing, `MountKey`, log |
| `createMount`, `createMountItem`, `updateMountItem`, `deleteMountItem` | N | not needed by the program: `saveMount` |
| `updateMount` | N | becomes `saveMount` |
| `deleteMount` | N, wrong | "the documents in it stay": the program deletes them after a question, and refuses otherwise. `WithImages`; else 409 `mount_has_images`; drawings too |
| `createImageDraw`, `updateImageDraw`, `deleteImageDraw` | N | plain; the four vendor columns stay out; an AI finding can be updated (points, colour, place), not added or deleted (bugs 81 to 83) |
| `createDocumentAdjust`, `updateDocumentAdjust`, `deleteDocumentAdjust` | N | not needed: `saveImageAdjustments` (neutral settings delete the row) |
| `list`/`getEobAttach`, `createEobAttach`, `deleteEobAttach` | N, short | 4.3; "the client removes the file": the API must |
| `list`/`getSheet`, `list`/`getSheetField`, `list`/`getEForm`, `list`/`getEFormField` | N | reads |
| `createSheet`, `updateSheet` | N | become `saveSheet` |
| `deleteSheet` | N, short | queue, reason, log |
| `createSheetFromDef` | N | fills on the server: for other clients. The program fills itself (`SheetFiller`) until reads move |
| `createSheetField`, `updateSheetField`, `deleteSheetField`, `createEFormField`, `updateEFormField`, `deleteEFormField` | N | **remove**: 3.10, 3.11 |
| `createEForm`, `updateEForm` | N | become `saveEForm` |
| `deleteEForm` | N | log text |
| `list`/`getSheetDef`, `list`/`getSheetFieldDef`, `list`/`getEFormFieldDef` | N | reads, cached |
| `createSheetDef`, `updateSheetDef`, `createEFormDef`, `updateEFormDef` | N, short | with `Fields` whole |
| `deleteSheetDef`, `deleteEFormDef` | N, short | 3.12's texts; `grouppermission`, `payplan`, `payplantemplate` |
| `createSheetFieldDef`, `updateSheetFieldDef`, `deleteSheetFieldDef`, and the three of `eformfielddefs` | N | not needed; `deleteAutoNote` (M-A) deletes fields through this area's function |
| the five of `eformimportrules` | N | remove (dead) |

Specified for the area: 88. Served: 11 (3 wrong, 1 short). Not served: 77, of which 11 to remove and 13 not needed by the program.

### 5.4 Missing (31)

| Operation | Request; checks beyond the common ones |
|---|---|
| `fileCapture` | 4.2 |
| `adoptPatientFiles` | `{PatNum}`; answers the new documents. `ImagingModule` |
| `saveImageAdjustments` | 4.3; Edit per image; answers those refused, the others saved, as today |
| `signDocument` | `ImageSignatureCreate` or `SignedImageEdit`; `Signature` as the treatment plan's; 409 `file_missing` |
| `moveImagesToPatient` | `ImageDelete` for each date, `SignedImageEdit`; 409 as a delete's (task, lab order, sheet, statement, saved plan); pairs together |
| `copyImages` | `ImageCreate` |
| `saveMount`, `placeMountImages`, `takeImageOutOfMount`, `splitMount`, `groupImagesIntoMount`, `dropImageIntoMount`, `retakeMountImage` | 3.5, 4.3; If-Match of the mount and of each image (`Items[n].ETag`): 412 with the program's "An image was changed on another computer. ..." |
| `saveImageAnalysis` | the vendor's request and its whole list of drawings; `ImagingModule`; no event per drawing, one for the image |
| `convertDocumentNote` | a document whose note holds a file (`_rawBase64_:`, `_download_:`): the client supplies the file; the row stays and gets it (today a new row and the old one deleted) |
| `allocateEobFile` | a name in `EOBs` |
| `saveSheet`, `createSheets`, `clearKioskSheets` | 4.4 |
| `saveEForm` | 4.5 |
| `createEFormDefs` | several with their fields (built-in ones, import); unique description with " (2)" |
| `createChartLetter`, `saveChartLetterVersion`, `updateChartLetter`, `deleteChartLetter`, `recoverChartLetterEdit`, `logChartLetterMismatch` | 3.13; the hash is computed by the API from the file; the older version and the newer change under one lock |
| `assignLabDocuments` | with M-G's `medlab` reassignment |
| `reassignImageCategory` | called by M-A's merge: the seven tables here; answers counts |
| `runImagesMaintenanceCheck` | 3.14 |
| `convertUserDashboard` | the sign-in step of 3.12; a user's own |

## 6. Generic or by hand

| Table | Permission | Required | In-use check | Log | Signal | Notes |
|---|---|---|---|---|---|---|
| `imagedraw` | `ImageEdit`, `SignedImageEdit` (3.6) | one of `DocNum`, `MountNum`; `DrawType` | none | none | none | hook: one ScaleValue per image or mount; `DrawText` must keep its point |
| `documentadjust`, `mountitemguide`, `documentpair` | - | - | - | - | - | read only in the generic layer; written inside their saves |

By hand: everything else. No list of this area is a plain "replace the list": each is saved with its parent (`saveMount`, `saveSheet`, `saveEForm`, `saveSheetDef`,
`saveEFormDef`), and shares one function `replace_children(parent, rows, key order, frozen rows)`.

## 7. Program side

1. **Business methods.** `ImageStore` is the seam: `Import` (four), `DeleteDocuments`, `ImportEobAttach`, `DeleteEobAttach`, `AddMissingFilesToDatabase`, `SaveChartLetterFile`
   route inside. `Import` gets one optional argument, `DocumentFields` (slot, teeth, date, provider, description, type, heading, window, orientation), so that group B becomes one
   call; a test fails when `Documents.Update` follows an `Import` in the same method. Group C uses `Import` too.
2. **Windows that must change:** Fill Sheet and Fill eForm (one request, signatures as points; the key no longer read back between writes), both designers, Mount Info with
   Layout, move and paste, Mount/Acquire, `RadiographImport` (its undo goes, the store seam `IRadiographStore` becomes one `File` method), the camera store, Sign, chart letters.
3. **Reads that write** (3.3's last two rows, `InsertMissing`, first eForm, mount renumbering): with the area on, the list shows a document without a valid category in the first
   one, without writing; the old crop is converted in memory and saved with the next display change.
4. **Caches:** `sheetdef`, `sheetfielddef`, `eformdef`, `eformfielddef` follow `sheetdef.*`, `eformdef.*` events as `InvalidType.Sheets` does. An open image, mount or form that
   another computer changed: `document.updated`, `mount.updated`; the module reloads when nothing is being drawn.
5. **`patient.ImageFolder`** is written by `IS` 67 and by the service (`documents.rs:125`), also for reads of the folder: with the patients area on, only the API makes it
   (`ensurePatientImageFolder`, [api-patients.md](api-patients.md), 7.1).
6. **On a timer or at start-up:** Enhance (300 ms), the kiosk's 4 s check (a read), auto import folder (a file watcher: it stops with a message when an import fails; the file
   stays in its folder, so nothing is lost), the analysis poll (3.7), the capture sender (new), orphaned chart letter edits (when the Chart opens).
7. **SQL outside its class:** `DI/Defs.cs:688-745`, `DI/DatabaseMaintenances.cs`, `B/EForms/EFormPatFields.cs:411-413`, conversions. `DirectWriters.tsv` needs the area for
   `documentadjust` (M-H).
8. **When the API is away:** images and forms can be read; captures wait (4.2); a form being filled stays open with "The form could not be saved. ... Try again." and its answers;
   the kiosk keeps the patient's answers on screen, as closing would lose them; signing, moving and deleting are refused with the usual words.

### 7.1 As built: the forms' half, switched off (MA-ROUTE-FORMS, 2026-12-24)

`B/Api/Images`: `ImagesCalls` (whether the area is routed, a save with its key, a file with its record), `FormTables` (the rows), `FormSignatures`, and a class for each kind of save. What differs from section 4:

- **`saveSheet`, `saveEForm`** as specified at `fe8ef7e`: signatures sit at their fields, there is no `Reason`, and the API works out what a save was; `RequiredSkipped`, `ToKiosk` and `InKiosk` say what it needs.
- **The key of a pad's signature** is worked out here, as the API will store the values: the stored rows by their numbers with the values as they will be, then the new ones in the order sent. New fields go in the
  order `SheetFieldCrud.Sync` writes them, so the rows are those of today.
- **What somebody else saved meanwhile** is read with the ETag just before the save, and asked as before; Fill eForm asks it now too, in both paths (bug 61).
- **eForm layouts** are read through the API when the designer opens, and its field windows work on a draft (`EFormDefDraft`), reached through `EFormFieldDefs` and `LanguagePats`, so that they did not have to change.
- **Files** (letters, EOBs) go to the API with their record; the program writes none of them. The key of an edited letter is made of its version and content.
- Unlock sends nothing; the API logs that signatures were cleared with the save that clears them.

### 7.2 As built: documents, mounts and captures, switched off (MA-ROUTE-IMAGES, 2026-12-24)

`B/Api/Images`: `DocumentSaves`, `DrawingSaves`, `MountSaves` with `MountLayoutDraft`, `AnalysisSaves`, `CaptureSaves`. What differs from section 4:

- **The API writes the files** (question 1): the program sends each with its fingerprint, reading it while it is sent, and never names or places one.
- **Each gesture has an operation of its own** (`placeMountImage`, `takeImageOutOfMount`, `splitMount`, ...) instead of one list of places, and names the images as the user saw them.
- **Drawings** are saved behind the screen, in order, each once; what cannot be saved is said, and the user tries again or gives it up.
- **An image that waits** (4.2) is where every unsaved image is: the quarantine, or the unsaved photos, with `Waiting=1` and `TakenByUserNum` in its sidecar. So nothing has to be moved when the user signs off: the sender
  (`IC/Recovery/WaitingCaptures.cs`) leaves it, and it is one of the computer's unassigned captures, which somebody files under their own name, with who took it (`Recovery` `Assigned`, `TakenByUserNum`). The API
  saves nothing in the name of a person who is not signed in, except the version of a chart letter.
- **The key of a capture** is made of its session, enable and place in it (`IC/Save/CaptureKeys.cs`), which the journal and the quarantine keep anyway: an image from any of its copies has the same. One that was
  deleted from the chart gets the next key made from it when a person files it again.
- **A mount is not made while the API is away** (`MountKey` waits for nothing): Mount/Acquire says so before the sensor is used, so no image is taken that would have no place.
- **The layout of a mount** is edited as a draft that `MountItems` reads and writes, so its windows stay as they are; Save sends all of it.
- **Staff see what waits** in the line about unassigned captures, at once and not after 15 minutes, and get a message when one is refused.

## 8. Ties to other areas

| Save | Other area | Until it has moved |
|---|---|---|
| Signed treatment plan's PDF; payment plan's PDF and signature (`FormSheetFillEdit.cs:2540`) | M-E, M-J | the file goes through `createDocument` from day one; the plan's own row is written by the program after it |
| eForm and sheet import into the chart (`F/FormSheetImport.cs`, `B/EForms/EFormImport.cs`) | M-C, M-F, M-G | reads this area only; its two log lines name the form. `importPatientForm` is M-C's. The mark "Imported" is its member `IsImported`, sent alone as the window's last call ([api-patients.md, 7.1](api-patients.md#71-imports-maintenance-and-masked-numbers-ma-route-rows-2026-12-23)) |
| Image category merge, delete of an auto note, `languagepat` | M-A | M-A's operations call this area's functions inside the API; while M-A is not on, the program calls `reassignImageCategory` after its own writes |
| Patient field renamed | M-C | the API's rename updates `eformfielddef`, `eformfield` |
| Statement documents | moved | none |
| Claim attachments, EOBs of claim payments and pre-authorizations | moved (claims) | `eobattach` has two writers until this area is on; the service already only deletes |
| Task and lab order attachments (delete checks), lab PDFs, screening sheets, amendments | M-I, M-G | read by the API today; `assignLabDocuments` waits for M-G |
| Layout delete: `grouppermission`, `payplan`, `payplantemplate`; checks on `referral`, `automation`, `laboratory`, `clinicpref`, `preference` | M-K, M-J, M-A, M-C, M-D | the API writes the three tables itself in this operation |
| Lab slip, prescription, referral slip sheets | M-D, M-G, M-C | independent saves |

## 9. Bugs found

Each verified in the code. "Program": fixed in the program, with a test. "API": only in saving code the API replaces. Fixed on 2026-12-22 ([BUGS-IMAGES](../port-notes/BUGS-IMAGES.md)); line
numbers are those before the fixes. Section 3 describes the program with them.

1. `CID` 2944-2956, 3012-3022 (paste; Move to Patient through `CI` 2529): only crop, rotation, flip, description and window are copied. Lost: teeth, provider, type (a PNG or TIFF
   X-ray becomes a Photo, `IS` 575), heading, note, signature, filters, drawings; the date becomes the file's. A move deletes the original, so they are gone. **API**
   (`moveImagesToPatient` moves the row); **program** for paste: copy the fields, not the signature.
   **Fixed** in the program too, moves and paste. A move keeps the rows (`ImageTransfer.Move`, `Documents.MoveToPatient`): patient, file and file name change, and with a mount its row; number, category, teeth, provider, date, type, note, signature, filters, drawings, AI requests and pairs stay. Order: every check; every file copied under a name `InsertMissing` skips, compared by SHA-256, renamed; the rows, all or none; the old files. Which of two files goes is decided by the row read again, so an image is never without its file. An image whose file is missing, in use or read-only: nothing moves. A pair's other image in a mount that stays leaves it as by Save as Single Image. Paste (`ImageTransfer.CopyDocument`, `CopyMount`): all of it but the signature, the date too; the copy takes the slot's teeth when it has none; drawings go along after Copy and stay behind after Copy without drawings, the scale always; an AI drawing is moved to the copy's coordinates; a paste that fails leaves nothing.
2. `CI` 2542-2568: Move to Patient deletes the originals without Delete's checks: a task attachment, lab order or statement keeps the number of a deleted image. And "Mount
   Deleted" is logged on the **new** patient (`_patient` has changed by then, 2567). **API**.
   **Fixed** in the program too. Refused before the patient is picked, and again at the move: attached to a task or a lab order, shown on a sheet (an image or the mount itself), the document of a statement, the PDF of a signed treatment plan (`treatplan.DocNum`). The log lines are `ImageDelete` `Document moved to patient #<n>: <FileName> ...` in the old chart and `ImageCreate` `Document moved from patient #<n>: ...` in the new one, the same for `Mount moved ...`, and for a signed image `Signed image edited (moved to another patient): ...` in the old one.
3. `CID` 4993-5001: opening a document whose note holds a file deletes the old row before the new one has its description, date and category. **API**.
   **Fixed in the API**, not in the program: `convertDocumentNote` keeps the row and gives it the file, so nothing on it is lost.
4. `DI/Mounts.cs:41`: the mount's own drawings and scale stay when it is deleted (`CID` 2405, `CI` 2562, 3310). **API**.
   **Fixed in the API**, not in the program: `deleteMount` deletes the `imagedraw` rows of the `MountNum` with it.
5. `IS` 1311-1352: the "referenced by sheets" check runs inside the loop, so deleting a mount can stop with half its images gone. The `ImageDelete` line is written only when a
   file was found in a folder store: none in database or cloud stores, or for a missing file. **API**.
   **Fixed in the API**, not in the program: all checks for all images, their pair partners and the mount come first, then the deletes; the `ImageDelete` line is always written, whatever the store and also when the file was gone.
6. `F/FormSheetFillEdit.cs:2641-2667`, `MM/ControlTreat.cs:2461-2489`, `F/FormLetterMerges.cs:482-492`, `Forms Reports/FormRpServiceDateView.cs:124-138`: an empty document row
   (patient 0) stays when the copy fails or the upload is cancelled; no `ImageCreate` line. **Program**: use `ImageStore.Import`.
   **Fixed**. All four use `ImageStore.ImportArchive`: the row with its patient, name and description first, then the file, then `ImageCreate` `Document Created: <FileName> with description ... with category ...`; a failed or cancelled save deletes the row. Names and descriptions as before. The PDF's bytes go in `RawBase64` only when images are stored in the database, no longer with cloud storage too.
7. `DI/ChartLetters.cs:296`: a file that cannot be written leaves a current letter without a file; in `SaveNewVersion` two current versions. **API**.
   **Fixed in the API**, not in the program: the new row, and `Superseded` on the old one, are written only after the file is there and matches its hash; a stop leaves the old letter current.
8. `IS` 225-231: with images in the database the signature's key never contains the file's bytes (they are written to a temporary file and not read), so a changed file keeps a
   valid signature. **API** (`signDocument` reads the bytes; the old form is still tried when checking).
   **Fixed in the API**, not in the program: `signDocument` reads the bytes from the row and seals them with the note; the present form is still tried when checking.
9. `CI` 2223-2240: the brightness and contrast slider saves without `ImageEdit` and `SignedImageEdit`, without a log line, and writes the whole row. Enhance does the same change
   with all three. **Program**: `ImageEnhance.Save`.
   **Fixed**. `ImageEnhance.SaveWindow`: Image Edit for the date, Signed Image Edit for a signed image, only the two window columns against the row as it is now, and Enhance's log line. Without the permission: the message, and the image shows its saved window again. Letting go where it was writes nothing.
10. `CI` 1252-1284: dragging an image to another category checks only a signed one; Item Info needs `ImageEdit` for the date. The same for a mount (1286). **Program**.
    **Fixed**. Image: `ImageEdit` for its date, `SignedImageEdit` when signed. Mount: `ImageEdit` for the mount's date, `SignedImageEdit` when one of its images is signed (`IsAuthorizedToEditMount`). Refused: the message, and the drag snaps back.
11. `CI` 1233: files dropped on the image list are imported without `ImageCreate`, which every other import asks. **Program**.
    **Fixed**. `ImageCreate` is asked first. A file that cannot be copied is named and the others go on (37).
12. `Frm/FrmMountEdit.xaml.cs:102`: no `ImageEdit`, no signed check though it changes the images' category, no log line; a later date can be typed, which takes the mount out of
    the lock (Item Info refuses that since an old security bug). **Program**. The Layout window's changes stay after Cancel. **API**.
    **Fixed**: permission, date and log. Save with a change needs the same as bug 10's mount; without a change it only closes. A later date needs `ImageDelete` for the present one ("Not allowed to future date this mount from: ..."). `Mounts.SaveInfo` writes the changed columns and `ImageEdit` `Mount Edited: <name> with category <category>`; when the category changed, the images' too, and `Signed image edited (moved to category <category>): ...` per signed image. The Layout button asks the same permission. **Fixed in the API**, not in the program: the Layout window's changes are saved with Mount Info's (`saveMount`), so Cancel cancels them.
13. `Frm/FrmEFormFillEdit.xaml.cs:148, 349-369`: Change Patient alone is not saved ("unchanged"), but both charts' Audit Trails say it moved. Also in Fill Sheet
    (`F/FormSheetFillEdit.cs:137`) the lines are written before the save and stay after Cancel. **Program**: log at the save; the patient counts as a change.
    **Fixed**, sheet and eForm. A changed patient is a change; the two lines (`... moved to patient #<n>`, `... moved from patient #<n>`) are written by the save, once, for the patient it had in the database and the one it has now. Closed without saving: nothing.
14. `Frm/FrmEFormFillEdit.xaml.cs:300, 322` with `DI/EForms.cs:220, 354`: the signature is sealed over the phone or SSN as typed, then the save rewrites it ("(555)555-0100"), so
    a form signed in that session opens with "Invalid Signature". **Program**: format before the signature is read.
    **Fixed**. `EForms.FinishAnswers` formats phone numbers and SSN, and empties what only a minor's guardian answers, before the signatures are read. A form that keeps a signature made before this opening keeps its answers exactly: they are checked, not formatted or emptied (before, a save of only its date or description made such a signature invalid, a tablet's for example).
15. The same file, 400-405: every save deletes all answers and inserts them again; a stop between leaves a form, perhaps a signed one, without answers. **API**.
    **Fixed in the API**, not in the program: the fields are updated in place by `ItemOrder`, never deleted and inserted.
16. `Frm/FrmEFormDefEdit.xaml.cs:785-810`: a field cut in the designer is not marked for deletion: after Save it comes back (pasted elsewhere, it is there twice).
    `FrmEFormDefs.xaml.cs:349-371`: Duplicate loses every translation. **Program** (cut), **API** (duplicate).
    **Fixed**: cut. A cut field is deleted by Save (at once when it was added in the same session). Cut, copied and pasted fields take their translations along. **Fixed in the API**, not in the program: Duplicate copies each field's `languagepat` rows (`saveEFormDef`).
17. `F/FormSheetFillEdit.cs:825-831`: changing or removing a patient image on a sheet writes at once, and stays after Cancel. On a sheet that was unlocked, the stored signature
    then no longer matches. **Program**: with the save.
    **Fixed**. Change, position and Delete of a patient image are saved with the sheet, together with the cleared signature; Cancel cancels them.
18. `F/FormSheetFillEdit.cs:122-135`: Add Field works on a locked, signed sheet and clears its signatures without Unlock. **Program**.
    **Fixed**. On a locked sheet: "This form is signed. Unlock it first; its signatures are then cleared."; off without Sheet Edit.
19. `F/FormSheetFillEdit.cs:603-621, 782-785`: the kiosk shows Unlock, so a patient can unlock and change a form that is signed. **Program**: hide it in the kiosk.
    **Fixed**. No Unlock in the kiosk; answers, drawings and signed boxes cannot be changed there. A signature box that is still empty can be signed: a sheet the practice signed first still gets the patient's signature.
20. `F/FormSheetFillEdit.cs:151, 231, 286, 338, 519`: E-mail, PDF, Print, Print/E-mail and To Kiosk save without the required fields' check and without asking when another
    computer changed the sheet meanwhile, so they overwrite it silently. **Program** (the question); required fields as `RequiredSkipped`.
    **Fixed**: the question ("There have been changes to this sheet since it was loaded. ...") is asked by E-mail, PDF, Print, Print/E-mail and To Kiosk before they save. They still save without the required fields, as before: `RequiredSkipped` in the API.
21. `F/FormSheetFillEdit.cs:502-516`: Save on an exam sheet, and Print and E-mail on any sheet, change the sheet without a `SheetEdit` line. **API**.
    **Fixed in the API**, not in the program: each `saveSheet` that changed something writes `<Description> from <date>`, whatever its `Reason`.
22. `F/FormSheetDefs.cs:146-176, 215-221`: a layout copied, duplicated or imported sends no signal (`_isChanged` stays false): other computers do not see it until they refresh.
    **API**.
    **Fixed in the API**, not in the program: every `saveSheetDef` signals `Sheets`, copies, duplicates and imports too.
23. `CID` 2757-2772: a bitmap that cannot be pasted into a mount shows its message, then fails on a null document. **Program**.
    **Fixed**. After the message nothing more is done.
24. `F/FormClaimEdit.cs:2551-2554`: cancelling a new payment deletes the rows of its EOBs, and leaves the scanned files in the EOBs folder. **API** (`deleteEobAttach`).
    **Fixed** in the program (2026-12-24): the files go too, and nothing goes when the payment cannot be deleted (a deposit). The API is to do it with the payment's delete.
25. `CI` 1728-1733 and 4298-4305: a photo of the Video window, and an image of the plain TWAIN loop, are dropped when their save fails (the second has its journal copy).
    **Program**, with 4.2's folder.
    **Fixed** (`ImagingCapture/Save/UnsavedImageKeeper.cs`). How an image is stored is unchanged; only a save that fails is new. A photo goes to `Photos\unsaved` with its patient, category and slot, and Camera, Unsaved photos files it; an X-ray goes to `Capture\quarantine\<guid>`, pixels unchanged, with patient, mount, slot, teeth, category and device, and Unassigned captures assigns it. The message says which.
26. `B/HL7/MessageParserMedLab.cs:952-957`: with image folders, once `MedLabEmbeddedFiles` exists the PDF of an unassigned lab is written to the computer's **temporary** folder
    (the `else` meant for cloud storage), and Edit MedLab then looks for it in `MedLabEmbeddedFiles`. **Program**, by M-G.
    **Fixed**. `MessageParserMedLab.GetEmbeddedFilesFolder`: always `MedLabEmbeddedFiles` with image folders, made when missing. With cloud storage the PDF of an unassigned lab still stays in the temporary folder: that store comes with the API. Files already in a temporary folder are not brought back.
27. `CentralManager/FormCentralPatientTransfer.cs:182`: says "retrieve Webforms to finish the transfer process"; no window does that any more, and the sheets stay in the other
    database with patient 0. Question 4.
    **Left**: the owner wants a new design (question 4).
28. `B/Bridges/Pearl/Pearl.cs:208-231`, `DI/PearlRequests.cs:144-157`: a request left at `Polling` or `Uploading` when the program ended is never polled again, and the image
    cannot be sent again ("This image is still being processed by Pearl.") until its annotations are deleted. **API**: such a status older than 10 minutes answers as `TimedOut`,
    which can be polled again.
    **Fixed in the API**, not in the program: a status `Polling` or `Uploading` older than 10 minutes answers as `TimedOut`, which can be polled again.

Found while fixing (2026-12-22):

29. `CI` 1286: a mount dragged to another category while another mount, or none, was shown: the one shown was moved, or the drag failed. It also wrote the whole row.
    **Fixed**. The mount that was dragged; only its category is written.
30. `F/FormSheetFillEdit.cs` 890 (`panelMain_MouseMove`) and 2402: after Unlock, erasing a pen drawing, or changing a screening's tooth chart, kept the signature, which was then stored
    invalid. The chart's answer was also written anew when a locked sheet was saved.
    **Fixed**. Both clear the signatures, as every other change does; a locked sheet's answers are never written anew.
31. The same file, 715: opening a signed sheet put its first field by tab order into a text box, which writes its text back with its own line ends.
    **Fixed**. No text box on a sheet that opens signed.
32. `B/UI/SignatureBoxSaves.cs`: saving an eForm whose signature shows as "Invalid Signature" replaced the signature by none.
    **Fixed**. Kept as it is until somebody clears it or changes an answer.
33. `CID` 2934, 3011: pasting an image with images in the database looked for a file and failed; a missing file ended a mount's paste in the middle.
    **Fixed** with 1.
34. `F/FormSheetFieldEditPatImage.cs`: Change and then Cancel kept the other image on the sheet, which saved it without clearing the signature.
    **Fixed**. The window works on a copy.
35. `CID` 2356: a mount shown on a sheet could be deleted (an image cannot).
    **Fixed**. "Cannot delete mount, it is referenced by sheets with the following dates:". In the API: `deleteMount`'s check.
36. `F/FormSheetFillEdit.cs` 2698, `Frm/FrmEFormFillEdit.xaml.cs:102`: Delete after a Change Patient that was not saved logged the delete in the other patient's chart.
    **Fixed**. The chart the form is in.
37. `CI` 1241: a file in use, dropped on the image list, ended in an error and left out the files after it.
    **Fixed**. Named in a message; the others are imported.
38. `CI` 2060: Remount also shifted the drawings a person made on the image itself, which are in the image's own pixels, and wrote the whole rows of both images.
    **Fixed**. Only the AI drawings, which are in the mount's coordinates, move with the image; only the place of each image is written.

Found in the mounts (2026-12-23; [BUGS-IMAGES](../port-notes/BUGS-IMAGES.md#findings-of-a-moved-image)). "Finding": an `imagedraw` row of an AI vendor (`ImageAnnotVendor` not 0). `MR` is
`B/Imaging/MountRegroup.cs`.

39. An image's findings stayed behind when it moved: dragged to another slot, swapped, moved by Adjust (`CID` 4432, 5472), taken out by Retake (`CaptureSessionController.Retake.cs` 269,
    `PhotoStore.cs` 166), or in a slot moved or resized in Layout (`FrmMountLayoutEdit`, `FrmMountItemEdit`). They then showed over the empty slot or over another image; after Retake they were hidden, but
    Remount and Save as Single Image put them on the wrong place.
    **Fixed** in the program too (`MR.MoveAiDrawings`; Retake's unmounted item now has the slot's place and size, so nothing need be written). In the API: the rule below, in `placeMountImages`,
    `retakeMountImage` and `saveMount`.
40. Turned, flipped or cropped anew in a mount (`CID` 2655, 3066, 3123, 3180, 3242; the sessions' Rotate), an image kept its findings where they were on the mount, off their teeth.
    **Fixed** in the program too. In the API: `updateDocument` with a `Reason` of Flip, RotateLeft, RotateRight, Rotate180, Size or Adjust, for an image in a mount.
41. `MR` 70, 77: into a mount and out of it, findings were only scaled and centred: neither turned, flipped nor moved by the crop. The way in took the image's size turned, the way out not turned; both were wrong
    for any image that is turned, flipped or cropped.
    **Fixed** in the program too: one function, the rule below.
42. `B/Imaging/ImageStore.cs` 518: the size of every DICOM file, and of a file that cannot be read, was 1 x 1, so its findings were scaled to nonsense.
    **Fixed** in the program too: DICOM is read; an unknown size is never guessed (below).
43. `B/Bridges/Pearl/Pearl.cs` 388: an answer that came after the image was moved, turned or taken out was drawn where the image had been when it was sent. A crop of another shape than its slot was also placed wrongly.
    **Fixed** in the program too. In the API: `saveImageAnalysis` places the findings by the image as it is **at the save**, not as it was sent; the points of the answer are in the picture that was sent, so it needs
    that picture's crop, rotation and flip. For a document deleted meanwhile nothing is drawn.
44. `B/Imaging/MountHelper.cs` 40: the picture of a mount for claims and sheets drew the findings of unmounted images, after Unmount or Retake over the new X-ray; the text that shows under the pointer came up for them
    too (`CID` 5434).
    **Fixed** in the program, which draws both: an image's findings show only while it is in a slot, and only within it.
45. `MR` 351-361, 398-406, 505-547: Save as Single Image, Split and Group write row by row. A stop leaves, for Split, some images out and the rest in the mount, which stays; for Group, the mount with the images placed so far
    and the others single. No image is lost, and doing it again finishes it. On the way out the image was written before its findings, so a stop could leave them on the single image at their place in the mount.
    **Fixed** in the program: that order (findings first). **Fixed in the API**, not in the program: all or nothing, one transaction for documents, items, findings and mount.
46. `Frm/FrmMountEdit.xaml.cs` 59, `FrmMountLayoutEdit`, `FrmMountItemEdit`: a change of the layout alone writes no Audit Trail line; nothing says that this is on purpose. Bug 12 gave Mount Info its line and left this out.
    **Fixed in the API**, not in the program: `saveMount` writes one `ImageEdit` `Mount Edited: <name> with category <category>` when anything of the mount **or of its items** changed (added, deleted, moved, resized,
    reordered, another rotation, teeth or text), and none when nothing did.
47. `MM/ControlChart.cs:5563` (`CanDeleteRow`): Delete in the progress notes deleted a referral letter kept as a PDF, with its PDF, without asking for Sheet Delete and whatever the lock date.
    **Fixed**. As the sheet's own window (`F/FormSheetFillEdit.cs:745`): `SheetDelete` for `sheet.DateTimeSheet`, with the lock date's exception of its layout (`sheetdef.BypassGlobalLock` BypassAlways, by
    `sheet.SheetDefNum`); a letter without it is skipped and counted. The document needs no permission of its own. In the API: `deleteSheet` asks exactly this, also for a letter with a `DocNum`.
48. The same, `DeleteRows`: the Delete key deleted any sheet of the progress notes, whatever its type and without a permission, and monitoring report entries (`rxpat.RxType` other than Rx), which the menu does not offer;
    and all planned procedures of a preauthorization at once. **Fixed**. All are skipped with a message. **The API must** refuse to delete such an entry (`deleteRxPat`); its delete of procedures
    already skips the last ones of a preauthorization (`Preauth`).

49. `F/FormScreenGroupEdit.cs` 242 (`AddAnonymousScreensForSheets`): one sheet was used for all anonymous persons screened in a row. Each save wrote over the answers of the person before, and every `screen` row had the same
    `SheetNum`.
    **Fixed**. A new sheet for each (`Screens.CreateNextSheet`), with the answers of the person before to start with, as before; a signature is not carried over. In the API: a sheet per person, then `saveScreenFromSheet`.
    Screenings saved before share the last person's sheet; what it said of the others is lost, the `screen` row of each is right.
50. `DI/EFormDefs.cs` `Delete`: an eForm layout that a forms rule of the check-in names (`eclipboardsheetdef.EFormDefNum`) could be deleted; the rule then named nothing. A sheet layout is refused.
    **Fixed**. Refused in the designer and by `Delete`: "This eForm is in use by the forms patients are asked to fill out. Not allowed to delete.", with the clinics. In the API: `deleteEFormDef` the same, 409 `in_use`.
51. `B/Imaging/ClaimAttachDicom.cs` 234: the copy of a DICOM image that Attach Images and a new claim put on a claim left out the image's saved filters, so it did not look as in the Imaging module; other images, and the picture
    for DentalXChange, had them.
    **Fixed**. `BuildClaimAttachFile` must be given them (`DocumentAdjusts.GetSettings`). What the program makes of an image for a claim or an e-mail, pixel for pixel: [golden-pictures.md](../develop/golden-pictures.md).

52. `F/FormSheetDefEdit.cs` 2776 (`UpdateRevisionID`): whether fields were added or removed is told by their number alone. One removed and one added in the same session leave `RevID` as it was, so patients are not asked to
    fill out the changed form, and an earlier answer is taken for the present one.
    **Fixed in the API**, not in the program: `saveSheetDef` compares by key. `RevID` + 1 when a stored `SheetFieldDefNum` is missing from the list sent, when a row without a number (a new field) is in it, or when the
    `FieldValue` of a static text with the same number differs. Once per save, never for a new layout. The program leaves `RevID` to it.
54. `ImagingCapture/Session/CaptureSessionController.Retake.cs` 93 (`SetSlotRotation`, "Always rotate this slot"): the layout's slot, this mount's slot and the Setup line are three writes. When the second fails the first
    stays, with a notice; when the line cannot be written both are put back, by two more writes that can fail too.
    **Fixed in the API**, not in the program: both slots and the `Setup` line, or none of them: the tables know no rollback, so what was written is taken back. The slot of this mount is the one of the same `ItemOrder`; without one in the layout: 422, nothing written.

55. `B/Imaging/ImageHelper.cs` 119 (`ApplyDocumentSettingsToImage`, second of two ways to window an 8-bit image): a stored `WindowingMax` above 255 on an ordinary image was used as it is, on the transparency too, so a claim's
    picture, a thumbnail, a patient's picture on a sheet and what the AI service gets came out darker, and a claim's JPEG darkened it once more. The display and e-mails limited it to 255. Nothing in the program stores such a value for an ordinary image (both sliders, right-drag,
    Enhance and its presets, All in mount, Imaging setup's default and the capture sessions give 0 to 255; retake and the AI bridge store none; a copy or paste takes the original's; only the import of a DICOM file stores
    4095, for that file); it can come with data of another program.
    **Fixed**. One function windows an 8-bit image everywhere (`ApplyColorSettings`), each value limited to 0 to 255. The claim's own rounded an exact half the other way now and then, so a claim's picture with a
    window can differ from before by one grey; it is now the e-mail's and the display's. In the API the same: only a DICOM image reads a value above 255 as the old 12-bit scale.

**Deviations of the API in the pictures it makes** (accepted as its renderer's, 2026-12-24; to be named to the owner before images are switched on). All other
[golden pictures](../develop/golden-pictures.md) it meets in every pixel, and the program stays as it is:

- An image flipped at 0 or 90 degrees can be one pixel aside. GDI+ puts it there or not by the image's size, from its own rounding, for which there is no formula; the API treats every size as "middle"
  ([what GDI+ does](../develop/golden-pictures.md#what-gdi-does-when-it-turns-or-flips)), as GDI+ does with every picture that is not flipped.
- At an angle that is no quarter turn, a pixel can differ by up to 2 grey steps.
- The outline of such a slanted image is hard, not half transparent.

**Deviations of the API in a sheet or an eForm it fills** (`fillSheet`, `fillEForm`; to be named to the owner before forms are switched on). It writes dates, times and amounts in the formats of the session (`LogFormat`,
`LogCulture`), so with an English (United States) Windows the text is the program's own. Where the session has no format, it is fixed:

- The names of months and days are English, whatever the language of the computer.
- `[dateTodayLong]` is always "Thursday, March 5, 2026", not in the long date format set in Windows.
- An amount without a currency sign (the grids, the deposit slip, the treatment plan) always has two decimals, not the number set in Windows.

**The rule for the findings of an image that goes elsewhere** (39 to 43). A single image's drawings, and its findings (`MountNum` 0), are in the pixels of the original image, before crop, flip and rotation. A finding of an
image in a mount (`DocNum` and `MountNum` set) is in the mount's coordinates. For an image of `w` x `h` pixels, **never swapped**, a point `(x, y)` of the image is in the mount at:

1. `x1 = x - w/2`, `y1 = y - h/2`; flipped: `x1 = -x1`.
2. Turned clockwise by `DegreesRotated` = a: `x2 = x1 cos a - y1 sin a - CropX`, `y2 = x1 sin a + y1 cos a + CropY`.
3. `X = Xpos + Width/2 + s x2`, `Y = Ypos + Height/2 + s y2`. With `CropW` and `CropH` above 0, `s = Width / CropW`; else `s` is the largest scale at which the turned image, `w |cos a| + h |sin a|` wide and
   `w |sin a| + h |cos a|` high, fits `Width` x `Height`.

Out of a mount is the exact inverse. From place to place: out with the **old** crop, rotation, flip and item, then in with the **new** ones, in one step (points are stored to a tenth, a text's place whole). When only the
item's place differs, it is a plain shift, and the size is not needed. A document with `IsCropOld` has its crop converted first (`ImageHelper.ConvertCropIfNeeded`). Then:

- Applied in the same transaction as the image's change, to the findings with this `DocNum` and the mount's `MountNum` (on the way in: `MountNum` 0). Never to a person's drawings: on the image they stay in its pixels, on the
  mount (`DocNum` 0) they stay where they are.
- A point can fall outside the slot or the mount, negative too: it is what the crop hides. It is kept as it is, not refused and not set to 0. It is drawn only within the image's slot.
- **Size not known** (the file is missing or cannot be read): the image's change is made, and no place is guessed. On the way in the finding keeps its points and `MountNum` 0: it does not show in the mount and is right when the
  image comes out. In every other case it keeps its points and gets `MountNum` -1 (`MR.MountNumNotPlaced`), which nothing shows; "Delete annotations" deletes it, and the image can then be sent again. The log says so.
- An unmounted image keeps its findings in the coordinates of its unmounted item. For Unmount and Retake that item is a copy of the slot's place and size.
- **A pair** (`documentpair`): findings are on the working image (`DocNumDisplay`), which is in the slot and is what the AI service gets. The 16-bit original has no mount item; only what was drawn on it itself is on it.
- When the program sends the moved findings (4.3), they are these.

Found while routing the forms' half ([MA-ROUTE-FORMS](../port-notes/MA-ROUTE-FORMS.md), 2026-12-24):

60. `DI/Sheets.cs` `IsChangedSinceRead`: a sheet deleted on another computer while it was open came back with the save, without a word: deleting does not touch `DateTSheetEdited`.
    **Fixed**. The question of bug 20 is asked for it too; restoring a sheet that opened as deleted asks nothing.
61. `Frm/FrmEFormFillEdit.xaml.cs` `TryToSaveData`: a form that another computer, or the patient on the website or the tablet, saved meanwhile was written over without a question.
    **Fixed**. "There have been changes to this form since it was loaded. ...", as Fill Sheet asks (`EForms.IsChangedSinceRead`).
62. `Frm/FrmEFormDefEdit.xaml.cs` `butSave_Click`: "Cannot have two page breaks back to back." was shown, and the form saved all the same.
    **Fixed**. The designer stays open.
63. The eForm designer stores translations, and an empty row for each new field, while you work: after Cancel, or when the program stops, they stay.
    **Fixed in the API's path**: `saveEFormDef` with a draft. The rule: nothing is stored before Save, and a field goes with its translations.
64. `F/FormPatientForms.cs:374`, `Forms Reports/FormRpTreatmentFinder.cs:212`: sheets sent to the kiosk, and letters kept by Treatment Finder, have no line in the Audit Trail.
    **Fixed in the API**: `createSheets` writes `<Description> from <date>` under `SheetEdit` for each.
65. `F/FormSheetFillEdit.cs:2346`: a referral letter kept as a PDF also stores its signature boxes, but not the fields they were made over, so the stored signature can never be valid.
    **Fixed in the API**: such a sheet has its parameters alone; the signature is on the PDF.
66. `Frm/FrmEFormFillEdit.xaml.cs:400`: an eForm deleted elsewhere while it is filled in is saved into nothing: no form, and rows of `eformfield` that belong to none.
    **Fixed in the API**: 404, and the window stays open.
67. `IS` `DeleteEobAttach`: the EOB of a file that is in use loses its row, and the file stays in the EOBs folder for good.
    **Fixed in the API**: `deleteEobAttach` answers 409 `file_in_use` and deletes neither. A file that is already gone is no failure. The EOBs of a deleted pre-authorization, and of a cancelled payment (24), the same way:
    all their files first, then the rows.
68. `Frm/FrmEFormFillEdit.xaml.cs` `TryToSaveData`: the window shows the form's date without seconds and compares it with the stored one, so Save of a form nobody changed, the first time after it was made, writes
    it again and logs an edit. **Fixed with the move**: the same minute is the same date (`EFormWindowSave`), and a form in which nothing differs is not sent.
69. `DI/ChartLetters.cs` `SaveNewVersion`: the permission to edit a chart letter is asked when it is opened, not when a version is stored, so a user who lost it since, or was hidden, still stores versions. Rare.
    **Fixed in the API**: `saveChartLetterVersion` checks it at each save; the edited file is kept, and staff are told where.
70. `OpenPmsDental/User Controls/ControlImageDisplay.cs` `DeleteDocument`: after a delete that failed (the file is in use, a sheet shows the image) the message came, and the picture left the screen, or its
    slot in the mount, as if it were gone. **Fixed in the program**: it stays (`MountFindingsMoveDbTests.ADeleteThatIsRefused_LeavesTheImageInItsSlot`, which fails without the fix).
71. `WpfControlsOD/UI/Controls/ImagingModule/UnmountedBar.xaml.cs` `butDelete_Click`: a refused delete of an unmounted image (a sheet shows it, its file is in use) was not caught: the program's error window came
    instead of the reason. **Fixed in the program**: the reason is shown and the image stays (`MountFindingsMoveDbTests.ADeleteInTheUnmountedBarThatIsRefused_SaysWhy`, which fails without the fix).
72. `WpfControlsOD/Frms/FrmDocInfo.xaml.cs` (Item Info): the list of categories has the visible ones only, with the first selected when the image's own is hidden, and Save stored that one: an image in a mount, whose
    list does not even show, left the mount's category unseen, and a single image moved unless the user noticed. **Fixed in the program**: an image in a mount keeps its category always, a single one unless another is
    picked (`MountFindingsMoveDbTests.ItemInfoOfAnImageInAMountOfAHiddenCategory_LeavesItsCategory` and `ItemInfoOfASingleImageInAHiddenCategory_MovesItOnlyWhenAnotherIsPicked`, which fail without the fix). Since bug 106 the
    image's own category is in the list, hidden or not.
73. `WpfControlsOD/Bridges/TigerView.cs` (the folder it watches): every error was swallowed, and a file whose name or patient is not known was passed over, so nobody could find out why an image never came.
    **Fixed in the program**: one line in the log for each, with its place in the folder and the reason, without its name; the file stays (`TigerViewFolderDbTests`, which fails without the fix).
74. `OpenPmsDentalBusiness/Bridges/Pearl/Pearl.cs` `ProcessResultsForOneImage`: a tooth part whose list of points was missing stopped the whole answer of the image analysis; one with an empty list was stored as a
    drawing without points, which GDI+ refuses, so the image could not be drawn any more (also `ImageHelper.DrawDrawings`, `ControlImageDisplay.cs`). **Fixed in the program**: such a finding is left out, the others are
    saved, and one that is stored already draws nothing (`AnalysisRouteTests.AFindingWithoutPoints_IsLeftOut_AndTheOthersAreSaved`, `AStoredDrawingWithoutPoints_DrawsNothing`, which fail without the fix).
75. Images in the database (`InDatabase`): `eobattach.RawBase64` is a `text` (65,535 characters) and `document.RawBase64` a `mediumtext` (16,777,215), and with the blank `sql_mode` of the program's sessions MariaDB
    cuts what doesn't fit without an error, so an EOB of more than 49,149 bytes and a document of more than 12,582,909 were stored damaged. `ehramendment.RawBase64` (`longtext`) holds any file, `document.Thumbnail`
    is never filled, button images are 22x22 or 20x20, and an invoice kept in the database was checked already. **Fixed in the program**: such a file is refused before anything is stored, with its size, the limit and what to do
    (`ImagesInDatabase`); the other files of an import go on, and one that was cut says so when it is opened, exported or sent (its length is the column's) (`ImagesInDatabaseDbTests`). **API**: refuse it the same way.
76. `DI/Documents.cs` `InsertMissing`: a file in the patient's folder whose name differed from its document's only in capitals was taken for a new one, so the image was in the chart twice, and deleting one took the
    other's file. **Fixed in the program**: in a folder such names are one file; in a cloud store they stay two (`StoredFileNameDbTests.AFileWhoseNameDiffersOnlyInCapitals_IsNotANewImage`, which fails without the fix).
77. `OpenPmsDental/User Controls/ControlImageDisplay.cs` (flip, turn, crop, Size, Adjust, teeth): the line in the Audit Trail names no document (`FKey` 0), so the image's own trail lacks it. **Fixed in the API**, not in
    the program: `updateDocument` and `placeMountImages` write the number.
78. `OpenPmsDentalBusiness/Imaging/ImageTransfer.cs` `CopyDocument` (paste): the line of the new image is written before its description and type are stored, so a radiograph is "Photo Created", without its description.
    **Fixed in the API**, not in the program: `copyImages` writes the line of the image as it is stored.
79. `WpfControlsOD/Frms/FrmDocInfo.xaml.cs` (Item Info of a signed image): "Signed image edited" has the description from before the change. **Fixed in the API**, not in the program: both lines have the new one.
80. `WpfControlsOD/Frms/FrmMountLayoutEdit.xaml.cs`, and the layout in Setup: Add puts a new slot above the mount, and Save stores it there, where nobody sees it whole. **Fixed with the move**: such a layout is not
    saved, and the message names the slot and asks to drag it into the mount.

Found in the tools that draw on an image (2026-12-26). The tests named are in `ImageDrawPermissionDbTests` unless another class is said, and fail without the fix:

81. `CID`, Edit Points: a point taken away with Shift from a line of two deletes the line, also an AI finding, which the eraser leaves on purpose and `deleteImageDraw` refuses. **Fixed in the program**: there the
    click does nothing; a point of a longer finding can still be moved or taken away (`EditPoints_WithShift_DeletesTheUsersLine_NeverAFinding`).
82. `Frm/FrmImageDrawEdit.xaml.cs`: the words of an AI finding's text could be changed. **Fixed in the program**: they can only be read; the place and the colours can be changed
    (`EditText_OfAFinding_KeepsItsWords_AndCannotDeleteIt`).
83. The same window: Delete deleted the text of an AI finding. **Fixed in the program**: Delete is off for it (the same test).
84. `CID`: what is not on the screen (the user's own drawings when they are hidden, AI findings when they, their layer or the service are off, and those of an unmounted image) was still found by Text, Edit Points, Line,
    Measure, Set Scale, Color and the Eraser, so a drawing that nobody saw was moved, coloured or deleted, and the text of a hidden finding came up under the pointer. **Fixed in the program**: one rule
    (`IsDrawingShown`) says what is drawn and what a tool can find (`TheUsersOwnDrawings_Hidden_NoToolFindsThem`, `Findings_Hidden_NoToolFindsThem`). What is drawn while the user's own drawings are hidden is stored,
    as before (`ANewDrawing_WhileTheUsersOwnAreHidden_IsStored`).
85. `TableTypes/ImageDraw.cs` and `ToothInitial.cs` `GetTextString`: a text was read up to its next semicolon, so what follows was not shown, and was lost when the text was opened and saved, or dragged on an image.
    **Fixed in the program**: everything after the first semicolon is the text (`MountRegroupTests.ADrawnText_KeepsItsSemicolons_AlsoWhenItIsMoved`, `MovedLabelTests.MoveTextLabel_KeepsTheTextWhole_EvenWithASemicolon`).

Found by the API's trial (2026-12-26), only in the program's way through the API; the tests named fail without the fix:

86. `Api/Images/MountSaves.cs` (`MountLayoutDraft`) and `Api/SetupLists/MountDefEdit.cs`: a slot added in a mount's layout, or in that of Setup, became the first slot, not the last. The layout is kept on the
    computer until Save, where the new slot's empty text stayed unset, and the windows took it for a text item: no number, before the slots. A new slot whose own window was
    saved was there twice, and that window's Delete did nothing. **Fixed in the program**
    (`MountsRouteTests.ASlotAddedToALayout_IsTheLastSlot`, `ASlotAddedToALayout_IsOneSlot_AlsoAfterItsOwnWindow`, `SetupLists2Tests.MountDef_NewPhotoMount_SlotsInTheirOrder_EveryPictureSlotAPhoto`).
87. `ImagingCapture/Recovery/CaptureRecoveryFiler.cs`: the line of a discarded unassigned capture did not say which patient the capture was bound to. **Fixed in the program**: the line is the one the program writes itself
    (`WaitingCapturesTests.Reassign_And_Discard_AreLoggedByTheApi`).
88. `Api/Images/SheetSaves.cs`: an old sheet without any field could not be saved, because an empty list of fields is refused. **Fixed in the program**: then no list is sent
    (`SheetsRouteTests.AnOldSheetWithoutFields_IsSaved`).
89. `Api/Images/ImagesCalls.cs`: an old sheet or eForm whose clinic is below 0 could not be saved, because the API answers no clinic and the program took that for a change. **Fixed in the program**: both are
    no clinic, and the stored value stays (`SheetsRouteTests.AnOldSheetWithAClinicBelowZero_IsSaved`).
90. `Api/Images/EFormSaves.cs`, `SheetSaves.cs`, `LayoutSaves.cs` and `ScreenSaves.cs`: saving an eForm, a sheet, a layout, a screening or its group that another computer had deleted said only "Not found". **Fixed in
    the program**: "This eForm was deleted on another computer.", as for an image (`EFormsRouteTests.DeletedElsewhere_IsSaidInTheProgramsWords_AndNothingIsSent`, and the like for the others).
91. `DI/ScreenPats.cs` `GetForScreenGroup`, also without the API: the patients of a screening group came in the order in which the database keeps the rows, where a new one takes the place of a deleted one. **Fixed in the
    program**: in the order in which they were added (`BPROCTests/ClinicalBugsDbTests.ScreeningGroup_ItsPatients_AreInTheOrderTheyWereAdded`).

Through the API, a change of an AI finding (its points, colour or place) is sent as `updateImageDraw`, as for a person's drawing; adding one is not (`DrawingsRouteTests`).

100. `F/FormScreenGroupEdit.cs`, with and without the API: Save wrote every field of a screening group as the window had opened with it, so what another computer had saved meanwhile was lost, and a county or a school that is
     not in its list any more was emptied. Without the API, a group that another computer had deleted closed as if it was saved. **Fixed in the program**: only what was changed in the window is put on the stored
     group (`DI/ScreenGroups.cs` `PutChanges`); of a field that both changed, the last save counts; the provider and the name are one value. `saveScreenGroup` takes the changed fields alone
     (`LettersAndEobsRouteTests.AGroupsFields_ThatAnotherComputerChanged_Stay`, `BPROCTests/ClinicalBugsDbTests.ScreeningGroup_WhatAnotherComputerChanged_Stays`, `_ACountyAndASchoolThatAreGone_Stay`,
     `_DeletedOnAnotherComputer_IsSaid_AndNothingIsSaved`).
101. `F/FormSheetFillEdit.cs` `butToKiosk_Click` and `ValidateSaveAndExit`: To Kiosk, and UnDelete of a deleted sheet, are on for a user without Sheet Edit. Nothing is saved then, but the Audit Trail got the line of a
     changed sheet. **Fixed in the program**: the line is written only when the sheet was saved; who may press them is as it was
     (`BPROCTests/SheetFillWindowDbTests.ToKioskAndUnDelete_WithoutPermission_SaveNothing_AndAreNotLogged`).
102. `CID` (double click on a text of a mount): the text's window opened without a question, though Layout, the other way to it, asks Image Edit for the mount's date, as the API does for both. **Fixed in the program** (owner,
     2026-12-27: "Yes, require it"): the double click asks what Layout asks, before the window opens: Image Edit for the mount's date, and Signed Image Edit when one of the mount's images is signed
     (`BPROCTests/MountFindingsMoveDbTests.ATextOfAMount_IsOpenedOnlyByWhoeverMayEditTheMount`).
103. `Api/Images/ImagesCalls.cs`, only through the API: before a file is sent the program asks for the largest one (`getDocumentStore`), which needs the Imaging module. Somebody without it could not keep a referral letter,
     a sheet, a treatment plan's archive, a perio chart or a task's attachment, which their own window lets them keep. **Fixed in the program**: refused that question for the missing right (403), the file is sent and the
     server decides; one it finds too large is refused in the words the program has for it, with the most when the server says it. Any other failure of the question stops the save, as before
     (`DocumentsRouteTests.WithoutTheImagingModule_TheFileIsSentAllTheSame`, `AFileThatTheServerFindsTooLarge_IsRefusedInTheSameWords`, `ALargestFileThatCannotBeRead_ForAnotherReason_StopsTheSave`).
104. `EFormFiller.FillFields` (`allergiesOther`, `problemsOther`): an eForm with a box for other allergies or problems could not be opened for a patient who has one whose definition no longer exists: the window stopped with an
     error. **Fixed in the program**: it is left out of the box, as one with a comma in its name is, and the import leaves it as it is (`EFormDbTests.Fill_AnAllergyAndAProblemWithoutADefinition_AreLeftOut`). The API must
     do the same in `fillEForm`.
105. `SheetFiller`, `[ExamSheet:...]` in a letter or referral: a combo box of the exam sheet in which nobody had selected anything (its value is the options alone, without a semicolon) stopped the letter with an error.
     **Fixed in the program**: nothing selected is blank, as the sheet itself shows it (`SecondaryInsStaticTextDbTests.PatientLetter_AComboBoxOfAnExamSheet_WithNothingSelected_IsBlank`). The same in `fillSheet`.
106. `SheetFiller`, `EFormFiller`: a number in square brackets in a static text or label, such as a year, was read as the field with that number. The text stayed as it was, but its data was read for nothing, and a debug build
     stopped. **Fixed in the program**: only a field's name is one (`StaticTextAndClaimFormRulesTests.StaticText_ANumberIsNoField`).
107. `SheetDataTableUtil.GetTable_ReferralLetterProceduresCompleted`: the grid of completed procedures in a referral letter looked for the provider with the procedure's number, so the column was empty or named somebody else.
     **Fixed in the program** (`SecondaryInsStaticTextDbTests.ReferralLetter_CompletedProcedures_NameTheirOwnProvider`).
108. `FormPatientForms`, Add eForm: the form was filled first and translated afterwards, so a translated label kept its words in square brackets, such as `[nameF]`. **Fixed in the program**: translated first
     (`EFormFiller.TranslateAndFill`; `EFormDbTests.Fill_InThePatientsLanguage_FillsTheTranslatedLabels`).
109. A consent form and a lab slip from the Treatment Plan module: the chosen procedures were looked up by their code, so `[treatmentPlanProcs]` and `[treatmentPlanProcsPriority]` named every planned procedure with that code (a crown
     on 14 for the one on 3), and the dates of the last exam, cleaning and X-rays were looked for among the chosen codes only. **Fixed in the program**: by the procedures themselves
     (`StaticTextData.GetForChosenProcs`; `SecondaryInsStaticTextDbTests.ChosenProcedures_OnlyThemselves_AndTheRestAsWithoutAChoice`).
110. `FormExamSheets`, Add: several exam sheets could be chosen, but only the last one opened and the others were dropped without a word. **Fixed in the program**: one is chosen at a time.
111. A mount that another computer deleted opened as an empty one, and its drawings were asked for with the number 0: those of every patient's single images. **Fixed in the program** ([READS-IMAGES](../port-notes/READS-IMAGES.md)
     B1; `BPROCTests/MountGoneDbTests`).
112. Letter merge took each field's highest value over all referrals and treatment plans, so one letter could mix two people. **Fixed in the program** (READS-IMAGES B2;
     `ChartLetterDbTests.LetterMergeValues_AreOfOneReferral_AndOfOneTreatmentPlan`). `getLetterMergeData` answers by the same rule.
113. Images in a category that was hidden later were missing from the patient's list. **Fixed in the program** (READS-IMAGES B3; owner, 2026-12-27: "Yes, show them"; `BPROCTests/HiddenImageCategoryDbTests`): they show under
     its name, marked as hidden, and nothing new is filed there.
114. Images of the same time, drawings, the unmounted images of a mount and a questionnaire's answers had no fixed order. **Fixed in the program** (READS-IMAGES B4; `BPROCTests/MountGoneDbTests`).

What the program does otherwise than the API, found by the API's trial (2026-12-26). **Fixed with the move**, not in the program:

92. `B/Bridges/Pearl/Pearl.cs`: `DateTChecked` of a request is never written.
93. A slot whose `ItemOrder` is 0 has the mark of a text item (made by an earlier version): the program numbers it nowhere.
94. `F/FormSheetFillEdit.cs`: OK writes `DateTSheetEdited` when nothing was changed; another computer that has the sheet open is then asked whether to write over a change that nobody made.
95. `DI/ScreenGroups.cs` `Delete`: the `screenpat` rows of the group stay.
96. `F/FormPatientForms.cs` (Copy): `DateTimeSig` of the original's signature stays on the copy, whose box is empty.
97. eForm layouts: a duplicate, an import and a delete send no signal for the translations or the layouts, nor does a dashboard that is made from one of the old kind. As 22.
98. `DI/Sheets.cs` `ClearFromTerminal`: Done in the kiosk sends no signal, so the Kiosk Manager of another computer goes on listing the patient's sheets.
99. `ImagingCapture/Save` (X-ray, photo, unassigned capture): the slot is looked at when the session begins or before the save, not in the save, so an image that another computer put there meanwhile shares it with the new
    one; the mount shows one of the two.
100. `FormSheetFillEdit` `TryToSaveData`: a save wrote the window's older note, name, date, patient and kiosk number over newer ones, so a colleague's note was lost and a form that was finished could come back into the kiosk's queue.

**The owner's rules of 2026-12-22 for changing images.** The API asks the same (`placeMountImages`, `takeImageOutOfMount`, `splitMount`, `dropImageIntoMount`, `imagedraws`):

- Drawing on an image needs Image Edit, and Signed Image Edit on a signed image (3.6).
- **Unmount and Remount** need Image Edit too, as dragging an image between slots does (answer: "Yes"): Image Edit for the mount's date, and Signed Image Edit when an image that moves is signed, for Remount also
  the one it takes the slot of. Without them the usual message, and nothing changes. The toolbar's button and the unmounted bar's are the only ways besides the drags, Save as Single Image, Split, Group and Drop,
  which asked already.
- **Retake** in a mount follows the same rule (answer: "Yes, same rule"): beside Image Create, Image Edit for the mount's date, and Signed Image Edit when the image taken out of its slot is signed.
  It is asked before the capture starts, never after an exposure: in the module (the unmounted bar's button and "Retake X-ray..."), again on the stored image before the capture session opens, and at Retake in a
  running X-ray or camera session. Without them nothing is opened, enabled or moved, and an exposure already on its way goes into its own slot. The new image is saved without a further question
  (`retakeMountImage` checks the image that leaves the slot; saving the new one needs Image Create alone). The plain Mount/Acquire loop fills empty slots only; its Retake button is the module's.
- A sheet that is signed, by the practice for example, can only be signed in the kiosk, not filled in or changed (answer: "Yes"; bug 19).

## 10. Questions for the owner

**Answered (owner, 2026-12-22)** ([decision](../decisions/owner-questions.md#the-questions-of-wave-3-the-wiki-and-image-storage-2026-12-22)): 2 and 3 as recommended. **1: no: the API itself works with Dropbox and SFTP**, so it writes and checks the file there as in the practice's own folders, and the
program writes no file and no row directly. **4: no: the transfer between offices is redesigned and made to work**, a design of its own; the present one is not moved.

1. **Images in Dropbox or on an SFTP server.** The API reaches only the practice's own folders (or the database). Recommendation: keep them working: the program goes on writing
   the file there, the API writes the row without checking the file, and says so.
2. **An X-ray series while the API is away.** Recommendation: the session goes on; each image waits on that computer and is saved by itself when the API is back. The alternative
   is today's pause after each failed save.
3. **Drawings on an image** need no permission today, on a signed image neither. Recommendation: Image Edit, and Signed Image Edit for a signed image, as for every other change;
   no log line per stroke.
4. **Central Manager's patient transfer** can no longer be finished in the receiving program and writes into another site's database. Recommendation: remove it; a transfer
   between sites would be a new design between two APIs.

Decided, not asked: Unlock of a signed sheet or eForm needs what editing it needs, and the API logs it with the save (`Signatures cleared: <Description> from <date>`); deleting a
signed eForm stays possible with eForm Delete, and stays logged.

## 11. Tests to keep or add

- Keep: `tests/ImagingCaptureTests`, `ImagingDeviceManagerTests` (journal, quarantine, launcher, retake), `ImagingTests`, `BIMGTests`, `M2IMGTests`, `SheetTests`,
  `M2SHEETSTests`, `EFormTests`, `ChartLetterTests`, `SignatureTests`, `BDBMTests` (Base64), `VPEARL1Tests`, `S0FTests` (thumbnails, EOB files).
- **File and row:** stop after each step of 4.1 and 4.2 (allocated, part written, renamed, recorded, answer lost), then retry and run the 24-hour job: always one row and one
  file. Two computers: Images opened between file and row adopts nothing.
- **Capture with the API away** (stand-in answering nothing, 503, slow): a series of 18, the program killed in the middle; after the restart all 18 in their slots, none twice,
  none in the quarantine; a slot filled meanwhile gives an extra.
- **Signed forms:** for each way of 3.10 and 3.11 one test that the API refuses or clears; a sheet and an eForm signed by the present program open valid after a save through the
  API, and the other way round, with parameters, all three line ends, an electronic and a Topaz text (`tests/TopazStandIn`).
- **Golden log lines:** every row of 3.3, 3.5, 3.9, 3.13 word for word, program against API.
- **Whole lists:** a missing or empty `Fields` or `Items` is refused; field numbers of a sheet never change; deleted fields take their translations.
- **Move:** an X-ray with teeth, note, signature, filters, drawings and a pair partner arrives complete, with the same number.
- `DirectWriterTests` for the 17 tables with the area on; no `Documents.Update` after `Import`.
