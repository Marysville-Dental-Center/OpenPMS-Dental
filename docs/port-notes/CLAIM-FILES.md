# Port note: CLAIM-FILES, PDF, Word, text and every common picture attached to a claim

Design: [claim-attach-files.md](../specs/claim-attach-files.md). The owner, 2026-12-20: "Unsupported attachement file in Edit Claim. Make
sure PDF, JPG, PNG, Word doc, all the most common types are supported." On cards: the OpenPMS API adds a PDF's pages; then "Why don't you
rename it to "Attached files", and allow not just images but also PDF, TIFF, etc to eb attached?" (decision record:
[owner-questions.md](../decisions/owner-questions.md#claim-files-pdf-word-and-other-files-attached-to-a-claim-2026-12-20)).

## What changed

- **Names** (`FormClaimEdit.designer.cs`, `FormImageSelectClaimAttach.designer.cs`, `OpenPmsApiClaimAttachments.TextImagesGo`): Attached
  Images is Attached Files, Attach Images is Attach Files, and their lines speak of files.
- **Every claim takes PDF, Word and text files** (`FormClaimEdit.AttachImages`): `CanAttachTxt`, `CanAttachDoc` and `CanAttachPdf`, which
  only Canadian attachments set, are set for every claim; `IsTextAsPdf` makes a text file a PDF when it is attached.
- **Import** (`FormImageSelectClaimAttach.butImport_Click`, `TryConvertImport`, `ImportFile`): the file window lists the kinds a claim takes
  (`ClaimAttachFiles.GetImportFilter`); a WebP, HEIC or HEIF photo is imported as a JPEG made by Windows' codecs, a text file (with
  `IsTextAsPdf`) as a PDF, each written under a folder of its own in the temporary folder and removed after; a kind not taken is refused
  with the list of kinds.
- **Attaching** (`SaveAttachment`, the new `WriteAttachment`): a text file in the patient's images is attached as a PDF; with
  `IsPagesAsPictures`, a PDF or TIFF is attached as its pages, one PNG each (`ClaimAttachPages`), "<file> page 2 of 3".
- **`ClaimAttachFiles`** (OpenPmsDentalBusiness/Imaging, new): the kinds, the text-to-PDF (PDFsharp, letter, Courier 10, wrapped) and the
  photo-to-JPEG (WPF's `BitmapDecoder`, which uses Windows' codecs) conversions, with their limits.
- **`ClaimAttachPages`** (OpenPmsDental/Misc, new): a PDF's pages drawn by PDFium (`PdfPagePictures`) and a TIFF's frames read by GDI+, as
  PNGs; at most 50 MB and 200 pages; a file that cannot be read whole is refused.
- **The OpenPMS API's connection** (`OpenPmsApiClaimAttachments`): `IsPrintable` takes .pdf, .tif and .tiff when the capabilities list
  Feature `AttachmentPages` on `/clearinghouse/mailings` (`IsAttachmentPagesServed`, `FuncIsAttachmentPagesServedOverride` for tests); Edit
  Claim sets `IsPagesAsPictures` while they do not. A Word document is refused with how to save it as a PDF.
- **What the API refuses to print although it prints pages** (2026-12-30; [design, section 3](../specs/claim-attach-files.md#3-on-the-openpms-apis-connection)):
  with the feature listed Edit Claim sets `IsPagesPrinted`, and `ClaimAttachPages.GetToAttach` makes pictures only of a fax of group 3
  (`TiffCompressions`), a PDF that may not be printed (`PdfPagePictures.GetFacts`) and a form whose entries have no pictures of their own
  (`PdfFormAppearances`). `OpenPmsApiClaimAttachments.NameAttachments` puts the file's name after the number in the API's refusal.
- **Corrected on 2026-12-30: a form's entries were on none of the pictures.** PDFium leaves a form's fields out of the page it draws (`FPDF_RenderPageBitmap`), also those that bring their pictures along; it
  draws them with a call of its own (`FPDF_FFLDraw`), which `PdfPagePictures` makes now, without any callback and without JavaScript. So a form that somebody had filled in went as an empty form wherever its
  pages went as pictures, and the small pictures of a scanned EOB that is one were empty too. A box whose ticked state has another name than Yes gets its cross under that name.
- **Corrected on the way:** a form whose entries have no pictures of their own was attached with the entries missing, and nothing said so; and a
  text file from the patient's images was made a PDF that Edit Claim then refused, while the API prints pictures only.

Nothing in the database changes; no fork step.

## Tests

- `tests/OpenPmsApiTests/ClaimAttachmentsTests.cs`: 3 new (the feature on and off, without a session, Word refused); the tests before keep
  the feature off.
- `tests/PdfLibraryTests/ClaimAttachRefusedTests.cs` (new, 11): the files that the API refuses, made in the test.
- `tests/PdfLibraryTests/ClaimAttachFilesTests.cs` (new, 10): the kinds, the text PDF, the photo JPEG, the PDF's and TIFF's pages, the
  limits and broken files.

## Gallery

G-CLAIM-FILES: Edit Claim's Attachments tab on its NEA/Manual page for the OpenPMS API and for another connection
(`FormClaimEdit#attach`, `OPMS_UI_CHATTACH_GALLERY_STATE=api` and `other`, FitGallery), and Attach Files (FB4cGallery,
`OPMS_FB4_GALLERY`), before and after, at 100% and 150%. Attach Files' before pictures are the approved G-FB4 ones byte for byte; nothing
is cut or moved, only texts change. Approved by the owner on 2026-12-21 (`approved.tsv`, after at b08eb492c).

## Not done here

- The OpenPMS API's printing of a PDF's and TIFF's pages: written in OpenPMS-Dental-API-Service, in a later version than the one in use
  ([design, section 4](../specs/claim-attach-files.md#4-the-openpms-apis-part)).
- Asking for the password of a PDF that needs one: it is refused with what to do, as before.
- A WebP or HEIC already in the patient's images (imported in the Imaging module) is not converted when attached; it is refused as before.
