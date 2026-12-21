# Open PMS - Dental, next version: release notes (unreleased)

Open PMS - Dental is a fork of Open Dental (c) Open Dental Software, Inc. and contributors, licensed under the GNU GPL v2. It is not affiliated with or endorsed by Open Dental Software, Inc.

This file collects the notes of the version after 0.5.2 until it is released; the release renames it to `v<version>.md`. The notes of
0.5.2 are [v0.5.2.md](v0.5.2.md).

Releases are not code-signed yet: how to check this release's files is in the [code signing policy](../code-signing-policy.md), and what
the program sends, and when, in the [privacy statement](../privacy.md).

## So far

- **Send Later and Send Now on a failed claim:** Edit Claim's **Send Again** did not send anything; it is now named **Send Later**: it puts
  the claim back to Waiting to Send, and the claim, as you save it, goes with the next claims sent from Insurance Claims. **Send Now**
  beside it saves your changes and sends the claim at once. Both send the claim as it is now, never the copy that failed; Claims to Send's
  **Retry** is what sends the failed copy again as it was ([A claim's delivery](../how-to/send-claims-through-the-openpms-api.md#a-claims-delivery)).
- **PDF, Word and other files attached to a claim:** Edit Claim's **Attached Images** is now **Attached Files**, and **Attach Files**
  takes PDF, Word (DOC, DOCX) and text files for every claim, besides pictures; a phone's HEIC or WebP photo is attached as a JPEG and a
  text file as a PDF. For a claim the OpenPMS API mails or faxes, a PDF or TIFF goes as its pages, one picture a page, and a Word document
  is to be saved as a PDF first ([Attach images and files to a claim](../how-to/attach-images-to-a-claim.md#attach-a-pdf-word-document-or-other-file)).
- **Previews work when the printer cannot be drawn for:** an ERA's preview (and Print Progress Notes) no longer closes the program when
  Windows cannot use the chosen printer with the printout's settings. The preview uses the printer's own paper of the same size, or another
  installed printer that works, and says so in its title; Print in the preview still lets you choose the printer. If no printer works, a
  message says which printer failed and what to check ([FB-4j](../specs/fb4-revisions.md#13-fb-4j-a-printer-windows-cannot-draw-for)).
- **The tooth chart's resize frame is smooth, and the Chart's tabs keep its layout:** while you drag the tooth chart's corner, the blue
  frame follows the mouse without lag or leftover lines; clicking a tab above treatment entry (Movements, Draw, Enter Treatment and the
  others) with the tooth chart enlarged no longer moves Patient Info and Progress Notes over the chart
  ([FB-4i](../specs/fb4-revisions.md#12-fb-4i-the-frame-and-the-tabs)).
- **Resizable columns in every list:** in every list of the program (the CRM's, the modules', every window's), drag a column's right edge in
  the header to make it wider or narrower, or double-click the edge to fit the column to what it holds, as in a table in Windows. A column
  keeps the width you gave it while the module or window is open; when the columns are wider than the list, it scrolls sideways.
  Printouts and sheets keep their usual widths ([Resize a list's columns](../how-to/resize-list-columns.md)).
