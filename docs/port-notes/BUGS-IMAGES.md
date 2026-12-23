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

## Fixed in the API, not in the program

3, 4, 5, 7, 8, 12 (the Layout window), 15, 16 (Duplicate's translations), 21, 22, 24, 28.

## Left

- 27: the owner wants a new design of the transfer between offices.
- 26: PDFs already written to a temporary folder are not brought back; with cloud storage an unassigned lab's PDF still stays there until that store comes with the API.
- 20: Print, PDF, E-mail and To Kiosk still save without the required fields, as before.
- Unmount and Remount ask no permission: not a bug of the list; see the choices below.
- `DocumentPairs.CopyPairsToPatient` is removed, and a paste brings drawings along: [IMG-DISP-2](IMG-DISP-2.md) and [B-IMG](B-IMG.md) describe the program before this.

## Choices for the owner

- Unmount, Remount and dragging an image between slots move images without Image Edit (dragging asks it, Unmount and Remount do not).
- A sheet the practice signed and sent to the kiosk: the patient can sign it, but no longer fill in answers that were left open.

