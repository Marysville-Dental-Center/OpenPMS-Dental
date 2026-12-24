# IMG-NAMES: an image's file name is checked before the file is used

Date: 2026-12-24. No schema change, no setting, no layout change.

A record names its file: a document, the scan of an EOB, an amendment, a sent claim attachment; a patient's record names the image folder. The program joins that name to the folder. It now checks the name first,
for every use of the file: open, thumbnail, export, copy, e-mail, print, move, save and delete, in a folder and in cloud storage alike.

## The rule

`PathInside` (`CodeBase/Utilities/PathInside.cs`) is the one check:

- **`IsFileName`:** the plain name of one file or folder: not blank, no `\`, `/` or `:`, no control character, not only dots and spaces, and not a name Windows keeps for a device (`NUL`, `COM1`, with an extension too).
  Everything else is allowed: letters of any language, digits, spaces, parentheses, two dots in a row, any length.
- **`GetFilePath`:** the folder and the name, joined as before, so the folder keeps its spelling (a share, a separator at its end, `/`). It must also lie in the folder.
- **`GetPath`:** the same for a relative path, which an entry of an archive and a stored lab message have. `ODZip.GetSafeExtractPath` and `MedLabs.GetMessagePath` go through it, unchanged in what they answer.

`StoredFiles` (`OpenPmsDentalBusiness/Imaging/StoredFiles.cs`) applies it to the records. `ImageStore`, `ImageTransfer`, `Documents`, `EobAttaches`, the claims' and sheets' code and the windows get their paths there.

## When a name is not one

- **Opening, exporting, copying, e-mailing, saving:** nothing is read or written. The message is "The file cannot be opened: the name stored for it is not the name of a file.", or the one the window has for a file it cannot
  open. A thumbnail shows "not available"; a sheet's image field stays blank.
- **Move to Patient:** nothing is moved. **Billing:** the statement is skipped, the others go on. **Edit MedLab:** the file is counted as not moved.
- **Delete:** the record goes, no file is touched.
- **The patient's folder:** it is not made or opened; the Imaging module says so, the Chart and Family modules show no pictures.
- **The log** (`StoredFiles`) gets one line with the record's number (`DocNum 12`), never the name.

A blank name is a record without a file, as before; in cloud storage nothing is asked for it any more.

Beside it: a patient whose folder cannot be opened no longer leaves the folder of the patient before in the Chart and Imaging modules.

## Names that were always made

All of them work as before (`StoredFileNameDbTests`, `PathInsideTests`): the patient's letters with the document's number (`Documents.GenerateUniqueFileName`), an `x` before a name that is taken, a number after it, the
date and number of an EOB or amendment, the names of sheets, treatment plans, letters and kiosk photos, Trophy and TigerView files, and whatever name a file in the patient's folder has when Images finds it there.

**To see it in a database:** [tools/check_stored_file_names.sql](../../tools/check_stored_file_names.sql) counts the stored names the program does not use. It only reads and shows no names.

## Not changed

E-mail attachments, with the files of claim attachments that are kept with them, have names with a folder of their own (`In`, `Out`) and are joined as before; so are the images of claim forms, sheets' layouts and the wiki.

## Tests

`tests/ImagingTests`: `StoredFileNameDbTests` (documents, EOBs, amendments, the patient's folder, cloud storage; open, export, save, move, copy, delete; the database check against the rule) and `PathInsideTests`.
`ODZipTests` and `LabOrderBugsDbTests` hold the two methods that now share the check.
