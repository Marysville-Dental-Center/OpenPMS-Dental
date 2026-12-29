# BUGS-IMAGES: the bugs of the images, sheets and forms inventory

The bugs of [api-images-forms.md](../specs/api-images-forms.md), section 9, sorted on 2026-12-22 so that none is fixed twice: those that lose data, spoil a signature or skip a permission are
fixed in the program; faults of saves the OpenPMS API replaces are fixed there. Section 9 says for each what the program does now, or what the API must do. With them, the owner's rule of the same
day for drawings ([decision](../decisions/owner-questions.md#the-questions-of-wave-3-the-wiki-and-image-storage-2026-12-22)).

## Fixed in the program

Files: `DI/` is `OpenPmsDentalBusiness/Data Interface/`, `B/` the rest of that project, `CI` is `ControlImages`, `CID` `ControlImageDisplay`. Tests by class.

| Bug | What changed | Files | Test |
|---|---|---|---|
| 1, 33 | Move to Patient keeps the row and everything on it; files copied, compared, then the rows, then the old files. Paste copies all but the signature | `B/Imaging/ImageTransfer.cs` (new), `DI/Documents.cs`, `DI/DocumentPairs.cs`, `CI`, `CID` | `ImageTransferDbTests`, `DocumentPairDbTests` |
| 2 | A move is refused for a task, lab order, sheet, statement or signed treatment plan; logged in the right charts | the same, `DI/Sheets.cs`, `DI/TreatPlans.cs` | `ImageTransferDbTests` |
| 6 | The program's own PDFs and letters: no empty row, a log line | `B/Imaging/ImageStore.cs`, `FormSheetFillEdit`, `ControlTreat`, `FormLetterMerges`, `FormRpServiceDateView` | `ImageBugsDbTests` |
| 9 | The brightness slider: permission, log, only its columns | `B/Imaging/ImageEnhance.cs`, `CI`, `CID` | `ImageBugsDbTests` |
| 10, 29 | A drag to another category needs Image Edit; the mount that was dragged | `CI`, `ImageSignaturePermissions.cs`, `DI/Mounts.cs` | `ImageBugsDbTests`, `WiringTests` |
| 11, 37 | Files dropped on the list need Image Create; one in use does not stop the others | `CI` | `WiringTests` (source) |
| 12 | Mount Info: permission, no later date, log, only what changed; Layout the same permission | `FrmMountEdit`, `DI/Mounts.cs` | `ImageBugsDbTests` |
| 13, 36 | Change Patient is saved, and logged by the save; Delete is logged in the chart the form is in | `FormSheetFillEdit`, `FrmEFormFillEdit`, `DI/Sheets.cs`, `DI/EForms.cs` | `SheetFillWindowDbTests`, `EFormMoveAndCutDbTests` |
| 14 | An eForm's answers are formatted before it is sealed, and never when it keeps an earlier signature | `DI/EForms.cs`, `CtrlEFormFill`, `FrmEFormFillEdit` | `EFormSignatureSaveTests` |
| 16 | A cut eForm field is deleted; translations go with a paste | `FrmEFormDefEdit`, `DI/EFormFieldDefs.cs`, `DI/LanguagePats.cs` | `EFormMoveAndCutDbTests` |
| 17, 34 | A sheet's patient image is saved with the sheet; its window's Cancel cancels | `FormSheetFillEdit`, `DI/SheetFields.cs` | `SheetFillWindowDbTests` |
| 18, 19 | Add Field on a locked sheet; no Unlock in the kiosk, empty signature boxes stay open | `FormSheetFillEdit` | `SheetFillWindowDbTests` |
| 20 | Print, PDF, E-mail and To Kiosk ask before writing over another computer's changes | `FormSheetFillEdit`, `DI/Sheets.cs` | `SheetFillWindowDbTests` |
| 23 | Paste of a bitmap that fails stops there | `CID` | none: one missing `return` |
| 25 | A photo or X-ray whose save fails is kept on the computer | `ImagingCapture/Save/UnsavedImageKeeper.cs` (new), `ImagingDeviceManager/Capture/CaptureQuarantine.cs`, `CI` | `UnsavedImageKeeperTests`, `CaptureQuarantineKeepTests` |
| 26 | The PDF of an unassigned lab always in `MedLabEmbeddedFiles` | `B/HL7/MessageParserMedLab.cs` | `ImageBugsDbTests` |
| 30, 31 | Erasing a drawing or changing a screening chart clears the signature; a sheet that opens signed gets no text box | `FormSheetFillEdit` | `SheetFillWindowDbTests` |
| 32 | An eForm signature that shows as invalid is not erased by a save | `B/UI/SignatureBoxSaves.cs` | `EFormSignatureSaveTests` |
| 35 | A mount shown on a sheet cannot be deleted | `CID`, `DI/Sheets.cs` | the check: `ImageTransferDbTests` |

## Drawing needs Image Edit

`ControlImageDisplay.IsAuthorizedToDraw`: Image Edit for the image's date, and Signed Image Edit on a signed image; on a mount, its date, and Signed Image Edit when one of its images is signed. Asked
when a drawing tool or Set Scale is picked and at every mouse down with a tool, which every added, changed or deleted drawing begins with, and before the AI annotations are deleted. Without it: the
message the other tools show. The drawing toolbar still opens (it also filters the AI layers), with no tool picked; Measure shows lengths to anybody and writes them only with the permission.
`ImageDrawPermissionDbTests` uses every tool on the display itself.

## Unmount and Remount need Image Edit

`MountRegroup.Unmount` and `Remount`, called by the toolbar's and the unmounted bar's buttons, ask what dragging an image between slots asks: Image Edit for the mount's date, and Signed Image Edit when an
image that moves is signed. Without them the usual message, and nothing changes. The drags between slots and into the mount, Save as Single Image, Split and Group asked already; there is no menu item or key for either.
With it, bug 38. `ImageBugsDbTests` (`UnmountAndRemount_...`), which fails with the check taken out, and `WiringTests`.

## Retake needs the same

The module's Retake asked Image Create and Image Edit, but not Signed Image Edit, and without the mount's date, so a user whose Image Edit has a date limit was refused for every mount, today's too. In a running
X-ray session it asked nothing, and the camera session's asked Image Delete only. Each now asks `ImageSignaturePermissions.IsAuthorizedToEditMount`, before anything is captured:

- `ControlImages.RetakeInMount` (the unmounted bar's button and "Retake X-ray..."), with the usual message, before a device is chosen;
- `CaptureSessionLauncher`, on the image as it is stored then, before the session's window opens;
- `CaptureSessionController.Retake` (a slot chosen in the running session, the X-ray just taken, and the Start of a session opened for a retake), with the reason in the red strip. The sensor is not
  enabled for the slot, and an X-ray of the enable that runs goes into its own slot. No query and no question: the user's permissions are in memory;
- the camera session's Retake (right-click and Ctrl+Z), which still needs Image Delete too.

Saving the new image asks nothing more, so it cannot be refused after the exposure; a save that fails keeps the X-ray as before. An X-ray just taken into a mount past the date limit cannot be retaken without the
permission either: the rule goes by the mount's date.

Tests: `RetakePermissionDbTests` of `ImagingCaptureTests` (the X-ray session, 5) and of `BPROCTests` (the module and the camera session, 4), three in `CaptureSessionRetakeTests`, one in `CaptureSessionLauncherTests`.
With the checks taken out 11 of the 13 fail; the other two are the allowed retake of the X-ray session and that it is asked once. Targeted gate (full build; `ImagingTests` 220, `ImagingCaptureTests` 1,037,
`BIMGTests` 28, `ImagingDeviceManagerTests` 637, `BPROCTests` 114, `ProjectFileTests` 172, `NoHqTests` 147): 2,355 tests, 2,344 passed, 11 skipped, none failed.

## Findings of a moved image

2026-12-23: bugs 39 to 46 of section 9, which has the exact rule. The AI findings of an image in a mount are stored in the mount's coordinates, so whatever changes where or how the image shows must change
them too. Before, only Remount and a drop did, and those without the image's rotation, flip and crop. A finding could so be seen over an empty slot or over another tooth.

**One function**, `MountRegroup.TryGetPlaceChange`: from an image's old place (mount item, crop, rotation, flip; none for a single image) to its new one, as `ControlImageDisplay.DrawMountOne` and `MountHelper` draw it.
`MountRegroup.MoveAiDrawings` applies it to the stored findings. Who calls it:

| What moves the image | Where |
|---|---|
| Drag and swap between slots, Adjust (also within a slot), Flip, Rotate, Size | `ControlImageDisplay.MoveFindings` |
| Remount, Group, Drop, Save as Single Image, Split; Move to Patient of a pair | `MountRegroup`, `ImageTransfer.PlanOutOfMount` |
| Paste | `ImageTransfer.CopyDrawings` |
| A slot moved or resized in Layout or in the item's window | `MountRegroup.UpdateMountItem` |
| Rotate in an X-ray or camera session | the stores' `UpdateDocument`, `MountRegroup.MoveAiDrawingsAfterTurn` |
| Unmount; Retake in both sessions | nothing to write: the unmounted item has the slot's place and size (`MountPlacement.CreateUnmountedItem`) |
| An AI answer that comes when the image is elsewhere, or shows otherwise, than when it was sent | `Bridges/Pearl/Pearl.cs`, `SetPlaceNow` |

- **Shown:** an image's findings only while it is in a slot, and only within the slot, like the image (`MountRegroup.IsShownInMount`): on the display, under the pointer, and on the picture for claims and sheets. On a single image
  only drawings with `MountNum` 0.
- **An image whose size cannot be read:** it moves as before; its findings are not put on a guessed place. Section 9 says how they are kept. The log names the document's number.
- `ImageStore.GetImageSize` gives the image's own size, never turned, DICOM too, and `Size.Empty` when it cannot be read (it gave 1 x 1 for both). A grid's slot turns it itself.
- `ImageDraw.GetTextPoint` reads negative numbers: a label that the crop hides can lie beyond the mount's edge. A text dragged by hand stops at the edge, as before.
- **Pairs:** the findings are on the working image, which is in the slot; the 16-bit original is not in the mount and is not touched.
- A person's drawings are as before: on the image they stay on it, on the mount they stay where they were drawn, also when the image under them is dragged away.

**Findings stored before this** are not changed. Those outside their image's slot can be found; the numbers are enough to open the images:

```sql
SELECT d.DocNum,d.MountNum,COUNT(*) AS Findings,MIN(doc.MountItemNum) AS MountItemNum
FROM imagedraw d JOIN document doc ON doc.DocNum=d.DocNum LEFT JOIN mountitem mi ON mi.MountItemNum=doc.MountItemNum AND mi.MountNum=d.MountNum
WHERE d.ImageAnnotVendor<>0 AND d.MountNum>0 AND (mi.MountItemNum IS NULL
 OR CAST(SUBSTRING_INDEX(IF(d.DrawType=0,d.DrawText,d.DrawingSegment),',',1) AS DECIMAL(12,1)) NOT BETWEEN mi.Xpos-1 AND mi.Xpos+mi.Width+1
 OR CAST(SUBSTRING_INDEX(SUBSTRING_INDEX(IF(d.DrawType=0,d.DrawText,d.DrawingSegment),';',1),',',-1) AS DECIMAL(12,1)) NOT BETWEEN mi.Ypos-1 AND mi.Ypos+mi.Height+1)
GROUP BY d.DocNum,d.MountNum
```

It looks at the first point of each finding. Before this version every row it lists is misplaced (dragged, swapped or retaken images); from this version on, an image with a crop can be listed rightly, for what its crop hides. It
**does not** find those that are off but still within the slot (turned, flipped or cropped in the mount), nor those of single images that came out of a mount turned or cropped. An automatic repair is not safe: the crop an image had
before a drag was not kept, and nothing says whether it was turned before or after its findings came. The safe way is, per image, Delete annotations and Send to Pearl again. On the screen the listed ones no longer show, since a
finding shows only within its image's slot.

Tests: where a finding must be is told by the program's own drawing of a picture with two marks (`tests/Shared/FindingPicture.cs`), not by a second formula. `MountRegroupTests` (the function at 0, 90, 180, 270, 30 and 358 degrees,
flipped, cropped, not square, in, out, and between all of them), `MountFindingsDbTests`, `MountFindingsMoveDbTests` (`BPROCTests`, on the display itself), `PhotoSessionDbTests`, `CaptureSessionRetakeTests`,
`PearlSendDbTests`. Run on the code before the fixes, 13 failed: five of
`MountFindingsDbTests`, all of `MountFindingsMoveDbTests`, and one each of `PhotoSessionDbTests`, `CaptureSessionRetakeTests` and `PearlSendDbTests`. The slot moved in Layout and the size of a
DICOM file are new functions; their tests fail with the fix taken out. `ImageTransferDbTests` had pinned a finding at the old, wrong place of an image that is turned, flipped and cropped; corrected.

Targeted gate (full build with analyzers, 11 suites): 4,670 tests, 4,634 passed, 36 skipped, none failed.

## Screenings, eForm layouts, pictures for claims

2026-12-24: bugs 49, 50, 51 and 55 of section 9.

- **49**: `Screens.CreateNextSheet` makes the sheet of the next anonymous person; `FormScreenGroupEdit` saved one sheet again and again. `ProcedureBugsDbTests` enters two persons in the windows themselves (`WindowRig.Run`
  takes a function for the windows that open).
- **50**: `EFormDefs.GetInUseText`, asked by the designer's Delete and by `EFormDefs.Delete`, which throws. `EFormMoveAndCutDbTests`.
- **51**: `ClaimAttachDicom.BuildClaimAttachFile` must be given the saved filters. `ProcedureAttachmentsClaimDbTests`.
- **55**: `ImageHelper.ApplyDocumentSettingsToImage` had a window function of its own; now `ApplyColorSettings`. `ClaimAttachImageTests`, and the golden pictures `claim-window-0-300-grey8` and `claim-window-50-300-grey8`.
- The [golden pictures](../develop/golden-pictures.md) in `tests/GoldenPictures`, for the OpenPMS API and for these.

Each test failed before its fix. Targeted gate (full build with analyzers, 11 suites): 4,609 tests, 4,574 passed, 35 skipped, none failed.

## Drawings on a screen that is not at 100%

GDI+ measures a font in points as large as it draws it on the same `Graphics`, at any scale of the screen. `ControlImageDisplay` enlarged that measure by the screen's scale once more: the background of a text, a measurement's
while it is dragged (on an image and on a PDF), the number of an empty slot, and the areas in which the tools find a text. The box with a finding's words was scaled as a whole; now only its margins and its widest line are. The
number of an upright slot was divided by the program's zoom, though a mount isn't enlarged by it. At 100% the pictures are the same; a text is found by the size in which it is drawn, a pixel or two different from before.

The words of the WPF toolbar in Images and in View EOB grew with the program's zoom twice: with the font of their host, and with the toolbar's own `LayoutTransform`. The toolbar has the theme's font now, and only the transform enlarges it.

**Left:** the font of a text drawing is in points, so on an enlarged screen it covers more of the image than on another computer. That is how the drawings are stored, and changing it would change every one that is there.
Tests: `BPROCTests/ImageDrawPermissionDbTests` ("At any scale of the monitor"), `OpenPmsApiTests/ImagesModuleTests.TheToolbarsWords_GrowWithTheZoom_Once`, and `UX5` of the window checks: the real main window of a program that starts at 150%.

## Fixed in the API, not in the program

3, 4, 5, 7, 8, 12 (the Layout window), 15, 16 (Duplicate's translations), 21, 22, 24, 28, 45 (all or nothing), 46, 52, 54.

## Left

- 27: the owner wants a new design of the transfer between offices.
- 26: PDFs already written to a temporary folder are not brought back; with cloud storage an unassigned lab's PDF still stays there until that store comes with the API.
- 20: Print, PDF, E-mail and To Kiosk still save without the required fields, as before.
- `DocumentPairs.CopyPairsToPatient` is removed, and a paste brings drawings along: [IMG-DISP-2](IMG-DISP-2.md) and [B-IMG](B-IMG.md) describe the program before this.

## Answered by the owner (2026-12-22)

- Unmount and Remount need Image Edit: "Yes", built (above).
- Retake of an X-ray in a mount: "Yes, same rule", built (above).
- A sheet the practice signed can only be signed in the kiosk, its open answers not filled in: "Yes", as built.

## Tests

New: `ImageTransferDbTests` (11), `ImageBugsDbTests` (7), `EFormSignatureSaveTests` (4, on the real fill control and signature box), `EFormMoveAndCutDbTests` (2), `UnsavedImageKeeperTests` (4, with a
store that fails), `CaptureQuarantineKeepTests` (2), `SheetFillWindowDbTests` (7) and `ImageDrawPermissionDbTests` (3), both on the windows themselves. Changed with the behaviour they pinned:
`DocumentPairDbTests` (the move), and in `WiringTests` of `BIMGTests` and `ImagingTests`, `SlotGuideWiringTests` and `M2ClipboardTests` the paste and the drag.

With the fixes taken out once, 26 of them failed: bugs 1 (paste), 2, 6, 9, 10, 12, 13, 14, 16, 18, 19, 20, 25, 26, 30, 31, 32, and the drawing rule. Not proved this way: the move of 1, whose former
code is gone, 11 (source), 17 and 34 (the window's direct writes are removed), 23, 29, 35 to 37.

The drawing tests at first passed for a wrong reason (the display was in Crop, whose own check answers first), which that run showed; corrected, and both fail with only the drawing check taken out.

The gate (full build with analyzers, 38 suites): 4,517 tests, 4,378 passed, 138 skipped, 1 failed: `ProjectFileTests`, `DirectWrites_AreExactlyThoseOfTheList_...`, expected:
`tests/ProjectFileTests/DirectWriters.tsv` is written anew when the tracks are joined. `document` and `mount` each have one SQL write more (`Documents.MoveToPatient`).

Unmount and Remount, afterwards, targeted (full build; `ImagingTests` 220, `BPROCTests` 82, `BIMGTests` 28, `VPEARL1Tests` 23, `NoHqTests` 147, `ProjectFileTests` 172): 672 tests, 670 passed, 1 skipped,
1 failed, the same expected one.

## Proposed lines for the release notes

- Move to Patient keeps everything on the image: teeth, provider, date, note, signature, filters, drawings. It is refused, with the reason, for an image attached to a task or lab order, shown on a
  sheet, or belonging to a statement or a signed treatment plan.
- Pasting an image or mount copies everything on it but the signature, drawings too (not after Copy without drawings), and also works with images stored in the database.
- Drawing on an image needs Image Edit, and Signed Image Edit on a signed image.
- Unmount and Remount need Image Edit, and Signed Image Edit for a signed image; Remount no longer shifts the drawings made on the image itself.
- The brightness and contrast slider, dragging an image or mount to another category, and Mount Info need Image Edit and are in the Audit Trail; dropping files on the image list needs Image Create.
- A photo of the Video window or an X-ray that cannot be saved is kept on the computer: file it from Camera, Unsaved photos, or from Unassigned captures in Setup, Imaging Devices.
- eForms: a form signed after a phone number or SSN was typed no longer opens with "Invalid Signature", and saving a form signed earlier leaves its answers and signature exactly as they are.
- eForms and sheets: Change Patient is saved by itself, and is in the Audit Trail only when it was saved.
- eForm setup: a field that was cut no longer comes back after Save, and keeps its translations when pasted.
- Sheets: a signed sheet cannot be unlocked or changed in the kiosk; a signature box that is still empty can be signed there.
- Sheets: Add Field asks to unlock a signed sheet first; changing a patient image is undone by Cancel; erasing a drawing clears the signature.
- Sheets: Print, PDF, E-mail and To Kiosk ask before writing over changes made on another computer.
- PDFs and letters the program saves to Images no longer leave an empty document behind when the save fails, and are in the Audit Trail.
- A mount shown on a sheet can no longer be deleted.
- Lab results: the PDF of a lab without a patient is kept with the practice's images, so it can be attached later.
