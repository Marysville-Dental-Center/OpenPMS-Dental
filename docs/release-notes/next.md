# Open PMS - Dental, next version: release notes (unreleased)

Open PMS - Dental is a fork of Open Dental (c) Open Dental Software, Inc. and contributors, licensed under the GNU GPL v2. It is not affiliated with or endorsed by Open Dental Software, Inc.

This file collects the notes of the version after 0.5 until it is released; the release renames it to `v<version>.md`. The notes of
0.5 are [v0.5.md](v0.5.md).

Releases are not code-signed yet: how to check this release's files is in the [code signing policy](../code-signing-policy.md), and what
the program sends, and when, in the [privacy statement](../privacy.md).

## So far

Fixes from the staff's report after 0.5 ([design](../specs/fb4-revisions.md#8-fb-4e-the-staffs-follow-up)):

- **Treatment Plan no longer closes the program.** Opening it sent the OpenPMS API "none" keys as 0, which the API refused, and the refusal
  ended the program. They are now left out; if the API still refuses or does not answer, the estimates last saved are shown, with a message.
- **A failed OpenPMS API request never closes the program.** It shows the API's reason, writes the crash report and keeps running.
- **The tooth chart grows as far as the screen allows.** Patient Info under it gets shorter, the free room at the right is used first, and
  Progress Notes keeps the width its columns need (no sideways scroll bar).
- **Group notes:** right-click in a group note you are typing for **Insert Auto Note...** and **Open Group Note...** (the window with the
  procedures attached); on the row's menu the first item is now named **Open Group Note...**.
- **The error window** shows its whole message (the top line was cut).

Records named the way staff know them ([design](../specs/record-names.md), [how-to](../how-to/see-which-record-an-alert-is-about.md)):

- **Alerts name the claim, not its number:** "the claim of Sampleton, Alex, 12/09/2026, Example Dental Benefits (primary), $412.00, Waiting
  to Send" in place of "claim 12", and the same for patients, appointments, procedures, tasks, payments, ERAs, deliveries and mailings. The
  details end with the numbers, for support. Double-click a name in the details to open it.
- **The Workflow window** shows what each run item is about (About column) and opens it on a double-click.
- **The OpenPMS API names the records** in its alerts, run items and refusals, so the program shows them without reading the practice
  database; with an older API it names them itself. A record you may not open, or of a clinic you are restricted from, shows by its kind
  ("the claim"). Names are never written to a log or a crash report.
- **The program's own messages and notes** name patients, claims, plans, task lists and supply orders instead of their numbers (the ERA
  auto split's notes, skipped statements, the e-mail duplicate message, image recovery, Predetermination Setup, Supply Stock, the plan merge
  warning, the camera bar, CRM's patient match).

Alerts that say what to do ([design](../specs/alert-open-targets.md), [how-to](../how-to/use-the-workflow-window.md#work-through-the-work-list)):

- **Tabs in the Alerts window:** All, Claims, Patients and appointments, Setup, Jobs and system, each with its count of open alerts; Mine
  filters every tab.
- **Open goes to the setting or record to fix:** an alert can open a setup window (Preferences on Account - General, Edit Clearinghouse,
  Edit Carrier, Front Desk Devices on PINs and others), an appointment or a patient's Account, each as its menu opens it.
- **An alert's details keep their lines**; the list shows each alert on one line.

A secondary claim's primary EOB ([design](../specs/primary-eob-attach.md), [how-to](../how-to/attach-images-to-a-claim.md#attach-the-primary-insurances-eob-to-a-secondary-claim)):

- **Primary EOB in Edit Claim:** on a secondary claim through the OpenPMS API, the Attachments tab's **Primary EOB** opens Attach Images
  with a folder for each of the primary claims' insurance payments with an EOB scanned, each page of a scanned PDF a tile of its own. A
  bulk check says how many other patients it pays, so only this patient's pages are picked. The picked pages are attached as one file the
  API sends as the claim's EOB, and the EoB box is checked.
- **No wrong warning for the EOB:** Send Claims no longer warns that a secondary claim's attached EOB (a PDF) cannot be printed; it warns
  only about an EOB the API cannot send, such as a TIFF.
- **PDFium** (BSD 3-Clause, `pdfium.dll`, x64) now ships with the program, to draw a PDF's pages; its notice is in THIRD-PARTY-NOTICES.txt,
  with the libraries compiled into the file (FreeType, libjpeg-turbo, OpenJPEG, Little CMS, zlib, ICU, HarfBuzz and others) and each one's
  license text.

The provider's pictures and narrative for the claim ([design](../specs/procedure-attachments-flow.md), [how-to](../how-to/send-claims-through-the-openpms-api.md#attachments-chosen-when-the-procedure-is-completed)):

- **One row for one tooth:** in Attachments for the Claim, procedures on the same tooth (or area) done the same day, such as a crown and
  its build-up, share one choice of pictures and one narrative, and **Complete** completes them all. **Separately for each procedure**
  splits them; a refusal of one says which and why. Procedures that need nothing are not listed, and the title line says how many need
  pictures or a narrative.
- **See the picture:** the picture under the mouse, or the one last clicked, shows large beside the pictures; a ticked picture has a tick
  in its corner, and the header says how many are ticked.
- **What is still needed, now:** the line under the list says what is chosen on screen ("Radiographs: 3 pictures ticked; Narrative: not
  written yet"); the payers' check runs when the draft is saved or completed.
- **No X-ray yet:** when no X-ray of the tooth from the last 12 months is there, the window says so; take one in Imaging and click
  **Refresh**.
- **The narrative** has spell check and your Quick Paste phrases (the **Quick Paste** button or the right-click menu); its header says which
  payer needs it.

## To do before the release

- Re-render the how-to picture of **Setup** > **eForms**, **Patient App** tab (`howto-eforms-patient-app.png`, EFormsWindowGallery
  `HowToScreenshots_EForms`) on a connected desktop, so it shows the **Patient portal** rows (0.5's known limitation); the release
  renames this file without this section.
