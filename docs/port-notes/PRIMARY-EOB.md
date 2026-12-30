# PRIMARY-EOB: a secondary claim's primary EOB pages in Attach Images, and the Send Claims warning (built)

The design: [primary-eob-attach.md](../specs/primary-eob-attach.md), with its [mocks](../specs/primary-eob-mocks/README.md); the owner's
decisions of 2026-12-19 ([owner-questions.md](../decisions/owner-questions.md#a-secondary-claims-primary-eob-the-api-finds-it-a-button-for-a-bulk-check-the-next-release-is-051-2026-12-19)).
For release 0.5.1. No schema change; the generated API client is unchanged (the API's rule is applied in the program, as the design says).

## Done

- **The API's rule** (`OpenPmsApiClaimAttachments`, business library): `IsEobName` (`PrimaryEOB_` or `MedicalEOB_` at the start, as
  written, or `EOB` in any case as a whole word, the neighbours not `char.IsLetter`), `IsEob` (a secondary claim only), `IsSendableEob`
  (PDF, JPEG, PNG, BMP, GIF, WebP), `HasEobAttached`, and `GetRefusal` and `GetWarning` with the claim's type. The 837's validation
  (`X837_5010`) warns only about an EOB the API cannot send ("Attached EOB the OpenPMS API cannot send (.tif)"), and about every other file
  it cannot print as before.
- **The primary's payments** (`PrimaryEobs`, business library): the type `P` claims of the patient with a claim procedure on one of the
  secondary's procedures, their claim procedures' distinct insurance payments, each payment's EOB scans in the order scanned, and the
  number of other patients it pays (`Claims.GetAttachedToPayment`); payments without a scan are left out, the rest ordered by check date.
  The pure parts (`GetPrimaryClaimNums`, `GetClaimPaymentNums`, `BuildPayments`) take their rows as arguments, so they are tested without
  a database. The folder's title and note, the page line, the shown name and the scan's kind are worded here too.
- **The attachment** (`PrimaryEobs.MakeFile`): a single picture page is copied byte for byte; anything else becomes one PDF made with
  PDFsharp, the PDF pages imported unchanged and each picture on a letter page (landscape when it is wider than high), fitted and centred,
  in the order picked. Its shown name is `PrimaryEOB_<yyyy-MM-dd>_<n>p<ext>`, formatted invariantly, naming no patient.
- **PDFium** (`PdfPagePictures`, program): the P/Invoke class of the design, `#nullable enable`, its functions in a nested `NativeMethods`.
  A form's fields are drawn after the page, by a call of their own (`FPDF_FFLDraw`): the page alone is without them (corrected 2026-12-30).
  One static lock serialises every call (PDFium is not thread-safe); `FPDF_InitLibrary` is called inside the lock before each use (it
  does nothing after the first call), so there is no static flag. The limits are constants with their reasons: 50 MB read, 200 pages
  drawn, 2000 pixels on a page's long side. A file PDFium cannot open, a missing or wrong `pdfium.dll`, or a page that cannot be drawn
  gives a result with the reason, never an exception; the log (`ClaimAttach`) gets the reason and the scan's number only.
- **The tiles** (`PrimaryEobTiles`, program): a scan read and drawn off the UI thread (`LoadScan`), one tile per page with "Page n of
  total", a scan that cannot be sent or read one tile that cannot be picked, with its text and no line under it; the preview drawn at the
  preview's size; the picked tiles grouped by payment.
- **`ThumbnailPicker`:** a group's note lines, drawn under the title on the header's second line (only a group with a note has one), and
  a tile that cannot be picked: a click, Ctrl, Shift, Ctrl+A, Space and the arrow keys skip it, and it is never drawn selected or focused.
  The layout takes each header's own height (a new `GetLayout` overload; the old one keeps its signature).
- **Attach Images** (`FormImageSelectClaimAttach`): given the payments, it loads the EOB folders first ("Loading the primary insurance's
  EOB pages..." meanwhile), then the picture folders as before. Attach saves each payment's picked pages as one file in the claim
  attachments folder (or cloud storage) under a new name and returns it as an EOB; its other picked pictures are attached as before. A
  database that keeps images in the database is refused with a message (as Import is).
- **Edit Claim:** **Primary EOB** (`butAttachPrimaryEob`) on the row of Add, Perio and Export, to their left, shown for a secondary claim
  whose clearinghouse is the OpenPMS API (`Attach_ShowPrimaryEob`). Without a payment with a scan it says the design's message. **Add**
  shows the same folders for such a claim. An EOB attached ticks **EoB** and does not raise the radiograph count.
- **The package:** `bblanchon.PDFium.Win32` 161.0.8206 (the newest stable on nuget.org on 2026-12-19), in `Directory.Packages.props` and
  the lock files of the program, PdfLibraryTests and UiRefreshTests by version and content hash; the program names it with
  `PrivateAssets="all"`, so it does not flow into the projects that reference the program. Its `runtimes\win-x64\native\pdfium.dll`
  (x64, no C runtime import) is copied to the top of the output by the program's win-x64 restore. `tools\Build-Release.ps1` lists it as a
  package file (byte for byte the package's), a native x64 file and a required file with its reason; the setup installs the staged folder
  whole, so `installer\OpenPmsDental.iss` is unchanged. THIRD-PARTY-NOTICES.txt names PDFium (BSD 3-Clause and Apache 2.0), the
  pdfium-binaries release `chromium/8206` that built the file, its build arguments and the PDFium commit
  (`9469fd74d12d2ed03cbbf600962d95cb032bf7b9`).
- **The libraries in pdfium.dll (done):** the notices first only pointed to the licence texts in PDFium's `third_party` folder, while
  BSD, IJG, FreeType, HarfBuzz, Anti-Grain Geometry and Unicode licences ask a binary to carry them. PDFium's entry now lists, under `Parts`, each
  library compiled into the file (FreeType, libjpeg-turbo, OpenJPEG, Little CMS, zlib, ICU, Abseil, HarfBuzz, Highway, libyuv, Brotli,
  fast_float, Dragonbox, Anti-Grain Geometry, libc++) with its revision (the one PDFium's DEPS pins, or PDFium's own copy), copyright
  and licence, and the file carries every licence text in full (new: BSD 2-Clause, FreeType, IJG, zlib, Unicode V3, ICU 1.8.1-57.1,
  HarfBuzz, Anti-Grain Geometry, the LLVM Exceptions), with the FreeType and IJG credit lines (also in NOTICE). The list comes from
  PDFium's build files for this build's arguments, each library checked in the file by its strings or tables; libpng, libtiff, bigint
  and simdutf, which pdfium-binaries' licence folder or PDFium's tree also name, are not in it. `ReleaseIdentityTests` checks the
  licence texts and the libraries. pdfium.dll also carries Microsoft's C runtime linked in, which the notices state (the owner's
  decision of 2026-12-19).
- **The EOB in a mailing's packet (done):** a secondary claim's mailing whose contents include the primary EOB (`Eob`, specification
  `90f10ed`) names it in Claims to Send's Packet column ("Claim form, EOB; 2 pages"; `OpenPmsApiClaimsToSend.GetPacketText`,
  `MailingsApiTests`).
- **Docs:** the how-tos [Attach images to a claim](../how-to/attach-images-to-a-claim.md#attach-the-primary-insurances-eob-to-a-secondary-claim)
  (with `howto-primary-eob.png`) and [Send claims through the OpenPMS API](../how-to/send-claims-through-the-openpms-api.md#attachments),
  the release notes, the roadmap, [ui-organization.md](../specs/ui-organization.md) row 71, [building.md](../develop/building.md).

## Differences from the design

- **By-total payments:** a primary claim's claim procedures without a procedure (`ProcNum` 0, a payment by total) count too: their
  payment pays that claim, so its EOB belongs to it.
- **Reading a scan:** the bytes are read from the storage directly (in the database, the local folder or cloud storage), the size checked
  before the file is read where the storage tells it, instead of `EobAttaches.GetPath`, which copies a cloud or database scan to a temporary
  file that nothing would remove.
- **"Already attached":** the words "(the claim already has a primary EOB attached)" go on the note's line under the title, not in the
  title, which does not fit on one line at 150% with them (as with the bulk check's line, found in the mocks).
- **Page numbers:** "Page n of total" counts the pages of the whole folder (all its scans), so a payment with two scans reads 1 to 4, not
  1 to 2 twice.
- **Scans that cannot be read:** a scan that is too large, missing or not a picture or PDF the program can draw is a tile that cannot be
  picked, like a TIFF, with its own words ("This scan cannot be read", "This PDF cannot be read", "This picture cannot be read").
- **Pictures in a joined PDF** are put on letter pages (fitted, landscape for a wide picture), so every page of the EOB has a paper size.
- **No image type for an EOB:** the claim's attachment kinds (the radiograph flag) are not recorded for an EOB attachment, so it is never
  counted or sent as a radiograph.
- **A WebP scan** is a tile that cannot be picked: the design's scan pictures are JPEG, PNG, BMP and GIF, and any other file is such a
  tile. The rule still lets a WebP EOB through (the API sends it).

## Tests

- `PrimaryEobRuleTests` (OpenPmsApiTests): every test case of the API's rule and more (the prefix's case, accented letters, digits),
  secondary only, the types that may be sent, the refusal and the warning for a secondary and a primary, a TIFF, a WebP and a file that is
  not the EOB; the primary claims and payments from rows; the payments' order, scans and bulk check; the words, in en-US.
- `X837AttachGoldenTests.Validate_Api_SecondarysEob_NotWarned_TiffEobNamed_PrimaryUnchanged` (GoldenOutputTests): the 837 validation's
  warning for a secondary's EOB.
- `PrimaryEobPaymentsDbTests` (BCLAIMTests): a secondary with two primaries and three payments, one a bulk check that also pays another
  synthetic patient; the payment without a scan and a primary of another procedure left out; nothing for a primary claim.
- `PrimaryEobPdfTests` (PdfLibraryTests): a three-page PDF made with PDFsharp drawn by PDFium (count, sizes, a white page with its black
  band), one page at the preview's size and at most 2000 pixels, a broken, cut, empty and too large file, 203 pages (200 drawn), eight
  threads at once; the attachment: PDF pages and pictures joined in the order picked (read back with PDFsharp and PDFium), a single
  picture copied as it is, the shown name, refusals.
- `PrimaryEobPickerTests` (FB2Tests): the header with a note is higher by its lines, unpickable tiles skipped by click, Ctrl, Shift, Ctrl+A
  and the arrow keys, a folder of unpickable tiles only, the folders built from scans (page lines, the TIFF's tile), grouping by payment,
  a scan that cannot be read.
- `ReleaseFilesTests.OutputFolder_HasPdfium_ThePackagesX64NativeAsset` and `InstallerTests` (ReleaseFlowTests): the package, its
  `PrivateAssets`, the release lists and the notice; the output's file is the package's x64 asset; a staged folder without it fails with
  its reason.
- The layout snapshot (`layout-snapshot/pilot.tsv`) records the button; the element inventory (`UI-13-inventory.tsv`) counts it.
- **Gallery** (`PrimaryEobGallery`, UiRefreshTests, `OPMS_PRIMARYEOB_GALLERY` names the folder): Edit Claim's Attachments tab before (a
  primary claim, as it was) and after (a secondary: Primary EOB), and Attach Images before (the FMXs) and after (a bulk check's folder from
  a synthetic three-page PDF drawn by PDFium and a TIFF, page 2 previewed), at 100% and 150%; it checks the button on Add's row and its
  text fitting, the folder's header lines fitting and no scrolling. Approved by the owner with release 0.5.1 (G-PRIMARY-EOB, 2026-12-19,
  "Approve and release"; rows of approved.tsv at 2aa7fba88).
