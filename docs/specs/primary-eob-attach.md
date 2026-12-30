# A secondary claim's primary EOB: Attach Images' EOB pages and the Send Claims warning (PRIMARY-EOB)

Status (2026-12-19): **built** for release 0.5.1 ([port note PRIMARY-EOB](../port-notes/PRIMARY-EOB.md)); the built gallery approved with
that release (G-PRIMARY-EOB, "Approve and release", 2026-12-19). Owner decisions:
[owner-questions.md](../decisions/owner-questions.md#a-secondary-claims-primary-eob-the-api-finds-it-a-button-for-a-bulk-check-the-next-release-is-051-2026-12-19).

## Why

The OpenPMS API sends a secondary claim with the explanation of benefits (EOB) of its primary insurance on every channel (specification
`90f10ed`): uploaded on the payer's site, as pages after a faxed claim form, printed after a mailed claim form, and listed in the 837 as
`PWK` `EB`. It finds the EOB itself, before it asks anyone: the primary's ERA, printed for that claim only; or else the EOB scan of the
primary claim's insurance payment, when that payment pays only this patient's claims. It recognises one among the claim's attachments by
the shown file name (`DisplayedFileName` starting `PrimaryEOB_` or `MedicalEOB_`, or containing the word EOB in any case).

Two cases are left to the program:

1. **A bulk check.** The payment pays several patients' claims, so its EOB scan shows other patients, and the API never sends it by itself.
   A person picks this patient's pages. The owner chose a button for it, staff picking the pages by their pictures, drawn with PDFium.
2. **The Send Claims warning.** Send Claims warns about any attached file the API cannot print as a claim image (a PDF, for instance);
   an EOB on a secondary is not a claim image, and the API prints or sends it, so the warning is wrong for it.

Attach Images cannot give a file one of the EOB names (it names every file by the patient and a number), so no other path is changed.

## 1. The EOB pages in Attach Images

**Where** (ui-organization U12, one window for one job): Edit Claim's **Attach Images** already lets staff pick a claim's pictures as
tiles under their folders, with a large preview, Ctrl+click and Shift+click. The EOB pages are one more folder there, and not a new
window. Edit Claim gets one button to open it on that folder.

- **The button:** **Primary EOB** in the Attached Images group of the NEA/Manual page, on the row of **Add**, **Perio** and **Export**, to
  their left. It shows only for a secondary claim (`ClaimType` `S`) whose clearinghouse is the OpenPMS API. It opens Attach Images
  scrolled to the EOB folder. Without one, it says "The primary claim has no insurance payment with an EOB scanned. Scan it in the
  payment's EOB window (Batch Insurance, EOB), or let the OpenPMS API find the primary's ERA." **Add** shows the same folder too, at the
  top.
- **The folder:** one folder for each insurance payment of the secondary's primary claims that has EOB scans. Its title is "Primary EOB:
  <carrier>, check <number>, <date>, <amount>". For a bulk check a second line of the folder's header says "(also pays <n> other
  patients: pick this patient's pages)": the title does not fit on one line at 100% or 150% (found in the mocks). The tile picker
  (`ThumbnailPicker`) gets a group note, drawn on a second header line that only a group with a note has, and a tile that cannot be
  picked (by a click, Shift, Ctrl, Ctrl+A or the arrow keys). Its tiles are the scans' pages, in the order they were scanned:
  - a picture file (JPEG, PNG, BMP, GIF) is one page;
  - a PDF is one tile for each page, drawn by PDFium;
  - a TIFF or any other file is one tile saying "This file cannot be sent as the EOB (.tif)", which cannot be picked and has no line
    under it.

  A page's line under the picture is "Page <n> of <total>". The preview shows the page large. Attach Images scrolls when its folders
  do not fit, as it does today.
- **The primary claims:** the claims of type `P` of the same patient that have a claim procedure on one of the secondary's procedures,
  whatever their status. Their insurance payments are the distinct `ClaimPaymentNum` of those claim procedures, and their scans the
  payments' `eobattach` rows (`EobAttaches.Refresh`, `GetPath` for local, in-database and cloud storage). A payment is a bulk check when
  `Claims.GetAttachedToPayment` gives more than one patient.
- **Attach:** the picked pages of one payment become one attachment.
  - A single picture page is copied as it is.
  - Anything else becomes one PDF, made with PDFsharp: the PDF pages are imported unchanged and the picture pages placed as pages
    (`ImageHelper.GetBitmapPDF`), in the order shown.

  Pages from two payments become two attachments. Each is saved in the claim attachments folder (EmailAttachments, or cloud storage, as
  Attach Images saves files) under a new name. Its shown name is `PrimaryEOB_` + the payment's date (`yyyy-MM-dd`) + `_` + its page
  count + `p` + the extension, e.g. `PrimaryEOB_2026-12-10_2p.pdf`, which names no patient. The **EoB** box is ticked. As every
  attachment in Edit Claim, they are saved at **OK** by the claims area's route (the program's or the OpenPMS API's, `ClaimsEditRouted`),
  and the radiograph count is not raised for them.
- **Already attached:** when the claim already has an attachment the API takes as its EOB, the folder title adds "(the claim already has
  a primary EOB attached)", and Attach still adds what is picked.

### PDFium

- **The package:** the pdfium-binaries project's NuGet package `bblanchon.PDFium.Win32`, the newest stable version, locked by version and
  content hash like every package (no new kind of download). Its `pdfium.dll` (x64) ships beside the program.
- **The source:** PDFium is Google's PDF engine, the one in Chrome and Edge (https://pdfium.googlesource.com/pdfium). Its licence is BSD
  3-Clause (with Apache 2.0 parts), which the AGPL allows. The binary is built by the pdfium-binaries project's public build
  (https://github.com/bblanchon/pdfium-binaries), whose release names the PDFium commit. NOTICE and the release's licence list name both
  sources.
- **What the program calls:** a small `#nullable enable` P/Invoke class (`PdfPagePictures`, in the program's project): `FPDF_InitLibrary`,
  `FPDF_LoadMemDocument`, `FPDF_GetPageCount`, `FPDF_LoadPage`, the page size, `FPDFBitmap_CreateEx`, `FPDF_RenderPageBitmap`,
  `FPDF_FFLDraw` for what is filled in in a form, which the page alone is without, and the matching closes. Each call is from one thread at a time (PDFium is not thread-safe), off the UI thread, as the thumbnails are loaded today.
- **Untrusted input:** a scan is read whole into memory only up to 50 MB. At most 200 pages are drawn. A page is drawn at no more than
  2000 pixels on its long side. A file PDFium cannot open is one tile saying so, and the log gets the reason, never the file's name. The
  limits protect the program and do not shape how the practice runs, so they are constants, each with its reason, not settings.

## 2. The Send Claims warning, and Attach Images' refusal

`OpenPmsApiClaimAttachments` gets the API's rule (from its `is_eob_name`, `eob_for_claim` and `images_of`), and the warning and the
refusal follow it:

- **The rule:** an attachment is the claim's EOB when the claim is a secondary (`ClaimType` `S`) and its `DisplayedFileName` starts with
  `PrimaryEOB_` or `MedicalEOB_` (as written, case counts), or contains `EOB` in any case as a whole word. A whole word means the
  characters before and after it, where there are any, are not letters (Unicode letters, `char.IsLetter`); digits, `_`, `-`, `.` and
  spaces are boundaries. The API's test cases are the program's too:
  - taken: `PrimaryEOB_claim1.pdf`, `MedicalEOB_scan.jpg`, `EOB.pdf`, `primary eob 2026.png`, `scan_Eob-1.jpg`;
  - not taken: `Teobaldo.png`, `bmx.jpg`, `jeobs.pdf`, `""`, `radiograph.png`.
- **What it may be:** a PDF, or a JPEG, PNG, BMP, GIF or WebP picture. A TIFF fails the API's delivery ("...the clearinghouse cannot
  print: attach it as a PDF, JPEG or PNG").
- **The warning:** the Warnings column says nothing about an EOB the rule takes and may send. It still names a TIFF EOB ("Attached EOB the
  OpenPMS API cannot send (.tif)"), every file on a primary claim as today, and every file that is not the EOB.
- **The refusal** in Attach Images: an EOB the rule takes is let through on a secondary when its type may be sent. Everything else is
  refused as today. In practice only the EOB folder's attachments have such names.

## 3. What is not changed

- The medical EOB prompt and its `MedicalEOB_` attachments.
- Other clearinghouses: the button and the folder are for the OpenPMS API only. With another clearinghouse, an EOB goes the way it
  went before.
- "Did every packet print?" does not name the EOB (not asked for).
- A tertiary claim (`ClaimType` `Other`): not covered. The API's rule is for secondaries only, and that is an open owner decision on the
  API's side.

## 4. Tests

- **The rule:** every test case above; the warning and the refusal for a secondary and a primary, a TIFF, a WebP, and a file that is not
  the EOB.
- **The primary's payments:** a secondary with two primaries and three payments, one of them a bulk check; payments with no scans are
  left out. In the database suites, synthetic patients only.
- **The pages:** a PDF made in the test with PDFsharp, three pages, drawn by `PdfPagePictures` (page count, sizes, a broken file, the
  limits).
- **Making the attachment:** picked pages joined in order; a single picture copied as it is; the shown name; the EoB box.
- **Release:** `pdfium.dll` in the release's file list, its licence named, the package locked.
- **The gallery:** Edit Claim's Attachments tab with the button, and Attach Images with a bulk check's folder, at 100% and 150%.

## 5. To settle with the API's specification

Asked of the OpenPMS API's specification session on 2026-12-19, and answered the same day (API-Service `92a3811`):

1. Several `PrimaryEOB_` attachments on one secondary (two payments) are all sent, in the order they were attached (`ClaimAttachNum`),
   merged into one PDF.
2. A PDF made from picked pages is sent as it is; any PDF with at least one page is.
3. Once any attachment matches the rule, the API uses only what is attached (no ERA or scan of its own), so nothing is sent twice. The
   attachment's `claimattach.created` event starts a run that sends the waiting secondary and closes its work-list item.

The work-list item (`claim_primary_eob.{n}`, "Attach the primary insurance's EOB to a secondary claim") says which case it is: with no ERA
and no scan, to scan the EOB into the primary claim's insurance payment; for a bulk check, to click **Open** and then **Primary EOB** in
Edit Claim and pick this patient's pages.

## Mocks

Before the build: Edit Claim's Attachments tab before and after, and Attach Images with a bulk check's EOB folder, at 100% and 150%,
with fictional patients, payers and pages.

Mocks: [primary-eob-mocks](primary-eob-mocks/README.md) (Edit Claim's Attachments tab before and with the Primary EOB button; Attach Images
before and with a bulk check's EOB folder, at 100% and 150%).
