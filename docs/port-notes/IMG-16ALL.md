# Port note: IMG-16ALL (every X-ray keeps a 16-bit original)

Why: the owner's request of 2026-12-23 ([owner-questions.md](../decisions/owner-questions.md)). Design: [specs/xray-16bit-originals.md](../specs/xray-16bit-originals.md), whose
section 13 has the slices.

| Slice | State |
|---|---|
| 1. The places that cannot take a single DICOM image; Pearl | built |
| 2. 16 bits for every target | not built |
| 3. Recovery and Reassign at 16 bits | not built |
| 4. The originals set aside | not built |
| 5. Twain Multi | not built |

## Slice 1: a DICOM image outside a mount

Bugs with any DICOM image, an imported one too. Slice 1 stands alone: it can be released without the others.

1. **Sheets** (`SheetDrawingJob.DrawFieldImage`): a letter, referral or form with a DICOM X-ray printed, e-mailed and made its PDF with an empty field; it takes the picture the sheet's window shows
   (`ImageHelper.GetBitmapOfDocumentFromDb`).
2. **Print of a category** (`ControlImages.ToolBarPrintCategory`, `ControlImageDisplay.CreatePDF`): a DICOM was left out; it prints through its window, with its filters.
3. **The Chart's image strip** (`ControlChart`): a double-click opens a DICOM in Images; it was handed to Windows. `ImageHelper.IsPicture` says what the program shows as a picture.
4. **Copy** (`ImageCopyRules`): the temporary file for other programs is a JPG (an image in a mount: a PNG) and says so in its name; a DICOM is always drawn, so they get a picture. Pasting inside the
   program still brings the DICOM. An image that cannot be opened gives a message instead of an error.
5. **Export** (`ImageExportRules`): JPEG first, PNG, TIFF, BMP, as on the screen, or DICOM, the stored file; also for an image in a mount. It copied the DICOM whatever the name said. A name in
   capitals (`X-RAY.PNG`) was saved as a JPEG for every image (`ImageStore.SaveBitmap`).
6. **Pearl** (`Pearl.SetupPearlForSendingSingle`, `RadiographImport`): in a category set for automatic sending every X-ray is sent, 16-bit ones and 8-bit copies of them too, as the picture through its
   window (owner, 2026-12-23); the 16-bit file is never sent, nor an image in the unmounted bar, nor the original of a pair. The button applied the brightness and contrast of an image in a mount twice.

Tests: `SingleDicomDbTests` (the sheet printed and as PDF, Pearl's picture, export and copy names), `PrintCategoryDicomDbTests` (the PDF of a category), `ImageCopyRulesDbTests`, `RadiographImportTests`,
`CaptureRecoveryFilerTests`, `SessionCaptureToClaimTests`. The windows' own dialogs and the clipboard are not run; a source check holds them to the rules above.
