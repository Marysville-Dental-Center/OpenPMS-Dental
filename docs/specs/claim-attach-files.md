# Files attached to a claim: PDF, Word, text and every common picture (CLAIM-FILES)

Status (2026-12-30): **built** in the program ([port note CLAIM-FILES](../port-notes/CLAIM-FILES.md)); the OpenPMS API's part (a PDF's
and a TIFF's pages printed with the claim) is written there and comes with a later version of it; the program goes by the feature it lists.
Owner decisions:
[owner-questions.md](../decisions/owner-questions.md#claim-files-pdf-word-and-other-files-attached-to-a-claim-2026-12-20).

## Why

Edit Claim's **Add** under **Attached Images** opened **Attach Images**, which took pictures only for a claim that is not Canadian: a PDF, a
Word document or a text file was refused with "The file does not have a valid format. Please try again or call support." Staff attach
narratives, perio charts and referral letters as PDF or Word files, and photos from a phone as HEIC or WebP. The owner asked that PDF, JPG,
PNG, Word and "all the most common types" be accepted, then that the box be named for files, not images.

On the OpenPMS API's connection, the API prints the attachments after the claim form when it mails or faxes the claim. It prints JPEG, PNG,
BMP and GIF pictures; a PDF or TIFF fails the claim (CH-ATTACH, [clearinghouse-followups.md](clearinghouse-followups.md), section 9).

## 1. Names

| Before | After |
|---|---|
| Edit Claim, Attachments, NEA/Manual and Canadian: **Attached Images** | **Attached Files** |
| Its line for another connection: "These images will NOT be automatically sent with an electronic claim." | "These files will NOT ..." |
| Its line for the OpenPMS API: "Images in this list go to the payer ..." | "Files in this list go to the payer ..." |
| The window **Attach Images** | **Attach Files** |
| Its hint: "Click a picture to select it, ..." | "Click a file to select it, ..." |

No new element ([ui-organization.md](ui-organization.md)): the texts of Edit Claim's attachment box and of its window change.

## 2. The files Attach Files takes, for every claim

| Kind | Extensions | Attached as |
|---|---|---|
| Pictures | .jpg, .jpeg, .png, .gif, .bmp, .tif, .tiff (and the other pictures the Imaging module reads) | as before |
| Phone and web photos | .webp, .heic, .heif | a JPEG made from it when imported (Windows' image codecs; a message says to save it as a JPEG when Windows has no codec for it) |
| PDF | .pdf | as it is (section 3 on the OpenPMS API) |
| Word | .doc, .docx | as it is (section 3 on the OpenPMS API) |
| Text | .txt | a PDF made from it (letter pages, Courier 10 points) |
| DICOM | .dcm | as before (CLAIM-DCM) |

Before, only Canadian attachments allowed PDF, Word and text files (Open Dental's `CanAttachTxt`, `CanAttachDoc`, `CanAttachPdf`); Edit
Claim now sets them for every claim. **Import**'s window lists these kinds first. A kind not listed is refused with the list of kinds a claim
takes, in place of "The file does not have a valid format". Canadian attachments keep a text file as it is.

Limits (the files are untrusted): a text file at most 1 MB, a photo at most 50 MB, a PDF or TIFF split into pages at most 50 MB and 200
pages; a file over a limit, or one that cannot be read, is refused whole with the reason.

## 3. On the OpenPMS API's connection

- **A PDF or TIFF.** The OpenPMS API prints a PDF's or a TIFF's pages after the claim form, each on its own page, once its capabilities
  list Feature `AttachmentPages` on `/clearinghouse/mailings` (specification, decision 2026-12-20). Until they do, Attach Files attaches the
  file's pages as pictures, one PNG each, named "<file> page 2 of 3": PDFium draws a PDF's pages (the long side 2000 pixels, about 180 dots
  an inch on a letter page), GDI+ reads a TIFF's. Once the API lists the feature, the file goes as it is, and the Send Claims warning no
  longer counts PDF and TIFF attachments as files the API cannot print.
- **What the API refuses to print although it lists the feature** goes as pictures still, so that nothing stops going
  (`ClaimAttachPages.NeedsPictures`):

  | File | What Attach Files does |
  |---|---|
  | a TIFF in fax group 3 (Compression 2 or 3) | its pages as pictures |
  | a PDF that may not be printed | its pages as pictures: who attaches it can read it |
  | a form with something filled in that has no picture of its own (no appearance) | its pages as pictures, with what was filled in: PDFium makes the pictures of texts and choices, a ticked box gets a cross under its own state's name (`PdfFormAppearances`, in a copy that is only drawn) |
  | such a form that does not let itself be changed | refused: print it to a PDF, and attach that one |
  | a PDF that needs a password to open | refused, as before: open it, print it to a PDF, and attach that one. The program does not ask for the password |
  | more than 200 pages | refused, as before: divide it, and attach the parts |

- **A file that was attached otherwise** (before, for another connection, or as a medical claim's EOB) and that the API cannot print: it
  refuses the claim before anything is sent, with the attachment's number (`claimattach.ClaimAttachNum`, always as "attachment 12") and what to
  do. Its words stand in Claims to Send and in Edit Claim's Delivery row, there with the file's name after the number. A refusal about all of a
  claim's attachments has no such number, and is shown as it is.
- **On a payer's website** the attached file itself is uploaded, as it is. **The cover letter of a paper claim** counts the pages that follow it.
- **A Word document** is refused on this connection: "The OpenPMS API cannot print a Word document with the claim, so it was not attached.
  In Word, save it as a PDF (File, Save As, PDF), then attach the PDF." Printing a Word document needs Word; the API runs on a server.
- **A primary EOB** keeps its own rules (PRIMARY-EOB).

Other connections (DentalXChange, EDS, NEA/Manual) get the file as it is, as Canadian attachments always did.

## 4. The OpenPMS API's part

- **Specification** (OpenPMS-Dental-API): `/clearinghouse/mailings` lists Feature `AttachmentPages` when the API prints the pages of a PDF
  (each page in its size, fitted to a letter page) and of a TIFF (each frame) after the claim form, for mail and for fax; a decision row
  dated 2026-12-20.
- **Implementation** (OpenPMS-Dental-API-Service): a design of the printing of the pages (rendering a PDF's pages on the server, a TIFF's
  frames, the limits, the failure reasons), the printable kinds of the attachment check, and the feature listed in the capabilities when
  built. Written there on 2026-12-30.

## 5. Tests

- `tests/OpenPmsApiTests/ClaimAttachmentsTests.cs`: PDF and TIFF printable only with the feature; the feature false without a session;
  Word refused with how to save it as a PDF, with and without the feature; the tests before keep the feature off.
- `tests/PdfLibraryTests/ClaimAttachFilesTests.cs`: the kinds by name; a text file made a PDF (one letter page with the text drawn on it,
  an empty file one page, 200 lines four pages, too large refused, the wrapping); a photo made a JPEG of its size, a file that is no picture
  refused; a PDF's pages and a TIFF's frames as PNGs; broken files refused whole.
- `tests/PdfLibraryTests/ClaimAttachRefusedTests.cs`: a made-up file of each kind that the API refuses (section 3), as pictures or refused
  with what to do; what was filled in is on the picture; an ordinary file goes as it is.

## Gallery

G-CLAIM-FILES: Edit Claim's Attachments tab for the OpenPMS API and for another connection, and Attach Files, before and after, at 100% and
150% ([port note](../port-notes/CLAIM-FILES.md#gallery)); approved by the owner on 2026-12-21.
