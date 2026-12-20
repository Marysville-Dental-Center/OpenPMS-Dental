# PRIMARY-EOB mocks

Pictures of a secondary claim's primary EOB pages in Attach Images, from the [PRIMARY-EOB design](../primary-eob-attach.md#1-the-eob-pages-in-attach-images),
made for the owner to review before the build. Each "after" picture is marked "MOCK: NOT BUILT". Each "before" picture shows the program as
it is. Orange outlines with numbers point at each change, and the band under the picture explains them. Every picture is at 100% and at
150% (`-150`). The patients, payer, check and pages are fictional.

| Window | Files | What it shows |
|---|---|---|
| Edit Claim, today | `primaryeob-claim-before.png`, `primaryeob-claim-before-150.png` | The Attachments tab on its NEA/Manual page for a claim whose clearinghouse is the OpenPMS API: the attachment ID made by Open PMS, the line saying the images go to the payer, two images attached, two radiographs. |
| Edit Claim, a secondary claim | `primaryeob-claim-after.png`, `primaryeob-claim-after-150.png` | The same page with **Primary EOB** on the row of Add, Perio and Export, to their left, as high as they are and 6 px from Add. |
| Attach Images, today | `primaryeob-pick-before.png`, `primaryeob-pick-before-150.png` | The patient's FMXs folder with four films, the first selected and shown in the preview. |
| Attach Images, from Primary EOB | `primaryeob-pick.png`, `primaryeob-pick-150.png` | A bulk check's folder first: "Primary EOB: Example Dental Plan, check 4417, 12/10/2026, $1,284.00", and on a second line "(also pays 3 other patients: pick this patient's pages)". Its tiles are a PDF's three pages ("Page 1 of 3" to "Page 3 of 3") and a TIFF that cannot be sent. Page 2, the one with Sam Rivera, is selected and shown large. The FMXs folder is below. |

## What the drawing showed

- **The folder's title does not fit on one line.** The payment and the bulk check's words together are wider than the picker at 100% and
  at 150%, so the header would cut them. The mock puts the bulk check's words on a second line of the folder's header. The picker's
  headers hold one line today, so the build needs a header with a second line (`ThumbnailPicker`). In the mock the header has the
  height of two of today's headers and the gap between them; a built two-line header can be lower.
- **The TIFF's tile** is drawn as the picker draws a tile with no picture. That it cannot be picked (by a click, Shift, Ctrl+A or the
  arrows) is new to the picker. Its line under the picture is left empty, because the design gives "Page n of total" only for pages.

## How they were made

`tests/UiRefreshTests/PrimaryEobMocks.cs` (opt-in `OPMS_PRIMARYEOB_MOCKS`) draws the real windows at 100% and 150%. Nothing is shown and no
database is used.

- **Edit Claim** is built as the galleries build it (no Load), with the CH-ATTACH gallery's two images and Edit Claim's own
  `Attach_ShowOpenPmsApi`. For the after pictures, the test adds the button at 96 dpi, so the layout manager scales it like the
  designer's buttons. The test checks that the text fits the button.
- **Attach Images** runs without its Load, which reads the patient's pictures from the database. The test sets up the window's picker as
  Load does and gives it the folders the build will give it. The films are the FB-4c gallery's synthetic films, and the EOB pages are
  synthetic letter pages drawn by the test. The mock draws the two-line header over the room of an empty header. The test checks that
  each line fits and that the one-line title does not.

FormClaimEdit, FormImageSelectClaimAttach and ThumbnailPicker are not changed.
