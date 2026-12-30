# Attach images and files to a claim

Attach a patient's X-rays and photos to a claim by picking them from thumbnails: each picture on its own, dated, with its tooth numbers.
Attach a PDF, a Word document or a text file from **Import**.

![Attach Files for a fictional patient: bitewings, FMX films and photos under their folders, two films selected and the second one previewed](../screenshots/howto-attach-images.png)

## Attach pictures

1. Open the claim in **Edit Claim**, then the **Attachments** tab, and click **Add** under **Attached Files**. **Attach Files** opens.
2. The patient's pictures are under their folders, newest first. Under each picture are its date and its tooth numbers (its description
   when it has no teeth). A picture in a mount, such as one film of a bitewing series, is shown and attached on its own.
3. Click a picture to see it large on the right, as the claim will get it. **Ctrl**+click adds or removes one, **Shift**+click selects a
   run of them; the arrow keys move and **Ctrl+A** selects all.
4. Click **Attach** (or double-click a picture). The selected pictures are added to the claim's attachments, and the radiograph count
   goes up by one for each.

**Import**, **Snipping Tool** and **Paste Image** still add a picture from a file, a snip or the clipboard; it is saved in the claim
attachments folder and attached at once.

## Attach a PDF, Word document or other file

Click **Import** in **Attach Files** and pick the file. A claim takes pictures (JPEG, PNG, GIF, BMP, TIFF), phone photos (HEIC, WebP: attached
as a JPEG), PDF, Word (DOC, DOCX) and text files (attached as a PDF).

When the claim goes through the OpenPMS API, which prints the attachments when it mails or faxes the claim:

- a PDF or TIFF is attached as its pages, one picture a page ("narrative page 1 of 2.png"), until the API prints PDF pages itself; afterwards
  only a file that it cannot print is: an older kind of fax, a PDF that may not be printed, some forms;
- a PDF that needs a password is refused: open it, print it to a PDF (Microsoft Print to PDF), and attach that one;
- a PDF or TIFF with more than 200 pages is refused: divide it, and attach the parts;
- a Word document is refused: in Word, **File** > **Save As** > **PDF**, then attach the PDF.

## Attach the primary insurance's EOB to a secondary claim

A secondary claim sent through the OpenPMS API goes with the primary insurance's explanation of benefits (EOB). The API finds it itself
(the primary's ERA, or the EOB scanned for a payment that pays only this patient); attach it yourself when the primary's payment is a bulk
check that pays other patients too, or to send a page you choose.

1. In **Edit Claim** of the secondary claim, on the **Attachments** tab, click **Primary EOB** (left of **Add**; it shows for a secondary
   claim through the OpenPMS API). **Add** shows the same folders.
2. **Attach Files** lists a **Primary EOB** folder above the picture folders for each insurance payment of the primary claims that has
   an EOB scanned in Batch Insurance: its carrier, check number, date and amount. A bulk check's second line says how many other patients
   it pays: pick this patient's pages only. Each page of a scanned PDF is a tile of its own; a scan the API cannot send (a TIFF) is shown
   but cannot be picked.
3. Click a page to see it large, **Ctrl**+click or **Shift**+click for more, and click **Attach**. The pages become one attachment named
   `PrimaryEOB_` with the date (a PDF when there is more than one page), the **EoB** box is checked, and the radiograph count is not
   raised. The API sends it as the claim's EOB.

If no payment has an EOB scanned, **Primary EOB** says so: scan it in the payment's EOB window (Batch Insurance, **EOB**), or leave it to
the API, which finds the primary's ERA.

![Attach Files for a fictional secondary claim: a bulk check's Primary EOB folder with three PDF pages and a TIFF that cannot be sent, above the FMXs; page 2 selected and previewed](../screenshots/howto-primary-eob.png)

## Choose the folders it shows

By default every folder shows. To show only some (for example BWs, FMXs, Panos, Tooth Charts and Photos):

1. **Setup** > **Definitions** > **Image Categories**, and double-click a folder.
2. Check **Show when attaching images to a claim**, and **Save**. Do the same for each folder to show.

Once one folder is checked, only the checked folders show. Uncheck them all to show every folder again.

![The FMXs folder's edit window with Show when attaching images to a claim checked](../screenshots/howto-image-folder-claims.png)

## See also

- Sending the attached images with the claim: [Send claims through the OpenPMS API](send-claims-through-the-openpms-api.md#attachments).
- Reference: [the design, section 4](../specs/fb4-revisions.md#4-fb-4c-claim-attachments-as-pictures), [port note FB-4](../port-notes/FB-4.md);
  PDF, Word and other files: [design](../specs/claim-attach-files.md), [port note CLAIM-FILES](../port-notes/CLAIM-FILES.md);
  the primary's EOB: [design](../specs/primary-eob-attach.md), [port note PRIMARY-EOB](../port-notes/PRIMARY-EOB.md).
