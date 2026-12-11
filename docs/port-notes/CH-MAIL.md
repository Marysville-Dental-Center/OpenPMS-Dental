# CH-MAIL: the mailings to print, in Claims to Send (built)

Design: [clearinghouse-followups.md](../specs/clearinghouse-followups.md), section 4 (the owner's answers of 2026-12-10, section 11:
Claims to Send is one window with Held, To mail and Failed). The API's operations are in the specification the program is pinned to
(OpenPMS-Dental-API `a42e536`, `openapi/clearinghouse.yaml`); the pin does not move. It follows [HELD-CLAIMS](HELD-CLAIMS.md) and
[HELD-FAX](HELD-FAX.md). How-to: [Send claims and check eligibility through the OpenPMS API](../how-to/send-claims-through-the-openpms-api.md),
"Claims to send".

## Done

- **The client** (`Api/Clearinghouse/ClearinghouseApiClient`): `ListMailings(clinicNum)` (no `State`, page by page, at most 2000;
  `ClinicNum` only for one clinic), `PrintMailings(nums,labels)` (1 to 100 mailings, `Labels` `Packet`, `Sheet` or `None`, 120 seconds),
  `GetMailingDocument(num)` (`Part` `Packet`), both through `SendForMedia` with `application/pdf` only and refused whole unless the bytes
  start `%PDF-`; `MarkMailingPrinted`, `MarkMailingMailed(num,date,tracking)` (a date with no time; the tracking number trimmed, left out
  when blank) and `CancelMailing(num,reason)`. The seven operations are one set in `/capabilities` (`OperationIdsMailings`); when the API
  does not serve them, To mail says "The OpenPMS API does not offer the mailings to print that this version of Open PMS uses." and Held and
  Failed work as before. `tools/api-client/operations.txt` lists them; `ApiModels.g.cs` regenerated (additions only).
- **The logic** (`Eclaims/OpenPmsApiClaimsToSend`, renamed from `OpenPmsApiHeldClaims`; the mailings in `OpenPmsApiClaimsToSend.Mail.cs`):
  the rows (patient and carrier names from the practice database; the packet's contents in words and its pages), the mailings Print takes,
  the keys `opms-mail{MailingNum}-Printed`, `-Mailed` and `-Cancel`, the actions with the API's words for a refusal (a `409` for a cancelled
  mailing marked mailed or a mailed one cancelled), and the claim recorded as printed after Mark Mailed through a seam
  (`RecordClaimPrintedInDb`: an etrans `ClaimPrinted` by `Etranss.SetClaimSentOrPrinted`, as Insurance Claims' Print). The log gets mailing
  numbers and counts only.
- **Claims to Send** (`FormClaimsHeld`, the window Held Claims was; its class name kept): **Show** offers Held, To mail and Failed. With To
  mail shown, the send buttons give way to **Print**, **Labels** (With each packet, On a label sheet, None), **View**, **Mark Mailed...**
  and **Cancel Mailing...**; Refresh moved beside Close. The grid allows several rows for To mail. Each action checks Claim Send first.
  Insurance Claims' toolbar button is **Claims to Send**, and passes the clinic it shows (one clinic; otherwise all).
- **The PDF print preview** (`FormPdfPreview`, new): the PDF in WebView2's viewer, served from memory (`ODWebView2.NavigateToPdf`: a file
  of an in-memory page of `WebView2PageStore`, which now answers `.pdf` as `application/pdf`), with **Print...** (Windows' print dialog) and
  **Close**. Nothing is written to disk; the bytes are dropped when the window closes. After Print's preview the window asks "Did every
  packet print?"; Yes marks each printed.
- The layout snapshot, the grid's window list (`grid-windows/6.tsv`: the preview), the entry points (`entry-points.tsv`), the element
  inventory (`UI-13-inventory.tsv`) and [ui-organization.md](../specs/ui-organization.md) #39 have the change.

## Choices where the design left one

- **Mark Mailed and Cancel Mailing ask through the program's input box** (`InputBox`: a date, today by default, and the tracking number;
  the reason), not new windows.
- **Print sends the mailings it prints by number**: the selected ones, or every waiting one when none is selected, at most 100 per click
  (the API takes 500; a hundred packets is already a large print). The rest wait for the next Print.
- **A cancel reason is required**; a tracking number is optional. Both are refused whole when too long or holding control characters.
- **The window keeps its class name** (`FormClaimsHeld`), so its pictures and checks keep their names; only its texts say Claims to Send.

## Tests

- `OpenPmsApiTests`: `MailingsApiTests` (15) against `FakeClearinghouseApi`, which gains mailings (`FakeClearinghouseApi.Mail.cs`; the fake
  server now sends `application/pdf` answers as bytes): the list page by page and by clinic; the rows and the packet in words; what Print
  takes; the print's query and the PDF kept in memory with nothing marked; a PDF refused when it is not one; too many or a bad labels value
  refused before any call; Mark Printed's key, no body and a replay; Mark Mailed's date, tracking number and the claim recorded printed;
  a cancelled mailing's `409` with the others still mailed; Cancel's reason and a mailed one's `409`, and `404`; the `422` of an unknown
  mailing; not served (no call; Held still works); `403`; the API not answering (nothing recorded). `HeldClaimsApiTests` (13) pass
  unchanged. `412` does not apply: the mailing operations take no `If-Match`.
- Gallery G-CH-MAIL, 100% and 150%: Insurance Claims (`FormClaimsSend`), Claims to Send showing Held (`FormClaimsHeld`) and To mail
  (`FormClaimsHeld-ToMail`), Clearinghouse Payers (its line now names Claims to Send) and the PDF preview. The renamed button and moved
  Refresh change pictures the owner approved in G-HELD-CLAIMS and G-HELD-FAX, so they are in it for approval again. `ClaimsToSendGallery`
  (UiRefreshTests) draws what FitGallery cannot: the Mark Mailed and Cancel Mailing input boxes (WPF, `OPMS_CHMAIL_GALLERY`, a connected
  desktop), and the PDF in the preview. WebView2 draws on its own surface, which printing a window leaves blank, so for the preview
  (`OPMS_UI_HELD_GALLERY_STATE=mail`) the browser's PDF viewer shows a synthetic packet in a borderless window off the screen, at the
  picture's scale, and its picture is drawn where the viewer is.
  Approved by the owner on 2026-12-10 (`approved.tsv`, 8 pictures at d215fbd0f); the PDF preview, then drawn blank, was left out.
  The preview with the PDF and the two input boxes, drawn since, were approved by the owner on 2026-12-10 as G-CH-MAIL-2
  (`approved.tsv`, 6 pictures at ccaa24a4b).

## Not in this package

The mailings' events (`clearinghouse.mailing.*`) refresh To mail with API-EVENTS ([the design](../specs/clearinghouse-followups.md), section 7); until then, Refresh.
