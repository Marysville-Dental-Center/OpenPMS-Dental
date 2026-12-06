# Open PMS - Dental, next version: release notes (unreleased)

Open PMS - Dental is a fork of Open Dental (c) Open Dental Software, Inc. and contributors, licensed under the GNU GPL v2. It is not affiliated with or endorsed by Open Dental Software, Inc.

This file collects the notes of the version after 0.2.1 until it is released; the release renames it to `v<version>.md`. The notes of
0.2.1 are [v0.2.1.md](v0.2.1.md).

## So far

What this version brings since 0.2.1:

- **A new licence for the program's own code: the GNU AGPL, version 3 or later** (owner, 2026-12-05). Everything Open PMS - Dental adds
  to or changes in Open Dental is under the GNU Affero General Public License, so a changed version offered to users over a network, as a
  hosted service for example, must offer them its source. Open Dental's own code keeps the GNU GPL, version 2 or later. The program folder
  now has `LICENSE` (the AGPL), `LICENSE-GPL-2.0.txt` and `LICENSE-GPL-3.0.txt`; `LICENSE-AGPL-3.0.txt` is gone, its text is `LICENSE`.
  Help > About > View Licenses, the setup's License Agreement page and the start-up splash say so ([NOTICE](../../NOTICE)).
- **Notes typed in Progress Notes** (staff feedback package FB-2a): a procedure's note, or a group note, opens for typing in its own row of
  the Chart module's Progress Notes (double-click, a click on the note line, Enter or F2), with Auto Note under it; Ctrl+Enter or leaving
  the row saves, Esc reverts. Procedure Info's and the Group Note window's rules apply (permissions, signatures, the merge when another user
  saved first). A new group note opens in its row. The right-click menu gains Edit Procedure..., Auto Note..., Add Procedure... and Sign
  Note..., which signs several notes with one signature. The Signed column shows the signer, or "Unsigned". Two settings in Setup >
  Preferences > Chart - Procedures: a double-click edits the note (on), a group note's second signature box (off).
  [How-to](../how-to/type-notes-in-progress-notes.md).
- **Insurance payments typed into Edit Claim** (FB-2a): Deduct, a new Allowed column, Ins Pay, Write-off, Remarks and Pay Tracking take
  typing in the claim's procedure list, with By Procedure's starting values and checks; the typed rows are shaded and Claim Status reads
  Received in italic until Save Payment. New buttons: Save Payment, Undo, Deductible, Write Off Unpaid. By Procedure and the other payment
  windows stay. [How-to](../how-to/enter-a-claim-payment.md).
- **Images out of a mount and into one** (staff feedback package FB-2b): in Imaging, **Save as Single Image** (right-click a mount's
  image, or **Single Image** in the unmounted bar) and **Split into Single Images** take images out of a mount; several images selected with
  Ctrl+click or Shift+click go into a new mount with **Group into Mount...** (a mount layout filled by teeth, or a simple grid). Nothing is
  copied or deleted. [How-to](../how-to/take-images-out-of-and-into-mounts.md).
- **Two modules at once** (staff feedback package FB-2c): any module but the CRM opens in its own window (right-click its button on the module
  bar, or Shift+click), beside the main window or on a second monitor. It always shows the current patient, refreshes after a change in the
  other module, saves its notes when you leave it, and opens again where it was at your next sign-in. On a wide screen, a second module can
  also show on the right side of the main window (right-click a button, **Show on the right side**); the choice is remembered for each
  module on the left.
  [How-to](../how-to/see-two-modules-at-once.md).
- **Blockouts dragged on the schedule** (staff feedback package FB-2b): in the Appointments module a blockout is moved by dragging it to
  another time, operatory or day (week view), resized from its bottom edge, and opened in Edit Blockout by a double-click on its top band
  (anywhere on one that blocks scheduling); elsewhere in an ordinary blockout a double-click still books. A drop that would be refused shows
  the not-allowed pointer; a blockout changed on another computer is not moved; each move is audited with both places.
  [How-to](../how-to/move-resize-and-edit-blockouts.md).
- **Camera photos go to one category** (staff request): every camera photo and video, quick or in a photo mount, goes to the **Camera
  photo category** in Setup > Imaging, never to the category selected in the image list. When it is not set, the first Camera click asks
  for it. [How-to](../how-to/take-intraoral-photos.md).
- **Routine maintenance, round 2** (MAINT-2): a checklist step can carry a picture of what it looks for (a colour gradient, a reference
  pattern), shown beside the checklist while recording; a result can be **Yes/No** with its failing answer; when a check fails,
  **Corrective actions** must be filled in, and the history shows them; due dates fall on work days only (a day someone is scheduled and not
  a practice holiday; the weekdays of **Work Days...** past the schedule), moved to the work day before. A schema step adds three columns to
  the program's own maintenance tables. [How-to](../how-to/track-routine-maintenance.md).
- **Extra X-rays in a layout** (staff request): once every slot of a layout has an X-ray, the sensor stays ready and further X-rays go to
  the layout's unmounted bar as Extra 1, Extra 2, ... until End, instead of finishing the session or going to unassigned captures.
  [How-to](../how-to/take-x-rays.md).
- **Windows beside the program** (FB-2d): Perio Chart, Lab Case, Edit Claim, Commlog, Insurance Plan, Edit Patient, Edit Procedure,
  Edit Appointment and Payment open in their own window beside the program from the modules, so the modules stay usable (several new commlogs can be open at once); changing patient, logging off or closing asks about unsaved changes. Perio Chart opens full screen with a larger
  chart. **Edit Claim is one person at a time:** anyone else gets the claim read-only, with a band naming who has it and Edit now once it
  is closed; Security Admin can release a hold (logged). A stopped computer's hold is freed after 5 minutes, a setting in Setup >
  Preferences > Account - Claim Receive.
  **An insurance plan changed elsewhere** (another window or computer) since its window opened is not saved over: Save says so and asks to
  open the plan again.
  **An appointment moved elsewhere** (dragged on the schedule, broken, or changed on another computer) since its window opened is not saved
  over: Save says so and offers to open it again with its current time, operatory and status.
- **Maintenance through the OpenPMS API** (MAINT-API-1, MAINT-API-2): routine maintenance reads and writes its data only through the
  OpenPMS API, on every computer, from this release; there is nothing to turn on. **Before updating:** update the OpenPMS API to the
  release that serves maintenance, and give every computer the API's address and certificate. On a computer without an address, or while
  the API is not answering, maintenance says so and offers Retry; nothing is written to the database instead. A computer still on an
  earlier release cannot open the database until it is updated. Recording a completion and deleting an item now write their audit entries
  in the business layer, whichever window does it. [How-to](../how-to/set-up-the-openpms-api.md#parts-of-the-program-that-use-the-api).
- **Prescription templates imported from a file** (RX-IMPORT): Setup > Prescriptions has **Import...**, which reads a CSV file of
  templates, refuses a file with any mistake (listing each by row and column), previews the rest and adds the new ones; rows already there
  are skipped. [How-to](../how-to/import-prescription-templates.md).
- **Fixed: discount plan years** (found in testing; Open Dental's own rule): when a discount plan subscription starts on a day other than
  January 1, a procedure dated earlier in its year than the start's anniversary was counted in the wrong plan year, one year too late (a
  plan from 1 March 2020: a procedure on 1 February 2023 counted in the year from 1 March 2023), so its annual maximum and frequency
  limits could be missed or wrongly applied. It now counts in the year from 1 March 2022.
- **Each patient has a different e-mail address** (UNIQUE-EMAIL): no two patients share one; Non-patient, Archived and Deleted charts are
  exempt. Saving an address
  another patient has stops with a message naming that patient. "Same for family" in Edit Patient now copies phones only (**Phones same for
  entire family**), Add Family never copies the first member's address, and merging patients moves the address to the patient merged into
  when it has none. Reports > Standard > Lists has **Patients Sharing an E-mail Address**. **Before updating:** this update waits while
  patients share an address; it lists them (Print, Export) and changes nothing. Correct them in the version you run now, then update.
  [How-to](../how-to/give-each-patient-their-own-email-address.md).
- **Fixed: main menu widths** (owner feedback): **Phone** is as wide as its text once the softphone registers (it kept the width of "Phone
  (not registered)"); each drop-down fits the items it shows, with no empty space on the right (it counted hidden items and added a fixed
  allowance); at 150% and other Windows scales the top menu's words are no longer spread apart (their width was scaled twice).
- **Fixed: call recordings for the Admin group** (owner): Listen to Call Recordings was granted to no group, so nobody could play a call
  recording until an administrator ticked it in Setup > Security. The upgrade now gives it to every user group that has Security Admin;
  other groups still get it only when an administrator ticks it.
- **Fixed: Merge Patients and the ortho placement date** (owner; Open Dental's own code): merging two charts no longer overwrites or clears
  the kept chart's ortho placement date override; the merged chart's date is used only when the kept chart has none, as for the emergency
  contact and the ortho months override.

Database steps: 2026120301 adds the program's own table `forkrecordlock` (Edit Claim's holds); 2026120401 adds a step picture, a Yes/No
failing answer and the corrective actions to the program's own maintenance tables (`maintstep`, `maintfield`, `maintrecord`); 2026120501
makes the patient portal column `patient._portal_active_email` the address of every chart but Non-patient, Archived and Deleted ones, with its unique key, the one recorded exception to
Open Dental's tables (it runs only once no two patients share an address); 2026120510 removes the switch rows of the areas routed to the
OpenPMS API, which nothing reads any more, and is the step that comes with routing maintenance; 2026120520 gives Listen to Call Recordings
to every user group that has Security Admin. The settings
are rows of the program's own settings table.
