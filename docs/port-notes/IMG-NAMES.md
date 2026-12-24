# IMG-NAMES: a stored file name is checked before the file is used

Date: 2026-12-24. No schema change, no setting, no layout change.

A record names its file: a document, the scan of an EOB, an e-mail's attachment, a sheet's image; a patient's record names the image folder. The program joins that name to the folder. It now checks the name first,
for every use of the file: open, thumbnail, export, copy, e-mail, print, move, save and delete, in a folder and in cloud storage alike.

## The rule

`PathInside` (`CodeBase/Utilities/PathInside.cs`) is the one check. The folder keeps its spelling (a share, a separator at its end, `/`), and the path must lie in it.

| Method | The name | For |
|---|---|---|
| `IsFileName`, `GetFilePath` | the plain name of one file or folder: not blank, no `\`, `/` or `:`, no control character, not only dots and spaces, not a name Windows keeps for a device (`NUL`, `COM1`, with an extension too) | files the program names |
| `GetPathBelow` | a plain name, or one with folders of its own before it (`sub\logo.png`), each part a plain name | files people put into a folder |
| `GetPath` | a relative path that ends inside the folder | the entries of an archive (`ODZip.GetSafeExtractPath`) and stored lab messages (`MedLabs.GetMessagePath`), unchanged in what they answer |

Everything else a name can hold is allowed: letters of any language, digits, spaces, parentheses, two dots in a row, any length.

`StoredFiles` (`OpenPmsDentalBusiness/Imaging/StoredFiles.cs`) applies it to the records; the program's code gets its paths there:

- **A plain name:** documents, EOBs, amendments and their thumbnails; the image in the patient's folder a sent claim attachment names; the patient's image folder; attachments of maintenance records; the file of an
  invoice in Accounting that is kept in the database; the file of a printer that prints to files.
- **A plain name, or one in the `In` or `Out` folder the program makes:** attachments of e-mails, of e-mail templates and of claims (`StoredFiles.IsAttachName`).
- **A name that may have folders of its own:** images of sheets and their layouts, claim forms' images, images of wiki pages and of e-mails, letter templates and their data files, plug-ins, the Trophy folder of a
  patient, the folder of the custom reports.

## When a name does not follow it

- **Opening, exporting, copying, e-mailing, saving:** nothing is read or written. The message is "The file cannot be opened: the name stored for it is not the name of a file.", or the one the window has for a file it cannot
  open. A thumbnail shows "not available"; an image field of a sheet or a claim form stays blank, as for an image that is not there.
- **Move to Patient:** nothing is moved. **Billing:** the statement is skipped, the others go on. **Edit MedLab:** the file is counted as not moved.
- **Delete:** the record goes, no file is touched; also in Database Maintenance's clean-up of e-mail attachments without a message.
- **The patient's folder:** it is not made or opened; the Imaging module says so, the Chart and Family modules show no pictures.
- **The log** (`StoredFiles`) gets one line with the record's number (`DocNum 12`), never the name.

A blank name is a record without a file, as before; in cloud storage nothing is asked for it any more.

Beside it: a patient whose folder cannot be opened no longer leaves the folder of the patient before in the Chart and Imaging modules. An image whose name has an apostrophe is shown in the wiki and in e-mails, and an
image of that kind sent with a claim is found. View Data in Letter Merge opens the file Print makes when the letter merge path has no separator at its end.

## Names that were always made

All of them work as before (`StoredFileNameDbTests`, `StoredFileNameOtherDbTests`, `PathInsideTests`): the patient's letters with the document's number (`Documents.GenerateUniqueFileName`), an `x` before a name that is
taken, a number after it, the date and number of an EOB, an amendment or an attachment, the names of sheets, treatment plans, letters and kiosk photos, Trophy and TigerView files, and whatever name a file in the
patient's folder has when Images finds it there.

**To see it in a database:** [tools/check_stored_file_names.sql](../../tools/check_stored_file_names.sql) counts the stored names the program does not use, table by table. It only reads and shows no names.

## Tests

`tests/ImagingTests`: `StoredFileNameDbTests` (documents, EOBs, amendments, the patient's folder, cloud storage; open, export, save, move, copy, delete; the database check against the rules), `StoredFileNameOtherDbTests`
(attachments, sheets, wiki, e-mails, maintenance) and `PathInsideTests`. `ODZipTests` and `LabOrderBugsDbTests` hold the two methods that share the check.
